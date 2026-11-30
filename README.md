# t2launch

Play Tribes 2 online on Linux with the native Loki client, without Wine.

Tribes 2 originally logged in through Sierra's WON services, which shut down
long ago. The TribesNext community patch replaced them with its own RSA
challenge-response login, but shipped only as a Windows executable patcher, so
Linux players ran the whole game under Wine. T2Launch runs the Loki Linux client
(release #25034, 2001) on a current 32-bit userland and adds what it needs at
runtime: an `LD_PRELOAD` hook that implements the TribesNext client handshake in
C, and a local WON emulator for login, the server list, and community features.
No game file, script, or archive is modified on disk.

## Features

- TribesNext login and joining TribesNext servers, using your existing
  `public.store` / `private.store` account files
- Account creation and Edit Account from the game's own dialogs, for
  TribesNext or the emulator's own accounts, with a CD key generator
- TribesNext accounts follow you: logging in on a new machine fetches the
  account from TribesNext
- A local WON emulator: login, server list (TribesNext plus LAN/other Torque
  masters), buddies, T-Mail, tribes, player profiles, news, and chat
- Optional remote mode, so several machines can share one emulator
- A system-tray desktop launcher with per-profile options, for the game or
  the dedicated server (`tribes2d.dynamic`)
- A dedicated server that TribesNext players can join, verified with
  TribesNext's T2CSRI protocol, with an optional restart after a crash
- Fixes for running a 2001 binary on current libraries: stack alignment, thread
  joins, GUI redraw, volume sliders, and monitor/mode selection

## Install

You need your own Tribes 2 Linux game files (Loki release #25034) and, for
online play, a TribesNext account. The launcher looks for the game in
`~/t2-linux/` by default:

```
~/t2-linux/
├── tribes2.dynamic            # Loki Linux binary (#25034)
├── base/                      # Game data, scripts, fonts, and account stores
└── *.vl2                      # Script archives
```

### Packages

The game is 32-bit, so the host needs multilib support. On Arch, enable the
`[multilib]` repository in `/etc/pacman.conf` if it is not already (CachyOS
enables it by default):

```ini
[multilib]
Include = /etc/pacman.d/mirrorlist
```

Then install:

```bash
sudo pacman -Syu --needed \
    lib32-glibc lib32-gcc-libs lib32-mesa lib32-glu lib32-libx11 lib32-libxext \
    lib32-libxrandr lib32-freetype2 lib32-libpulse lib32-gmp \
    gcc python xdotool xorg-xrandr
```

| Package | Used for |
|---------|----------|
| `lib32-glibc`, `lib32-gcc-libs` | 32-bit loader and C runtime; `gcc -m32` builds |
| `lib32-mesa`, `lib32-glu` | OpenGL |
| `lib32-libx11`, `lib32-libxext`, `lib32-libxrandr` | X11 windowing (the bundled SDL links XRandR) |
| `lib32-freetype2` | TrueType text rendering |
| `lib32-libpulse` | `t2_oss.so` (built from `t2_oss.c`) gives Loki OpenAL its OSS `/dev/dsp` through PulseAudio/PipeWire; `padsp` is the fallback |
| `lib32-openal` (optional) | OpenAL Soft for `audio.backend=openal`, which replaces the game's Loki OpenAL |
| `lib32-gmp` | the RSA helper used for TribesNext authentication |
| `gcc` | compiling the hook, RSA helper, and stack-realignment shim |
| `python` | the WON emulator and the desktop launcher |
| `xdotool`, `xorg-xrandr` | keeping the window on the selected monitor and mode |

`strace` is optional (for `T2LAUNCH_TRACE_CONNECTS=1`).

Debian/Ubuntu and Fedora are untested but supported. The game starts through
`/lib/ld-linux.so.2`, which each distribution's 32-bit C library provides, and
the launcher finds the 32-bit `libpulsedsp.so` under `/usr/lib32/pulseaudio`
(Arch), `/usr/lib/i386-linux-gnu/pulseaudio` (Debian/Ubuntu), or
`/usr/lib/pulseaudio` (Fedora), skipping 64-bit copies. The rough equivalents
of the Arch list are:

```bash
# Debian/Ubuntu
sudo dpkg --add-architecture i386 && sudo apt update
sudo apt install libc6:i386 libgl1:i386 libglu1-mesa:i386 libx11-6:i386 libxext6:i386 \
    libxrandr2:i386 libfreetype6:i386 pulseaudio-utils:i386 libgmp-dev:i386 \
    gcc-multilib python3-venv xdotool x11-xserver-utils

# Fedora
sudo dnf install glibc-devel.i686 libgcc.i686 mesa-libGL.i686 mesa-libGLU.i686 \
    libX11.i686 libXext.i686 libXrandr.i686 freetype.i686 pulseaudio-utils.i686 \
    gmp-devel.i686 gcc python3 xdotool xrandr
```

On Debian/Ubuntu, `pulseaudio-utils:i386` may replace the 64-bit
`pulseaudio-utils`; without it the game runs silently.

### Desktop launcher

```bash
./install.sh
~/.local/bin/t2launch
```

`install.sh` installs the launcher into a private Python environment with
PySide6. It checks for each package above (32-bit libraries through the
`ldconfig` cache, the compiler with a trial `gcc -m32` build) and prints one
install command for whatever is missing, for the detected distribution; it
still installs the launcher. The launcher also names any missing 32-bit library
before it starts the game.

## Usage

### Desktop launcher

T2Launch runs in the system tray. The tray menu lists profiles alphabetically;
click one to launch it, and hover the icon to see which are running. Open
**Settings** to choose the game directory, create and edit profiles, choose the
fullscreen display, toggle the hook, configure autolaunch, or **Rebuild** the
support binaries.

Settings are stored in `~/.config/t2launch/settings.json` with private
permissions. Launcher and crash-stage diagnostics are written, with login
arguments redacted, to `~/.local/state/t2launch/launch-diagnostics.log`.

### Profile options

Each profile's editor has three tabs. **Game** holds the command-line flags
(the profile supplies `-online` or `-nologin`). **WON emulator** and **Hook**
are generated from `t2options.py`, which declares every option once: its
default, its type, what it depends on, and how it is applied. An option whose
requirements are unmet is greyed out with a "Requires: …" note (for example,
the TribesNext handlers need WON emulation and the hook's console commands);
its saved choice comes back when the dependency does. **Show advanced options**
reveals the debugging and compatibility settings. The Hook tab groups related
sections into category tabs, and numeric values open an edit dialog when clicked
so scrolling through settings cannot change them accidentally.

At launch, options become environment variables for `runtime/run-game`, and the
hook's options are written to `~/.local/state/t2launch/hook/<profile>.conf`
(one `key=value` per line, mode 0600), passed as `T2LAUNCH_HOOK_CONFIG`. The
hook reads a value from that file, then from the option's legacy environment
variable (such as `T2LAUNCH_FULL_REDRAW`), then its default, so command-line
launches keep working. Unknown keys are kept, and in-game scripts can read any
option with `hook_option("key")`.

### Dedicated server

A profile's **Game executable** (top of the Game tab) picks the game client
(`tribes2.dynamic`) or the dedicated server (`tribes2d.dynamic`); **Add server
profile** makes one for Katabatic CTF with local WON emulation. A server
profile hides the client-only options (video, gamescope, audio, the server
browser, Discord, the depot, the TribesNext login) and adds a **Dedicated
server** section:

- **Server console**: `terminal` opens the server in a terminal window
  (`$TERMINAL`, else x-terminal-emulator, konsole, gnome-terminal,
  xfce4-terminal, alacritty, kitty, foot or xterm) so you can type console
  commands; it stays open after the server stops. `headless` runs it in the
  background, with its output in the launcher log.
- **Restart the server if it crashes**: start it again 5 seconds after a crash
  (a nonzero exit or a signal). A clean `quit();`, Ctrl+C, or a fifth crash
  within two minutes stops it.
- **Let TribesNext players join** (on by default): see below.

`-dedicated` is added when the profile doesn't have it. The server uses the
same `~/.loki/tribes2` as the game: it reads `prefs/ServerPrefs.cs`, and on exit
writes back `prefs/ClientPrefs.cs` with the values it loaded, so whichever of
a running game and server exits last writes that file.

With WON emulation on, the server logs in as `Tribes2Server` (the fixed
identity every dedicated server sends) and wonemu gives it a server
certificate. Players with a WON certificate from wonemu authenticate through
WON as before. TribesNext players have none, so the hook lets them connect and
runs the server half of TribesNext's T2CSRI 1.1 protocol in memory:

1. It pokes the client and receives its account certificate in chunks.
2. It checks the certificate's signature against the TribesNext root key in
   native code.
3. It encrypts the client's challenge plus its own to the account key.
4. Once the client returns the server half, it continues the stock connect
   with the account's name and GUID as the player's AuthInfo, so admin lists,
   bans and smurf checks work by GUID.

A player who doesn't finish within 15 seconds is dropped with TribesNext's own
message. TribesNext clients name the address they connected to, and the server
refuses a login naming any address other than its public one, its bind address
or the player's own LAN, as TribesNext servers do. The public address is
**Public IPv4 address**, or, when that's empty, the active UPnP address or the
one run-game looks up from TribesNext (`www.tribesnext.com/whatismyip.php`) at
launch. Without a valid public address, only LAN players and players using the
bind address can join. Clan tags from TribesNext community certificates are
not shown.

### UPnP for dedicated and listen servers

Under **Hook options → Network → Server hosting**, turn on
**Forward the hosted UDP port with UPnP**.
It is off by default. The hook watches the game's actual IPv4 UDP listener.
It works in a dedicated profile and when you host a multiplayer game from
the stock client. Browsing, joining, and single-player do not forward any
ports. You can also use `T2LAUNCH_UPNP=1` if not passing a profile config, or
`hook_upnp(1)` / `hook_upnp(0)` to change just the running game.

The helper talks only to the IPv4 default gateway. Enable **UPnP IGD Service**
on DD-WRT and make sure the game's UDP port is permitted by your host
firewall. It maps that same port on the router, uses a renewable five-minute
lease, and removes its own mapping when hosting stops or the port changes.
It does not replace existing mappings, open TCP ports, or request permanent
rules. A configured **Public IPv4 address** still wins; with it blank,
`hook_option("server.public_address")` uses the router's WAN IPv4 while the
lease is active. This does not change the listen client's authentication
mode, publish a server listing, configure an upstream NAT or bypass a
firewall. If the router reports a non-public IPv4, the helper leaves the
port alone.

wonemu's own accounts get GUIDs from 1,000,000,000 up, a range TribesNext
account GUIDs (in the low millions) never reach, so a wonemu account can't
share a TribesNext player's GUID, and admin and ban lists can't mix them up.
Each account keeps its GUID in the community database, and a new account whose
first choice is taken gets the next free one. A wonemu login always uses its own
account's GUID, even when this machine also holds a TribesNext account with the
same name. Accounts made before this change are moved into the range the first
time wonemu starts, along with their tribes, buddies, mail, forum posts and
news; GUIDs written into a server's `$Host::AdminList` or ban list for those
accounts must be added again.

A headless server writes its log line by line, so the output in the launcher
log is current and survives a crash.

#### Test results

Tested on 2026-10-25 with the Loki #25034 dedicated server on Katabatic CTF and
local WON emulation:

| Test | Result |
|------|--------|
| Hook in `tribes2d.dynamic` | Pass: WON verifier and redirect, monotonic clock, 64/s and 1000-byte packets, server patches, console commands, T2CSRI handlers |
| Server login to wonemu (`Tribes2Server`) | Pass: the server gets a certificate, loads the mission and answers browser queries |
| Join with a WON certificate (Linux client, native authentication off) | Pass: accepted through WON as `LouCypher`, GUID 2004299, not a smurf, no T2CSRI exchange |
| Join as a TribesNext player (Linux client with **TribesNext native authentication** on, which sends no WON certificate) | Pass: the full T2CSRI exchange (certificate, challenge, response), then in game |
| T2CSRI checks from the server console | Pass: a real certificate from `public.store` verifies; tampered and forged certificates and a wrong challenge response are refused |
| Restart after a crash (`SIGSEGV`) | Pass: restarted under a new process after 5 s; `SIGTERM` stopped the loop and the server |

Not yet tested: a Windows TribesNext or QoL client, players connecting from
outside the LAN, and the terminal console opened from the launcher.

Two server-console quirks turned up while testing:

- The Loki server console keeps the last 32 lines in
  `~/.loki/tribes2/history.txt`. When its input is not a terminal (a pipe or a
  FIFO), it runs each new line together with the last saved entry, so a saved
  `quit();` stops the next server on its first input.
- A local variable (`%name`) used outside a function crashes the server; wrap
  console checks in a function.

### Command line

```bash
./runtime/run-game tribes2 ~/t2-linux -online
T2LAUNCH_EXECUTABLE=dedicated T2LAUNCH_WON_MODE=local ./runtime/run-game tribes2 ~/t2-linux -mission Katabatic CTF
```

The first launch compiles `t2_hook.so`, `rsa_helper`, and `t2_realign.so` into
`games/tribes2/` with `gcc -m32` (`./runtime/build`), and rebuilds them when
their sources change. The launcher checks that every library the game links
resolves before starting it. The game runs on the host's 32-bit libraries plus
the bundled Loki-era libraries in `runtime/compat-libs/`.

| Variable | Effect |
|----------|--------|
| `T2LAUNCH_WON_MODE` | `off` (default), `local`, or `remote`; see [WON emulator](#won-emulator) |
| `T2LAUNCH_EXECUTABLE` | `client` (default) or `dedicated`; see [Dedicated server](#dedicated-server) |
| `T2LAUNCH_SERVER_RESTART=1` | Restart the dedicated server after a crash |
| `T2LAUNCH_SOFTWARE_GL=1` | Use software GL instead of the hardware driver |
| `T2LAUNCH_USE_PADSP=0` | Run the game with no sound layer at all |
| `T2LAUNCH_AUDIO_BACKEND` | `openal` (default, OpenAL Soft through `t2_openal.so`), `builtin` (Loki OpenAL on `t2_oss.so`), or `padsp` (Loki OpenAL on the legacy libpulsedsp shim) |
| `T2LAUNCH_OPENAL_DEVICE` | With `openal`: OpenAL Soft device name to open instead of the default |
| `T2LAUNCH_OPENAL_FREQUENCY` | With `openal`: force the mixing rate in Hz (default: the device's own) |
| `T2LAUNCH_OPENAL_TRACE=1` | With `openal`: log device setup and music streaming |
| `T2LAUNCH_AUDIO_OUTPUT` / `T2LAUNCH_AUDIO_INPUT` | PulseAudio/PipeWire sink / source name (`pactl list short sinks`); blank = default |
| `T2LAUNCH_MIC_GAIN` | Linear microphone gain, 0 to 8 (default 1) |
| `T2LAUNCH_MIC_GATE` | Microphone noise gate threshold, 0 to 50 percent of full scale (default 0 = off) |
| `T2LAUNCH_OSS_DEBUG=1` | Trace the OSS shim's calls on stderr |
| `T2LAUNCH_FULL_REDRAW=0` | Turn off the full-canvas redraw (see [Runtime compatibility](#runtime-compatibility)) |
| `T2LAUNCH_OPENAL_VOLUME_FIX=0` | Turn off the volume-slider fix |
| `T2LAUNCH_PULSE_SINK` | Send game audio to this sink (from `pactl list short sinks`) instead of the default output |
| `FULLSCREEN=true` | Start fullscreen (same as `-f`/`--fullscreen`) |
| `T2LAUNCH_TRACE_CONNECTS=1` | Record resolver names and, with `strace`, `connect()` calls under `~/.local/state/t2launch/diagnostics` |
| `T2LAUNCH_REALIGN_TRACE_AL=1` | Log each OpenAL gain call |

### Display and audio

Tribes 2 runs windowed at its selected resolution with hardware OpenGL unless
fullscreen is requested. An X11 watcher (`runtime/window_resize.sh`) keeps the
window on the selected monitor and scales fullscreen output while preserving
the game's aspect ratio; in windowed mode it follows the saved game resolution
when SDL 1.2 leaves the window at its previous size. It is skipped with
gamescope or `video.render_scale`, which size the fullscreen themselves.

SDL 1.2's windowed `SDL_ListModes` may report "any size", and Tribes 2 then
falls back to a short built-in 4:3 list. The launcher enables SDL XRandR
enumeration, and the hook substitutes the host display's real mode list for
that case only.

The bundled Loki OpenAL can only use OSS (`/dev/dsp`, `/dev/mixer`). `t2_oss.so`,
preloaded in place of `padsp`, answers those calls itself and plays/records
through libpulse-simple on its own threads, so the game thread never enters
libpulse (padsp aborted inside libpulse when a session changed servers). It also
lets a profile pick the output and microphone device and the microphone gain
(Audio options), and only opens the microphone while the game is reading it. The
in-game Settings dialog also gets an **Output** list on the Sound page (in the
Bit Rate/Channels row, which the game disables on Linux) and a **Microphone
Device** list on the Voice page. Picking one switches the running streams at
once and is remembered in the game's prefs (`$pref::T2Launch::AudioOutput` /
`AudioInput`, which override the launcher's choice).
Voice on the wire is still the game's GSM codec. `T2LAUNCH_AUDIO_BACKEND=padsp`
restores the old shim.

By default (`T2LAUNCH_AUDIO_BACKEND=openal`, Audio > Sound output layer) the
launcher replaces Loki's OpenAL with the system's OpenAL Soft, which mixes in floating point,
resamples properly, and talks to PipeWire/PulseAudio itself. Install the 32-bit
package (`lib32-openal`, `libopenal1:i386`, or `openal-soft.i686`); without it
the launcher prints a note and keeps Loki on `t2_oss.so` (the `builtin` layer). The game folder is not touched:
`t2_realign.so` sends the client's `dlopen("./libopenal.so.0")` to
`t2_openal.so`, which accepts the Loki calls Tribes 2 makes and forwards them:

- The Loki device string `'( (sampling-rate 22050 ))` and context attributes
  are replaced by the default device at its own rate.
- `AL_GAIN_LINEAR_LOKI` becomes `AL_GAIN`. OpenAL Soft applies gain to 2D
  sources, so the volume sliders work without the Loki volume fix (which stays
  off for any library that is not Loki's).
- Music, which Loki pulled from the game's MP3 decoder with
  `alBufferDataWithCallback_LOKI`, is streamed through a short buffer queue.
- Voice capture (`alCapture*_EXT`) uses OpenAL Soft's capture device.

The output and microphone device, microphone gain and noise gate options
apply, and so do the in-game **Output** and **Microphone Device** lists:
OpenAL Soft is started on its PulseAudio backend (PipeWire serves it too;
set `ALSOFT_DRIVERS` to choose another), and a change moves the running output
with `ALC_SOFT_reopen_device` (OpenAL Soft 1.23 or later) and reopens the
microphone. Reverb was never active (the client only binds the IASIG functions
when Loki advertises them, which it does not).

The game renders text from the font caches in `base.vl2` and, for other sizes,
from the TrueType files in your install's `base/fonts/` (the Loki release ships
Arial and Verdana there). It aborts if Arial is missing, so keep that folder
intact; no font files come from this repository.

## Accounts

### TribesNext login

Log in with your TribesNext name and password. The hook watches the login
fields in memory, verifies the password against the encrypted key in
`base/private.store`, and uses the recovered private exponent to answer the
server's challenge. Passwords and private exponents are never written to disk
or included in diagnostics; the temporary C password buffer is cleared after
verification, and challenge input reaches `rsa_helper` over a pipe, not its
command line.

The game sends the login name in capitals, whatever you type. With WON
emulation the emulator answers with the account's own name (a TribesNext
account's certificate name, or a Native account's name as created), so players
appear as registered rather than in capitals. A wrong password or unknown name
gets the game's own "Please check your login name and password" message.

The published TribesNext source does not include the production
certificate-signing key, so T2Launch sends the official AuthServer certificate
unchanged and leaves its issuer signature to the game server.

### Creating an account in the game

With WON emulation on, the stock **Create New Account** button works. The new
account goes to the first checked Auth backend (see [Backends](#backends)):

- **TribesNext** (the default): registered with the official TribesNext
  account server and installed in `base/public.store` and
  `base/private.store`, exactly as `tribesnext.py create-account` does below.
  Only possible on the machine running the emulator; another machine gets a
  Native account instead.
- **Native**: an account in the emulator's own database.

The game uppercases the login name before sending it, so the account takes its
capitalization from the warrior name when the two are the same name. TribesNext
accounts have a single name; a different warrior name is ignored for them.

The dialog asks for a CD key and checks it itself, offline, before sending
anything. Use your own key or generate one:

```bash
python3 wonemu.py --generate-cd-key
```

Nothing verifies keys any more, and the emulator discards the key after
checking its format; account keys always come from `/dev/urandom`. Turn the
dialog off with the **Allow account creation** profile option
(`T2LAUNCH_WON_ACCOUNT_CREATION=0`).

### Logging in on another machine

Logging in with a TribesNext name that is not installed on this machine fetches
it from TribesNext (`RECOVER`, using the name and password) and installs it, so
an existing account works on a fresh install. A failed lookup is not retried for
five minutes with the same name and password. Routine logins of an installed
account do not contact TribesNext; to refresh its stores anyway, start the
emulator with `--refresh-tribesnext` or set `T2LAUNCH_REFRESH_TRIBESNEXT=1`.

### Edit Account and forgotten passwords

**Edit Account** shows and updates the account's email and "send me
information" setting, which are kept on this machine, and changes Native
passwords. TribesNext has no way to change a password: the stock dialog reports
an error if the password is changed, and saves nothing.

The emulator cannot send email and TribesNext has no password reset, so the
"email me my login info" requests always fail; a login name that does not exist
gets the stock "No such login name" message.

### Creating an account from the shell

## WON emulator

`wonemu.py` stands in for Sierra's WON services: the directory, login,
community database (DBProxy), IRC, and master server.

### Local mode

Set **WON emulation** to `local` on a profile's WON emulator tab and leave
**Load t2_hook.so** enabled (on the command line, `T2LAUNCH_WON_MODE=local`).
The launcher starts or reuses the emulator and checks it is ready before
starting the game. Readiness includes an implementation fingerprint and the
service's addresses, ports, and master sources, so a running emulator is
restarted when its code or configuration changes, and an unrelated process on
the port is never reused. It keeps running across game instances.

By default it listens on `127.0.0.1`. **Listen on** and **Port** move the
directory; the other four ports always follow it:

| Port | Handler |
|------|---------|
| TCP 15104 | WON directory (GetDir) and service discovery |
| TCP 15105 | Signed public-key block and Auth1 login |
| TCP 15106 | DBProxy community database |
| TCP 15107 | IRC certificate/challenge login and chat |
| UDP 15108 | Torque master protocol and TribesNext list proxy |

The hook points the game at the emulator by replacing the three Sierra
bootstrap strings in the running client's memory when it loads, before
`console_start.cs` calls `WONInit()`.
They come from the profile's **Game connects to** field
(`T2LAUNCH_WON_ENDPOINTS`): one `host:port`, optionally followed by up to two
comma-separated fallbacks, each at most 27 characters (the size of the original
strings). Left empty in local mode, it is the listen address and port. The hook
checks the original strings first and restores page permissions afterward; on
an unsupported executable it fails instead of patching.

### Remote mode

Set **WON emulation** to `remote` to use an emulator on another machine without
starting one locally.

1. On the server machine, set **Listen on** to a LAN address or `0.0.0.0` and
   launch once so the emulator starts. It prints a warning, since the login,
   community, and master services become reachable on the network.
2. On each client, enter the server's `host:port` in **Game connects to**.
3. Copy the server's `~/.local/state/t2launch/wonemu/verifier.der` to each
   client and select it as **Remote verifier file**; the game checks the
   emulator's signatures against that key.

Remote clients log in with the server's own T2Launch accounts. TribesNext
accounts work only in local mode, because checking a TribesNext password needs
that account's key files on the machine doing the check; the emulator never
uses its installed TribesNext keys for a login from another machine. It answers
status and stop requests only from its own machine (including its own LAN
address), so a LAN-reachable instance cannot be stopped remotely.

### Backends

In local mode the WON emulator tab lists the emulator's backends in priority
order (↑/↓ to reorder), with a column per service, each with a checkbox and,
where the service needs one, an address:

| Backend | Auth | Master (server list) | IRC |
|---|---|---|---|
| TribesNext | the account's installed key files (this machine only) | HTTP list, `http://master.tribesnext.com` | community data through the robot API; with a chat server address, chat relayed to that IRC network |
| Native | the emulator's own accounts | servers that heartbeat to this emulator | the emulator's community store and its own chat |
| Torque master (any number) | — | another Torque-protocol master, `host:port` | — |

TribesNext is first by default, with every service checked, then Native. Tribes
2 sees one login, one server list, and one community, whichever backends supply
them:

- **Auth** tries each checked backend in order; the first that accepts the
  password logs the player in. A wrong password or unknown account falls
  through to the next.
- **Master** merges the server lists of every checked backend, in order. Local
  game servers' heartbeats are forwarded to TribesNext when it is checked.
- **IRC** serves a player's own data (buddies, T-Mail, history, memberships)
  from the backend that logged them in, or the next checked backend that can:
  TribesNext community data needs a TribesNext login; Native serves anyone.
  Player and tribe searches merge every checked backend, and a name TribesNext
  does not know opens its native profile. Chat goes to the first checked
  backend that offers it.

With a chat server entered in TribesNext's IRC cell, the emulator connects each
player to that IRC network under their account name (as TribesNext's own client
fix does), relays chat both ways, and keeps DBProxy and the WON handshake local.
If the chat server cannot be reached or drops, the player gets a notice and chat
falls back to the emulator's own. The address is empty by default: the server
TribesNext's published client fix used, `irc.arloria.net:6667`, no longer
resolves, so enter the current one to turn the relay on.

On the command line, `--backends` (or `T2LAUNCH_WON_BACKENDS`) takes the list as
JSON:

```json
[{"kind":"tribesnext","auth":true,"master":true,"irc":"chat.example.net:6667"},
 {"kind":"native","auth":true,"master":true,"irc":true}]
```

`"irc": true` serves TribesNext community data without relaying chat. The older
`--master-sources kind=address,...` and `--master-backend local|tribesnext|hybrid`
options set only the master column; `--tribesnext-master-url` points at another
compatible HTTP list.

### Local accounts

Native accounts are stored in `community.sqlite3` as salted PBKDF2 password
hashes, independent of Sierra/WON signing keys and `private.store`. Create one
with the game's **Create New Account** dialog when Native is the first checked
Auth backend (see [Accounts](#accounts)), or reserve a name and enter it with a
password in the game's online login screen; the first login sets the password:

```bash
python3 wonemu.py --reserve-local-account NAME
```

Accounts in `private.store` are still accepted as a legacy fallback (the store
beside the game binary, or `--private-store`).

### Community features

For TribesNext logins, community features use the TribesNext robot API:

- player and clan search, profiles, and rosters; profile memberships; player
  history (`uhist`)
- buddy and block lists (`robot_mail.php` `viewlist`/`addlist`/`dellist`)
- T-Mail (`box`/`read`/`send`/`delete`). The stock client caches whole
  messages, so each inbox poll reads the bodies of up to 25 new messages, which
  marks them read on TribesNext. Clan invitations arrive as `invite` T-Mail with
  a JSON body and are shown with the stock accept/reject links, which answer
  through `uaccept`/`ureject`. TribesNext drops mail sent to yourself.
- TribesNext has no player picture, so a chosen picture is kept locally by
  certificate GUID (visible only on this machine).

TribesNext sessions do not fall back to local records when a robot lookup fails,
and local-only operations are rejected for them. For native logins, the
emulator's SQLite community store provides:

- player search, profiles, descriptions, pictures, and profile history
- tribes: search, profiles, rosters, creation, settings, membership roles,
  primary tribe, and invitations
- buddy lists, online presence, and T-Mail (send, inbox, read, delete, deleted
  mail, sender block lists)
- news articles (post, edit, and delete by the author), the MOTD, and the
  classic web-link rows
- forums: a General board and tribe forums, with posts editable by their author
  and topics manageable by tribe moderators. The stock #25034 shell has no
  Forums tab, so these are reached only through existing forum links.

The MOTD on the News tab can be edited by the native accounts listed in the
WON tab's **MOTD editors** option (advanced). Those logins carry the stock
client's news-editor membership (tribe id 1402), so the stock Edit button
appears; editors can also edit or delete any news article. Local tribes never
get ids 1401 or 1402, which the stock client treats as staff.

The stock client sends no other DBProxy queries. A community query wonemu
doesn't know gets an "Unsupported DBProxy query N" reply, logged as
`irc_dbproxy_query` with its number and argument length; an unknown message
on the account service is logged as `unhandled` with its type and SHA-256.

### Running it by hand

```bash
python3 wonemu.py          # start in the foreground
python3 wonemu.py --stop   # stop the running instance
```

State and logs are in `${XDG_STATE_HOME:-~/.local/state}/t2launch/wonemu/`:

| File | Contents |
|------|----------|
| `keys.json` | the generated private root and auth keys |
| `verifier.der` | the public verifier that remote clients need |
| `community.sqlite3` | accounts and community data (`--community-db` moves it) |
| `traffic.jsonl` | decoded directory queries and message metadata; frames appear only as a size and SHA-256 |
| `wonemu.log` | stdout/stderr when started by the launcher |

No frame is logged as bytes, encrypted or not: an encrypted login could be
decrypted with `keys.json`. Credentials, emails, and CD keys never reach the
logs.

Other options: `--auth-port`, `--dbproxy-port`, and so on move individual
listeners; `--auth-key-profile native` uses the client's embedded 2048-bit
group instead of the default compact `compat` group; `--empty-directory` serves
successful directory queries with no entities.

The directory is contacted only when the game's native WON login runs;
`-nologin` skips it. To start discovery by hand from the game console:

```cs
WONInit();
WONStartLogin("wonemu_probe", "probe_not_a_real_password", false);
echo(WONLoginResult());
```

## How it works

### The hook

`t2_hook.so` is loaded with `LD_PRELOAD` on the game process only, ahead of the
bundled SDL, with `t2_realign.so` as an `LD_AUDIT` module:

```
LD_AUDIT=games/tribes2/t2_realign.so
LD_PRELOAD=games/tribes2/t2_hook.so:/usr/lib32/pulseaudio/libpulsedsp.so:runtime/compat-libs/libSDL-1.2.so.0
```

Its constructor installs the emulator's verifier when WON emulation is on.
Everything that touches TorqueScript waits for the render loop (in the
dedicated server, its main-loop `usleep`): the hook interposes
`SDL_GL_SwapBuffers`, and on the game's main thread, once the
console table exists, it registers its console commands and installs the
runtime T2CSRI (TribesNext client) handlers. The hook toggle removes only
`t2_hook.so`. The hook reads `base/*.store` from `T2LAUNCH_GAME_DIR` and runs
the RSA helper from `T2LAUNCH_RSA_HELPER`, so nothing is copied into the game
folder.

It also fixes the #25034 Community Browser in memory: the local player's broken
TRIBES-tab callback is replaced with a `DatabaseQueryArray(13, ...)` request
that prefetches tribe memberships, adds them to the browser tabs and membership
checks, and repaints the member list when rows arrive. An empty AuthInfo
display name falls back to the saved login name, and IRC nickname filtering is
disabled on tribe creation fields.

### Runtime compatibility

The project first ran the game in a 32-bit Ubuntu 16.04 Docker image. That image
supplied nothing a current multilib host cannot, but four behaviors of the game
need handling on current 32-bit libraries:

- **Stack alignment.** Tribes 2 and its Loki libraries keep the 4-byte stack
  alignment of 2001 compilers; current 32-bit libraries assume 16 bytes and use
  SSE stores such as `movaps` on stack slots. The first crash is in libX11's
  `_XSend`, reached from the bundled SDL's `XSync`. When an old object binds a
  function in a modern system library (including through `dlsym` and
  `glXGetProcAddress`), `t2_realign.so` returns a thunk that realigns the stack
  and copies sixteen argument words. glibc's core libraries are excluded so
  `setjmp` and friends never run in an extra frame. The hook and helpers are
  built with `-mstackrealign`.
- **Joining detached threads.** At shutdown and while loading missions the
  client joins threads it created detached. LinuxThreads returned `EINVAL`;
  NPTL reads the freed thread descriptor. The hook interposes `pthread_create`,
  `pthread_detach`, and `pthread_join`, and refuses joins on threads it did not
  record as joinable.
- **Back-buffer contents.** Torque's GUI redraws only dirty regions and assumes
  the back buffer still holds the previous frame. Current drivers do not
  preserve it, which shows as flicker and ghost cursors. With
  `T2LAUNCH_FULL_REDRAW=1` (the default) the hook calls `Canvas.reset()` after
  every swap, so each frame is drawn in full.
- **Volume controls.** Torque plays interface sounds, the shell hum, and music
  as `AL_SOURCE_RELATIVE` sources and sets their gain with Loki's linear
  `AL_GAIN_LINEAR_LOKI`. The bundled `libopenal.so.0` applies source gain in its
  distance-attenuation filter, which returns early for relative sources, so
  every volume slider was ignored. `t2_realign.so` tracks relative sources and
  also sets `AL_MAX_GAIN`, which Loki's min/max filter still applies, to the
  value that yields the requested linear gain (Loki maps it non-linearly; the
  table was measured from its output).

`MESA_EXTENSION_MAX_YEAR=2000` and `__GL_ExtensionStringVersion=17700` keep the
GL extension string short enough for the client's fixed buffer.

### Game clock

The Linux client's `Platform::getRealMilliseconds` (`0x081CFA44`) divides
`rdtsc` ticks by a rate it measures against `gettimeofday` for 100 ms at
startup, the same timestamp-counter clock behind the Windows multi-core
speed-up reports. CPUs that report `constant_tsc` and `nonstop_tsc`, with the
kernel's clocksource set to `tsc`, keep the counter in step across cores. Older
multi-core CPUs, some virtual machines, and hosts whose kernel marks the TSC
unstable do not. With the **Game clock from the system monotonic clock** hook
option (`runtime.monotonic_clock`, on by default) the hook checks the
function's prologue and replaces it in memory with a jump to a
`CLOCK_MONOTONIC` clock before the game starts. The log names the kernel
clocksource. No CPU affinity is needed.

### Other reported Tribes 2 issues

- **Network rates.** The engine limits packet rate to 32 per second each way
  and packet size to 450 bytes. The stock defaults are the 56K preset
  (16/20/240); the stock Options → Network **T1/LAN** preset already sets the
  maximum (32/32/450). Servers set the same `$pref::Net::` values in their
  ServerPrefs. No hook change is needed.
- **Build identifier** (`net.build_identifier`, `25034` by default). The hook
  replaces the native `getT2VersionNumber()` result for the selected client or
  dedicated-server profile. It does not change the Torque packet protocol
  (which remains 51). The client asks master servers not to pre-filter by build
  ID, then its **Current Version** browser filter compares results locally
  against the configured value. Use the same ID in client and server profiles
  for custom-ID peers; the engine's peer-version check requires matching IDs.
  A separate ID can be assigned to review or mod profiles, so the setting is
  usable for other asset configurations too. Matching custom-ID listing and
  joins, plus local filtering of nonmatching servers, have been user-verified.
  The dedicated server's master-info serializer calls
  `getT2VersionNumber()` at `0x082338e4` and writes the returned 32-bit value at
  `0x08233904`.
- **Crash dialogs and server restarts.** On Linux a crash does not wait on a
  dialog: Loki's signal handler prints `BUG! (Segmentation Fault)  Going down
  hard...` and exits. `$pref::Engine::ExitOnException` and
  `purgeNativeTextures()` do not exist in the Linux binaries. The stock scripts
  already call `purgeResources()` on each mission load. Dedicated servers run
  `tribes2d`, which the hook does not load into; the stock
  `tribes2d-restart.sh` restarts it after a crash.
- **Servers with many bots.** `queryMasterServer()` given only a port (the
  browser's "All servers") defaults the maximum bot count to 16
  (`0x082E6B23`), and the client drops servers reporting more;
  `ChooseFilterDlg.cs` also clamps a filter's Max Bots to 16. With **List
  servers with more than 16 bots** (`browser.many_bots`, on by default) the
  hook raises the default to 255 in memory and redefines
  `FilterEditDlg::setMaxBots` at runtime to allow 0-255. Counts are compared
  unsigned, so values above 127 are handled as written. A server reporting
  200 players, 255 maximum, and 150 bots lists and opens its info dialog
  without the crash reported for the Windows client. A player list longer
  than one 1500-byte reply (200 rows, 4803 bytes declared, 1446 sent) shows
  the 62 complete rows that arrived.

### Quality-of-life options

The TribesNext "QoL fixes" update is Windows only. These hook and launcher
options bring the parts of it that fit the Linux client:

- **HUD bar values** (`ui.hud_get_value`, on) and **vertical HUD bars**
  (`ui.vertical_fill`, on). The health, energy, capacitor and heat bars
  (`HudDamage`, `HudEnergy`, `HudCapacitor`, `HudHeat`, all `HudBarBaseCtrl`)
  register a `value` and a `verticalFill` field, but the game never stores the
  fill it draws and only fills left to right. The hook replaces the part of the
  bar's `onRender` (`0x0818EA5E`) that asks the bar for its fill: the fill is
  stored in `value`, so a custom HUD can read `HudDamage.getValue()`, and a bar
  with `verticalFill = 1` fills from the bottom up. `getValue()` on a bar
  returns that stored fill. A bar draws its fill in its `subRegion`
  (`x y width height`), clipped to its `extent`, so a taller bar needs both
  set taller. A bar made from script shrinks to its `minExtent`, so set that
  to the full size as well.
  This is the Linux version of the Windows `l33thax` patch.
- **HUD bar directions** (`ui.bar_flip`, on). HUD bars inherit `flipVertical`
  and `flipHorizontal` from bitmap controls, but the game only uses them to
  mirror a bitmap; a bar's fill ignores them. With this option each bar can use
  them; bars that leave them at 0, which includes every stock HUD, fill as
  before. The flip along the fill reverses it: `flipVertical` makes a vertical
  bar fill from the top, and `flipHorizontal` makes a horizontal bar fill from
  the right. The flip across the fill inverts the bar, which then shows the
  empty part (0% full, 100% empty); `getValue()` still returns the real value.
  `tests/hudBarDemo.cs` shows every direction with tall bars.
- **DOOMHud** (`scripts/DOOMHud/DOOMHud.vl2`) is a standalone classic status-bar
  skin using bundled DOOM art and fonts. It reads health and energy from the
  T2 hook's `HudDamage`/`HudEnergy` `.value` fields; it no longer needs the old
  `t2health.exe` or `support.vl2`. The package README documents its layout and
  rebuild command.
- **HUD demo pack** (`scripts/HudDemo/HudDemo.vl2`). It includes the `hudBarDemo.cs`
  test, both HUDbot/Tani horizontal and vertical health/energy samples, and the
  Tribes 2 beta horizontal compass artwork. Compass mode is circular,
  horizontal, or both; set it in-game with `hudBarDemoSetCompassMode("both")`.
  The same script retains the T2 RadarHUD with terrain shading, camera-relative
  rotation, teammates, assigned waypoint, and opponents only while in the
  client's visible ShapeBase set; it works in player, observer, and demo views
  while PlayGui/NavHud is active. Credits: PenguinOfDoom, Andrew (HUDbot 0.2b),
  and NoFix. See
  `scripts/HudDemo/README.md` for install and rebuild instructions.
- **Avoid demo playback hangs** (`demo.playback_fix`, on). `Tribes2DemoPlayback.exe`
  is the 25034 executable with one byte changed (file offset `0x2018BE`, VA
  `0x6024BE`: a `je` becomes `jmp`) to stop a hang during demo playback in certain
  events; T2TV's `.t2tv` playback needed the same patch. The routine (Linux
  `0x0827C9AC`) takes a fast path when it is the server connection with a full
  packet buffer (`0x0827C434`: `+0x83FC - +0x8400 == +0x840C >= 30`); the hook
  changes the `je` at `0x0827CA5A` to `jmp` so the generic path is always used.
  It is applied at startup, so live games use the generic path too. Verified that a
  28-player demo and a self-hosted match both run normally with it on and off; the
  hang's trigger itself was not reproduced.
- **Switch players in demos** (`review.demo_camera`, off). Build 25034 hides every
  script object whose flag bit `0x40` is set from the script engine: the object
  dump loop skips it (`0x080FA598`), `SimSet.getObject()` returns -1 for it
  (`0x080FCD8A`) and a method call on it is refused as "Unable to find object"
  (`0x080F0E1E`). The hook removes those three checks, the native equivalent of the
  three `memPatch()` lines in Lou Cypher's DemoCam script (Windows `437462`,
  `4376BC`, `42E93B`). Use it with the DemoCam pack (`scripts/DemoCam/DemoCam.vl2`,
  the original script without its memPatch calls): Down locks on or off, Left and
  Right pick the player you watch. The patch is applied when the client starts and
  is not limited to demos, so scripts can see those objects in live games too while
  it is on. Verified on a 28-player demo: with the option, the control object moves
  to players it cannot reach without it. See `scripts/DemoCam/README.md`.
- **Observer IFF** (`ui.observer_iff`, off). The IFF render draws no markers
  while the control object is an observer camera; the hook skips that check
  (`0x081936BF`), as the Windows `l33thax` patch did.
- **Join LAN servers outside your subnet** (`ui.lan_join_anywhere`, off). When
  connecting to a server flagged LAN, the client matches the server's first two
  address octets against its own interfaces and, on no match, refuses with
  "Cannot join a LAN server with no matching Class B IP address". The hook makes
  the post-check branch (`0x082370CE`) unconditional so the join always
  proceeds, the Linux equivalent of PenguinOfDoom's Windows `t2classbpatch`.
  Client-side; the dedicated server's own LAN restriction is handled separately
  by `server.tribesnext_auth`.
- **Disable distance fog** (`ui.no_fog`, off). The engine turns on OpenGL
  distance fog with `glEnable(GL_FOG)`. Since the game resolves even core GL
  functions through `SDL_GL_GetProcAddress` (which the hook already wraps), the
  hook returns a `glEnable` that drops `GL_FOG` and passes every other
  capability through, so fog is never applied — no engine code patched. This is
  the Linux equivalent of the Windows `T2NoFog` patch.
- **Unlock visible distance** (`ui.visible_distance`, off). The game clamps
  `$pref::visibleDistanceMod` to the range 0.5–1.0 in a small clamp routine; the
  upper branch (`0x081DC7F2`, taken only when the value exceeds 1.0) forces it
  back to 1.0. The hook NOPs that branch so a larger value survives — set it in
  the console (`$pref::visibleDistanceMod = 2;`) to render terrain farther. The
  clamp writes back to the pref, so every reader picks up the larger value, and
  the 0.5 lower bound is kept. This is the Linux equivalent of PenguinOfDoom's
  Windows `visdist` patch.
- **Disable flash whiteout** (`ui.no_whiteout`, off). `GameConnection::readPacket`
  stores the white flash the server sends for your player (concussion grenades
  and the like) as `readFloat(7) * 1.5` at `+0x844c`, the same offset as on
  Windows. The hook loads 0 instead of the 1.5 scale (`0x08275B38`), so the
  received flash is always 0; the bits are still read, so the stream stays in
  sync. Only your client changes: a listen server you host still sends real
  flash values to other players. This is the Linux equivalent of HappyMod 2's
  "no whiteout".
- **Demo header tag** (`demo.protocol_tag`, `3342340` / `0x00330004` by default).
  The client hook uses this profile-scoped value when writing a `.rec` header,
  when checking a header for playback, and in `getDemoVersion()`. Set
  `3145732` / `0x00300004` to pass the #24834-era header gate. This changes only
  the recording header identity; it does not change the network build ID,
  protocol 51, or the packet/block parser, and accepting the header does not
  guarantee the rest of an old recording is compatible.
- **Demo review — replacement assets** (`review.cheat_view` + `review.replace_models`, off). A launch
  for reviewing a suspected cheater's recorded demo: render the demo with an hm2-style replacement
  pack (`_hm2.vl2`: bright/visible models, visible cloak) so it looks the way the suspect saw it, which
  helps tell a shot lined up on an artificial target from a lucky one. On this build a mounted `.vl2`
  cannot override a model in a core volume like `shapes.vl2`, so the pack is instead extracted as
  **loose files** under `base/` (`shapes/` and `textures/`). The review hook explicitly prefers
  the staged loose resource before preload: the native lookup can otherwise select a volume
  entry ahead of its loose counterpart in a mixed hash collision chain, leaving only some
  replacements active. `run-game` extracts the pack to a launcher-managed cache
  (`~/.local/share/t2launch/review/`), copies each top-level dir into the game's `base/` as real files
  on a review launch, tracks what it added in an ownership sentinel, and removes it on non-review
  launches, so the stock install keeps no copy (models replace for the whole launch, so a review launch
  is for watching demos, not live play). `review.cheat_view` also applies the Linux equivalents of
  hm2's global-beacon visibility, FFI visibility checks, extended range, and 0.9 mesh alpha during
  demo playback, restoring the original instructions when playback ends. No-cloak and player
  IFF indicators with autobeacon disabled, plus global-beacon visibility through a profile
  on/off comparison, have been confirmed in playback. Extended range and its Ctrl+Shift+F6 HUD
  control have also been confirmed by toggling IFF visibility while demo playback was paused.
  The corrected lookup has restored the replacement flag in playback. A full cache audit of
  the supplied pack verified all 15 compatible models loaded loose, with cached CRCs matching
  the pack payloads. The pack's scout-vehicle model is DTS v24; this client supports up to v23,
  so that model is deliberately skipped in favor of stock.
  Replacement-asset launches also apply the supplied hm2 GUI's beacon presentation: its
  happy base/target images, cyan enemy lines, yellow vehicle lines, white friendly lines,
  and one-pixel line width. Its large label offset moves beacon-distance text offscreen.
  These settings are applied before native HUD texture loading, only when both replacement
  HUD images are available, and last for the review asset launch. Marker artwork and thin
  colored lines have been confirmed in playback; runtime diagnostics also verify both loaded
  happy beacon texture handles.
  Review playback automatically logs a model-cache snapshot once, after the first gameplay HUD
  draw, so console typing during playback is unnecessary. Loading-screen swaps do not trigger it.
  It logs each cached DTS resource's logical name and backing
  loose file or volume to the launcher's output and `~/.local/state/t2launch/launch-diagnostics.log`
  (under `$XDG_STATE_HOME` when set). Starting another demo after leaving playback captures another
  snapshot. The optional console command `echo(hook_review_models("flag.dts"));` filters names
  when console input is available.
  This reads the resource cache without loading or replacing models; a cached resource can also
  belong to a menu preview or an earlier scene, so it is not a list of only currently drawn objects.
  Additional `Review model use:` rows link ghost items, players, static shapes, and turrets to
  their actual datablock/resource pointers, distinguishing them from unused cached alternatives.
  Bitmap textures use a separate native loading path; the same loose-file preference covers
  that path while preserving the client's image-format search order. Review asset launches log
  `Review bitmap source:` lookups, deduplicated and capped at 1024 unique sources per process.
  The first gameplay snapshot also logs cached happy-face/beacon/crosshair texture keys and the
  beacon HUD's configured names versus loaded handles. These are source/cache diagnostics,
  not screenshots or verification of GPU pixel contents. `hook_review_textures([key filter])`
  provides the same read-only cache report when console input is available.
- **Demo review — autobeacon** (`review.autobeacon`, on with demo-review reconstruction).
  Reconstructs hm2's assignment of up to 32 recorded beacons to enemy players, selected structures,
  and waypoints. Targets are ranked by horizontal angle every 20 rendered frames and their current
  positions are followed between rankings. Beacon coordinates and types are borrowed only for the
  native HUD draw and restored before it returns. The demo must contain beacon objects; the hook
  logs how many recorded beacons and assigned targets it found. This path has static binary and
  synthetic native tests; beacon assignment and tracking of moving players have been confirmed
  in demo playback.
  **Ctrl+Shift+F10** switches target reassignment on/off during playback. Off shows the
  recording's original beacon placement; ordinary beacons can still be visible. The HUD reports
  whether reassignment is selected for active review playback, rather than merely whether the
  shared dispatcher is installed. Live switching, HUD feedback, and the change between recorded
  and target-assigned beacon placement have been confirmed in playback.
  The same native renderer also supplies weapon-trajectory aim indicators when the recorded
  weapon has a valid projectile aim solution: a line to an aim point marked by a beacon circle.
  This display has been observed in grounded and airborne playback and depends on the mounted
  weapon and pilot state. As in the hm2 reference, borrowed beacons retain their native zero
  velocity; these indicators are not a separate moving-target velocity predictor.
- **Demo review — IFF and no-cloak** (`review.ffi` and `review.no_cloak`, both on with
  demo review). Select these independently to reconstruct a particular combination of effects.
  **Ctrl+Shift+F8** toggles the hm2 IFF/FFI checks; **Ctrl+Shift+F9** toggles the 0.9 mesh-alpha
  override. Independent IFF and no-cloak switching, plus no-cloak HUD feedback, have been confirmed
  in playback.
  Turning either off restores its native instructions. Native IFF can still show
  teammates and other ordinarily visible targets, and replacement assets remain a separate setting.
- **Demo review — range and beacon visibility** (`review.extended_range` and
  `review.global_beacons`, both on with demo review). These can be disabled independently while
  keeping the player IFF and no-cloak reconstruction enabled. During playback,
  **Ctrl+Shift+F6** toggles range and **Ctrl+Shift+F7** toggles global beacons. Together with the
  F8/F9/F10 controls above, status appears on the HUD (`review.shortcuts`, on). All five shortcuts
  use Ctrl+Shift. The shortcuts use playback's global action map, so console typing
  is unnecessary. They bind only vacant keys and remove only their own bindings on playback exit.
  Setup logs report each binding as `bound`, `occupied`, or `failed`; accepted key/console changes
  also log configured/applied state. Loki uses `shift-ctrl f6` through `shift-ctrl f10` as the
  action descriptors for these physical key combinations.
  Space pauses the recording for a comparison from the same viewpoint. If a shortcut is already
  assigned, use the profile checkbox before launching. Console commands are also available:
  `echo(hook_review_range(0));` / `echo(hook_review_range(1));`, or
  `echo(hook_review_global_beacons(0));` / `echo(hook_review_global_beacons(1));`.
  No argument queries the current setting. Output distinguishes the configured value from the
  currently applied state; range output also shows the mission's stock far distance. Console
  changes last for this process and still require review mode plus active demo playback to apply.
  Disable autobeacon when comparing native beacon visibility so targets remain at recorded locations.

  Ordinary review IFF is controlled by `review.ffi` independently of both beacon options. The separate
  `ui.observer_iff` option controls the camera-mode HUD gate; fog and visible-distance options
  affect the world scene and clipping. These use different patch sites from review beacon
  group filtering and the review far-distance loads. A range toggle changes a cutoff, not
  marker color or shape, so targets within the stock range can look identical in both states.
- **FOV range** (`ui.fov_range`, off). `setFov()` clamps the field of view to
  1-179 degrees; with this on it accepts 0-360, as the Windows `l33thax` patch
  allowed.
- **Datablock access on client objects** (`ui.client_datablocks`, off,
  advanced). `getDataBlock()` and `setDataBlock()` refuse client (ghost)
  objects with "can't get/set the datablock of a client object!", and
  `setTargetId()` ignores them; with this on, client scripts can use all three
  on ghosts, as with the Windows `l33thax` patch.
- **Render modifier rules** (`render.datablock_rules` and
  `render.object_rules`, advanced). Each file has its own enable checkbox and
  **Open…** button. The object-rules field starts with the bundled example
  config selected; its sample rules are commented out. Set
  `render.sky_rotation_speed` to control the hook's native sky rotation; the
  default is `0` (disabled), with speeds from `-20` to `20` radians/second.
  Point either rules option
  at a line-based config file to replace object/datablock fields locally. Rule
  lines start with `client`, `server`, or `both`, then `connect` or `frame`,
  followed by `ObjectPattern.FieldPattern = value`. `connect` rules reapply
  when the connection, mission group, or server connection group changes, then
  retry briefly while mission objects arrive;
  `frame` rules reapply every frame. `class:Pattern` selects by Torque class name;
  `*` matches any number of characters and `?` matches one in object/class
  selectors and field names.
  A rule applies its value to every match, so keep wildcard patterns narrow.
  Rules reach every object in the client's object table (ghosts such as `Sky`,
  datablocks, unnamed objects), not just those inside a SimGroup. A write is
  skipped when the field already holds the value, and when it does change the
  hook asks the engine to re-read the object (currently `Sky.materialList`
  reloads the cube faces; new classes are one row in the hook's refresh
  registry), so a rule overrides whatever the server sent.

  Conditional rules test a field of the same object first:
  `client frame class:Sky.materialList = "*lush*" ? materialList = "grid.dml"`.
  The left side is `Object.field <op> value`, joined with `&` for more tests
  (`=` and `!=` glob-match case-insensitively or compare numbers; `<`, `>`,
  `<=`, `>=` compare numbers). After `?` come one or more comma-separated
  `field = value` actions applied to that object when every test passes.
  Blank/comment lines are ignored and every value is passed as a string, so
  vectors such as `20 30` work without quotes. Example files
  with commented syntax documentation are in
  `runtime/render-modifiers.datablocks.example.cfg` and
  `runtime/render-modifiers.objects.example.cfg`.

  The datablock example changes every `Sky` class instance's `materialList` to
  `grid.dml` (Torque resolves it under `textures/`). The minimal `zGridSkyBox.vl2` contains that one DML and
  its six `koko/skies/Grid_*` PNG cube faces—none of the original archive's
  unrelated DMLs. The DML uses the stock `lush/skies/lush_day_emap` environment
  map from `lush.vl2`. The grid volume is installed as `base/zGridSkyBox.vl2`; set
  `render.datablock_rules` to the example config path to use it. The assignment
  runs client-side and changes only the local rendered sky. The example applies
  it on connect and each frame so it can override server updates during mission
  loading.
- **Safe soundpacks** (`security.safe_soundpacks`, on). A chat message carrying
  `~w<file>` makes the client play `<file>` as a sound: `scripts/client.cs`
  hands `<file>` to `alxGetWaveLen` and `alxCreateSource`, which parse it as a
  WAV through the Loki OpenAL loader. A malicious player (relayed by the server)
  or the server itself can point `~w` at a file that exists but is not a WAV — a
  config, a `.vl2`, a shared library — and the loader trusts the bogus
  RIFF/WAVE chunk sizes and crashes the client with a signal (Windows showed an
  unhandled-exception dialog; Linux just exits). The hook overrides both console
  functions so that when the name is a loose file that is not a valid WAV it
  returns the engine's own safe `0` instead of letting the fragile parser see
  it. This covers both the system-message and player-chat `~w` paths. Registered
  sounds, files inside `.vl2` volumes and real `.wav` soundpacks pass through
  unchanged; the guard only ever blocks a file that could not have produced
  audio anyway, so it cannot silence a legitimate soundpack.
  `security.max_soundpack_kbytes` (8192 KiB by default, `0` disables) adds a
  size ceiling: a `~w` file larger than that is refused before it is loaded, so
  a valid but enormous WAV cannot be used to stall the client or exhaust memory
  even though it would pass the game's own `$MaxMessageWavLength` duration cap.
  The ceiling is far above any real soundpack clip.
- **Web links** (`browser.web_links`, on). Loki's `gotoWebPage()` formats
  `$LOKI_BROWSER` with the URL and runs it with `system()`, or searches for
  netscape and mozilla. Unless `LOKI_BROWSER` is already set, the hook sets it
  to a marker that its `system()` turns into `xdg-open <url>`: one argument,
  no shell, only `http`, `https`, and `ftp` URLs without quotes, spaces, or
  backslashes, and without the game's `LD_*` loader settings.
- **Packet rate and size** (`net.packet_limits`, on). The client clamps
  `$pref::Net::PacketRateToClient` to 32 and `$pref::Net::PacketSize` to 450
  at three sites (`0x081F8EAE`, `0x081FB382`, `0x081FB683` and the size
  checks after them) before asking the server for that rate. The hook raises
  the limits to 64 and 1000, widens the Network options sliders to match, and
  adds a "TribesNext QoL" preset (64/32/1000). A connection takes the larger
  update delay and the smaller packet size of the two sides' requests
  (`0x081F96A4`), so a stock server keeps sending at its own 32/450; QoL
  servers accept the higher request.
- **Frame rate limit** (`video.fps_limit`, 0 = off). After each
  `SDL_GL_SwapBuffers` the hook sleeps to an absolute `CLOCK_MONOTONIC`
  deadline; a frame that runs more than one period late restarts the
  schedule rather than rushing to catch up.
- **Resizable game window** (`video.resizable`, on). Drag the edges in
  windowed mode. The game updates its viewport after the resize settles,
  with a `640 × 480` minimum to keep the fixed-size menus usable.
- **Custom resolution in Video options** (`video.custom_resolution`, on).
  In the game's **Settings → Video**, clear **Full Screen**, choose
  **Custom** in **Resolution**, enter **Width** and **Height** in pixels,
  then **Apply Changes**. The dimensions are independent, so no fixed
  aspect ratio is imposed. Values below the floor snap to it; fullscreen
  continues to use the display's supported modes. Both toggles are under
  **Hook options → Graphics → Video**, for client profiles only.
- **Borderless window** (`video.borderless`, off). Windowed
  `SDL_SetVideoMode` calls get `SDL_NOFRAME`, and `SDL_VIDEO_CENTERED=1`
  places the window. Choose the desktop resolution for borderless fullscreen.
- **VSync** (`video.vsync`, on). The Linux client never probes for a
  swap-control extension, so `$SwapIntervalSupported` stays unset, the Video
  options checkbox is disabled, and `setVerticalSync()` does nothing. The hook
  sets `$SwapIntervalSupported`, replaces `setVerticalSync()` with one that
  calls `glXSwapIntervalEXT` (or the MESA or SGI variant), applies
  `$pref::Video::disableVerticalSync` at startup, and reapplies the setting
  after a video mode change.
- **Gamma** (`video.gamma`, on). The Video options gamma slider (0 to 1)
  reaches `SDL_SetGamma` as gamma 0.48 to 1.48, which sets X11 gamma ramps;
  XWayland and most compositors ignore them. The hook records the value and,
  before each swap, copies the back buffer into a texture and draws it back
  through a GLSL shader computing `pow(colour, 1/gamma)`, saving and
  restoring the GL state around the pass. Neutral is near the middle of the
  slider.
- **Fullscreen below native resolution** (`video.render_scale`, off; `fit` or
  `stretch`). On Wayland the game's fullscreen (its bundled SDL 1.2.11) can't
  switch the physical monitor's mode, and below the native resolution it can
  land unscaled in a corner.
  With this option, when the game asks for such a fullscreen (alt+enter), the
  hook opens it at the monitor's native size (which fills the panel) and binds
  its own framebuffer in place of the window's, at the game's resolution — the
  game never uses framebuffer objects, so it draws there unchanged and keeps
  its own resolution and large HUD. Before each swap the frame is scaled into
  the window, keeping the aspect ratio with black bars (`fit`) or filling it
  (`stretch`). The hook also points the game's `glDrawBuffer`/`glReadBuffer`
  at that framebuffer and maps absolute mouse positions in `SDL_PollEvent`
  events back to the game's resolution (relative motion, which steers, is
  untouched). Windowed mode is unchanged, so alt+enter toggles between a
  normal window and a filled fullscreen. While it is on, `run-game` skips
  `window_resize.sh`. Whatever the fullscreen path, the hook remembers the
  window's position when you leave windowed mode and puts it back on return
  (SDL 1.2 would otherwise let the window manager place it, possibly on
  another monitor).
- **Sharpening** (`video.sharpen`, 0 = off, up to 1). AMD-style
  contrast-adaptive sharpening added to the gamma shader pass; useful with a
  scaled fullscreen. With `video.upscaler` set to `fsr` it sets the strength of
  FSR's RCAS pass instead.
- **ReShade effects** (`video.reshade`, off; `video.reshade_preset`,
  `video.reshade_shaders`). Runs real ReShade `.fx` shaders and `.ini` presets on
  the finished frame. ReShade itself is a Windows DLL and cannot be loaded into
  this native OpenGL client, so the hook carries its own runtime: ReShade's open
  source FX compiler (`third_party/reshadefx`, v6.8.0) builds into `t2_fx.so`,
  which translates each effect to GLSL, and the hook draws the technique chain
  through ping-pong buffers (multi-pass effects, render targets, mipmaps,
  blending, image textures such as LUTs, and the usual built-in uniforms:
  `frametime`, `framecount`, `timer`, `pingpong`, `random`, `date`). Point
  `video.reshade_shaders` at a folder laid out like the reshade-shaders
  repository (`Shaders/`, `Textures/`; default
  `~/.local/share/t2launch/reshade`) that includes `ReShade.fxh`, and
  `video.reshade_preset` at a preset (a path, or a file name inside `Presets/`).
  Presets use ReShade's format (`Techniques`, `TechniqueSorting`,
  `PreprocessorDefinitions`, and one `[effect.fx]` section of uniform values);
  editing the preset file reloads it in the running game. Not supported: Windows
  `.addon` DLLs and compute shaders. Depth-buffer effects
  (DoF, fog, SSAO) get the scene's depth: the hook copies it just before the
  game clears the depth buffer for the HUD, flips it to ReShade's top-row-first
  convention (also with `video.msaa` and `video.render_scale`), and defines
  `RESHADE_DEPTH_INPUT_IS_REVERSED=0` and a `RESHADE_DEPTH_LINEARIZATION_FAR_PLANE`
  of far/near taken from the game's own frustum (500/0.1 on most maps);
  override either in the preset's `PreprocessorDefinitions`. In the game,
  Scroll Lock turns the effects on and off, Ctrl+Scroll Lock loads the next
  preset in `Presets/` and Shift+Scroll Lock the previous one (the launcher
  lists the presets in a drop-down). Ctrl+Home opens an in-game ReShade panel
  built from the game's own dialog controls (the hook evaluates it at runtime;
  no game files change): effects on/off, a preset list, an effect list, and
  sliders and check boxes for every uniform of the selected effect (8 per page,
  vectors as one slider per component, ranges from `ui_min`/`ui_max`). Changes
  apply immediately; SAVE writes them back to the preset file. `runtime/fetch-reshade-shaders [slim|legacy]`
  downloads the crosire/reshade-shaders collection into the default folder when
  you run it. Needs `g++` with
  32-bit support at build time (`runtime/build` prints a note when it is
  missing). Shaders are not bundled.
- **Sky views and the Matrix map** (`sky.layout`, `sky.full_box`; `scripts/Matrix`). The hook renders into the
  Sky's six face textures, so any face can host "views" (rectangles with a source, opacity and blend mode) while the
  engine keeps drawing the sky itself: fog, camera and depth stay right, and a face with no view shows its original
  graphics. Views are added at runtime with `t2launch_skyViewAdd(face, spec, ...)` and saved as layouts; sources so
  far are built-in GPU animations (`builtin:plasma|stars|aurora|gradient|solid|calibrate`) and ffmpeg media:
  `video:<file/URL>`, `image:<file>` and `video360:<file/URL>` (face `all`, with audio). `sky.full_box` (or
  `t2launch_skyFullBox(1)`) draws the lower half of the sky walls the engine normally clips, for maps without
  terrain. `scripts/Matrix` is such a map (`zMatrix.vl2`, Deathmatch, no `TerrainBlock`); its README lists the
  commands, the face geometry and the install steps. Ctrl+End opens an in-game panel to add, move, fade and remove views and
  to save or load layouts. `terminal[:profile]` shows an interactive shell (Ctrl+PageUp types into it) and `console` shows the game console live.
- **Anti-aliasing** (`video.msaa`, 0/2/4/8). The game draws into a
  multisampled framebuffer that is resolved each frame (window-system MSAA
  would break the copy-based gamma pass and the game's `glReadPixels`
  screenshots, which read a resolved copy instead).
- **Render resolution** (`video.render_resolution`, 100; 50/67/75/125/150/200).
  The game draws into the hook's framebuffer at this percentage of its own
  resolution, without ReShade. The game keeps its own coordinates: the hook
  scales `glViewport`, `glScissor`, `glLineWidth` and `glPointSize`, answers
  viewport and scissor queries in the game's pixels, and serves
  `glReadPixels`/`glCopyTex(Sub)Image2D` from a copy at the game's size, so
  the HUD layout, mouse and screenshots are unchanged. Above 100 is
  supersampling: at swap a tent-filtered downsample smooths every edge,
  including alpha-tested trees, fences and grates that MSAA misses (200 costs
  about 4x the GPU time; it combines with `video.msaa`). Below 100 the frame
  is drawn smaller and upscaled with `video.upscaler`. ReShade effects run at
  the internal resolution, before the scale, so their depth buffer matches.
- **Upscaler** (`video.upscaler`, bilinear; `fsr`). How a frame smaller than
  its place on screen is scaled up, from `video.render_scale` or a render
  resolution below 100. `fsr` is AMD FidelityFX Super Resolution 1 ported to
  GLSL in the hook: the edge-adaptive EASU upscale, then RCAS sharpening
  (with the gamma pass) into the window. `video.sharpen` sets the RCAS
  strength (0 keeps AMD's default of 0.2 stops; 1 is the strongest), in place
  of the plain contrast-adaptive sharpening.
- **Full-resolution HUD** (`video.hud_full_res`, on). With either kind of
  upscaling, only the 3D scene is scaled. The game clears the depth buffer
  once right after its scene (the same point ReShade's depth is taken), so at
  that clear the hook scales the scene (ReShade, then bilinear or FSR's EASU
  and RCAS) into a second framebuffer at the screen size and moves the game's
  drawing there, with its coordinates scaled to match: the HUD, chat and
  crosshair are drawn at full resolution and are not sharpened twice. Frames
  with no 3D scene (menus, loading screens) are drawn at full resolution from
  the start. ReShade effects then apply to the scene only.
- **Live render settings** (console). `t2launch_renderResolution(150)`,
  `t2launch_upscaler("fsr")`, `t2launch_hudFullRes(0)`, `t2launch_sharpen(0.5)`
  and `t2launch_msaa(4)` change those options for the rest of the session; the
  render target is rebuilt before the next frame, so you can compare without
  restarting. With no argument each returns the current value, and
  `t2launch_renderStatus()` reports what is drawing (game size, drawn size,
  scaler, HUD, MSAA). The launcher's Video options stay the saved defaults. The
  fullscreen size (`video.render_scale`) is decided when the mode is set, so it
  is not among them.
- **Anisotropic filtering** (`video.anisotropy`, off/2/4/8/16). Whenever the
  game sets a mipmapped min filter, the hook also sets
  `GL_TEXTURE_MAX_ANISOTROPY_EXT`, capped to the driver's maximum (logged at
  the first texture). Non-mipmapped GUI textures stay at 1x.
- **Mipmaps** (`video.mipmaps`, stock/quality). quality turns bilinear
  (`GL_LINEAR_MIPMAP_NEAREST`) into trilinear, and replaces the engine's
  box-filtered mip uploads with levels rebuilt from the base image in linear
  light with an alpha-weighted 1-3-3-1 filter. Textures with mostly on/off
  alpha (trees, grates) keep the base level's alpha-test coverage at every
  level, so they do not thin out at distance.
- **HD texture packs** (`texture.pack_dir`; `texture.dump`, `texture.dump_dir`).
  Each base level the game uploads is hashed (64-bit FNV-1a over its size,
  format and tight pixel rows). If the pack folder holds `<hash>.png` (or
  `.tga`/`.jpg`), that image is uploaded instead with a full rebuilt mip chain,
  and the game's own mip levels and sub-image updates for it are dropped. It
  must keep the original's aspect ratio and be at least as large. With
  `texture.dump` on, every distinct base level is written as `<hash>.png` to
  the dump folder (default `texture-dump` in the game folder): upscale those
  and put them in a pack folder. Uniform textures are never dumped or replaced.
  `./texture_pack.py build texture-dump hd-pack --scale 4` does the upscale
  (alpha-aware Lanczos, or any external tool via `--upscaler 'cmd {input}
  {output}'`, such as an ESRGAN build), keeps files you have already edited,
  and `./texture_pack.py check texture-dump hd-pack` flags wrong names, sizes
  and aspect ratios.
- **MangoHud overlay** (`video.mangohud`, off). `run-game` preloads the
  32-bit `libMangoHud_shim.so` (`lib32-mangohud` on Arch) with `MANGOHUD=1`;
  its overlay draws at the real swap, after the hook's post pass.
- **Hide `EXT_compiled_vertex_array`** (`video.disable_locked_arrays`, off).
  Some drivers (AMD's rewritten Windows OpenGL driver, per TribesNext forum
  thread 4362) tear and flicker after the game first calls `glLockArraysEXT`,
  and `$pref::OpenGL::disableEXTCompiledVertexArray` does not cover every
  use. The game resolves GL through `SDL_GL_GetProcAddress`; with this option
  the hook hands it a `glGetString` whose extension list omits the extension
  and no `glLockArraysEXT`, so the console lists it under "Disabled
  Extensions". Mesa's radeonsi is not known to be affected, so it is off by
  default.
- **Gamescope** (`video.gamescope`, off). `run-game` starts the game inside
  gamescope with the chosen game and output sizes, scaler, filter (`fsr`,
  `nis`, ...), fullscreen, and relative mouse mode. gamescope itself runs
  without the game's `LD_*` settings, and `window_resize.sh` is skipped.
  Rendering the game below the output size and upscaling it is the Linux
  stand-in for the update's UI scaling (a larger HUD on a high-DPI screen).
  When no gamescope render size is set, `run-game` reads the game's own
  `$pref::Video::resolution` and renders at that; either way it writes that
  resolution and `$pref::Video::fullScreen = 1` back to `ClientPrefs.cs` (user
  state the game rewrites anyway) so the game boots fullscreen at exactly the
  gamescope size and gamescope upscales it to fill the monitor — no in-game
  resolution picking and no centered-with-bars. gamescope is always
  fullscreen, so it is not a windowed/fullscreen toggle. On Wayland the game's
  own fullscreen (through its bundled SDL 1.2.11, not the system's
  sdl12-compat) can't switch the physical monitor's mode, and below the native
  resolution it was seen landing unscaled in a corner; `video.render_scale`
  fills it while keeping alt+enter between a window and fullscreen.
- **Missing map files** (`net.depot_downloads`, off). When a server's map
  uses an interior, shape, or terrain the client lacks, the game disconnects
  with "Unable to load interior: X", "Unable to load shape: X", or "You are
  missing a file needed to play this mission: X". With this option the hook
  wraps the stock `onConnectionToServerLost` in a package: `depot.py` looks
  the file up in the TribesNext depot index
  (`https://www.tribesnext.com/files/depot.txt`, cached for a day), downloads
  it from `depot.tribes2.net`, checks its size and MD5, and saves it under
  `~/.loki/tribes2/base/interiors`, `shapes`, or `terrains` with the name the
  game asked for. The game then rescans with `setModPaths(getModPaths())`
  and rejoins, once per missing file and up to 32 files per server. A server
  that answers the rejoin with "Server is cycling missions" (a map change,
  or an empty server reloading its map) is retried every 5 seconds for a
  minute. Unknown files, failed downloads, and a file that is still missing
  after its download keep the stock DISCONNECTED box. Missing textures don't
  stop a map loading, so they aren't fetched.
- **Native TribesNext authentication** (`net.native_auth`, off). QoL servers
  can authenticate accounts in the connection handshake, and those with
  `$Host::RequireAuth` reject clients that don't. Once the TribesNext account
  is unlocked, the hook retargets the two `writeFlag` calls that send the WON
  certificate flag (`0x08236844` in the challenge request, `0x08237556` in
  the connect request) and replaces the inline flag read in the challenge
  response (`0x082376E2`). The challenge request then carries the QoL
  client's native flag: `0x54`, an 8-byte nonce, the server's IPv4 address,
  and the account blob (name, GUID, the key's exponent and modulus as bytes,
  and the 512-byte certificate signature). A QoL server answers with a
  challenge encrypted to the account key; the hook decrypts it with
  `rsa_helper`, finds the nonce, and sends 40 bytes of it back in the connect
  request. QoL servers read all of this at protocol 51 as well, and their
  protocol-52 game data would not parse in this client, so it keeps
  announcing 51. A stock server ignores the extra bits; one logged in to WON
  accepts the connection without checking a WON certificate. This is distinct
  from the script-level T2CSRI exchange used by a T2Launch dedicated server
  (`server.tribesnext_auth`); leave `net.native_auth` off when connecting to
  that server.
- **Discord presence** (`discord.presence`, off). Shows the menus, or the
  map, game type, server and player count while you're in a game, in the
  Discord desktop client on the same machine. The stock client keeps what the
  server told it on joining in `$clServerName`, `$clMissionName` and
  `$clMissionType`; every 5 seconds the hook asks a runtime
  `t2launch_presence()` for the state and writes each change as a line to
  `discord_presence.py`, which it starts beside the game. The helper sends it
  over Discord's IPC socket (`$XDG_RUNTIME_DIR/discord-ipc-N`, including the
  Flatpak, Snap and Vesktop locations), connects whenever Discord is running,
  and exits when the game does. The default `discord.app_id` matches the
  TribesNEXT QoL patch; the advanced setting can override it. The application
  art asset should be named `tribes2`.

### Server gametypes (Tron, falling blocks, Snake, Pong, Breakout, Invaders, Galaga, Galaga with real models, Pac-Man, Frogger, Matrix Girders)

The dedicated server can run extra rulesets that stock clients play without downloading anything. They are
TorqueScript files in `scripts/Gametypes/` that the hook evaluates in memory at startup; list them (comma
separated) in the `server.gametype_script` option, with `Retro.cs` first (the shared input helper the games need). Each one switches itself on only while its own mission is
running, so ordinary maps are untouched. The missions are in `scripts/Matrix/zMatrix.vl2` (copy it into the
server's `base/`; the Matrix pack README describes it).

| Mission | Script | What it is |
|---|---|---|
| `MatrixTron` | `Tron.cs` | Light cycles on an upright wall; the last rider alive wins |
| `MatrixBlocks` | `Blocks.cs` | Guideline falling blocks. Two players play a versus match side by side in one view: the same pieces, garbage to the opponent, a top-out loses the round, first to 3. More players get solo boards. Blocks are still force fields, as 3D cubes or flat tiles (the beacon key, stock B, switches your board; `$Tet::Style` sets the default). The view is a rail the mouse cannot turn (see below) |
| `MatrixSnake` | `Snake.cs` | Classic snake, one board per player |
| `MatrixBreakout` | `Breakout.cs` | Arcade Breakout, one board per player: coloured rows scoring 1/3/5/7, three lives, speed-ups, paddle halves at the ceiling |
| `MatrixInvaders` | `Invaders.cs` | Space Invaders, one board per player: a marching formation that speeds up, bombs, four erodible shields, a mystery ship, three lives |
| `MatrixPong` | `Pong.cs` | Pong with big seven-segment scores; one player plays the CPU, two play each other, first to 11 |
| `MatrixGalaga` | `Galaga.cs` | Galaga, one board per player: enemies swoop in and form up, then dive and shoot; a boss takes two butterflies along; every fourth stage is a challenging stage with a perfect bonus. No tractor beam or dual fighter |
| `MatrixGalagaReal` | `GalagaReal.cs` | The same Galaga with game models: Bioderm players as the aliens (heavy bosses, medium butterflies, light bees), a Shrike as your ship, grenade and mortar-ammo items as shots and bombs, on a pale backdrop. Every moving thing is a stock player, vehicle or item (a script that adds shape datablocks must call `retroRefreshCrc()`, see Retro.cs, or the server's CRC challenge drops the client) |
| `MatrixPacman` | `Pacman.cs` | Pac-Man, one maze per player (two at most): 19 x 21 maze of force-field walls, dots and corner pellets, four ghosts with the classic chase / scatter targets, blue ghosts worth 200 to 1600, a side tunnel. Forward / back / strafe steer. No fruit |
| `MatrixFrogger` | `Frogger.cs` | Frogger, one board per player: five lanes of traffic, a median, five lanes of logs and turtles that carry you, five bays at the top. A key press is one hop. Faster each round; no snakes, crocodiles or diving turtles |
| `MatrixGirders` | `Girders.cs` | Matrix Girders, a barrel-and-ladder climbing game built from game models: cargo-container girders, pole ladders, a heavy Bioderm brute firing round, burning barrels from a mortar, a small human climber and a captive at the top, against a pale backdrop so the dark models show. Barrels that reach the drum at the bottom light it and let out blue fireballs that roam the girders and ladders. A shock lance hangs over two girders: jump up to take it and for nine seconds it smashes what is in front of you (no jumping or climbing meanwhile). Three stages in turn, faster each time round: the plain girders, broken girders with gaps to jump, and girders whose orange-faced sections crumble under you. Jump a barrel or fireball for 100, reach the captive for 1000 plus a shrinking bonus; three lives; a top-10 table is saved in the server's `prefs/girdersHighScores.cs`. The first two players race on side-by-side boards in one view (same stage, same barrels, first to the top takes the round, first to 3 rounds the match); more players get solo boards (four in all), and later arrivals watch until a board is free. The first stage's scenery is shapes in the mission file; later stages are built the same way at run time, a stage height above (a script that adds shape datablocks must call `retroRefreshCrc()`, see Retro.cs, or the server's CRC challenge drops the client). Rail view |

They are ordinary deathmatch missions, so the stock time limit still cycles the server to the next map when it runs out. Host them from a game folder that has no add-on packs players may lack (the profile option *Game folder for this profile*): a server sends every datablock its packs' scripts define to each joining player, whatever the map, so a pack such as the Discord Map Pack in the server's `base/` turns away players without it. They all use the same controls: forward, back and strafe are the d-pad, and no client changes are needed. A seated player is a stock Player whose armor (`Retro.cs`, loaded before the games in `server.gametype_script`) is patched to creep at 0.6 m/s with its pitch locked; it is hidden and stands on an invisible floor in front of its board. The server reads the keys from that tiny velocity and resets it every tick, so the view moves by centimetres at most (a camera cannot do this: the client moves it at its own 40 m/s, which the server cannot change). Fire, jump and jet reach the games as trigger presses and releases. Spectators keep the stock free-fly camera. The engine clamps camera pitch to about 80 degrees, so
every board stands upright and is seen side-on. The engine also has no view-only camera, so touching the mouse
turns the view briefly until the server turns it back; keep the mouse still while playing.

`MatrixBlocks` and `MatrixGirders` use the rail view from Matrix Side Scroll instead (`retroAttachRail` in `Retro.cs`): the client looks
through a second hidden Player that takes no moves, while the seated player, parked out of sight, takes the keys and
the mouse, so the view never moves. On a dedicated server with the current hook the keys are read straight from the
stock Move (`player.t2launch_getArcadePad()`: strafe and forward axes, then the six trigger flags); without it they are
read from the seated player's velocity as in the other games.

**Matrix Side Scroll.** A stock-client platformer with the connected Player on a
2D lane, breakable bricks, reward blocks, and a separate side-view camera. See
the [Side Scroll host and controls guide](scripts/Matrix/SIDESCROLL.md).

## Development

### Repository layout

```
t2launch/
├── runtime/
│   ├── run-game               # Launch script
│   ├── build                  # Compile hook/helpers with the host 32-bit toolchain
│   ├── common.sh              # Shared shell helpers
│   ├── tribes2.cfg            # Per-game config
│   ├── window_resize.sh       # Follow game mode and selected display
│   └── compat-libs/           # Loki-era compatibility libraries
├── games/tribes2/             # Built t2_hook.so, rsa_helper, t2_realign.so
├── t2_hook.c                  # LD_PRELOAD hook and runtime game patches
├── t2_realign.c               # LD_AUDIT stack-realignment, Loki volume fix, OpenAL redirect
├── t2_openal.c                # Loki OpenAL interface on OpenAL Soft (audio.backend=openal)
├── rsa_helper.c               # GMP-backed RSA helper
├── wonemu.py                  # WON directory/auth/DBProxy/IRC/master emulator
├── woncrypto.py               # WON wire-format crypto
├── community_store.py         # SQLite community store
├── tribesnext.py              # TribesNext certificate/challenge/account helpers
├── depot.py                   # TribesNext depot download for missing map files
├── discord_presence.py        # Discord rich presence over the local IPC socket
├── t2options.py               # Profile option declarations
├── t2launch_app.py            # Desktop launcher
├── install.sh                 # Launcher installer and dependency check
└── tests/
```

Run the tests with `python3 -m unittest discover -s tests -v`.

For the hook options and review regressions alone:

```bash
python3 -m unittest tests.test_options tests.test_game_binaries -v
```

`NativeReviewTests` builds and runs the review-patch, memPatch, autobeacon,
model/texture diagnostic, HUD-presentation, shortcut-parser, and native resource-lookup
C fixtures with the host's 32-bit toolchain.
The first four use synthetic objects and mappings and need no installed game. The parser and
resource-lookup fixtures require only the installed Loki client; the latter reproduces mixed
volume/loose collision precedence using the client's actual lookup/registration code. Byte-anchor
checks require both client and dedicated binaries. Native cases skip with a reason when Linux,
GCC's i386 development libraries/runtime, or the parser's client fixture are unavailable.
Fixture builds use temporary directories; processes run with launcher/loader environment overrides
removed and child core dumps disabled. No game is launched and no playback input or screenshots are needed.

Adding a profile option means one `Option(...)` entry in `t2options.py`, plus a
row in the hook's `hook_options[]` table when the hook applies it;
`tests/test_options.py` checks the two lists agree. New emulator backends are
added as new kinds in `BACKEND_KINDS` in `wonemu.py`, mirrored in
`t2options.py`.

### Debugging

Check that the hook loaded:

```bash
./runtime/run-game tribes2 ~/t2-linux -nologin 2>&1 | grep Registered
```

From the game console, `echo(hook_sha1("abc"));` should print
`a9993e364706816aba3e25717850c26c9cd0d89d`.

To see game console output in the terminal, add to `base/autoexec.cs`:

```cs
$Con::logBufferEnabled = false;
$pref::NoClearConsole = true;
$winConsoleEnabled = true;
enablewinconsole(true);
```

### Hook console commands

Unless noted otherwise, global commands in this table require `hook.console_commands`.
Arguments are shown after the command name.

| Command | Arguments | Description | Availability |
|---------|-----------|-------------|--------------|
| `memPatch` | `<hex-address> <hex-patch> [sha256:<64-hex>]` | Legacy-compatible memory patch command; writes only in `enabled` mode with a matching running-executable checksum. | Always registered; behavior set by `hook.mem_patch` |
| `hook_test` | — | Returns `ok_from_c`. | Global |
| `hook_option` | `<key>` | Returns the effective hook option value (config, environment override, or default). | Global |
| `dumpConsoleConstructor` | `[file]` | Lists every console function the engine registers through a `ConsoleConstructor` (IFC22's command of the same name): node address, `Class::function`, callback kind (`sc`/`ic`/`fc`/`vc`/`bc`) and address, min/max arguments, usage. Each line goes to the game log and to `console-constructors-<client\|dedicated>.txt` in `$T2LAUNCH_TRACE_DIR` (default `~/.local/state/t2launch/diagnostics`), or to `file`; the command returns the entry count and path. The list head is `0x084921F4` in the client and `0x08487434` in the dedicated server (Windows `0x9E8734`), found at the top of `ConsoleConstructor::setup()` (`0x080E6F20` / `0x080E5E10`). The client has 272 such entries; commands registered directly with `Con::addCommand` are not in this list. | Global (client and dedicated) |
| `hook_hud_demo_heading` | — | Returns the controlled object's heading in degrees, or an empty string when unavailable. | Client; registered independently of `hook.console_commands` |
| `hook_hud_demo_compass_markers` | `<north-id> <east-id> <south-id> <west-id> <strip-id>` | Supplies the bitmap control IDs used by the native horizon compass renderer. | Client; registered independently of `hook.console_commands` |
| `hook_review_range` | `[enabled]` (`0` or `1`) | Query or set extended review range; reports configured/applied state and stock/review far distances. | Client |
| `hook_review_global_beacons` | `[enabled]` (`0` or `1`) | Query or set review beacon visibility; reports configured/applied state. | Client |
| `hook_review_ffi` | `[enabled]` (`0` or `1`) | Query or set review IFF/FFI reconstruction; reports configured/applied state. | Client |
| `hook_review_no_cloak` | `[enabled]` (`0` or `1`) | Query or set the review no-cloak alpha override; reports configured/applied state. | Client |
| `hook_review_autobeacon` | `[enabled]` (`0` or `1`) | Query or set review target reassignment; reports whether it is active during demo playback. | Client |
| `hook_review_models` | `[filename-filter]` | Log cached DTS resources and backing loose files/volumes; does not load or replace models. | Client |
| `hook_review_textures` | `[key-filter]` | Log texture-cache entries and beacon HUD handles; no filter lists all keys. | Client |
| `hook_sha1` | `<string>` | Return the SHA-1 digest as 40 hexadecimal characters. | Global |
| `hook_rsa_mod_exp` | `<base-hex> <exponent-hex> <modulus-hex>` | Return the RSA modular exponentiation result in hexadecimal. | Global; needs the bundled RSA helper |
| `hook_rand64` | — | Return a random, unpadded 64-bit hexadecimal value. | Global |
| `hook_profile_browser_wake` | — | Log once that the runtime Community Browser hooks are active. | Global |
| `hook_tn_unlock` | `<username> <password>` | Unlock the installed TribesNext account key in memory; does not log the password. | Global |
| `hook_tn_certificate_length` | — | Return the unlocked account certificate length. | Global |
| `hook_tn_certificate_chunk` | `<offset>` | Return a safe chunk of the unlocked account certificate. | Global |
| `hook_tn_decrypt` | `<hex>` | Decrypt a server challenge using the unlocked account key. | Global |
| `hook_tn_clear` | — | Clear unlocked account material from memory. | Global |
| `hook_tn_trace` | `<stage> [safe-state ...]` | Emit a diagnostic for a recognized TribesNext authentication stage. | Global |
| `hook_tn_join_trace` | `<address> <ready>` | Log the selected server address and whether the account key is ready. | Global |
| `hook_tn_ip_trace` | `<ip> <hex>` | Log the parsed challenge IPv4 address and its encoded form. | Global |
| `hook_tn_ipv4_hex` | `<dotted-ipv4>` | Encode an IPv4 address in T2CSRI challenge order. | Global |
| `hook_tn_hex_ipv4` | `<hex>` | Decode an eight-digit T2CSRI IPv4 suffix to dotted form. | Global |
| `hook_tn_verify_cert` | `<certificate>` | Return `1` if the TribesNext root key signed the certificate, otherwise `0`. | Global |
| `hook_depot_fetch` | `<file>` | Start fetching a missing map asset from the TribesNext depot; returns `1` when started, otherwise `0`. | Client; `net.depot_downloads` enabled |
| `hook_depot_status` | — | Return `running`, `ok <path>`, or `error <reason>` for the active depot download. | Client; `net.depot_downloads` enabled |
| `setVerticalSync` | `<bool>` | Set GLX vertical sync; returns `1` on success or `0` when unsupported. | Client; `video.vsync` enabled |
| `shazbot_command_label` | `<id> <pressed>` | Record one weapon/pack command label (`pressed` is `0` or `1`). | Client; command-label capture enabled and active |
| `shazbot_test_weapon_slot` | `<slot-id>` | Label and issue a scripted weapon-slot command (`0`–`5`). | Client; auto weapon-slot test and command-label capture enabled |
| `shazbot_demo_record_start` | — | Start command-label capture for a demo recording. | Client; command-label capture enabled |
| `shazbot_demo_record_stop` | — | Stop command-label capture for a demo recording. | Client; command-label capture enabled |
| `shazbot_command_capture_start` | — | Start direct command-label capture. | Client; command-label capture enabled |
| `shazbot_command_capture_stop` | — | Stop direct command-label capture. | Client; command-label capture enabled |
| `shazbot_hud_weapon_clear` | — | Clear the HUD-mirrored weapon inventory. | Client; Shazbot telemetry enabled |
| `shazbot_hud_weapon_item` | `<hud-slot> <name> <add-item>` | Update one HUD-mirrored weapon item (`add-item` is `0` or `1`). | Client; Shazbot telemetry enabled |
| `shazbot_hud_weapon_active` | `<name>` | Set the active weapon in the HUD-mirrored inventory. | Client; Shazbot telemetry enabled |

`HudBarBaseCtrl.getValue()` is a control method, not a global command; it is
registered when `ui.hud_get_value` is enabled. `setVerticalSync` is also
registered before the `hook.console_commands` gate.

`hook.mem_patch` defaults to `warn`: every call is refused, and legacy
two-argument calls print the running executable's SHA-256 in a copyable
`sha256:<hex>` form. `off` silently ignores calls. `enabled` permits writes
only when the third argument matches that executable hash; it refuses legacy
calls without a checksum. The digest is platform-specific and does not
translate Windows addresses to Linux addresses—scripts still need addresses
for the host executable they target.

### Binary addresses (Tribes 2 Linux #25034)

The client (`tribes2.dynamic`) and the dedicated server (`tribes2d.dynamic`)
are separate builds of the same engine code at different addresses. The hook
picks its address set from the executable's name and byte-checks every site
before patching. Both columns, verified against each binary:

| Function | Client | Server | Convention |
|----------|--------|--------|------------|
| `Con::addMethodS` | `0x080E85C0` | `0x080E74B0` | `__cdecl` |
| `Con::addMethodV` | `0x080E8618` | `0x080E7508` | `__cdecl` |
| `Con::addMethodI` | `0x080E8670` | `0x080E7560` | `__cdecl` |
| `Con::addMethodB` | `0x080E8720` | `0x080E7610` | `__cdecl` |
| `Con::evaluate` | `0x080E88F4` | `0x080E77E4` | `__cdecl` |
| `Con::execute` | `0x080E7560` | `0x080E6450` | `__cdecl` |
| `Con::getReturnBuffer` | `0x080F1C9C` | `0x080F0B8C` | `__cdecl` |
| Console global ptr | `0x08493DEC` | `0x0848902C` | — |
| `Sim::postEvent` | `0x080FE264` | `0x080FD154` | `__cdecl` |
| `WONGetAuthInfo` | `0x0834E804` | `0x083434A4` | console callback |
| AuthInfo parser | `0x08348FCC` | `0x0833DC6C` | `__cdecl` |
| `Auth2Certificate::UnpackData` | `0x083615A4` | `0x08355504` | `__thiscall` |

Further patch sites, by target (a dash means the site exists only there):

| What | Client | Server |
|------|--------|--------|
| `Platform::getRealMilliseconds` | `0x081CFA44` | `0x081CD014` |
| WON bootstrap strings | `0x084846B1` | `0x08479751` |
| WON verifier slot | `0x0849A860` | `0x0848F520` |
| Packet rate/size clamps | `0x081F8EAE`, `0x081FB382`, `0x081FB683` | `0x081EDB4E`, `0x081F0022`, `0x081F0323` |
| Challenge reply "server has a certificate" flag | — | `0x0822B604` |
| LAN-only check for servers without a certificate | — | `0x0822BC85` |

The server has no `SDL_GL_SwapBuffers`. `Platform::process` (`0x081CF400`)
ends each main-loop pass with `usleep(1000)`, so the hook interposes `usleep`
and does its main-thread work there.

### AuthInfo (`WONGetAuthInfo`)

The game's "Failed to get account information" check reads `WONGetAuthInfo()`.
The client builds that text from the current Auth2 certificate (global
`0x086C0434`). It ignores the identity data (type 0) and decodes the first
community-data entry (Auth2 data type 1: `u32 communityId, u16 len, blob`),
whose blob is little-endian:

```
u8 tribeCount (<= 10; the client does not check)
  per tribe: u32 id, u16+tag (<= 15), u8 appendTag, u16+name (<= 63), u32 rank,
             u16+title (<= 40) only when rank > 9
u16+warrior name (<= 31)
```

If a length is over its limit, or the entry is missing, `WONGetAuthInfo()`
returns `""`. `woncrypto.t2_auth_info_blob()` builds this blob, and
`Emulator.auth_info_tribes()` fills it at login from TribesNext or the local
community store. The value stays set across game-server disconnects, so the
game's own `checkNamesAndAliases()` runs unmodified.

### Auth protocol notes

The auth listener serves a key block signed with a per-install emulator root
key, which the client verifies against an in-memory replacement for its
embedded WON verifier. The default `compat` key profile uses a compact
safe-prime group to avoid a legacy-client overflow in its 2048-bit ElGamal
output. Message 3 is decoded through the ElGamal wrapper and Blowfish
login-data transform; a valid account completes the encrypted message-4/5
challenge and receives a signed Auth1/Auth2 certificate reply with an encrypted
session-key confirmation. The reply carries the account's registered name, not
the client's uppercased login name. An unknown account gets message 6 with
`WS_AuthServ_UserNotFound` (-1506) and a wrong password
`WS_AuthServ_BadPassword` (-1507), which the stock script shows as "check your
login name and password"; a malformed exchange gets -1.

Auth1 sessions are cached in memory for the IRC listener, whose
`CERT`/`CHALLENGE`/`CHALRESP` exchange encrypts CB33/CB35 with the client's
Auth1 key and includes the signed Auth2 certificate. It validates the known
CB34 proof encoding, with a loopback-only path for legacy CB34 layouts bound to
a verified Auth1 session. DBProxy requests arrive as chunked `DBQA` messages
and long results go out as `DBMSG` continuations.

### DBProxy account messages

The login screen's account dialogs talk to the DBProxy port (service 14).
Requests are message 1002 with a sub type; the reply's sub type is one higher,
and every reply is `status | u16-length text | 0x80 | body`. A status from the
stock script's list (`-2803` name taken, `-2804` bad name, `-2806` no such name,
`-2807` bad CD key) shows its own message; another code with text shows
`Error - <text>`.

| Sub | Dialog | Transport |
|-----|--------|-----------|
| 2 | Create Account: login, password, email, flags, CD key and warrior name | Message 2 fetches DBProxy's public key (reply 3), message 4 sends an ElGamal-wrapped Blowfish key, message 5 carries the encrypted request; the reply is in the clear |
| 6 / 4 | Edit Account: fetch email and "send info", then update password, email, flag | Peer authentication (`0xCB` 0x32–0x35, as for IRC, with a DBProxy certificate signed by the auth key), then `0x0C \| u16 id \| CryptTransform(u16 sequence \| message)` keyed by the 0x33 challenge, on later connections too |
| 8 / 14 | Email my password (by login name) / my login name (by email) | In the clear; their failures carry no text |
| 16 | Account-name lookup | In the clear |

## Credits

- **TribesNext** (tribesnext.com) — community authentication system
- **t2-mapper** (exogen/t2-mapper) — protocol and crypto reference implementation
- **IFC22** — binary address reference and API documentation
- **Loki Software** — Linux port of Tribes 2
- **tribes-2-docker** — the original Docker launcher this project started from

## License

This project is for educational and preservation purposes. Tribes 2 is
copyrighted by Dynamix/Interplay.
