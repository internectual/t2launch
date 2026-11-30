import http.server
import importlib.util
import os
from pathlib import Path
import socket
import threading
import unittest
from unittest import mock
from xml.etree import ElementTree as ET
from xml.sax.saxutils import escape

SPEC = importlib.util.spec_from_file_location("upnp_igd", Path(__file__).resolve().parents[1] / "runtime" / "upnp_igd.py")
igd = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(igd)


class Router(http.server.BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass

    def respond(self, xml, status=200):
        data = xml.encode()
        self.send_response(status)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if self.path == "/redirect":
            self.send_response(302)
            self.send_header("Location", "http://192.0.2.42/never")
            self.end_headers()
            return
        self.respond(f"""<root xmlns="urn:schemas-upnp-org:device-1-0">
          <!-- a typical router emits XML comments -->
          <device><deviceType>urn:schemas-upnp-org:device:InternetGatewayDevice:1</deviceType>
          <serviceList><service><serviceType>{igd.SERVICES[1]}</serviceType>
          <controlURL>/wan</controlURL></service></serviceList></device></root>""")

    def do_POST(self):
        assert self.path == "/wan"
        name = self.headers["SOAPAction"].strip('"').split("#")[1]
        xml = ET.fromstring(self.rfile.read(int(self.headers["Content-Length"])))
        request = igd.xml_values(xml[0][0])
        self.server.calls.append((name, request))
        values = {}
        if name == "GetExternalIPAddress":
            values = {"NewExternalIPAddress": self.server.wan}
        elif name == "GetSpecificPortMappingEntry":
            if not self.server.entry:
                self.respond("<Fault><errorCode>714</errorCode></Fault>", 500)
                return
            values = self.server.entry
        elif name == "AddPortMapping":
            self.server.entry = dict(request)
            if self.server.permanent:
                self.server.entry["NewLeaseDuration"] = "0"
        elif name == "DeletePortMapping":
            self.server.entry = {}
        fields = "".join(f"<{key}>{escape(value)}</{key}>" for key, value in values.items())
        self.respond(f"<Envelope><Body><{name}Response>{fields}</{name}Response></Body></Envelope>")


class PortMappingTests(unittest.TestCase):
    def setUp(self):
        self.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Router)
        self.server.calls = []
        self.server.entry = {}
        self.server.wan = "8.8.4.4"  # synthetic reply, never contacted
        self.server.permanent = False
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.url = f"http://127.0.0.1:{self.server.server_port}/wan"
        self.mapping = igd.Mapping("127.0.0.1", self.url, igd.SERVICES[1], "192.168.70.12", 28175)

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()

    def test_insert_refresh_and_delete_owned_udp_lease(self):
        for _ in range(2):
            self.assertEqual(self.mapping.refresh(), ("8.8.4.4", igd.RENEW))
        adds = [args for name, args in self.server.calls if name == "AddPortMapping"]
        self.assertEqual(len(adds), 2)
        self.assertEqual(adds[0]["NewProtocol"], "UDP")
        self.assertEqual(adds[0]["NewExternalPort"], "28175")
        self.assertEqual(adds[0]["NewInternalPort"], "28175")
        self.assertEqual(adds[0]["NewInternalClient"], "192.168.70.12")
        self.assertEqual(adds[0]["NewLeaseDuration"], "300")
        self.assertEqual(adds[0], adds[1])
        self.mapping.remove()
        self.assertFalse(self.server.entry)

    def test_cannot_replace_or_remove_existing_mapping(self):
        entry = {"NewInternalPort": "28175", "NewInternalClient": "192.168.70.12",
                 "NewPortMappingDescription": "owned by another app"}
        self.server.entry = entry.copy()
        with self.assertRaisesRegex(igd.IGDError, "already has a mapping"):
            self.mapping.refresh()
        self.mapping.remove()
        self.assertEqual(self.server.entry, entry)
        self.assertNotIn("AddPortMapping", [name for name, _ in self.server.calls])
        self.assertNotIn("DeletePortMapping", [name for name, _ in self.server.calls])

    def test_cgnat_and_permanent_leases_not_advertised(self):
        self.server.wan = "100.65.2.3"
        with self.assertRaisesRegex(igd.IGDError, "no public IPv4"):
            self.mapping.refresh()
        self.assertFalse(self.server.entry)
        self.server.wan = "8.8.4.4"
        self.server.permanent = True
        with self.assertRaisesRegex(igd.IGDError, "finite"):
            self.mapping.refresh()
        self.mapping.remove()
        self.assertFalse(self.server.entry)

    def test_worker_cleans_up_on_lifetime_eof(self):
        read, write = os.pipe()
        mapped = threading.Event()
        with mock.patch.object(igd, "choose_mapping", return_value=self.mapping):
            def printer(message, *_, **__):
                if message == "8.8.4.4":
                    mapped.set()
            with mock.patch("builtins.print", side_effect=printer):
                worker = threading.Thread(target=igd.run, args=("0.0.0.0", 28175, read), daemon=True)
                worker.start()
                try:
                    self.assertTrue(mapped.wait(5))
                finally:
                    os.close(write)
                    worker.join(6)
                    os.close(read)
        self.assertFalse(worker.is_alive())
        self.assertFalse(self.server.entry)

    def test_ssdp_description_and_gateway_policy(self):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as ssdp:
            ssdp.bind(("127.0.0.1", 0))
            ssdp.settimeout(4)
            def reply():
                packet, client = ssdp.recvfrom(1024)
                if packet.startswith(b"M-SEARCH"):
                    for location in ("http://192.0.2.42/ignored", self.url.replace("/wan", "/desc")):
                        ssdp.sendto(f"HTTP/1.1 200 OK\r\nLOCATION: {location}\r\n\r\n".encode(), client)
            task = threading.Thread(target=reply, daemon=True)
            task.start()
            with mock.patch.object(igd, "SSDP", ssdp.getsockname()):
                self.assertEqual(igd.discover("127.0.0.1", "127.0.0.1"), (self.url, igd.SERVICES[1]))
            task.join()
        with self.assertRaises(igd.IGDError):
            igd.gateway_url("http://127.0.0.1@192.0.2.42/a", "127.0.0.1")
        with self.assertRaises(igd.IGDError):
            igd.read_xml("127.0.0.1", self.url.replace("/wan", "/redirect"))


if __name__ == "__main__":
    unittest.main()
