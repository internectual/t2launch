import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from PIL import Image  # noqa: E402

import texture_pack  # noqa: E402


class TexturePackTest(unittest.TestCase):
    def setUp(self):
        self.work = tempfile.TemporaryDirectory()
        self.dump = Path(self.work.name) / "dump"
        self.pack = Path(self.work.name) / "pack"
        self.dump.mkdir()
        Image.new("RGB", (32, 16), (200, 10, 10)).save(self.dump / "00112233aabbccdd.png")
        cutout = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
        cutout.paste((40, 200, 40, 255), (8, 8, 24, 24))
        cutout.save(self.dump / "ffeeddccbbaa9988.png")
        Image.new("RGB", (8, 8)).save(self.dump / "0000000000000001.png")
        (self.dump / "notes.txt").write_text("ignored")

    def tearDown(self):
        self.work.cleanup()

    def test_build_scales_skips_small_and_keeps_existing(self):
        self.assertEqual(texture_pack.main(["build", str(self.dump), str(self.pack), "--scale", "2"]), 0)
        with Image.open(self.pack / "00112233aabbccdd.png") as image:
            self.assertEqual(image.size, (64, 32))
        with Image.open(self.pack / "ffeeddccbbaa9988.png") as image:
            self.assertEqual(image.mode, "RGBA")
            # Premultiplied resize: cutout edges keep their colour, not black.
            r, g, b, a = image.getpixel((15, 32))
            self.assertTrue(a > 0 and g > 150, (r, g, b, a))
        self.assertFalse((self.pack / "0000000000000001.png").exists())
        Image.new("RGB", (128, 64), (1, 2, 3)).save(self.pack / "00112233aabbccdd.png")
        texture_pack.main(["build", str(self.dump), str(self.pack), "--scale", "2"])
        with Image.open(self.pack / "00112233aabbccdd.png") as image:
            self.assertEqual(image.size, (128, 64))  # hand-made file kept
        self.assertEqual(texture_pack.check(self.dump, self.pack), [])

    def test_check_reports_bad_files(self):
        self.pack.mkdir()
        Image.new("RGB", (64, 64)).save(self.pack / "00112233aabbccdd.png")
        Image.new("RGB", (64, 64)).save(self.pack / "1234123412341234.png")
        Image.new("RGB", (64, 64)).save(self.pack / "grass.png")
        problems = texture_pack.check(self.dump, self.pack)
        self.assertEqual(len(problems), 3)
        self.assertIn("aspect", problems[0])


if __name__ == "__main__":
    unittest.main()
