"""Per-profile launch options for the WON emulator, the hook, and the runtime.

This registry is the single source of truth: the launcher builds its WON and
Hook tabs from it, turns a profile's choices into environment variables for
runtime/run-game, and writes the hook's key=value config file. Options applied
by the hook must also appear in the option table in t2_hook.c.
"""

from __future__ import annotations

import json
import os
import re
import shutil
import subprocess
from dataclasses import dataclass, field, replace
from pathlib import Path

WON_MODES = ("off", "local", "remote")
WON_ACTIVE = ("local", "remote")
# Backends wonemu offers the game, mirroring BACKEND_KINDS in wonemu.py: each
# kind lists the services it supports and how each is addressed (None: no
# address, "url": http(s) URL, "endpoint": host:port, "chat": optional host:port).
BACKEND_KINDS = {
    "tribesnext": {"auth": None, "master": "url", "irc": "chat"},
    "native": {"auth": None, "master": None, "irc": None},
    "torque": {"master": "endpoint"},
}
BACKEND_SERVICES = ("auth", "master", "irc")
BACKEND_LABELS = {"tribesnext": "TribesNext", "native": "Native (this wonemu)",
                  "torque": "Torque master"}
BACKEND_DEFAULT_ADDRESSES = {("tribesnext", "master"): "http://master.tribesnext.com"}
# TribesNext first for every service, then wonemu's native services.
DEFAULT_BACKENDS = (
    {"kind": "tribesnext", "auth": True, "master": "http://master.tribesnext.com", "irc": True},
    {"kind": "native", "auth": True, "master": True, "irc": True},
)
# The hook rewrites each 28-byte bootstrap string in place.
WON_ENDPOINT_MAX = 27
_ENDPOINT = re.compile(r"^([A-Za-z0-9.-]+):(\d{1,5})$")

# Sections remain headings within a category; sections sharing a category get
# a single page in the Hook options tab.
HOOK_SECTION_CATEGORIES = {
    "Hook": "General",
    "Runtime": "General",
    "Debugging": "General",
    "Community": "Community",
    "Video": "Graphics",
    "Sky views": "Graphics",
    "Gamescope": "Graphics",
    "Server browser": "Interface",
    "Interface": "Interface",
    "Render modifiers": "Rendering",
    "Demo review": "Demo review",
    "Network": "Network",
    "Security": "Network",
    "Telemetry": "Telemetry",
    "Discord": "Discord",
    "Audio": "Audio",
    "Dedicated server": "Dedicated server",
    "Server hosting": "Network",
}


def hook_category(option: Option) -> str:
    """Category tab for a Hook option; section stays as its in-tab heading."""
    return HOOK_SECTION_CATEGORIES.get(option.section, option.section)


@dataclass(frozen=True)
class Option:
    key: str
    section: str  # heading in the launcher's WON or Hook tab
    label: str
    kind: str  # bool, choice, int, float, text, endpoints, backends
    default: object
    help: str = ""
    choices: tuple = ()
    minimum: float | None = None
    maximum: float | None = None
    requires: tuple = ()  # (key, allowed values) pairs that must all hold
    advanced: bool = False
    env: str | None = None  # applied as an environment variable for run-game
    hook: bool = False  # applied through the hook's config file
    tab: str = field(default="hook")
    devices: str = ""  # "sinks", "sources" or "reshade_presets": the launcher offers a list to pick from
    file_dialog: str = ""  # "open" or "directory": add a chooser for file-valued options
    file_filter: str = "All files (*)"
    hidden: bool = False  # stored option displayed as a control on a related row
    enabled_key: str = ""  # bool option required to apply this option

    @property
    def off_value(self):
        """The value an option takes while its requirements are unmet."""
        return False if self.kind == "bool" else self.default


OPTIONS = (
    # Game tab: which executable the profile runs
    Option("game.executable", "Executable", "Game executable", "choice", "client",
           choices=("client", "dedicated"), env="T2LAUNCH_EXECUTABLE", tab="game",
           help="client runs the game (tribes2.dynamic); dedicated runs the dedicated server "
                "(tribes2d.dynamic) with -dedicated, which has no window, video or sound."),
    Option("game.directory", "Executable", "Game folder for this profile", "text", "", tab="game",
           file_dialog="directory",
           help="Run this profile from another Tribes 2 folder, for example a lean dedicated-server copy "
                "without client-only map packs (a server sends every pack's datablocks to joining players, "
                "so a pack there that players lack keeps them out). Empty uses the launcher's game folder."),
    # WON emulator
    Option("won.mode", "WON emulator", "WON emulation", "choice", "off", tab="won",
           choices=WON_MODES, env="T2LAUNCH_WON_MODE",
           help="off: the game's own login (use -nologin for LAN). local: start wonemu on this "
                "machine; TribesNext accounts work here. remote: use a wonemu on another machine "
                "with its own T2Launch accounts. TribesNext logins are local only, since they "
                "need the account's key files on the machine checking the password."),
    Option("won.endpoints", "WON emulator", "Game connects to (host:port)", "endpoints", (),
           tab="won", env="T2LAUNCH_WON_ENDPOINTS", requires=(("won.mode", WON_ACTIVE),),
           help="Where the game looks for the WON directory: up to three host:port entries of at "
                f"most {WON_ENDPOINT_MAX} characters. Leave empty in local mode to use the bind "
                "address and port below (127.0.0.1:15104 by default)."),
    Option("won.verifier", "WON emulator", "Remote verifier file", "text", "", tab="won",
           file_dialog="open", file_filter="Verifier files (*.der);;All files (*)",
           env="T2LAUNCH_WON_VERIFIER", requires=(("won.mode", ("remote",)),),
           help="verifier.der from ~/.local/state/t2launch/wonemu/ on the machine running "
                "wonemu; the game checks the emulator's signatures with it."),
    Option("won.bind_address", "Local service", "Listen on", "text", "127.0.0.1", tab="won",
           env="T2LAUNCH_WON_BIND", requires=(("won.mode", ("local",)),),
           help="127.0.0.1 keeps the service on this machine; 0.0.0.0 or a LAN address lets other "
                "machines use it."),
    Option("won.base_port", "Local service", "Port", "int", 15104, tab="won", minimum=1,
           maximum=65531, env="T2LAUNCH_WON_BASE_PORT", requires=(("won.mode", ("local",)),),
           help="Directory port; auth, DBProxy, IRC, and master use the next four."),
    Option("won.advertise_address", "Local service", "Advertise address", "text", "", tab="won",
           env="T2LAUNCH_WON_ADVERTISE", advanced=True, requires=(("won.mode", ("local",)),),
           help="Address the directory gives clients for the other services. Empty: the listen "
                "address, or this machine's outward address when listening on 0.0.0.0."),
    Option("won.backends", "Backends", "Backends", "backends", DEFAULT_BACKENDS, tab="won",
           env="T2LAUNCH_WON_BACKENDS", requires=(("won.mode", ("local",)),),
           help="Which backend serves each service, in priority order. Auth tries each checked "
                "backend in turn; Master merges every checked server list; IRC serves a player's "
                "community data from the backend that logged them in (or the next checked one) "
                "and merges searches across checked backends. A TribesNext IRC address also "
                "relays chat to that IRC network; empty keeps chat local."),
    Option("won.refresh_tribesnext", "Local service", "Refresh TribesNext keys at login", "bool",
           False, tab="won", env="T2LAUNCH_REFRESH_TRIBESNEXT", advanced=True,
           requires=(("won.mode", ("local",)),),
           help="Re-download this account's certificate and key from the TribesNext "
                "account server at each login."),
    Option("won.account_creation", "Local service", "Allow account creation", "bool",
           True, tab="won", env="T2LAUNCH_WON_ACCOUNT_CREATION",
           requires=(("won.mode", ("local",)),),
           help="Let the game's Create Account dialog register accounts with the first "
                "checked Auth backend: TribesNext (this machine only) or Native."),
    Option("won.motd_editors", "Local service", "MOTD editors", "text", "", tab="won",
           env="T2LAUNCH_WON_MOTD_EDITORS", advanced=True, requires=(("won.mode", ("local",)),),
           help="Comma-separated native (T2Launch) accounts that may edit the News tab's message "
                "of the day and any news article. TribesNext logins can't be editors."),
    Option("won.auth_key_profile", "Local service", "Auth key profile", "choice", "compat",
           tab="won", choices=("compat", "native"), env="T2LAUNCH_AUTH_KEY_PROFILE", advanced=True,
           requires=(("won.mode", ("local",)),),
           help="compat avoids the client's oversized-challenge truncation."),
    # Hook: community and TribesNext
    Option("hook.console_commands", "Hook", "Console commands", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Register the hook's hook_* commands (SHA1, RSA, TribesNext key access). "
                "The memPatch compatibility command is controlled separately."),
    Option("hook.mem_patch", "Hook", "Legacy memPatch handling", "choice", "warn",
           choices=("off", "warn", "enabled"), hook=True, advanced=True,
           requires=(("launcher.load_hook", (True,)),),
           help="off silently ignores calls; warn refuses patches and prints the executable SHA-256; "
                "enabled applies only three-argument calls with a matching SHA-256."),
    Option("hook.tribesnext", "Community", "TribesNext login and game-server auth", "bool", True,
           hook=True,
           requires=(("launcher.load_hook", (True,)), ("won.mode", ("local",)),
                     ("hook.console_commands", (True,))),
           help="Unlock the stored TribesNext key at login and answer T2CSRI challenges "
                "when joining TribesNext servers."),
    Option("hook.tribes_tab", "Community", "Browser TRIBES tab fix", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)), ("won.mode", WON_ACTIVE)),
           help="Always fetch a player's tribes through the emulator's community service."),
    # Video
    Option("video.full_redraw", "Video", "Redraw the whole GUI every frame", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Avoids flicker and ghost cursors on drivers that do not preserve the back buffer."),
    Option("video.fps_limit", "Video", "Frame rate limit (0 = off)", "int", 0, hook=True,
           minimum=0, maximum=1000, requires=(("launcher.load_hook", (True,)),),
           help="Cap frames per second to save CPU, GPU, and power; 0 leaves the game uncapped."),
    Option("video.resizable", "Video", "Resizable game window", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Drag the edges of the window to resize the game's viewport. Minimum 640 × 480."),
    Option("video.custom_resolution", "Video", "Custom resolution in Video options", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Add a windowed Custom entry with width and height fields. Minimum 640 × 480."),
    Option("video.borderless", "Video", "Borderless window", "bool", False, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Draw windowed modes without a title bar or frame; pick the desktop resolution "
                "for borderless fullscreen."),
    Option("video.vsync", "Video", "Make the VSync option work", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Enable the Video options VSync checkbox and set the GLX swap interval when it "
                "changes; the Linux client never detects swap control on its own."),
    Option("video.gamma", "Video", "Make the gamma slider work", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Apply the Video options gamma in a shader pass; the game's X11 gamma ramps do "
                "nothing under Wayland and most compositors."),
    Option("video.render_scale", "Video", "Fullscreen below native resolution", "choice", "off",
           choices=("off", "fit", "stretch"), hook=True, env="T2LAUNCH_RENDER_SCALE", requires=(("launcher.load_hook", (True,)),),
           help="When the game goes fullscreen (alt+enter) at a resolution below the monitor's, open "
                "the fullscreen at the native size and scale the game's picture up to fill it: fit "
                "keeps the aspect ratio (bars where it differs), stretch fills the screen. The game "
                "keeps rendering at its own resolution, so the HUD stays large, and windowed mode is "
                "unchanged. Works on Wayland, where a real mode switch is impossible."),
    Option("sky.layout", "Sky views", "Sky layout to load", "text", "", file_dialog="open",
           file_filter="TorqueScript layouts (*.cs *.cfg);;All files (*)",
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Name of a saved sky-view layout (~/.local/share/t2launch/skyviews/<name>.cfg) to load "
                "when the game starts; views draw animations, video or other sources over the faces of the "
                "sky. t2launch_skyViewAdd() and the Matrix map add views at runtime."),
    Option("sky.full_box", "Sky views", "Draw the whole sky box", "bool", False,
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Draw the lower half of the four sky walls too. The engine clips them at the camera's height "
                "because terrain normally hides them; maps without terrain (like Matrix, which turns this on "
                "itself) need it. Affects every sky while on."),
    Option("sky.media", "Sky views", "Video sources on the sky", "bool", True,
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Let sky views play video, images, streams and 360 video through ffmpeg (a separate 64-bit "
                "process per source, started when a view is added and stopped when it is removed)."),
    Option("sky.ffmpeg", "Sky views", "ffmpeg program", "text", "", file_dialog="open",
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Path of the ffmpeg to use for sky video; blank uses ffmpeg from PATH."),
    Option("sky.stream_audio", "Sky views", "Play the video's audio", "bool", True,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Play the sound of sky videos through the audio output (a second ffmpeg; the sync with the "
                "picture is approximate)."),
    Option("sky.ytdlp", "Sky views", "yt-dlp program", "text", "", hook=True, advanced=True,
           file_dialog="open",
           requires=(("sky.media", (True,)),),
           help="Path of yt-dlp, used for YouTube links in sky views; blank uses ~/.local/bin/yt-dlp or PATH."),
    Option("sky.youtube_height", "Sky views", "YouTube video height", "int", 2160, minimum=144, maximum=4320,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Largest video height to stream from YouTube; Higher is sharper but heavier to decode (1440 and up is VP9, which has no hardware shortcut here); 360 videos with a mesh are sent to the GPU as YUV, which keeps 2160 smooth. 4320 (8K) works but needs several CPU cores and about 2 GB of memory."),
    Option("sky.face_size", "Sky views", "Sky face size (pixels)", "int", 1024, minimum=512, maximum=4096,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Size the six sky faces are drawn at (rounded down to a power of two). The engine's own faces are 512 pixels; "
                "1024 shows the detail of a 1440p video, at some GPU cost."),
    Option("sky.stream_volume", "Sky views", "Video volume (percent)", "int", 50, minimum=0, maximum=200,
           hook=True, advanced=True, requires=(("sky.stream_audio", (True,)),),
           help="Volume of sky video audio, 100 = as recorded."),
    Option("sky.stream_loop", "Sky views", "Loop videos", "bool", True,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Start a video over when it ends; otherwise its views are removed and the faces show the "
                "regular sky again."),
    Option("sky.stream_fps", "Sky views", "Video frame rate", "int", 24, minimum=1, maximum=60,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Frames per second decoded for sky video."),
    Option("sky.video_width", "Sky views", "Video width", "int", 1280, minimum=128, maximum=3840,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Decoded width of flat video (16:9); the sky face textures are only 512 pixels wide, so more "
                "than 1280 buys little."),
    Option("sky.sphere_width", "Sky views", "360 video width", "int", 2048, minimum=256, maximum=4096,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Decoded width of 360 video (the height is half); 4096 needs a fast CPU."),
    Option("sky.terminal_width", "Sky views", "Terminal view width", "int", 1024, minimum=256, maximum=2048,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Pixel size of terminal and console views on the sky; they are drawn by sky_terminal.py "
                "(needs the launcher's PySide6)."),
    Option("sky.terminal_height", "Sky views", "Terminal view height", "int", 768, minimum=192, maximum=2048,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Pixel height of terminal and console views."),
    Option("sky.terminal_font", "Sky views", "Terminal font size (pixels)", "int", 16, minimum=8, maximum=48,
           hook=True, advanced=True, requires=(("sky.media", (True,)),),
           help="Font size of terminal and console views."),
    Option("video.reshade", "Video", "ReShade effects", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Run ReShade .fx shaders and a ReShade preset on the finished frame (needs t2_fx.so)."),
    Option("video.reshade_preset", "Video", "ReShade preset", "text", "", devices="reshade_presets",
           file_dialog="open", file_filter="ReShade presets (*.ini);;All files (*)",
           hook=True, requires=(("video.reshade", (True,)),),
           help="Preset .ini: a path, or a file name inside <ReShade folder>/Presets."),
    Option("video.reshade_shaders", "Video", "ReShade folder", "text", "", file_dialog="directory",
           hook=True, requires=(("video.reshade", (True,)),),
           help="Folder with Shaders/ and Textures/ (the reshade-shaders layout). "
                "Blank uses ~/.local/share/t2launch/reshade."),
    Option("video.sharpen", "Video", "Sharpening (0 = off)", "float", 0.0, minimum=0.0, maximum=1.0,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Contrast-adaptive sharpening in the post pass, 0 to 1. Useful with a scaled "
                "fullscreen."),
    Option("video.render_resolution", "Video", "Render resolution (% of the game's)", "choice", "100",
           choices=("50", "67", "75", "100", "125", "150", "200"), hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Draw the game at this percentage of its own resolution and scale the frame into the "
                "window at each swap. Above 100 is supersampling: a filtered downsample smooths every "
                "edge, including trees and fences that MSAA misses (200 costs about 4x the GPU time). "
                "Below 100 renders fewer pixels and upscales with video.upscaler. The HUD keeps its "
                "layout either way."),
    Option("video.upscaler", "Video", "Upscaler", "choice", "bilinear", choices=("bilinear", "fsr"),
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="How a frame smaller than the screen is scaled up (video.render_scale fullscreen, or "
                "video.render_resolution below 100): bilinear, or AMD FSR 1 (edge-adaptive upscale "
                "plus RCAS sharpening, whose strength video.sharpen sets; 0 keeps AMD's default)."),
    Option("video.hud_full_res", "Video", "Full-resolution HUD when upscaling", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="When the picture is scaled up (video.render_scale or a render resolution below 100), "
                "scale only the 3D scene and draw the HUD, chat and menus at the screen's full "
                "resolution over it, so text stays sharp. Turn off if the HUD looks wrong."),
    Option("video.msaa", "Video", "Anti-aliasing (MSAA samples)", "choice", "0",
           choices=("0", "2", "4", "8"), hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Draw the game into a multisampled framebuffer and resolve it at each frame, which "
                "smooths polygon edges. Costs GPU time; 4 is a good start."),
    Option("video.mangohud", "Video", "MangoHud overlay", "bool", False, env="T2LAUNCH_MANGOHUD",
           help="Show MangoHud's frame rate and frame time overlay (needs 32-bit MangoHud, "
                "lib32-mangohud on Arch)."),
    Option("video.disable_locked_arrays", "Video", "Hide EXT_compiled_vertex_array", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="For drivers that tear or flicker once the game locks vertex arrays: hide the "
                "extension so the game never uses it."),
    Option("video.anisotropy", "Video", "Anisotropic filtering", "choice", "off",
           choices=("off", "2", "4", "8", "16"), hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Force anisotropic filtering on every mipmapped texture, capped to the driver's "
                "maximum. Sharpens terrain and floors at shallow angles; GUI text is left alone."),
    Option("video.mipmaps", "Video", "Mipmaps", "choice", "stock", choices=("stock", "quality"),
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="quality: trilinear filtering, and mip levels rebuilt gamma-correctly so distant "
                "textures keep their brightness and alpha-tested trees and grates keep their shape."),
    Option("texture.pack_dir", "Video", "HD texture pack folder", "text", "", file_dialog="directory",
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Folder of <hash>.png replacements (.tga and .jpg also work), matched by the "
                "content of the texture the game uploads. Make them from a texture dump; keep "
                "each image's aspect ratio. Relative paths are inside the game folder."),
    Option("texture.dump", "Video", "Dump textures", "bool", False, hook=True, advanced=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Write each distinct texture the game uploads as <hash>.png, the names a texture "
                "pack uses."),
    Option("texture.dump_dir", "Video", "Texture dump folder", "text", "", file_dialog="directory",
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Where dumped textures go; blank means texture-dump inside the game folder."),
    Option("video.software_gl", "Video", "Software OpenGL", "bool", False,
           env="T2LAUNCH_SOFTWARE_GL", help="Render with Mesa's software rasterizer."),
    Option("video.xrandr_modes", "Video", "Offer the display's real video modes", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Replace Tribes 2's short built-in windowed mode list with the host's modes."),
    # Server browser
    Option("browser.many_bots", "Server browser", "List servers with more than 16 bots", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="The browser hides servers with more than 16 bots unless a filter allows more, "
                "and the filter editor stops at 16. Raise both limits to 255."),
    Option("browser.web_links", "Server browser", "Open web links in the default browser", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="The game only knows netscape and mozilla; open links from the game with xdg-open."),
    # Interface
    Option("ui.hud_get_value", "Interface", "HUD bars report their value", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Store each HUD bar's fill in its value field, so scripts can read health, energy, "
                "capacitor and heat with HudDamage.getValue() and the like (for custom HUDs)."),
    Option("ui.vertical_fill", "Interface", "HUD bars honour verticalFill", "bool", True, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="A HUD bar with verticalFill = 1 fills from the bottom up instead of left to "
                "right; the game registers the field but never used it."),
    Option("ui.bar_flip", "Interface", "HUD bars honour flipVertical and flipHorizontal", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="HUD bars inherit flipVertical and flipHorizontal from bitmap controls but ignore "
                "them. The flip along the fill reverses it (a vertical bar fills from the top, a "
                "horizontal one from the right); the flip across it inverts the bar, which shows "
                "the empty part (0% full, 100% empty)."),
    Option("ui.observer_iff", "Interface", "Observers see IFF markers", "bool", False, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Show the IFF markers over players while observing in camera mode."),
    Option("ui.lan_join_anywhere", "Interface", "Join LAN servers outside your subnet", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="The client refuses to connect to a LAN-flagged server whose IP is not in your own "
                "class-B subnet (\"Cannot join a LAN server with no matching Class B IP address\"); "
                "this lets the connection through, as the Windows t2classbpatch did."),
    Option("ui.no_fog", "Interface", "Disable distance fog", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Drop glEnable(GL_FOG) so the engine's OpenGL distance fog is never applied, the "
                "Linux equivalent of the Windows T2NoFog patch."),
    Option("ui.visible_distance", "Interface", "Unlock visible distance past 1.0", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="The game clamps $pref::visibleDistanceMod to at most 1.0; this removes the cap so a "
                "larger value (set it in the console, e.g. $pref::visibleDistanceMod = 2;) renders "
                "terrain farther, as the Windows visdist patch did."),
    Option("ui.no_whiteout", "Interface", "Disable flash whiteout", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Drop the white flash (concussion grenades and the like) the server sends for your "
                "player, as HappyMod 2's no-whiteout did."),
    # Render modifiers. Empty paths keep the optional line files inactive.
    Option("render.datablock_rules_enabled", "Render modifiers", "Use datablock modifier rules", "bool",
           False, hook=True, advanced=True, hidden=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Enable the datablock modifier rules file selected below."),
    Option("render.datablock_rules", "Render modifiers", "Datablock modifier rules", "text", "",
           hook=True, advanced=True, enabled_key="render.datablock_rules_enabled",
           file_dialog="open", file_filter="Modifier rules (*.cfg *.cs);;All files (*)",
           requires=(("launcher.load_hook", (True,)),),
           help="Path to a commented line-based config for datablock field replacements on connect "
                "or every frame."),
    Option("render.object_rules_enabled", "Render modifiers", "Use object modifier rules", "bool",
           False, hook=True, advanced=True, hidden=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Enable the per-frame object modifier rules file selected below."),
    Option("render.object_rules", "Render modifiers", "Object modifier rules", "text", "",
           hook=True, advanced=True, enabled_key="render.object_rules_enabled",
           file_dialog="open", file_filter="Modifier rules (*.cfg *.cs);;All files (*)",
           requires=(("launcher.load_hook", (True,)),),
           help="Path to a commented line-based config for per-frame object field replacements."),
    Option("render.sky_rotation_speed", "Render modifiers", "Sky rotation speed (radians/sec)",
           "float", 0.0, minimum=-20.0, maximum=20.0, hook=True, advanced=True,
           requires=(("launcher.load_hook", (True,)),),
           help="Native sky rotation speed. Zero disables sky rotation; this profile option "
                "overrides pref::skyRotationSpeed."),
    # Demo review (anti-cheat forensics): reconstruct what a suspect saw. Use a
    # review launch to watch demos, not to play live.
    Option("review.demo_camera", "Demo review", "Switch players in demos", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Lets scripts see and take control of the players in a demo, which build 25034 hides "
                "from the script engine, so the DemoCam script (scripts/DemoCam) can switch the "
                "player you watch (Down locks, Left/Right pick). While on, scripts can see these "
                "objects in every game, not only demos."),
    Option("review.cheat_view", "Demo review", "Demo-review reconstruction", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="A launch for reviewing a suspected cheater's demo: show what their hacked client "
                "would have shown. During playback, apply the selected hm2-style visibility, "
                "range and mesh-alpha effects. Enable individual pieces below."),
    Option("review.ffi", "Demo review", "Reconstruct hm2 IFF/FFI visibility", "bool", True,
           hook=True, requires=(("review.cheat_view", (True,)),),
           help="Use hm2-style player IFF/FFI visibility checks during demo review. "
                "Ctrl+Shift+F8 toggles this effect when playback review shortcuts are enabled."),
    Option("review.no_cloak", "Demo review", "Reconstruct hm2 no-cloak", "bool", True,
           hook=True, requires=(("review.cheat_view", (True,)),),
           help="Use hm2's 0.9 mesh alpha during demo review. Ctrl+Shift+F9 toggles this effect "
                "when playback review shortcuts are enabled; off restores the native alpha load."),
    Option("review.autobeacon", "Demo review", "Reconstruct hm2 autobeacon targets", "bool", True,
           hook=True, requires=(("review.cheat_view", (True,)),),
           help="During demo playback, borrow up to 32 recorded beacons to mark enemy players, "
                "selected structures and waypoints, ranked by horizontal angle as in hm2. "
                "The recorded beacon positions and types are restored after each draw. "
                "Ctrl+Shift+F10 toggles target reassignment when playback shortcuts are enabled. "
                "The demo must contain beacon objects."),
    Option("review.extended_range", "Demo review", "Extend review indicator range", "bool", True,
           hook=True, requires=(("review.cheat_view", (True,)),),
           help="Use a 20000-unit camera/HUD range during demo review. This can be compared with "
                "the recorded mission's stock range using hook_review_range(0) and hook_review_range(1)."),
    Option("review.global_beacons", "Demo review", "Show all recorded beacons", "bool", True,
           hook=True, requires=(("review.cheat_view", (True,)),),
           help="Show recorded beacons across sensor groups during demo review. Compare with "
                "stock visibility using hook_review_global_beacons(0) and hook_review_global_beacons(1)."),
     Option("review.shortcuts", "Demo review", "Playback review shortcuts", "bool", True,
            hook=True, requires=(("review.cheat_view", (True,)), ("hook.console_commands", (True,))),
            help="During review playback, Ctrl+Shift+F6 toggles extended range and Ctrl+Shift+F7 "
                 "toggles global beacons; Ctrl+Shift+F8 toggles IFF, F9 toggles no-cloak, and F10 toggles "
                 "autobeacon (all with Ctrl+Shift). "
                 "Status appears on the HUD. Existing bindings "
                 "are preserved, and the review bindings are removed when playback ends."),
     Option("demo.playback_fix", "Demo review", "Avoid demo playback hangs", "bool", True,
            hook=True, requires=(("launcher.load_hook", (True,)),),
            help="Skip the packet routine's fast path for a full demo buffer, the one-byte change in the "
                 "Windows Tribes2DemoPlayback.exe that prevents a hang during demo playback in certain "
                 "events (the same patch .t2tv playback needs). The generic path is always used, in live "
                 "games as well."),
     Option("demo.protocol_tag", "Demo review", "Demo header tag", "int", 3342340,
            hook=True, advanced=True, minimum=1, maximum=2147483647,
            help="Set the 32-bit tag written to new demo headers and required when playing them. "
                 "3342340 (0x00330004) is the #25034 default; 3145732 (0x00300004) matches "
                 "#24834-era headers. This changes only the .rec header identity, not the packet "
                 "parser or network protocol; matching the tag does not guarantee payload compatibility."),
     Option("review.replace_models", "Demo review", "Use the hm2 replacement asset pack", "bool", False,
           env="T2LAUNCH_REVIEW_MODELS", hook=True, requires=(("review.cheat_view", (True,)),),
           help="Render demos with the hm2 asset pack (_hm2.vl2: bright/visible models, visible cloak, "
                "hm2's HUD) so a demo looks the way the suspect saw it. The launcher installs the "
                "replacement shapes/textures as loose files for the whole launch, "
                "so this is a review-only launch, not for live play. Put _hm2.vl2 in the launcher's "
                "review directory (~/.local/share/t2launch/review/)."),
    Option("ui.fov_range", "Interface", "setFov() accepts 0-360 degrees", "bool", False, hook=True,
           requires=(("launcher.load_hook", (True,)),),
           help="setFov() normally clamps the field of view to 1-179 degrees; allow 0-360."),
    Option("ui.client_datablocks", "Interface", "Datablock access on client objects", "bool", False,
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Let client scripts call getDataBlock(), setDataBlock() and setTargetId() on "
                "ghosted (client) objects, which the game refuses."),
    # Security
    Option("security.safe_soundpacks", "Security", "Block malicious ~w soundpack sounds", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="A \"~w<file>\" chat message plays <file> as a sound. A malicious player or server "
                "can point it at a file that exists but is not a WAV (a config, a .vl2, a library), "
                "which the audio loader mis-parses and crashes the client. This blocks any ~w sound "
                "that is not a valid WAV; real soundpacks still play."),
    Option("security.max_soundpack_kbytes", "Security", "Largest ~w sound to load (KiB, 0 = no cap)",
           "int", 8192, hook=True, minimum=0, maximum=2097151,
           requires=(("launcher.load_hook", (True,)), ("security.safe_soundpacks", (True,))),
           help="Also refuse a ~w sound whose file is larger than this many KiB before it is loaded, "
                "so a valid but enormous WAV can't be used to stall or exhaust memory. The game's own "
                "duration limit still applies. 8192 KiB is far above any real soundpack clip."),
    # Network
    Option("net.packet_limits", "Network", "Allow 64 packets/s and 1000-byte packets", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Raise the 32/s and 450-byte limits: the client asks QoL-patched TribesNext "
                "servers for more and gets a matching \"TribesNext QoL\" network preset; the "
                "dedicated server sends up to 64/s and 1000 bytes to clients that ask. Stock "
                "peers still hold their end to 32/s and 450 bytes."),
    Option("net.build_identifier", "Network", "Reported build identifier", "int", 25034,
           hook=True, minimum=1, maximum=2147483647,
           requires=(("launcher.load_hook", (True,)),),
           help="Change the numeric Tribes 2 build identifier used for master-list matching and "
                "peer version checks without changing the wire protocol. Use the same value in "
                "client and server profiles for a custom server; 25034 is the retail default. "
                "Profiles with different asset sets (including review profiles) can use a "
                "different identifier and still connect to matching servers. The browser's "
                "Current Version filter matches this value; turning that filter off shows all IDs."),
    # Optional Project Shazbot bridge. It emits read-only Player/target observations,
    # view, muzzle-vector, native aim-marker geometry, and received game packets.
    Option("telemetry.shazbot", "Telemetry", "Send player spatial telemetry to Shazbot", "bool", False,
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
            help="Send opt-in, client-only Player/target observations, view-cone, muzzle-vector and native aim-marker telemetry to a local Shazbot receiver "
                "over a non-blocking Unix datagram socket. No game state or input is changed. "
                "The receiver defaults to /tmp/shazbot.sock."),
      Option("telemetry.shazbot_socket", "Telemetry", "Shazbot socket path", "text", "/tmp/shazbot.sock",
              hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
              help="Unix datagram socket for the optional Shazbot telemetry producer."),
      Option("telemetry.shazbot_packet_capture", "Telemetry", "Forward received game packets to Shazbot", "bool", False,
             hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
             help="Mirror received Tribes 2 ConnectionProtocol data packets to the configured Shazbot Unix socket for offline capture. Non-blocking and read-only; requires shazbotd --hook-packet-capture."),
      Option("telemetry.shazbot_notification_socket", "Telemetry", "Shazbot capture notification socket", "text", "/tmp/shazbot-notify.sock",
             hook=True, advanced=True, requires=(("telemetry.shazbot", (True,)),),
             help="Unix datagram socket for local Shazbot capture lifecycle notices."),
     Option("telemetry.shazbot_actions", "Telemetry", "Allow policy actions to control this client", "bool", False,
            hook=True, advanced=True, requires=(
                ("launcher.load_hook", (True,)), ("telemetry.shazbot", (True,)),
            ),
            help="When enabled, accept explicit policy Action frames from the local Shazbot runtime and apply them to this client's Move inputs. Off by default."),
      Option("telemetry.shazbot_action_socket", "Telemetry", "Shazbot action socket path", "text", "/tmp/shazbot-action.sock",
             hook=True, advanced=True, requires=(
                 ("launcher.load_hook", (True,)), ("telemetry.shazbot_actions", (True,)),
             ),
             help="Unix datagram socket bound by the game hook for opt-in same-client policy actions."),
       Option("telemetry.shazbot_command_labels", "Telemetry", "Record weapon/pack command labels", "bool", False,
              hook=True, advanced=True, requires=(
                  ("launcher.load_hook", (True,)), ("hook.console_commands", (True,)),
                  ("telemetry.shazbot", (True,)),
              ),
               help="Allow the opt-in Shazbot collector to capture timestamped weapon/pack command labels from hook-managed input bindings. Off by default."),
       Option("telemetry.shazbot_auto_weapon_slot_test", "Telemetry", "Run scripted weapon-slot test", "bool", False,
              hook=True, advanced=True, requires=(
                  ("launcher.load_hook", (True,)), ("telemetry.shazbot", (True,)),
                  ("telemetry.shazbot_command_labels", (True,)),
              ),
              help="Allow Sentry's per-session TorqueScript to call hook-exposed weapon-slot commands without changing key bindings."),
       Option("telemetry.shazbot_weapon_slot_test_script", "Telemetry", "Sentry weapon-slot script path", "text", "",
              hook=True, advanced=True, requires=(
                  ("launcher.load_hook", (True,)), ("telemetry.shazbot_auto_weapon_slot_test", (True,)),
              ),
              file_dialog="open", file_filter="TorqueScript files (*.cs);;All files (*)",
              help="Per-session prefs/ script that calls the hook's bounded weapon-slot test command."),
     Option("net.depot_downloads", "Network", "Download missing map files from the TribesNext depot",
           "bool", False, hook=True,
           requires=(("launcher.load_hook", (True,)), ("hook.console_commands", (True,))),
           help="When a server's map needs an interior, shape or terrain you don't have, fetch it "
                "from depot.tribes2.net into ~/.loki/tribes2/base, check its MD5 and rejoin. "
                "Missing textures don't stop a map loading and aren't fetched."),
    Option("net.native_auth", "Network", "TribesNext native authentication", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)), ("hook.tribesnext", (True,))),
           help="Prove your TribesNext account in the connection handshake, as the QoL client "
                "does, so servers that require it ($Host::RequireAuth) let you in. Replaces the "
                "WON certificate in the handshake; the game still connects at protocol 51."),
    # Discord
    Option("discord.presence", "Discord", "Show what you're playing in Discord", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Rich presence: the menus, or the map, game type, server and player count while "
                "you're in a game. Needs the Discord desktop client running on this machine."),
    Option("discord.app_id", "Discord", "Discord application ID", "text", "488764170460725249",
           hook=True, advanced=True, requires=(("discord.presence", (True,)),),
           help="The Discord application whose name and art the presence shows. Its art asset "
                "should be named \"tribes2\"."),
    # Gamescope
    Option("video.gamescope", "Gamescope", "Run inside gamescope", "bool", False,
           env="T2LAUNCH_GAMESCOPE",
           help="Run the game in a gamescope window: render at a lower game resolution and "
                "upscale it (a larger HUD on high-DPI screens), with FSR or NIS filtering. "
                "Keep the game windowed at the game size below; gamescope handles fullscreen."),
    Option("video.gamescope_width", "Gamescope", "Game width (0 = gamescope default)", "int", 0,
           minimum=0, maximum=16384, env="T2LAUNCH_GAMESCOPE_WIDTH",
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_height", "Gamescope", "Game height (0 = gamescope default)", "int", 0,
           minimum=0, maximum=16384, env="T2LAUNCH_GAMESCOPE_HEIGHT",
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_output_width", "Gamescope", "Output width (0 = monitor)", "int", 0,
           minimum=0, maximum=16384, env="T2LAUNCH_GAMESCOPE_OUTPUT_WIDTH", advanced=True,
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_output_height", "Gamescope", "Output height (0 = monitor)", "int", 0,
           minimum=0, maximum=16384, env="T2LAUNCH_GAMESCOPE_OUTPUT_HEIGHT", advanced=True,
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_scaler", "Gamescope", "Scaling", "choice", "auto",
           choices=("auto", "integer", "fit", "fill", "stretch"), env="T2LAUNCH_GAMESCOPE_SCALER",
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_filter", "Gamescope", "Upscale filter", "choice", "linear",
           choices=("linear", "nearest", "fsr", "nis", "pixel"), env="T2LAUNCH_GAMESCOPE_FILTER",
           requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_fullscreen", "Gamescope", "Gamescope fullscreen", "bool", True,
           env="T2LAUNCH_GAMESCOPE_FULLSCREEN", requires=(("video.gamescope", (True,)),)),
    Option("video.gamescope_grab_cursor", "Gamescope", "Relative mouse mode", "bool", True,
           env="T2LAUNCH_GAMESCOPE_GRAB_CURSOR", advanced=True,
           requires=(("video.gamescope", (True,)),),
           help="Always use relative mouse motion; the game steers by warping the pointer."),
    # Audio
    Option("audio.openal_volume_fix", "Audio", "Volume slider fix", "bool", True,
           env="T2LAUNCH_OPENAL_VOLUME_FIX",
           help="Apply in-game volume to interface sounds, the shell hum, and music, which "
                "Loki's OpenAL otherwise plays at full volume. Loki only; OpenAL Soft needs no fix."),
    Option("audio.backend", "Audio", "Sound output layer", "choice", "openal",
           choices=("builtin", "padsp", "openal"), env="T2LAUNCH_AUDIO_BACKEND",
           help="openal: replace the game's Loki OpenAL with the system's OpenAL Soft through "
                "t2_openal.so (needs the 32-bit OpenAL Soft package; falls back to builtin without it). "
                "builtin: Loki OpenAL with T2Launch's own OSS-to-PulseAudio layer. padsp: Loki OpenAL "
                "with the legacy libpulsedsp shim."),
    Option("audio.output_device", "Audio", "Output device", "text", "",
           env="T2LAUNCH_AUDIO_OUTPUT", devices="sinks", requires=(("audio.backend", ("builtin", "openal")),),
           help="PulseAudio/PipeWire sink name (see `pactl list short sinks`); blank uses the default."),
    Option("audio.input_device", "Audio", "Microphone device", "text", "",
           env="T2LAUNCH_AUDIO_INPUT", devices="sources", requires=(("audio.backend", ("builtin", "openal")),),
           help="PulseAudio/PipeWire source name (see `pactl list short sources`); blank uses the default."),
    Option("audio.mic_gain", "Audio", "Microphone gain", "float", 1.0, minimum=0.0, maximum=8.0,
           env="T2LAUNCH_MIC_GAIN", requires=(("audio.backend", ("builtin", "openal")),),
           help="Linear gain applied to the microphone before the game's voice encoder."),
    Option("audio.mic_gate", "Audio", "Microphone noise gate", "float", 0.0, minimum=0.0, maximum=50.0,
           env="T2LAUNCH_MIC_GATE", requires=(("audio.backend", ("builtin", "openal")),),
           help="Mute the microphone while it stays below this percent of full scale (0 = off); "
                "typical values are 2 to 8."),
    Option("audio.launch_reset", "Audio", "Reset audio at the launch screen", "bool", True,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Restart the audio driver once the launch screen appears and replay the shell hum."),
    # Runtime
    Option("runtime.thread_join_guard", "Runtime", "Guard detached-thread joins", "bool", True,
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Refuse the client's joins on detached threads, which crash modern glibc."),
    Option("runtime.monotonic_clock", "Runtime", "Game clock from the system monotonic clock", "bool",
           True, hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Time the game with CLOCK_MONOTONIC instead of the CPU's timestamp counter, which "
                "can run fast or jump between cores on some CPUs and virtual machines."),
    # Dedicated server
    Option("server.console", "Dedicated server", "Server console", "choice", "terminal",
           choices=("terminal", "headless"), env="T2LAUNCH_SERVER_CONSOLE",
           requires=(("game.executable", ("dedicated",)),),
           help="terminal opens the server in a terminal window where you can type console "
                "commands; headless runs it in the background with its output in the launcher log."),
    Option("server.auto_restart", "Dedicated server", "Restart the server if it crashes", "bool",
           False, env="T2LAUNCH_SERVER_RESTART", requires=(("game.executable", ("dedicated",)),),
           help="Start the server again 5 seconds after it crashes; a clean quit, Ctrl+C or a "
                "fifth crash within two minutes stops it."),
    Option("server.tribesnext_auth", "Dedicated server", "Let TribesNext players join", "bool", True,
           hook=True,
           requires=(("game.executable", ("dedicated",)), ("launcher.load_hook", (True,)),
                     ("hook.console_commands", (True,))),
           help="Accept players without a WON certificate and verify their TribesNext accounts "
                "with T2CSRI, as TribesNext servers do. Players with a WON certificate from "
                "wonemu still authenticate through WON."),
    Option("server.gametype_script", "Dedicated server", "Gametype script", "text", "",
           hook=True, advanced=True, file_dialog="open",
           file_filter="TorqueScript files (*.cs);;All files (*)",
           requires=(("game.executable", ("dedicated",)), ("launcher.load_hook", (True,)),
                     ("hook.console_commands", (True,))),
           help="TorqueScript files (comma-separated) the server evaluates in memory at startup "
                "to add custom rulesets (packages that activate only on their own missions). "
                "Clients download nothing. Empty loads none."),
    Option("server.upnp", "Server hosting", "Forward the hosted UDP port with UPnP", "bool", False,
           hook=True, requires=(("launcher.load_hook", (True,)),),
           help="Opt in to Internet exposure for the game UDP port when hosting a dedicated or listen server. "
                "Uses a temporary mapping on the default router; never acts when you are only playing or browsing."),
    Option("server.public_address", "Server hosting", "Public IPv4 address", "text", "",
           hook=True, advanced=True, requires=(("launcher.load_hook", (True,)),),
           help="Manual public IPv4 override. Empty uses the active UPnP mapping when available, or the "
                "dedicated server's normal TribesNext lookup. This is not a port-forwarding setting."),
    # Debugging
    Option("debug.trace_connects", "Debugging", "Trace resolver and connect() calls", "bool",
           False, env="T2LAUNCH_TRACE_CONNECTS", advanced=True,
           help="Writes to ~/.local/state/t2launch/diagnostics (connect() needs strace)."),
    Option("debug.trace_openal", "Debugging", "Trace OpenAL gain calls", "bool", False,
           env="T2LAUNCH_REALIGN_TRACE_AL", advanced=True),
)
# Options for the game client only: the dedicated server has no window, video,
# sound, server browser or account login.
CLIENT_ONLY = frozenset((
    "hook.tribesnext", "hook.tribes_tab", "video.full_redraw", "video.fps_limit", "video.borderless",
    "video.resizable", "video.custom_resolution",
    "video.vsync", "video.gamma", "video.render_scale", "video.render_resolution", "video.upscaler", "video.hud_full_res", "video.sharpen", "sky.layout", "sky.full_box", "sky.media", "sky.ffmpeg", "sky.stream_audio", "sky.stream_volume", "sky.stream_loop", "sky.stream_fps", "sky.ytdlp", "sky.youtube_height", "sky.face_size", "sky.video_width", "sky.sphere_width", "sky.terminal_width", "sky.terminal_height", "sky.terminal_font", "video.reshade", "video.reshade_preset", "video.reshade_shaders", "video.msaa", "video.anisotropy", "video.mipmaps", "texture.pack_dir", "texture.dump", "texture.dump_dir", "video.mangohud", "video.disable_locked_arrays", "video.software_gl",
    "video.xrandr_modes", "browser.many_bots", "browser.web_links", "net.depot_downloads",
    "net.native_auth", "discord.presence", "discord.app_id", "audio.openal_volume_fix",
    "audio.backend", "audio.output_device", "audio.input_device", "audio.mic_gain", "audio.mic_gate",
    "audio.launch_reset", "debug.trace_openal", "ui.hud_get_value", "ui.vertical_fill", "ui.bar_flip",
    "ui.observer_iff", "ui.fov_range", "ui.client_datablocks", "ui.lan_join_anywhere", "ui.no_fog",
    "ui.visible_distance", "ui.no_whiteout", "review.demo_camera", "review.cheat_view", "review.autobeacon", "review.replace_models",
    "review.extended_range", "review.global_beacons", "review.shortcuts",
      "review.ffi", "review.no_cloak", "demo.playback_fix", "demo.protocol_tag",
       "telemetry.shazbot", "telemetry.shazbot_socket", "telemetry.shazbot_packet_capture",
       "telemetry.shazbot_notification_socket",
       "telemetry.shazbot_actions",
       "telemetry.shazbot_action_socket", "telemetry.shazbot_command_labels",
       "telemetry.shazbot_auto_weapon_slot_test", "telemetry.shazbot_weapon_slot_test_script",
    "security.safe_soundpacks", "security.max_soundpack_kbytes",
    *(option.key for option in OPTIONS if option.section == "Gamescope"),
))
OPTIONS = tuple(replace(option, requires=(("game.executable", ("client",)),) + option.requires)
                if option.key in CLIENT_ONLY else option for option in OPTIONS)
BY_KEY = {option.key: option for option in OPTIONS}
HOOK_CONFIG_DIR = Path(os.environ.get("XDG_STATE_HOME", Path.home() / ".local/state")) / "t2launch/hook"


def migrate(profile):
    """Return the profile's options, converting the old "wonemu" flag."""
    options = dict(profile.get("options") or {})
    if "won.mode" not in options:
        options["won.mode"] = "local" if profile.get("wonemu") else "off"
    if "won.master_sources" in options and "won.backends" not in options:
        options["won.backends"] = backends_from_master_sources(options["won.master_sources"])
    options.pop("won.master_sources", None)
    return options


def coerce(option, value):
    """Convert a stored or typed value to the option's kind, or raise ValueError."""
    if option.kind == "bool":
        if value is None:
            return option.default
        if isinstance(value, str):
            value = value.strip().lower()
            if not value:
                return option.default
            return value in ("1", "true", "yes", "on")
        return bool(value)
    if option.kind == "endpoints":
        return _coerce_endpoints(option, value)
    if option.kind == "backends":
        if value is None or (isinstance(value, str) and not value.strip()):
            return option.default
        return _coerce_backends(option, value)
    if option.kind == "int":
        if value is None or (isinstance(value, str) and not value.strip()):
            return option.default
        value = int(value)
    elif option.kind == "float":
        if value is None or (isinstance(value, str) and not value.strip()):
            return option.default
        value = float(value)
    else:
        value = "" if value is None else str(value).strip()
        if not value and option.default not in ("", None):
            return option.default
    if option.kind == "choice" and value not in option.choices:
        raise ValueError(f"{option.label}: choose one of {', '.join(option.choices)}")
    if option.kind in ("int", "float"):
        if option.minimum is not None and value < option.minimum:
            raise ValueError(f"{option.label}: must be at least {option.minimum}")
        if option.maximum is not None and value > option.maximum:
            raise ValueError(f"{option.label}: must be at most {option.maximum}")
    if option.kind == "text" and re.search(r"[\r\n=]", value):
        raise ValueError(f"{option.label}: may not contain '=' or line breaks")
    return value


def _coerce_endpoints(option, value):
    items = value.split(",") if isinstance(value, str) else list(value or ())
    endpoints = [str(item).strip() for item in items if str(item).strip()]
    if len(endpoints) > 3:
        raise ValueError(f"{option.label}: at most three entries")
    for endpoint in endpoints:
        match = _ENDPOINT.match(endpoint)
        if not match or not 0 < int(match.group(2)) <= 65535:
            raise ValueError(f"{option.label}: {endpoint!r} is not host:port")
        if len(endpoint) > WON_ENDPOINT_MAX:
            raise ValueError(f"{option.label}: {endpoint!r} is longer than {WON_ENDPOINT_MAX} characters")
    return tuple(endpoints)


def _coerce_backends(option, value):
    if isinstance(value, str):
        value = json.loads(value)
    backends = []
    for entry in value or ():
        kind = entry.get("kind") if isinstance(entry, dict) else None
        if kind not in BACKEND_KINDS:
            raise ValueError(f"{option.label}: unknown backend {kind!r}")
        backend = {"kind": kind}
        for service, address_type in BACKEND_KINDS[kind].items():
            enabled = entry.get(service, False)
            if enabled == "":
                enabled = True  # checked with no address (an unchecked cell saves False)
            if not enabled:
                backend[service] = False
            elif address_type is None or (address_type == "chat" and
                                          (enabled is True or not str(enabled).strip())):
                backend[service] = True
            else:
                address = enabled.strip() if isinstance(enabled, str) else ""
                address = (address or BACKEND_DEFAULT_ADDRESSES.get((kind, service), "")).rstrip("/")
                label = f"{BACKEND_LABELS[kind]} {service}"
                if address_type == "url" and not re.match(r"^https?://[^\s,]+$", address):
                    raise ValueError(f"{option.label}: {label} needs an http(s) URL")
                if address_type in ("endpoint", "chat") and not _ENDPOINT.match(address):
                    raise ValueError(f"{option.label}: {label} needs host:port")
                backend[service] = address
        backends.append(backend)
    if not any(backend.get("auth") for backend in backends):
        raise ValueError(f"{option.label}: check Auth for at least one backend")
    return tuple(backends)


def backends_from_master_sources(sources):
    """Backends equivalent to an older won.master_sources list."""
    backends = [dict(backend) for backend in DEFAULT_BACKENDS]
    sources = [tuple(item) for item in sources or ()]
    backends[0]["master"] = next((address for kind, address in sources if kind == "tribesnext"), False)
    backends[1]["master"] = ("lan", "") in sources
    backends += [{"kind": "torque", "master": address} for kind, address in sources if kind == "torque"]
    return backends


def chosen(options):
    """The profile's values merged over the defaults, ignoring unknown keys."""
    values = {option.key: option.default for option in OPTIONS}
    for key, value in (options or {}).items():
        if key in BY_KEY:
            try:
                values[key] = coerce(BY_KEY[key], value)
            except (TypeError, ValueError):
                pass
    # Existing profiles had paths but no separate enable checkboxes. Preserve
    # the old behavior for those stored paths when loading their settings.
    for path_key, enabled_key in (
        ("render.datablock_rules", "render.datablock_rules_enabled"),
        ("render.object_rules", "render.object_rules_enabled"),
    ):
        if enabled_key not in (options or {}) and values[path_key]:
            values[enabled_key] = True
    return values


def reset_option(options, key):
    """Return a profile's option values with one registered option at default."""
    if key not in BY_KEY:
        raise KeyError(key)
    values = dict(options or {})
    values[key] = BY_KEY[key].default
    return values


def unmet(option, values, context):
    """The requirements of an option that its profile does not meet."""
    merged = {**values, **(context or {})}
    return [(key, allowed) for key, allowed in option.requires if merged.get(key) not in allowed]


def effective(options, context=None):
    """Values after dependencies: an option with unmet requirements is off.

    Requirements are resolved in declaration order, so an option may depend on
    one declared before it (hook.tribesnext on hook.console_commands).
    """
    values = chosen(options)
    for option in OPTIONS:
        if unmet(option, values, context):
            values[option.key] = option.off_value
    return values


def validate(options, context=None):
    """Raise ValueError for the first value or combination the profile rejects."""
    for key, value in (options or {}).items():
        if key in BY_KEY:
            coerce(BY_KEY[key], value)
    values = effective(options, context)
    if values["video.gamescope"] and not shutil.which("gamescope"):
        raise ValueError("Run inside gamescope needs gamescope installed")
    if values["won.mode"] == "remote":
        if not values["won.endpoints"]:
            raise ValueError("Remote WON emulation needs the remote host:port to connect to")
        if not values["won.verifier"]:
            raise ValueError("Remote WON emulation needs the remote wonemu's verifier file")


def audio_devices(kind):
    """(name, description) pairs of PulseAudio/PipeWire sinks or sources.

    Monitor sources (loopbacks of an output) are left out of the source list.
    An empty list means no server or no pactl; the launcher then offers only
    the default plus a typed name.
    """
    if kind not in ("sinks", "sources"):
        raise ValueError("kind must be 'sinks' or 'sources'")
    try:
        result = subprocess.run(["pactl", "-f", "json", "list", kind], capture_output=True,
                                text=True, timeout=3)
        entries = json.loads(result.stdout) if result.returncode == 0 else []
    except (OSError, ValueError, subprocess.SubprocessError):
        return []
    devices = []
    for entry in entries:
        name = str(entry.get("name", ""))
        if not name or (kind == "sources" and name.endswith(".monitor")):
            continue
        devices.append((name, str(entry.get("description") or name)))
    return devices


def reshade_presets(folder=""):
    """(file name, file name) pairs of the ReShade presets in <folder>/Presets."""
    root = Path(folder).expanduser() if folder else Path.home() / ".local/share/t2launch/reshade"
    try:
        names = sorted(path.name for path in (root / "Presets").iterdir()
                       if path.suffix.lower() == ".ini" and path.is_file())
    except OSError:
        return []
    return [(name, name) for name in names]


def device_choices(kind, folder=""):
    """Entries for an option whose value is picked from what the system offers."""
    if kind == "reshade_presets":
        return reshade_presets(folder)
    return audio_devices(kind)


def _text(value):
    if isinstance(value, bool):
        return "1" if value else "0"
    if isinstance(value, (tuple, list)):
        if value and isinstance(value[0], dict):  # backends
            return json.dumps(list(value), separators=(",", ":"))
        return ",".join(value)  # endpoints
    return str(value)


def launch_env(options, context=None):
    """Environment variables for runtime/run-game from a profile's options."""
    values = effective(options, context)
    env = {option.env: _text(values[option.key]) for option in OPTIONS
           if option.env and not unmet(option, values, context)}
    # Options a mode does not use are left out, so run-game applies its defaults.
    env["T2LAUNCH_WON_MODE"] = values["won.mode"]
    return env


def hook_config(options, context=None):
    """The hook's config file text (key=value lines) from a profile's options."""
    values = effective(options, context)
    lines = ["# Written by T2Launch for one launch; see t2options.py."]
    lines += [f"{option.key}={_text(values[option.key])}" for option in OPTIONS if option.hook]
    return "\n".join(lines) + "\n"


def write_hook_config(profile_name, options, context=None, session_id=None):
    """Write the hook config for a profile (mode 0600) and return its path."""
    HOOK_CONFIG_DIR.mkdir(parents=True, exist_ok=True)
    HOOK_CONFIG_DIR.chmod(0o700)
    slug = re.sub(r"[^A-Za-z0-9._-]+", "_", profile_name).strip("._") or "profile"
    path = HOOK_CONFIG_DIR / f"{slug}.conf"
    if session_id is not None:
        session_id = str(session_id)
        if not re.fullmatch(r"[A-Za-z0-9_-]{1,64}", session_id):
            raise ValueError("session_id must contain only letters, digits, '_' or '-' (max 64)")
        path = HOOK_CONFIG_DIR / f"{slug}-{session_id}.conf"
    fd = os.open(path, os.O_CREAT | os.O_WRONLY | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w", encoding="utf-8") as stream:
        stream.write(hook_config(options, context))
    os.chmod(path, 0o600)
    return path
