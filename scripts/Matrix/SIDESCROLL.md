# Matrix Side Scroll

A one-seat, server-driven sidescroller prototype for an unmodified Tribes 2
client. It covers the opening of NES World 1-1 through the first pit, with
stock cargo containers, lined decking, Nexus cylinders, and player models.
The banner now comes after the last three bricks beyond the pit, so every
block is reachable before the course ends. It is not yet wired into an arcade
lobby; enemy behavior, collision, and movement are prototype approximations.

The native version uses the connected `GameConnection.player` as the visible
runner. A separate camera rail forwards stock inputs to that same Player.
The engine drives ground movement, jump launch, collision and the movement
animations. The server adds short-hop release and in-air steering to that
same Player's velocity. Invisible boxes keep play in one lane and give each
pipe a single straight collision surface, independent of its decoration.

- **Move Left / Right:** left / right along the lane (stock: S / F; WASD: A / D).
- **Jump:** tap for a short hop or hold for full height (stock: Space).
  To land on the upper reward block, jump from beside it on the lower row,
  then steer onto the top. Jump straight underneath it to collect its coin.
- **Jet:** hold to run (stock: right click).
- **Fire:** hold to crouch (stock: left click).
- **Weapon Cycle:** zoom (stock: mouse wheel).
- **Restart:** Fire or Jet after a loss or clear, or hold Fire and tap Jet
  while grounded for a manual restart.

The speed and acceleration targets were converted from the
[NES movement tables](https://6502disassembly.com/nes-smb/SuperMarioBros.html#SymJumpMForceData)
using 16 pixels per tile and about 60 frames per second. This is a
Tribes 2 interpretation, not a frame-accurate reimplementation.

In native mode, jump into the underside of a brick to shatter it. Its
collision is removed with the mesh. A marked reward block gives one coin
and stays solid; the marker pops out to show it is spent. Restart restores
the blocks and markers.

The static forcefield backdrop uses a stock white texture and one frame.
The mission's `$Ms::Backdrop` selects the backdrop and brick finish:
`outside` (sky blue / clay), `water` (deep blue / teal), `underground`
(black / blue slate), or `castle` (black / gray stone). These are art profiles;
the prototype only includes the outdoor course.

## Host

Run `python3 scripts/Matrix/tools/make_sidescroll_mis.py` to regenerate the
mission from its tile layout, then `python3 scripts/Matrix/build_vl2.py` and
install the Matrix pack on the dedicated server. Load
`ArcadeActors.cs,SideScroll.cs,SideScrollNative.cs` in
`server.gametype_script` (with full paths), and host `MatrixSideScroll DM`.
Do not load Retro for this mode; the actual Player, not a slow input proxy,
runs the course. Rebuild the dedicated T2Launch hook for the motion input
reader; the client needs no mission pack, textures, or hook.

The geometry uses [Ian Albert's NES maps](https://ian-albert.com/games/super_mario_bros_maps/)
as a layout reference, with tile coordinates cross-checked against the
[World 1-1 object data](https://github.com/Xkeeper0/smb1/blob/master/src/levels/objects.asm).
No Mario screenshots, sprites, or ROMs are packaged.

## Legacy scripted regression

Only for comparison with the scripted prototype, load Retro instead of
SideScrollNative and also load `SideScrollDemo.cs` after
`SideScroll.cs`. It replays a known sequence of ordinary actions, including
both stomps and the first pit, and loops after a short pause. Press **Jet**
to take over manually. Omit that script for normal play.


## Stock actor sequences

`ArcadeActors.cs` supports named looping sequences, one-shot native actions,
held native actions (including Matrix Girders' death convention), and a frozen
pose sampled from a stock sequence. The optional fifth argument requests an
explicit restart; ordinary updates should leave a continuous loop alone. Use the model's own sequence names; not
every armor ships the same names. On this stage, the ski sequence (or the sitting fallback)
supplies a low pose for crouch, and `death1` is held until replay or restart.
