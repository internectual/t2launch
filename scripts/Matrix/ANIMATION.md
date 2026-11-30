# Matrix animation notes

## Keep pose, movement and input separate

In native Side Scroll, the visible runner is the connected Player and receives
stock movement input. Only the side-view camera is separate. The older replay
mode uses a hidden controller and a separate stock Player model. Use velocity
for motion in either mode; frequent `Player::setTransform()` calls set the stock
no-warp flag and snap on the client. Keep the actor lane clear of scenery
collision; the server owns the actual collision surfaces.

## Choose the stock animation path by intent

`ArcadeActors.cs` supports a named cyclic script thread, a timed freeze of a
script thread for a pose, a native one-shot, and a native action held at its
end for poses and deaths. This uses normal client packets. Retail
`ShapeBase` script threads only carry a five-bit sequence index; later stock
sequences must use the Player native action path. Not all stock sequences
are full-body Player actions; an expression, look overlay, or mounted pose
does not necessarily make sense as locomotion.

- **Side Scroll:** native Player locomotion for the runner, explicit low
  crouch and held death, and a stock cyclic gait for the Bioderms. The legacy
  replay uses a cyclic gait for its runner too and replaces the visible cast
  on reset while keeping the camera and input seat.
- **Matrix Girders:** the existing `death1` hold, held root release, wave, and
  barrel sequence remain unchanged. Loading the optional shared helper
  also enables the gait refresh.
- **Galaga Real:** flying actors and shots are still repositioned by the
  flight game. There is no ground gait to reuse. Motion interpolation and
  flight pose verification should be tested separately rather than
  applying a run cycle to airborne models.
- **Grid games:** Blocks and the other board renderers do not use visible
  Player skeletons. Keep their display and tile motion separate from
  actor animation.

Do not call `hide()` on a live decorative Player. The retail dedicated
binary can crash after unlinking it while it is still ticking. Park and
fade a defeated actor, then dispose of it through normal object cleanup.
