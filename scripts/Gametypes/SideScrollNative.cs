// Load after ArcadeActors.cs and SideScroll.cs, WITHOUT Retro.cs.
// The real GameConnection Player receives stock Moves through the camera
// rail and is the visible runner. Native collision, jump and locomotion.
$Ms::NativeEnabled = true;
$Retro::Eye = 2.12;  // Light Human's stock eye height, used by the rail only.
$MsN::Yaw = 0;
$MsN::GuideY = 0;
$MsN::Band = 1.12;
$MsN::RunnerHeight = 2.16;
$MsN::WalkSpeed = 13.5;
$MsN::RunSpeed = 22.5;
$MsN::RiseGravityAdd = 42;
$MsN::FallGravityAdd = 58;

function msnDatablocks()
{
   if (isObject(MsNativeRunner))
      return;
   eval("datablock ForceFieldBareData(MsNativeCollider) : defaultSolidFieldBare {"
      @ " color = \"0 0 0\"; powerOffColor = \"0 0 0\";"
      @ " baseTranslucency = 0; powerOffTranslucency = 0; needsNoPower = true;"
      @ " framesPerSec = 1; numFrames = 1; scrollSpeed = 0; };");
   %flat = " teamPermiable = true; otherPermiable = true; needsNoPower = true;"
      @ " texture[0] = \"special/whiteAlpha255\"; framesPerSec = 1; numFrames = 1;"
      @ " umapping = 0; vmapping = 0; scrollSpeed = 0; baseTranslucency = 0.23;";
   eval("datablock ForceFieldBareData(MsBackdropOutside) : defaultForceFieldBare {"
      @ %flat @ " color = \"0.42 0.62 0.82\"; };");
   eval("datablock ForceFieldBareData(MsBackdropWater) : defaultForceFieldBare {"
      @ %flat @ " color = \"0.13 0.42 0.72\"; };");
   eval("datablock ForceFieldBareData(MsBackdropUnderground) : defaultForceFieldBare {"
      @ %flat @ " color = \"0 0 0\"; };");
   %tint = " teamPermiable = true; otherPermiable = true; needsNoPower = true;"
      @ " texture[0] = \"special/whiteAlpha255\"; framesPerSec = 1; numFrames = 1;"
      @ " scrollSpeed = 0; baseTranslucency = 0.36;";
   eval("datablock ForceFieldBareData(MsBrickClay) : defaultForceFieldBare {"
      @ %tint @ " color = \"0.86 0.34 0.14\"; };");
   eval("datablock ForceFieldBareData(MsBrickSlate) : defaultForceFieldBare {"
      @ %tint @ " color = \"0.25 0.52 0.82\"; };");
   eval("datablock ForceFieldBareData(MsBrickTeal) : defaultForceFieldBare {"
      @ %tint @ " color = \"0.12 0.72 0.65\"; };");
   eval("datablock ForceFieldBareData(MsBrickStone) : defaultForceFieldBare {"
      @ %tint @ " color = \"0.56 0.60 0.67\"; };");
   eval("datablock PlayerData(MsNativeRunner) : LightMaleHumanArmor {"
      @ " maxForwardSpeed = 0; maxBackwardSpeed = 0; maxSideSpeed = " @ $MsN::WalkSpeed @ ";"
      // Both tier steps are four tiles. Leave clearance above the next
      // lip so steering onto it does not require a frame-perfect apex.
      @ " runForce = 1900; jumpForce = 3280; jetForce = 0; underwaterJetForce = 0;"
      @ " minJetEnergy = 1000; jetEnergyDrain = 0; underwaterJetEnergyDrain = 0;"
      @ " upResistSpeed = 45; minJumpSpeed = 28; maxJumpSpeed = 42;"
      @ " minLookAngle = 0; maxLookAngle = 0; maxFreelookAngle = 0;"
      @ " boundingBox = \"1.10 1.10 " @ $MsN::RunnerHeight @ "\"; minImpactSpeed = 99999;"
      @ " useEyePoint = false; firstPersonOnly = true; };");
   eval("datablock PlayerData(MsNativeRun) : MsNativeRunner {"
      @ " maxSideSpeed = " @ $MsN::RunSpeed @ "; runForce = 2740; jumpForce = 3530; };");
   eval("datablock PlayerData(MsNativeDuck) : MsNativeRunner {"
      @ " maxSideSpeed = 5.6; jumpForce = 0;"
      @ " boundingBox = \"1.10 1.10 1.24\"; };");
   eval("datablock PlayerData(MsNativeMob) : LightMaleBiodermArmor {"
      @ " boundingBox = \"0.92 0.92 1.42\"; maxForwardSpeed = 4.15;"
      @ " maxBackwardSpeed = 4.15; maxSideSpeed = 4.15; minImpactSpeed = 99999; };");
   eval("datablock StaticShapeData(MsBrickArt) { shapeFile = \"stackable1l.dts\"; };");
   eval("datablock StaticShapeData(MsCacheArt) { shapeFile = \"stackable2m.dts\"; };");
   eval("datablock StaticShapeData(MsCacheLight) { shapeFile = \"octahedron.dts\"; };");
   t2launch_refreshCrcChallenge();
}

function msnCollider(%group, %x, %y, %z, %w, %d, %h)
{
   %col = new ForceFieldBare()
   {
      dataBlock = MsNativeCollider;
      position = %x SPC %y SPC %z;
      scale = %w SPC %d SPC %h;
      rotation = "1 0 0 0";
   };
   %group.add(%col);
   return %col;
}

function msnTileCollider(%group, %b)
{
   return msnCollider(%group, getWord(%b, 0) * $Ms::Tile, -$MsN::Band,
         $Ms::Base + getWord(%b, 2) * $Ms::Tile,
         (getWord(%b, 1) - getWord(%b, 0)) * $Ms::Tile, 2 * $MsN::Band,
         (getWord(%b, 3) - getWord(%b, 2)) * $Ms::Tile);
}

function msnArt(%group, %data, %position, %scale)
{
   %obj = new StaticShape()
   {
      dataBlock = %data;
      position = %position;
      scale = %scale;
   };
   %group.add(%obj);
   return %obj;
}

function msnPanel(%group, %data, %x, %y, %z, %w, %h)
{
   %panel = new ForceFieldBare()
   {
      dataBlock = %data;
      position = %x SPC %y SPC %z;
      scale = %w SPC 0.06 SPC %h;
   };
   %group.add(%panel);
   return %panel;
}

function msnPrepareArt()
{
   %data = MsBackdropOutside;
   if ($Ms::Backdrop $= "water")
      %data = MsBackdropWater;
   else if ($Ms::Backdrop $= "underground" || $Ms::Backdrop $= "castle")
      %data = MsBackdropUnderground;
   msnPanel(MissionCleanup, %data, -70, 16, $Ms::Base - 60, $Ms::End * $Ms::Tile + 140, 138);

   // The scripted comparison mode keeps the mission's fixed scenery.
   %i = 0;
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      if (getWord($Ms::Box[%k], 5) $= "")
         continue;
      %art = nameToID("MsBlock" @ %i);
      %badge = nameToID("MsBadge" @ %i);
      if (isObject(%art))
         %art.delete();
      if (isObject(%badge))
         %badge.delete();
      %i++;
   }
}

function msnBrickFinish()
{
   switch$ ($Ms::Backdrop)
   {
      case "underground": return MsBrickSlate;
      case "water": return MsBrickTeal;
      case "castle": return MsBrickStone;
   }
   return MsBrickClay;
}

function msnBuildTile(%cl, %k)
{
   %b = $Ms::Box[%k];
   %kind = getWord(%b, 5);
   %x = (getWord(%b, 0) + 0.5) * $Ms::Tile;
   %z = $Ms::Base + getWord(%b, 2) * $Ms::Tile;
   %g = %cl.msGroup;
   if (!isObject(%cl.msnCollider[%k]))
      %cl.msnCollider[%k] = msnTileCollider(%g, %b);
   if (%kind $= "brick" && !isObject(%cl.msnArt[%k]))
   {
      %cl.msnArt[%k] = msnArt(%g, MsBrickArt, %x SPC 2.8 SPC %z, "0.448 0.76 1.14");
      %cl.msnTint[%k] = msnPanel(%g, msnBrickFinish(), %x - 1.05, 1.95, %z + 0.12, 2.10, 2.10);
   }
   if (%kind $= "reward")
   {
      if (!isObject(%cl.msnArt[%k]))
         %cl.msnArt[%k] = msnArt(%g, MsCacheArt, %x SPC 2.7 SPC %z, "2.10 1.65 2.24");
      if (!isObject(%cl.msnBadge[%k]))
         %cl.msnBadge[%k] = msnArt(%g, MsCacheLight, %x SPC 1.57 SPC (%z + 1.23), "1.22 0.55 1.22");
   }
}

function msnCourse(%group)
{
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      %b = $Ms::Box[%k];
      if (getWord(%b, 5) $= "")
         msnTileCollider(%group, %b);
   }
   // Invisible lane boundaries; the objects people see are stock scenery.
   msnCollider(%group, -1, $MsN::Band, $Ms::Base - 14, $Ms::End * $Ms::Tile + 2, 0.2, 34);
   msnCollider(%group, -1, -$MsN::Band - 0.2, $Ms::Base - 14, $Ms::End * $Ms::Tile + 2, 0.2, 34);
   // The intentional course pit stays lethal; the starting edge is not a pit.
   msnCollider(%group, -0.60, -$MsN::Band, $Ms::Base - 14, 0.20, 2 * $MsN::Band, 34);
}

function msnHud(%cl)
{
   if (%cl.msFinished)
      %msg = "COURSE CLEARED  |  Fire or Jet: replay";
   else if (%cl.msDead)
      %msg = "TRY AGAIN  |  Fire or Jet: restart";
   else
      %msg = "Hold Jump: higher  |  Jet: run  |  Fire: crouch  |  Wheel: zoom";
   bottomPrint(%cl, "MATRIX SIDE SCROLL  |  NATIVE PLAYER  |  COINS " @ %cl.msCoins NL %msg, 0, 2);
}

function msnReset(%cl)
{
   cancel(%cl.msnResetEvent);
   %cl.msnResetEvent = "";
   if (!$Ms::Active || !%cl.msSeated || !isObject(%cl.player) || !isObject(%cl.msRail))
      return;
   msReset(%cl, $Ms::Start);
   %cl.msnVZ = 0;
   %cl.msnJumpHeld = false;
   %cl.msnRise = false;
   %cl.msnMotionAt = getSimTime();
   %cl.msnRunHeld = false;
   if (isObject(%cl.msnEffects))
      %cl.msnEffects.delete();
   %cl.msnEffects = new SimGroup();
   %cl.msGroup.add(%cl.msnEffects);
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      %cl.msnBroken[%k] = false;
      if (getWord($Ms::Box[%k], 5) !$= "")
         msnBuildTile(%cl, %k);
   }
   %cl.msGround = false;
   %cl.msnDuck = false;
   %cl.player.setDataBlock(MsNativeRunner);
   arcadeActorSequence(%cl.player, "idle", "", 0);
   %cl.player.setTransform(($Ms::Start * $Ms::Tile) SPC $MsN::GuideY SPC ($Ms::Base + 0.10) SPC "0 0 1" SPC $MsN::Yaw);
   %cl.player.setVelocity("0 0 0");
   msnAttach(%cl);
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      %mob = %cl.msEnemy[%k];
      %mob.startFade(0, 0, false);
      %mob.setVelocity("0 0 0");
      %mob.setTransform((getWord($Ms::EnemyStarts, %k) * $Ms::Tile) SPC $MsN::GuideY SPC ($Ms::Base + 0.08) SPC "0 0 1 -1.5708");
      arcadeActorSequence(%mob, "idle", "", 0);
   }
   %cl.msCamWarps = 0;
   msView(%cl, true);
   msnHud(%cl);
}

function msnAttach(%cl)
{
   if (%cl.getControlObject() != %cl.msRail)
      %cl.setControlObject(%cl.msRail);
   if (%cl.msRail.getControlObject() != %cl.player)
      %cl.msRail.setControlObject(%cl.player);
}

// Trigger callbacks run inside the Player's move. Rewind only after that move
// finishes so it cannot continue collision processing from the old location.
function msnRequestReset(%cl)
{
   cancel(%cl.msnResetEvent);
   %cl.msnResetEvent = schedule(0, %cl, "msnReset", %cl);
}

function msnSeat(%cl)
{
   if (!$Ms::Active || !isObject(%cl.player) || %cl.msSeated || isObject($Ms::Seat))
      return;
   msnDatablocks();
   %g = new SimGroup();
   MissionCleanup.add(%g);
   %cl.msGroup = %g;
   msnCourse(%g);
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      %mob = new Player() { dataBlock = MsNativeMob; };
      %g.add(%mob);
      %cl.msEnemy[%k] = %mob;
   }
   msStartRail(%cl);
   %cl.msSeated = true;
   $Ms::Seat = %cl;
   msnReset(%cl);
   commandToClient(%cl, 'setHudMode', 'Standard');
   echo("SIDESCROLL SEAT: " @ %cl @ " native Player=" @ %cl.player @
      " input receiver=" @ %cl.msRail.getControlObject());
}

function msnTrigger(%cl, %trigger, %val)
{
   if (%cl.msDead || %cl.msFinished)
   {
      if (%val && (%trigger == 0 || %trigger == 3))
         msnRequestReset(%cl);
      return;
   }
   if (%trigger == 2)
      %cl.msnJumpHeld = %val;
   if (%trigger == 3)
   {
      if (%val && %cl.msnDuck && %cl.msGround)
         msnRequestReset(%cl);
      else
         %cl.msnRunHeld = %val;
   }
   if (%trigger == 0)
      %cl.msnDuck = %val;
}

function msnNativeEnemies(%cl, %oldX, %oldZ)
{
   %x = %cl.msX;
   %z = %cl.msZ;
   for (%k = 0; %k < getWordCount($Ms::EnemyStarts); %k++)
   {
      if (%cl.msEK[%k])
         continue;
      %mob = %cl.msEnemy[%k];
      %ex = getWord(%mob.getTransform(), 0) / $Ms::Tile;
      %left = %k == 0 ? 11 : 40.35;
      %right = %k == 0 ? 27.58 : 45.58;
      if ((!%cl.msEA[%k] && %ex < %cl.msCam + 10) ||
          (%cl.msEA[%k] && mAbs(%ex - %cl.msnGoal[%k]) < 0.5))
      {
         if (%cl.msEA[%k])
            %cl.msED[%k] = -%cl.msED[%k];
         %cl.msEA[%k] = true;
         %cl.msnGoal[%k] = %cl.msED[%k] < 0 ? %left : %right;
         %t = %mob.getTransform();
         %yaw = %cl.msED[%k] < 0 ? -1.5708 : 1.5708;
         %mob.setTransform(getWords(%t, 0, 2) SPC "0 0 1" SPC %yaw);
      }
      if (%cl.msEA[%k])
      {
         %mv = %mob.getVelocity();
         %mob.setVelocity((%cl.msED[%k] * 4.05) SPC 0 SPC getWord(%mv, 2));
         if (arcadeActorSequence(%mob, "loop", "run", 0))
            arcadeActorKeepLoop(%mob);
      }
      if (!%cl.msEA[%k])
         continue;
      // Sweep through the enemy's top so a fast fall cannot miss the stomp
      // just because it crossed the contact band between samples. The
      // padding covers the engine's native Player/Player collision skin.
      %top = (getWord(%mob.getTransform(), 2) - $Ms::Base + 1.42) / $Ms::Tile;
      %contact = %top + 0.12;
      %stomp = false;
      if (%oldZ >= %contact && %z < %contact)
      {
         %along = (%oldZ - %contact) / (%oldZ - %z);
         %hitX = %oldX + (%x - %oldX) * %along;
         %stomp = mAbs(%hitX - %ex) <= 0.65;
      }
      if (%stomp)
      {
         %cl.msEK[%k] = true;
         arcadeActorSequence(%mob, "idle", "", 0);
         %mob.startFade(0, 0, true);
         %mob.setTransform((192 + %k) SPC 5 SPC 334 SPC "0 0 1 0");
         %mob.setVelocity("0 0 0");
         %v = %cl.player.getVelocity();
         %cl.msnRise = false;
         %cl.player.setVelocity(getWord(%v, 0) SPC 0 SPC 21);
         echo("SIDESCROLL NATIVE STOMP: enemy " @ %k);
      }
      else if (mAbs(%x - %ex) <= 0.65 && %z < %top - 0.08 && %z > -0.35)
         %cl.msDead = true;
   }
}

function msnChipStep(%obj, %born, %x, %y, %z, %vx, %vz, %spin, %ms)
{
   if (!isObject(%obj))
      return;
   %t = (getSimTime() - %born) / 1000;
   if (%t >= %ms / 1000)
   {
      %obj.delete();
      return;
   }
   %obj.setTransform((%x + %vx * %t) SPC %y SPC (%z + %vz * %t - 20 * %t * %t)
                     SPC "0 1 0" SPC (%spin * %t));
   schedule(48, %obj, "msnChipStep", %obj, %born, %x, %y, %z, %vx, %vz, %spin, %ms);
}

function msnStrikeTile(%cl, %k)
{
   %b = $Ms::Box[%k];
   %x = (getWord(%b, 0) + 0.5) * $Ms::Tile;
   %z = $Ms::Base + getWord(%b, 2) * $Ms::Tile;
   if (getWord(%b, 5) $= "reward")
   {
      %cl.msUsed[%k] = true;
      %cl.msCoins++;
      %badge = %cl.msnBadge[%k];
      msnChipStep(%badge, getSimTime(), %x, 1.57, %z + 1.23, 0, 8, 9, 400);
      // The marker belongs to this run, not to the persistent block.
      %cl.msnEffects.add(%badge);
      %cl.msnBadge[%k] = "";
      return;
   }
   %cl.msnBroken[%k] = true;
   %obj = %cl.msnCollider[%k];
   %obj.delete();
   %cl.msnCollider[%k] = "";
   %obj = %cl.msnArt[%k];
   %obj.delete();
   %cl.msnArt[%k] = "";
   %obj = %cl.msnTint[%k];
   %obj.delete();
   %cl.msnTint[%k] = "";
   for (%i = 0; %i < 4; %i++)
   {
      %dir = (%i % 2) * 2 - 1;
      %px = %x + %dir * 0.55;
      %pz = %z + 0.35 + 0.32 * %i;
      %chip = msnArt(%cl.msnEffects, MsBrickArt, %px SPC 2.1 SPC %pz, "0.12 0.22 0.23");
      msnChipStep(%chip, getSimTime(), %px, 2.1, %pz, %dir * (2.5 + %i), 3 + %i, %dir * 10, 480);
   }
}

function msnHeadHit(%cl, %oldZ, %oldVZ, %vz)
{
   // The retail solver stops a fast upward sweep slightly short of the
   // ceiling. Require that sudden stop as well as underside proximity.
   if (%cl.msCrouched || %oldVZ - %vz < 7 || %oldVZ < 3 ||
       %vz > 0.5 || %cl.msZ < %oldZ - 0.015)
      return;
   %head = $Ms::Base + %cl.msZ * $Ms::Tile + $MsN::RunnerHeight;
   %oldHead = $Ms::Base + %oldZ * $Ms::Tile + $MsN::RunnerHeight;
   // The collision skin grows with the speed of the upward sweep. Without
   // a speed-scaled margin a fast jump stops but never activates the brick.
   %skin = msClamp(0.14 + 0.025 * %oldVZ, 0.24, 0.98);
   %pick = -1;
   %near = 999;
   for (%k = 0; %k < $Ms::BoxCount; %k++)
   {
      %b = $Ms::Box[%k];
      if (getWord(%b, 5) $= "" || %cl.msnBroken[%k] || %cl.msUsed[%k] ||
          !isObject(%cl.msnCollider[%k]))
         continue;
      %left = getWord(%b, 0);
      %bottom = $Ms::Base + getWord(%b, 2) * $Ms::Tile;
      %dist = mAbs(%cl.msX - (%left + 0.5));
      if (%dist >= 0.5 + 0.55 / $Ms::Tile || %dist >= %near ||
          %head < %bottom - %skin || %head > %bottom + 0.04 ||
          %oldHead > %bottom + 0.04 || %oldHead + %oldVZ * 0.096 < %bottom - 0.1)
         continue;
      %pick = %k;
      %near = %dist;
   }
   if (%pick >= 0)
      msnStrikeTile(%cl, %pick);
}

function msnNearSupport(%cl)
{
   for (%i = 0; %i < $Ms::BoxCount; %i++)
   {
      %b = $Ms::Box[%i];
      if (!%cl.msnBroken[%i] && mAbs(%cl.msZ - getWord(%b, 3)) < 0.09 &&
          %cl.msX + 0.55 / $Ms::Tile > getWord(%b, 0) &&
          %cl.msX - 0.55 / $Ms::Tile < getWord(%b, 1))
         return true;
   }
   return false;
}

function msnMotion(%cl, %v, %oldZ, %oldVZ, %wasGround, %dt, %axis)
{
   %pl = %cl.player;
   %vx = getWord(%v, 0);
   %vz = getWord(%v, 2);
   if (%cl.msGround || %vz <= 0)
      %cl.msnRise = false;
   if (%wasGround && %vz > 5 && %oldVZ < 0.5)
   {
      %cl.msnRise = true;
      %cl.msnTakeoffZ = %oldZ;
   }
   %newZ = %vz;
   if (%cl.msnRise && !%cl.msnJumpHeld && %cl.msZ - %cl.msnTakeoffZ >= 0.33)
   {
      %newZ = msMin(%vz, 10.5);
      %cl.msnRise = false;
   }
   // Add fall acceleration only while clear of a supporting surface.
   // Leaving the retail floor solver at its original gravity keeps its
   // contact detection (and hence native takeoff and ground control) intact.
   if (!%cl.msGround && (%vz > 0 || !msnNearSupport(%cl)))
   {
      %gravity = %vz > 0 ? $MsN::RiseGravityAdd : $MsN::FallGravityAdd;
      %newZ -= %gravity * %dt;
   }
   %newX = %vx;
   if (!%cl.msGround && mAbs(%axis) > 0.05)
   {
      %cap = %pl.getDataBlock() == MsNativeRun ? $MsN::RunSpeed : $MsN::WalkSpeed;
      // Only change X, keep momentum with no input, and brake/reverse
      // gradually. The native Player still resolves the pipe and floor.
      %newX = msToward(%vx, %axis * %cap, 20.0 * %dt);
   }
   if (mAbs(%newX - %vx) > 0.01 || mAbs(%newZ - %vz) > 0.01)
      %pl.setVelocity(%newX SPC getWord(%v, 1) SPC %newZ);
}

function msnTick(%cl)
{
   %pl = %cl.player;
   if (!isObject(%pl) || !isObject(%cl.msRail))
      return;
   msnAttach(%cl);
   if (%cl.msFinished || %cl.msDead)
   {
      %pl.setVelocity("0 0 0");
      msView(%cl, false);
      return;
   }
   %t = %pl.getTransform();
   %v = %pl.getVelocity();
   %oldX = %cl.msX;
   %oldZ = %cl.msZ;
   %oldVZ = %cl.msnVZ;
   %wasGround = %cl.msGround;
   %now = getSimTime();
   %dt = msClamp((%now - %cl.msnMotionAt) / 1000, 0.0, 0.096);
   %cl.msnMotionAt = %now;
   %cl.msnVZ = getWord(%v, 2);
   %cl.msX = getWord(%t, 0) / $Ms::Tile;
   %cl.msZ = (getWord(%t, 2) - $Ms::Base) / $Ms::Tile;
   %cl.msGround = mAbs(%cl.msnVZ) < 0.15 && msnNearSupport(%cl);
   %axis = 0;
   if ($T2Launch::ArcadeMove)
   {
      %move = %pl.t2launch_getArcadeMove();
      %axis = getWord(%move, 0);
      %cl.msnJumpHeld = getWord(%move, 1);
      %cl.msnRunHeld = getWord(%move, 2);
   }
   if (!%cl.msnJumped && %cl.msZ > 1.1)
   {
      %cl.msnJumped = true;
      echo("SIDESCROLL NATIVE INPUT: stock jump raised connected Player; lane y=" @ getWord(%t, 1));
   }
   if (!%cl.msnMoved && %cl.msX > $Ms::Start + 1.0)
   {
      %cl.msnMoved = true;
      echo("SIDESCROLL NATIVE INPUT: connected Player moved itself on the plane");
   }
   %yaw = getWord(%t, 6) * getWord(%t, 5);
   if (mAbs(%yaw - $MsN::Yaw) > 0.12 && mAbs(%yaw - $MsN::Yaw + 6.283185) > 0.12)
   {
      %pl.setTransform(getWords(%t, 0, 2) SPC "0 0 1" SPC $MsN::Yaw);
      %pl.setVelocity(getWord(%v, 0) SPC 0 SPC getWord(%v, 2));
   }
   if (%cl.msnDuck && %cl.msGround && !%cl.msCrouched)
   {
      %cl.msCrouched = true;
      %cl.player.setDataBlock(MsNativeDuck);
      if (!arcadeActorSequence(%pl, "hold", "ski", 0))
         arcadeActorSequence(%pl, "hold", "sitting", 0);
      echo("SIDESCROLL NATIVE POSE: connected Player crouched");
   }
   else if (!%cl.msnDuck && %cl.msCrouched && msCanStand(%cl))
   {
      %cl.msCrouched = false;
      %cl.player.setDataBlock(%cl.msnRunHeld ? MsNativeRun : MsNativeRunner);
      arcadeActorSequence(%pl, "idle", "", 0);
   }
   else if (%cl.msGround && !%cl.msCrouched)
   {
      %armor = %cl.msnRunHeld ? MsNativeRun : MsNativeRunner;
      if (%pl.getDataBlock() != %armor)
         %pl.setDataBlock(%armor);
   }
   %next = msClamp(%cl.msX + 3.4, 8, $Ms::End - 7.5);
   if (%next > %cl.msCam)
      %cl.msCam = msToward(%cl.msCam, %next, 10.5 * 0.032);
   msView(%cl, false);
   %coins = %cl.msCoins;
   msnHeadHit(%cl, %oldZ, %oldVZ, %cl.msnVZ);
   msnMotion(%cl, %pl.getVelocity(), %oldZ, %oldVZ, %wasGround, %dt, %axis);
   msnNativeEnemies(%cl, %oldX, %oldZ);
   if (%cl.msZ < -3.4)
      %cl.msDead = true;
   if (%cl.msX >= $Ms::Finish && %cl.msGround && !%cl.msDead)
      %cl.msFinished = true;
   if (%cl.msDead)
   {
      %pl.setVelocity("0 0 0");
      arcadeActorSequence(%pl, "hold", "death1", 0);
   }
   if (%cl.msDead || %cl.msFinished || %coins != %cl.msCoins)
      msnHud(%cl);
}
