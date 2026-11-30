// Matrix Side Scroll. Load after Retro.cs and ArcadeActors.cs. Colliders come from
// MatrixSideScroll.mis; the stock client only receives ordinary game objects.
$Ms::Mission = "MatrixSideScroll";
$Ms::CamDist = 24;
$Ms::CamEye = 309;
$Ms::ActorY = -4.0;
$Ms::PadY = -42;
$Ms::ActorScale = ($Ms::CamDist + $Ms::ActorY) / $Ms::CamDist;
$Ms::Half = 0.30;
$Ms::Tall = 0.90;
$Ms::Duck = 0.53;
$Ms::Crawl = 2.65;
$Ms::MinFov = 54;
$Ms::MaxFov = 105;
$Ms::Start = 2.5;
$Ms::Gravity = 27;
$Ms::Jump = 16.35;
$Ms::Speed = 6.1;
$Ms::Sprint = 8.1;
$Ms::EnemySpeed = 1.7;

function msMin(%a, %b) { return %a < %b ? %a : %b; }
function msMax(%a, %b) { return %a > %b ? %a : %b; }
function msClamp(%x, %lo, %hi) { return msMin(%hi, msMax(%lo, %x)); }

function msToward(%x, %target, %amount)
{
   if (%x < %target)
      return msMin(%target, %x + %amount);
   return msMax(%target, %x - %amount);
}

function msReset(%p, %x)
{
   %p.msX = %x;
   %p.msZ = 0;
   %p.msVX = 0;
   %p.msVZ = 0;
   %p.msGround = true;
   %p.msFace = 1;
   %p.msCam = msMax(8, %x + 4);
   %p.msFinished = false;
   %p.msDead = false;
   %p.msCoins = 0;
   %p.msCrouched = false;
   %p.msHeight = $Ms::Tall;
   for (%k = 0; %k < $Ms::BoxCount; %k++)
      %p.msUsed[%k] = false;
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      %p.msEX[%k] = getWord($Ms::EnemyStarts, %k);
      %p.msED[%k] = -1;
      %p.msEA[%k] = false;
      %p.msEK[%k] = false;
   }
}

function msCanStand(%p)
{
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      if (%p.msnBroken[%k])
         continue;
      %b = $Ms::Box[%k];
      if (%p.msX + $Ms::Half > getWord(%b, 0) + 0.0001 &&
          %p.msX - $Ms::Half < getWord(%b, 1) - 0.0001 &&
          %p.msZ < getWord(%b, 3) - 0.0001 &&
          %p.msZ + $Ms::Tall > getWord(%b, 2) + 0.0001)
         return false;
   }
   return true;
}

function msPhysics(%p, %dir, %jump, %held, %run, %dt, %duck)
{
   if (%p.msFinished || %p.msDead)
      return;
   %oldX = %p.msX;
   %oldZ = %p.msZ;
   %p.msCrouched = (%duck && %p.msGround) || (%p.msCrouched && !msCanStand(%p));
   %p.msHeight = %p.msCrouched ? $Ms::Duck : $Ms::Tall;
   %spd = %p.msCrouched ? $Ms::Crawl : (%run ? $Ms::Sprint : $Ms::Speed);
   %accel = %p.msGround ? 34 : 22;
   %p.msVX = msToward(%p.msVX, %dir * %spd, %accel * %dt);
   if (%dir)
      %p.msFace = %dir;
   if (%jump && %p.msGround && !%p.msCrouched)
   {
      %p.msVZ = $Ms::Jump;
      %p.msGround = false;
   }
   if (!%held && %p.msVZ > 5.3)
      %p.msVZ = 5.3;
   %p.msVZ -= $Ms::Gravity * %dt;
   %x = msClamp(%oldX + %p.msVX * %dt, $Ms::Half, $Ms::End - $Ms::Half);
   %z = %oldZ + %p.msVZ * %dt;
   %bottom = %oldZ;
   %top = %oldZ + %p.msHeight;
   %eps = 0.0001;

   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      %b = $Ms::Box[%k];
      %lo = getWord(%b, 0);
      %hi = getWord(%b, 1);
      %bz = getWord(%b, 2);
      %tz = getWord(%b, 3);
      if (%bottom >= %tz - %eps || %top <= %bz + %eps)
         continue;
      if (%x > %oldX && %oldX + $Ms::Half <= %lo + %eps && %x + $Ms::Half > %lo)
      {
         %x = %lo - $Ms::Half;
         %p.msVX = 0;
      }
      else if (%x < %oldX && %oldX - $Ms::Half >= %hi - %eps && %x - $Ms::Half < %hi)
      {
         %x = %hi + $Ms::Half;
         %p.msVX = 0;
      }
   }
   %verticalHit = -1;
   %p.msGround = false;
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      %b = $Ms::Box[%k];
      if (%x + $Ms::Half <= getWord(%b, 0) + %eps ||
          %x - $Ms::Half >= getWord(%b, 1) - %eps)
         continue;
      %floor = getWord(%b, 3);
      %roof = getWord(%b, 2) - %p.msHeight;
      if (%z < %oldZ && %oldZ >= %floor - %eps && %z <= %floor)
      {
         %z = %floor;
         %verticalHit = %k;
         %p.msGround = true;
      }
      else if (%z > %oldZ && %oldZ <= %roof + %eps && %z >= %roof)
      {
         %z = %roof;
         %verticalHit = %k;
      }
   }
   if (%verticalHit >= 0)
   {
      %p.msVZ = 0;
      if (!%p.msGround && getWord($Ms::Box[%verticalHit], 4) > 0 && !%p.msUsed[%verticalHit])
      {
         %p.msUsed[%verticalHit] = true;
         %p.msCoins++;
      }
   }
   %p.msX = %x;
   %p.msZ = %z;
   // Classic-style forward-only camera. The same scene stays mounted.
   %target = msClamp(%x + 3.4, 8, $Ms::End - 7.5);
   if (%target > %p.msCam)
      %p.msCam = msToward(%p.msCam, %target, 9.0 * %dt);
   else if (%x < %p.msCam - 6.7)
   {
      %p.msX = %p.msCam - 6.7;
      %p.msVX = 0;
   }

   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      if (%p.msEK[%k])
         continue;
      if (!%p.msEA[%k] && %p.msEX[%k] < %p.msCam + 10)
         %p.msEA[%k] = true;
      if (!%p.msEA[%k])
         continue;
      %ex = %p.msEX[%k] + %p.msED[%k] * $Ms::EnemySpeed * %dt;
      // Patrol between the adjacent pipes (or the start).
      %left = %k == 0 ? 11.0 : 40.32;
      %right = %k == 0 ? 27.67 : 45.67;
      if (%ex < %left || %ex > %right)
      {
         %p.msED[%k] = -%p.msED[%k];
         %ex = msClamp(%ex, %left, %right);
      }
      %p.msEX[%k] = %ex;
      if (mAbs(%ex - %p.msX) > 0.62 || %p.msZ >= 0.63 || %p.msZ + %p.msHeight <= 0)
         continue;
      if (%oldZ >= 0.53 && %p.msZ < %oldZ)
      {
         %p.msEK[%k] = true;
         %p.msZ = 0.63;
         %p.msVZ = 8.0;
         %p.msGround = false;
      }
      else
         %p.msDead = true;
   }
   if (%p.msZ < -3.1)
      %p.msDead = true;
   if (%p.msX >= $Ms::Finish && %p.msGround && !%p.msDead)
      %p.msFinished = true;
}

// Presentation. Keep scenery static and move just the controller, runner, and enemies.
function msActor(%group, %armor, %scale)
{
   %a = new Player() { dataBlock = %armor; };
   %group.add(%a);
   %a.setScale(%scale SPC %scale SPC %scale);
   %a.setTransform("0 0 298 0 0 1 1.5708");
   return %a;
}

function msWeightless(%group, %position, %scale)
{
   %zone = new PhysicalZone()
   {
      position = %position;
      rotation = "1 0 0 0";
      scale = %scale;
      polyhedron = "0.000000 1.0000000 0.0000000 1.0000000 0.0000000 1.0000000 0.0000000 -1.0000000 0.0000000 0.0000000 0.0000000 1.0000000";
      velocityMod = 1;
      gravityMod = 0;
      appliedForce = "0 0 0";
   };
   %group.add(%zone);
}

function msStage(%cl)
{
   %g = new SimGroup();
   MissionCleanup.add(%g);
   %cl.msGroup = %g;
   // Matrix Girders' actor setup: the models coast under velocity. Keep them
   // just in front of the props, so the engine does not fight tile collision.
   msWeightless(%g, "-5 5 289", "210 11 47");
   return true;
}

function msRetireActor(%obj, %slot)
{
   if (!isObject(%obj))
      return;
   // Do not use hide(), which removes a ticking Player from the scene.
   arcadeActorSequence(%obj, "idle", "", 0);
   %obj.startFade(0, 0, true);
   %obj.setVelocity("0 0 0");
   %obj.setTransform((192 + %slot) SPC 3 SPC 332 SPC "0 0 1 0");
}

function msNewActors(%cl)
{
   %old = %cl.msCast;
   if (isObject(%old))
   {
      msRetireActor(%cl.msRunner, 0);
      for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
         msRetireActor(%cl.msEnemy[%k], %k + 1);
      %old.schedule(160, "delete");
   }
   %cast = new SimGroup();
   %cl.msGroup.add(%cast);
   %cl.msCast = %cast;
   %cl.msRunner = msActor(%cast, "LightMaleHumanArmor", 0.94 * $Ms::ActorScale);
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
      %cl.msEnemy[%k] = msActor(%cast, "LightMaleBiodermArmor", 0.70 * $Ms::ActorScale);
}

function msAnimate(%obj, %animation)
{
   if (%obj.msAnim $= %animation)
      return;
   if (arcadeActorSequence(%obj, "loop", %animation, 0))
   {
      %obj.msAnim = %animation;
      %obj.msAnimStarts++;
      if (!%obj.msSawAnim[%animation])
      {
         %obj.msSawAnim[%animation] = true;
         echo("SIDESCROLL ANIMATION: " @ %obj.getDataBlock().getName() SPC %animation);
      }
   }
   else if (!%obj.msBadAnim[%animation])
   {
      %obj.msBadAnim[%animation] = true;
      error("SIDESCROLL: stock animation unavailable: " @ %animation);
   }
}

function msPose(%obj, %x, %z, %face, %vx, %vz, %grounded, %snap, %viewX, %viewVX, %pose)
{
   %yaw = %face < 0 ? -1.5708 : 1.5708;
   %k = $Ms::ActorScale;
   // Project the actor back onto the tile plane from the current camera.
   // Its feet line up with the blocks even though the real models clear them.
   %gx = %viewX + (%x * $Ms::Tile - %viewX) * %k;
   %gz = $Ms::CamEye + ($Ms::Base + %z * $Ms::Tile + 0.035 - $Ms::CamEye) * %k;
   %t = %obj.getTransform();
   %ex = %gx - getWord(%t, 0);
   %ez = %gz - getWord(%t, 2);
   if (%snap || %yaw !$= %obj.msYaw || mAbs(%ex) > 1.7 || mAbs(%ez) > 1.5 ||
       mAbs(getWord(%t, 1) - $Ms::ActorY) > 0.15)
   {
      %obj.setTransform(%gx SPC $Ms::ActorY SPC %gz SPC "0 0 1" SPC %yaw);
      %obj.msYaw = %yaw;
      %obj.msWarps++;
      %ex = 0;
      %ez = 0;
   }
   %xVel = %vx * $Ms::Tile * %k + %viewVX * (1 - %k) + msClamp(8 * %ex, -6, 6);
   // The stock Player applies gravity before it integrates this velocity.
   // The shallow feedback also handles zones that cancel part of that step.
   %zVel = %vz * $Ms::Tile * %k + msClamp(9 * %ez, -6, 6) - $DefaultGravity * 0.032;
   %obj.setVelocity(%xVel SPC 0 SPC %zVel);
   if (%pose $= "death" || %pose $= "crouch")
   {
      if (%obj.msAnim !$= %pose)
      {
         arcadeActorSequence(%obj, "idle", "", 0);
         if (%pose $= "death")
            %ok = arcadeActorSequence(%obj, "hold", "death1", 0);
         else
         {
            %ok = arcadeActorSequence(%obj, "pose", "ski", 96);
            if (!%ok)
               %ok = arcadeActorSequence(%obj, "hold", "sitting", 0);
         }
         if (%ok)
         {
            %obj.msAnim = %pose;
            %obj.msSawAnim[%pose] = true;
            echo("SIDESCROLL ANIMATION: " @ %pose);
         }
      }
      return;
   }
   if (%obj.msAnim $= "crouch" || %obj.msAnim $= "death")
   {
      arcadeActorSequence(%obj, "idle", "", 0);
      %obj.msAnim = "";
   }
   // Use Matrix Girders' single cyclic stride for movement, including in the
   // air. A short pipe stop or stomp must not restart the script thread:
   // late/coalesced packets can otherwise carry a one-shot's end state.
   %now = getSimTime();
   if (!%grounded || mAbs(%vx) > 0.25)
      %obj.msStrideUntil = %now + 220;
   if (%now < %obj.msStrideUntil)
   {
      msAnimate(%obj, "run");
      if (%obj.msAnim $= "run")
         arcadeActorKeepLoop(%obj);
   }
   else if (%obj.msAnim $= "run")
   {
      arcadeActorSequence(%obj, "idle", "", 0);
      %obj.msAnim = "";
   }
}

function msStartRail(%cl)
{
   %g = %cl.msGroup;
   msWeightless(%g, "-5 -18 298", "210 12 21");
   %rail = msActor(%g, "LightMaleHumanArmor", 1);
   %eye = $Ms::CamEye - $Retro::Eye;
   %rail.setTransform((8 * $Ms::Tile) SPC (-$Ms::CamDist) SPC %eye SPC "0 0 1 0");
   %rail.startFade(0, 0, true);
   %cl.msRail = %rail;
   // Stock control chains let the back-end Player take input while the outer
   // Player supplies the eye point. No viewport or input extension on client.
   %cl.msOldFov = %cl.getControlCameraFov();
   %cl.msFov = msClamp(%cl.msOldFov, $Ms::MinFov, $Ms::MaxFov);
   %cl.setControlObject(%rail);
   %rail.setControlObject(%cl.player);
   %cl.setControlCameraFov(%cl.msFov);
}

function msReadPad(%cl)
{
   %pl = %cl.player;
   if (%cl.getControlObject() != %cl.msRail)
   {
      %cl.setControlObject(%cl.msRail);
      %cl.msRail.setControlObject(%pl);
   }
   %v = %pl.getVelocity();
   %vx = getWord(%v, 0);
   %vy = getWord(%v, 1);
   %mask = 0;
   if (%vy > $Retro::VelMin) %mask = %mask | 1;
   if (%vy < -$Retro::VelMin) %mask = %mask | 2;
   if (%vx < -$Retro::VelMin) %mask = %mask | 4;
   if (%vx > $Retro::VelMin) %mask = %mask | 8;
   %pl.setVelocity("0 0 0");
   %now = getSimTime();
   if (%mask)
   {
      %cl.msHeld = %mask;
      %cl.msHeldAt = %now;
   }
   else if (%cl.msHeld && %now - %cl.msHeldAt < $Retro::HoldMs)
      %mask = %cl.msHeld;
   else
      %cl.msHeld = 0;
   %t = %pl.getTransform();
   if (mAbs(getWord(%t, 6)) > $Retro::YawEps ||
       VectorDist(getWords(%t, 0, 2), %cl.retroAnchor) > 0.11)
      %pl.setTransform(%cl.retroAnchor SPC "0 0 1 0");
   return %mask;
}

function msView(%cl, %snap)
{
   %rail = %cl.msRail;
   %x = %cl.msCam * $Ms::Tile;
   %y = -$Ms::CamDist;
   %z = $Ms::CamEye - $Retro::Eye;
   %t = %rail.getTransform();
   %actual = getWord(%t, 0);
   %ex = %x - %actual;
   %ez = %z - getWord(%t, 2);
   %vx = (%x - %cl.msLastViewTarget) / 0.032;
   if (%snap || mAbs(%ex) > 3.5 || mAbs(getWord(%t, 6)) > 0.04 ||
       mAbs(getWord(%t, 1) - %y) > 0.1 || mAbs(%ez) > 0.8)
   {
      %rail.setTransform(%x SPC %y SPC %z SPC "0 0 1 0");
      %cl.msCamWarps++;
      %actual = %x;
      %ex = 0;
      %ez = 0;
      %vx = 0;
   }
   %cl.msLastViewTarget = %x;
   %cl.msViewX = %actual;
   %cl.msViewVX = msClamp(%vx + 7.5 * %ex, -3, 24);
   %rail.setVelocity(%cl.msViewVX SPC 0 SPC (msClamp(12 * %ez, -3, 3) - $DefaultGravity * 0.032));
}

function msDrawEnemies(%cl, %snap)
{
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      %obj = %cl.msEnemy[%k];
      if (%cl.msEK[%k])
      {
         if (!%obj.msParked)
         {
            // Retail 25034 can crash if hide() unlinks a live Player from
            // the scene. Keep the actor registered and park it off the board.
            arcadeActorSequence(%obj, "idle", "", 0);
                     %obj.msAnim = "";
            %obj.setVelocity("0 0 0");
            %obj.setTransform((197 + %k) SPC 3 SPC 330 SPC "0 0 1 0");
            %obj.startFade(0, 0, true);
            %obj.msParked = true;
         }
         continue;
      }
      if (%obj.msParked)
      {
               %obj.msParked = false;
         %snapEnemy = true;
      }
      else
         %snapEnemy = %snap;
      %ev = %cl.msEA[%k] && !%cl.msFinished && !%cl.msDead ? %cl.msED[%k] * $Ms::EnemySpeed : 0;
      %viewX = isObject(%cl.msRail) ? %cl.msViewX : %cl.msCam * $Ms::Tile;
      msPose(%obj, %cl.msEX[%k], 0, %cl.msED[%k], %ev, 0, true, %snapEnemy, %viewX, %cl.msViewVX);
   }
}

function msDraw(%cl, %snap)
{
   %vx = %cl.msVX;
   %vz = %cl.msVZ;
   if (%cl.msDead || %cl.msFinished)
   {
      %vx = 0;
      %vz = 0;
   }
   msView(%cl, %snap);
   msPose(%cl.msRunner, %cl.msX, %cl.msZ, %cl.msFace, %vx, %vz,
      %cl.msGround || %cl.msDead || %cl.msFinished, %snap, %cl.msViewX, %cl.msViewVX,
      %cl.msDead ? "death" : (%cl.msCrouched ? "crouch" : ""));
   msDrawEnemies(%cl, %snap);
}

function msHud(%cl)
{
   %header = %cl.msDemoOn ? "AUTOPLAY  |  Jet: take over" : "MATRIX SIDE SCROLL";
   if (%cl.msFinished)
      %status = %cl.msDemoOn ? "PIT CLEARED!  |  replay starts shortly" : "PIT CLEARED!  |  Fire, Jump or Jet to replay";
   else if (%cl.msDead)
      %status = "TRY AGAIN  |  Fire, Jump or Jet to restart";
   else
      %status = "Strafe: move  |  Jump/Fire: jump  |  Back: crouch  |  Forward: sprint  |  Wheel: zoom";
   bottomPrint(%cl, %header @ "  |  1-1 OPENING  |  COINS " @ %cl.msCoins NL %status, 0, 2);
}

function msRestart(%cl)
{
   // Reuse the camera and input seat, not the visible Players. A fresh
   // network object gets a fresh stock animation thread on the client.
   msNewActors(%cl);
   msReset(%cl, $Ms::Start);
   %cl.msPending = false;
   %cl.msDemoStep = 0;
   %cl.msDemoWaitUntil = getSimTime() + 3500;
   %cl.msDemoDoneAt = "";
   %cl.msCamWarps = 0;
   %cl.msRunner.msWarps = 0;
   msDraw(%cl, true);
   msHud(%cl);
}

function msSeat(%cl)
{
   if ($Ms::NativeEnabled)
   {
      msnSeat(%cl);
      return;
   }
   if (!$Ms::Active || !isObject(%cl.player) || %cl.msSeated)
      return;
   if (isObject($Ms::Seat) && $Ms::Seat != %cl)
   {
      if (isObject(%cl.camera))
      {
         %cl.camera.setFlyMode();
         %cl.camera.setTransform((8 * $Ms::Tile) SPC (-$Ms::CamDist) SPC $Ms::CamEye SPC "1 0 0 0");
         %cl.setControlObject(%cl.camera);
         commandToClient(%cl, 'setHudMode', 'Observer');
      }
      bottomPrint(%cl, "Watching. The prototype has one seat.", 4, 1);
      return;
   }
   msStage(%cl);
   if (!retroAttach(%cl, 8 * $Ms::Tile, $Ms::PadY, $Ms::CamEye))
   {
      %cl.msGroup.delete();
      return;
   }
   // RetroFloor's tiny-opacity force field stays behind the cabinet camera.
   // This board has no force-field scenery and requires no new client assets.
   msStartRail(%cl);
   %cl.msSeated = true;
   %cl.msDemoOn = $Ms::DemoEnabled;
   $Ms::Seat = %cl;
   commandToClient(%cl, 'setHudMode', 'Standard');
   msRestart(%cl);
   echo("SIDESCROLL SEAT: " @ %cl @ " stock controls attached");
}

function msTick()
{
   cancel($Ms::Tick);
   if (!$Ms::Active)
      return;
   $Ms::Tick = schedule(32, 0, msTick);
   %cl = $Ms::Seat;
   if (!isObject(%cl) || !%cl.msSeated || (!$Ms::NativeEnabled && !isObject(%cl.msRunner)))
      return;
   if ($Ms::NativeEnabled)
   {
      msnTick(%cl);
      return;
   }
   %mask = msReadPad(%cl);
   %dir = ((%mask & 8) != 0) - ((%mask & 4) != 0);
   %coins = %cl.msCoins;
   %over = %cl.msDead || %cl.msFinished;
   if (%cl.msDemoOn)
      msDemoTick(%cl);
   else
      msPhysics(%cl, %dir, %cl.msPending, %cl.msJumpHeld || %cl.msFireHeld, (%mask & 1) != 0, 0.032, (%mask & 2) != 0);
   %cl.msPending = false;
   msDraw(%cl, false);
   if (%coins != %cl.msCoins || %over != (%cl.msDead || %cl.msFinished))
      msHud(%cl);
}

function msLeave(%cl)
{
   if (%cl.msSeated)
   {
      if (isObject(%cl.msRail))
         %cl.msRail.setControlObject(0);
      if (isObject(%cl.player))
      {
         %cl.setControlObject(%cl.player);
         if (%cl.msOldFov > 0)
            %cl.setControlCameraFov(%cl.msOldFov);
      }
      if (!$Ms::NativeEnabled)
         retroDetach(%cl);
   }
   if (isObject(%cl.msGroup))
      %cl.msGroup.delete();
   %cl.msSeated = false;
   if ($Ms::Seat == %cl)
      $Ms::Seat = "";
}

function msWatch()
{
   cancel($Ms::Watch);
   $Ms::Watch = schedule(250, 0, msWatch);
   %on = $CurrentMission $= $Ms::Mission && isObject(MissionCleanup);
   if (%on && !$Ms::Active)
   {
      if ($Ms::BoxCount != 16 || $Ms::Tile <= 0)
      {
         error("SIDESCROLL: mission geometry did not load");
         return;
      }
      if ($Ms::NativeEnabled)
      {
         msnDatablocks();
         msnPrepareArt();
      }
      $Ms::Active = true;
      activatePackage(T2LaunchSideScroll);
      msTick();
      echo("SIDESCROLL READY: " @ $Ms::BoxCount @ " colliders");
   }
   else if (!%on && $Ms::Active)
   {
      if (isObject($Ms::Seat))
         msLeave($Ms::Seat);
      $Ms::Active = false;
      cancel($Ms::Tick);
      deactivatePackage(T2LaunchSideScroll);
   }
}

function msZoomTarget(%fov, %direction)
{
   if (%direction !$= "prev" && %direction !$= "next")
      return %fov;
   return msClamp(%fov + (%direction $= "prev" ? -6 : 6), $Ms::MinFov, $Ms::MaxFov);
}

function msZoom(%cl, %direction)
{
   %cl.msFov = msZoomTarget(%cl.msFov, %direction);
   %cl.setControlCameraFov(%cl.msFov);
}

package T2LaunchSideScroll
{
   function serverCmdCycleWeapon(%client, %direction)
   {
      if ($Ms::Active && %client.msSeated)
         msZoom(%client, %direction);
      else
         Parent::serverCmdCycleWeapon(%client, %direction);
   }

   function DMGame::equip(%game, %player) {}

   function DMGame::clientMissionDropReady(%game, %client)
   {
      Parent::clientMissionDropReady(%game, %client);
      if (!isObject(%client.player))
      {
         %game.assignClientTeam(%client);
         %game.spawnPlayer(%client, false);
      }
      msSeat(%client);
   }

   function DMGame::ObserverOnTrigger(%game, %data, %obj, %trigger, %val)
   {
      %cl = %obj.getControllingClient();
      if (isObject(%cl) && $Ms::Active && !%cl.msSeated && %val && %trigger == 0 && !isObject($Ms::Seat))
      {
         msSeat(%cl);
         return false;
      }
      return Parent::ObserverOnTrigger(%game, %data, %obj, %trigger, %val);
   }

   function Armor::onTrigger(%data, %player, %trigger, %val)
   {
      %cl = %player.getControllingClient();
      if (!isObject(%cl) || !%cl.msSeated)
      {
         Parent::onTrigger(%data, %player, %trigger, %val);
         return;
      }
      if ($Ms::NativeEnabled)
      {
         msnTrigger(%cl, %trigger, %val);
         return;
      }
      if (%trigger == 0)
         %cl.msFireHeld = %val;
      if (%trigger == 2)
         %cl.msJumpHeld = %val;
      if (%cl.msDemoOn)
      {
         if (%val && %trigger == 3)
         {
            %cl.msDemoOn = false;
            msRestart(%cl);
         }
         return;
      }
      if (%val && (%trigger == 0 || %trigger == 2 || %trigger == 3))
      {
         if (%trigger == 3 || %cl.msDead || %cl.msFinished)
            msRestart(%cl);
         else
            %cl.msPending = true;
      }
   }

   function DMGame::onClientLeaveGame(%game, %client)
   {
      msLeave(%client);
      Parent::onClientLeaveGame(%game, %client);
   }
};

if (!$Ms::Installed)
{
   $Ms::Installed = true;
   msWatch();
}
