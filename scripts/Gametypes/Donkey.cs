// Donkey: server-side ruleset for the MatrixDonkey mission, a barrel-and-ladder climbing game built from real game models:
// cargo containers for the girders, poles for the ladders, a heavy Bioderm carrying a mortar as the brute, a small human as
// the climber, a human captive at the top, and round grenade shells with a fire on them for the barrels. The first stage's
// girders, ladders and drum are TSStatic shapes in the mission file (scripts/Matrix/tools/make_donkey_mis.py writes it);
// the later stages are built the same way at run time, one stage per board at a time, a stage height above the first. The
// people are standalone players of the stock armors. The barrels are static shapes of a shape datablock defined here
// (DkBomb, the stock grenade shell), which needs retroRefreshCrc() from Retro.cs: the server's CRC challenge is computed
// before the script runs, so without the refresh every client is dropped a few seconds after joining. A particle emitter
// cannot be moved once a client has it, so each barrel's fire (and each fireball) is a short-lived emitter created at its
// spot every few tens of milliseconds. A pale force-field backdrop makes the dark models stand out. The climber's walk cycle
// is chosen here, because nothing is solid under a standalone player and the engine would never pick one.
// Evaluated in memory by the t2launch hook (server.gametype_script, after Retro.cs); clients download nothing.
// The package is active only while $CurrentMission is MatrixDonkey.
//
// Rules: climb six girders to the top, where the captive waits, while the brute at the top fires barrels down at you.
// Barrels roll along a girder, drop off its end (or through a gap) onto the one below, and sometimes take a ladder. A barrel
// that reaches the drum at the bottom lights it, and the drum lets out a blue fireball that wanders the girders and ladders.
// Jump a barrel or a fireball for 100; touch one and you lose a life, and so does falling through a gap. A shock lance hangs
// over two girders: jump up to take it, and for nine seconds it smashes what is in front of you (300 a barrel, 500 a
// fireball), but you cannot jump or climb while you hold it. Reaching the captive scores 1000 plus a bonus that shrinks
// while you climb, and takes you to the next stage, faster each time:
//   1 Barrel stack     the plain girders
//   2 Broken girders   gaps to jump (barrels drop through them), a fireball from the start
//   3 Crumbling girders the orange-faced sections give way under you a moment after you stand on them (back after a death)
// then round again. Three lives.
//
// Two players: the first two seats race on side-by-side boards in one shared view. Both boards get the same stage and the
// same barrels (thrown together, taking the same ladders); a death sends you back to the bottom with no life lost; the first
// to the captive takes the round, the first to $Dk::VsRounds rounds the match, and a new match starts. Each round is the
// next stage. Further players get solo boards beyond the pair, four boards in all; anyone past that watches with the stock
// free-fly camera and takes a board as soon as one is free.
//
// Controls (stock keybinds): strafe walks, forward / back climbs a ladder you are standing at, jump, jet or fire jumps.
// The view is a Retro.cs rail (retroAttachRail): the client looks through a hidden Player that takes no moves, and the
// seated player, parked out of sight, takes the keys, so neither the keys nor the mouse move the view. With the dedicated
// hook the keys come straight from the stock Move (t2launch_getArcadePad); presses arrive through Armor::onTrigger.
// Going to observer gives up the board. A top-10 table is kept in the server's prefs folder ($Dk::HighFile).

$Dk::Mission = "MatrixDonkey";
$Dk::Height = 32;
$Dk::Z0 = 300;                       // world height of the first stage's floor (the mission file's models)
$Dk::StageRise = 100;                // each later stage stands this much higher than the one before
$Dk::Stages = 3;
$Dk::Spacing = 40;                   // between boards
$Dk::Seats = 4;
$Dk::SeatOffset[0] = 0;  $Dk::SeatOffset[1] = 1;  $Dk::SeatOffset[2] = -1; $Dk::SeatOffset[3] = 2;
$Dk::Girders = 7;                    // 0 bottom .. 5 the brute's, 6 the captive's
$Dk::GirderGap = 4.6;                // height between girders
$Dk::GirderV0 = 1.0;                 // surface of the bottom girder
$Dk::Thick = 0.6;
$Dk::ManSize = 1.4;
$Dk::WalkSpeed = 6;
$Dk::ClimbSpeed = 4;
$Dk::JumpSecs = 0.7;
$Dk::JumpHeight = 2.6;
$Dk::FallG = 22;                     // gravity for the climber falling through a gap
$Dk::StandSlack = 0.3;               // the climber stands on a girder while his middle is this close to its end
$Dk::BarrelSize = 1.2;
$Dk::BarrelScale = 5;                // the grenade shell is a few centimetres across
$Dk::BarrelDrop = 0;                 // from the shell's origin to its middle
$Dk::BarrelSpeed = 5.5;
$Dk::BarrelFall = 22;                // gravity for a falling barrel
$Dk::MaxBarrels = 7;
$Dk::DrumU = -13.2;                  // the drum at the left end of the bottom girder
$Dk::MaxFire = 3;                    // fireballs per board
$Dk::FireSpeed = 2.2;
$Dk::FireClimb = 1.6;
$Dk::FireTurn = 0.15;                // chance per second that a fireball turns round
$Dk::FireLadder = 0.35;              // chance that a fireball takes a ladder it passes
$Dk::FireHeight = 0.6;               // a fireball's middle above the girder
$Dk::LanceMs = 9000;                 // how long the shock lance lasts
$Dk::LanceWarnMs = 2000;             // it flickers for this long before it runs out
$Dk::LanceLift = 2.2;                // it hangs this high over its girder: jump to take it
$Dk::LanceReach = 2.4;               // it smashes what is this close in front of the climber
$Dk::LanceScale = 1.3;
$Dk::CrumbleMs = 700;                // a crumbling section gives way after this long under the climber
$Dk::LadyLoopMs = 2400;              // the captive's wave is started again this often
$Dk::ManSlack = 0.3;                 // metres the climber may drift from where the game says he is before he is put back
$Dk::GravComp = 0;                   // gravity over one tick, added to his upward velocity (none: the board has a no-gravity zone)
$Dk::MuzzleU = -9.6;                 // where the brute's mortar points out, across from the centre line
$Dk::MuzzleV = 1.7;                  // and how far above the girder
$Dk::MuzzleUp = 3;                   // a barrel leaves the muzzle going up a little...
$Dk::MuzzleSpeed = 7;                // ...and forward
$Dk::SparkMs = 40;                   // a new flame puff behind each barrel this often
$Dk::SparkLifeMs = 60;               // and it burns this long
$Dk::LadderChance = 0.22;
$Dk::Lives = 3;
$Dk::RespawnMs = 1500;
$Dk::GameOverMs = 4500;
$Dk::WinMs = 2500;
$Dk::CamDist = 46;
$Dk::CamZShift = -0.5;
$Dk::VsCamDist = 52;                 // the shared race view, in front of the board plane (both boards fit)
$Dk::VsRounds = 3;                   // round wins that take a race match
$Dk::CountMs = 3000;                 // countdown before a race round
$Dk::RoundGapMs = 3500;              // pause after a race round
$Dk::ParkBack = 6;                   // seated players stand this far behind their view (out of sight, in scope)
$Dk::LadderY = 1.6;                  // the ladders stand just behind the walkway
$Dk::ManScale = 0.56;                // a human is 2.5 m tall
$Dk::ApeScale = 1.25;                // the heavy Bioderm is 3 m tall
$Dk::BackY = 4;                      // the backdrop sits well behind everything: a force field draws white where it is close in depth
                                     // to another one behind it
$Dk::TickMs = 32;
$Dk::Park = "0 -300 316";            // unused barrels and lances wait behind the camera: in scope (so the client has them) but out
                                     // of sight; far away they would never be sent
$Dk::HighFile = "prefs/dkHighScores.cs";   // the server's saved high-score table (in its prefs folder)
$Dk::HighCount = 10;

// ---------------------------------------------------------------------------------------------------------
// the stages: girders as sections (left end, right end, crumbles), ladders (lower girder, position), lance spots

function dkTables()
{
   for (%k = 0; %k < $Dk::Girders; %k++)
      $Dk::PV[%k] = $Dk::GirderV0 + %k * $Dk::GirderGap;

   // 1: the plain girders (these are the mission file's models: make_donkey_mis.py has the same numbers)
   dkStage(0, "BARREL STACK", 0);
   dkSeg(0, 0, -15, 15, 0);
   dkSeg(0, 1, -15, 11, 0);
   dkSeg(0, 2, -11, 15, 0);
   dkSeg(0, 3, -15, 11, 0);
   dkSeg(0, 4, -11, 15, 0);
   dkSeg(0, 5, -15, 11, 0);
   dkSeg(0, 6, -6, 2, 0);
   dkLad(0, 0, -9);  dkLad(0, 0, 4);
   dkLad(0, 1, -6);  dkLad(0, 1, 8);
   dkLad(0, 2, -7);  dkLad(0, 2, 4);
   dkLad(0, 3, -4);  dkLad(0, 3, 9);
   dkLad(0, 4, -8);  dkLad(0, 4, 6);
   dkLad(0, 5, -1);
   dkLanceSpot(0, 2, 11);
   dkLanceSpot(0, 4, 1);

   // 2: gaps of 2.5 m to jump; the left-hand way up needs a jump on girder 3
   dkStage(1, "BROKEN GIRDERS", 1);
   dkSeg(1, 0, -15, 15, 0);
   dkSeg(1, 1, -15, -4, 0);   dkSeg(1, 1, -1.5, 11, 0);
   dkSeg(1, 2, -11, 3, 0);    dkSeg(1, 2, 5.5, 15, 0);
   dkSeg(1, 3, -15, -6, 0);   dkSeg(1, 3, -3.5, 4, 0);   dkSeg(1, 3, 6.5, 11, 0);
   dkSeg(1, 4, -11, 0, 0);    dkSeg(1, 4, 2.5, 15, 0);
   dkSeg(1, 5, -15, 11, 0);
   dkSeg(1, 6, -6, 2, 0);
   dkLad(1, 0, -9);  dkLad(1, 0, 6);
   dkLad(1, 1, -7);  dkLad(1, 1, 9);
   dkLad(1, 2, -8);  dkLad(1, 2, 1);
   dkLad(1, 3, -1);  dkLad(1, 3, 9);
   dkLad(1, 4, -5);  dkLad(1, 4, 7);
   dkLad(1, 5, -1);
   dkLanceSpot(1, 1, -12);
   dkLanceSpot(1, 4, 10);

   // 3: whole girders, but the marked sections crumble
   dkStage(2, "CRUMBLING GIRDERS", 0);
   dkSeg(2, 0, -15, 15, 0);
   dkSeg(2, 1, -15, -5, 0);   dkSeg(2, 1, -5, 0, 1);     dkSeg(2, 1, 0, 11, 0);
   dkSeg(2, 2, -11, -2, 0);   dkSeg(2, 2, -2, 4, 1);     dkSeg(2, 2, 4, 15, 0);
   dkSeg(2, 3, -15, -6, 1);   dkSeg(2, 3, -6, 3, 0);     dkSeg(2, 3, 3, 11, 0);
   dkSeg(2, 4, -11, -3, 0);   dkSeg(2, 4, -3, 3, 1);     dkSeg(2, 4, 3, 15, 0);
   dkSeg(2, 5, -15, 11, 0);
   dkSeg(2, 6, -6, 2, 0);
   dkLad(2, 0, -9);  dkLad(2, 0, 5);
   dkLad(2, 1, -8);  dkLad(2, 1, 8);
   dkLad(2, 2, -4);  dkLad(2, 2, 10);
   dkLad(2, 3, -5);  dkLad(2, 3, 6);
   dkLad(2, 4, -7);  dkLad(2, 4, 9);
   dkLad(2, 5, -1);
   dkLanceSpot(2, 2, 12);
   dkLanceSpot(2, 3, 0);
}

function dkStage(%s, %name, %fires)
{
   $Dk::StageName[%s] = %name;
   $Dk::StageFires[%s] = %fires;
   $Dk::Ladders[%s] = 0;
   $Dk::Lances[%s] = 0;
   for (%k = 0; %k < $Dk::Girders; %k++)
      $Dk::SegN[%s, %k] = 0;
}

function dkSeg(%s, %k, %a, %b, %crumbles)
{
   %j = $Dk::SegN[%s, %k];
   $Dk::SegA[%s, %k, %j] = %a;
   $Dk::SegB[%s, %k, %j] = %b;
   $Dk::SegF[%s, %k, %j] = %crumbles;
   $Dk::SegN[%s, %k] = %j + 1;
   // the girder's outer ends, where the climber meets a wall
   if (%j == 0 || %a < $Dk::PX0[%s, %k])
      $Dk::PX0[%s, %k] = %a;
   if (%j == 0 || %b > $Dk::PX1[%s, %k])
      $Dk::PX1[%s, %k] = %b;
}

function dkLad(%s, %k, %u)
{
   %j = $Dk::Ladders[%s];
   $Dk::LK[%s, %j] = %k;
   $Dk::LU[%s, %j] = %u;
   $Dk::Ladders[%s] = %j + 1;
}

function dkLanceSpot(%s, %k, %u)
{
   %i = $Dk::Lances[%s];
   $Dk::LanceK[%s, %i] = %k;
   $Dk::LanceU[%s, %i] = %u;
   $Dk::Lances[%s] = %i + 1;
}

// the section of girder %k under %u on this client's board (counting only sections still standing), or -1
function dkFloorAt(%cl, %k, %u, %slack)
{
   %s = %cl.dkStage;
   %seat = %cl.dkSeat;
   for (%j = 0; %j < $Dk::SegN[%s, %k]; %j++)
      if ($Dk::SegOn[%seat, %k, %j] && %u >= $Dk::SegA[%s, %k, %j] - %slack && %u <= $Dk::SegB[%s, %k, %j] + %slack)
         return %j;
   return -1;
}

// the girder something falling from girder %k at %u lands on (the bottom one runs the whole width)
function dkLandLevel(%cl, %k, %u)
{
   for (%kk = %k - 1; %kk > 0; %kk--)
      if (dkFloorAt(%cl, %kk, %u, 0) >= 0)
         return %kk;
   return 0;
}

// the ladder from girder %k (going up) that is within %tol of %u, or -1
function dkLadderUp(%cl, %k, %u, %tol)
{
   %s = %cl.dkStage;
   for (%j = 0; %j < $Dk::Ladders[%s]; %j++)
      if ($Dk::LK[%s, %j] == %k && mAbs($Dk::LU[%s, %j] - %u) <= %tol)
         return %j;
   return -1;
}

// where the climber meets a wall on girder %k
function dkWallLo(%cl, %k)
{
   %x0 = $Dk::PX0[%cl.dkStage, %k] + 0.7;
   if (%k == 5 && %x0 < -9)
      %x0 = -9;                                  // the brute's corner
   return %x0;
}

function dkWallHi(%cl, %k)
{
   return $Dk::PX1[%cl.dkStage, %k] - 0.7;
}

// ---------------------------------------------------------------------------------------------------------
// datablocks: deleted by DestroyServer, so defined at install and again after every CreateServer

function dkDatablocks()
{
   if (!isObject(DkBomb))
   {
      // the barrels are the grenade shell, a round dot from any side (an item cannot be tipped over, a static shape can); a new
      // shape datablock needs the server's CRC challenge recomputed or every client is dropped a few seconds later
      eval("datablock StaticShapeData(DkBomb) { shapeFile = \"grenade_projectile.dts\"; };");
      retroRefreshCrc();
   }
   // a short, dense flame: the stock debris fire, living a third as long and ejecting twice as often
   if (!isObject(DkFlame))
      eval("datablock ParticleData(DkFlame) : DebrisFireParticle { lifetimeMS = 100; sizes[0] = 0.6; sizes[1] = 1.1; sizes[2] = 0.6; };");
   if (!isObject(DkFlameEmitter))
      eval("datablock ParticleEmitterData(DkFlameEmitter) : DebrisFireEmitter { ejectionPeriodMS = 8; particles = \"DkFlame\"; };");
   // a fireball: a bigger flame, blue so it reads apart from the barrels
   if (!isObject(DkBlaze))
      eval("datablock ParticleData(DkBlaze) : DebrisFireParticle { lifetimeMS = 130; sizes[0] = 1.0; sizes[1] = 1.6; sizes[2] = 0.7;"
         @ " colors[0] = \"0.55 0.75 1.0 1.0\"; colors[1] = \"0.3 0.5 1.0 0.8\"; colors[2] = \"0.1 0.2 0.9 0.0\"; };");
   if (!isObject(DkBlazeEmitter))
      eval("datablock ParticleEmitterData(DkBlazeEmitter) : DebrisFireEmitter { ejectionPeriodMS = 6; particles = \"DkBlaze\"; };");
   // force fields (no shape file, so they are safe to define from a script): a pale backdrop so the dark models stand out,
   // and an orange face on the sections that crumble
   if (!isObject(DkBack))
      eval("datablock ForceFieldBareData(DkBack) : defaultForceFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0; color = \"0.72 0.8 0.95\"; baseTranslucency = 0.22;"
         @ " needsNoPower = true; };");
   if (!isObject(DkCrack))
      eval("datablock ForceFieldBareData(DkCrack) : defaultForceFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0; color = \"1.0 0.45 0.1\"; baseTranslucency = 0.55;"
         @ " needsNoPower = true; };");
}

function dkField(%db, %x, %y, %z, %sx, %sy, %sz)
{
   return new ForceFieldBare() {
      dataBlock = %db;
      position = %x SPC %y SPC %z;
      rotation = "1 0 0 0";
      scale = %sx SPC %sy SPC %sz;
   };
}

function dkPurgeZones()
{
   %z = nameToID("MissionCleanup/PZones");
   if (%z > 0)
      %z.delete();
}

// a player model standing still: %armor on %x %y %z, scaled, facing along %yaw
function dkActor(%armor, %scale, %x, %y, %z, %yaw)
{
   %p = new Player() {
      dataBlock = %armor;
   };
   %p.setScale(%scale SPC %scale SPC %scale);
   %p.setTransform(%x SPC %y SPC %z SPC "0 0 1" SPC %yaw);
   %p.setVelocity("0 0 0");
   return %p;
}

// a stock model placed at run time (no datablock, like the mission file's)
function dkStatic(%g, %shape, %x, %y, %z, %rot, %sx, %sy, %sz)
{
   %o = new TSStatic() {
      shapeName = %shape;
      position = %x SPC %y SPC %z;
      rotation = %rot;
      scale = %sx SPC %sy SPC %sz;
   };
   %g.add(%o);
   return %o;
}

// ---------------------------------------------------------------------------------------------------------
// geometry: (u, v) = across from the centre line, and up from the stage's floor

function dkBoardX(%seat)
{
   return $Dk::SeatOffset[%seat] * $Dk::Spacing;
}

function dkStageZ(%s)
{
   return $Dk::Z0 + %s * $Dk::StageRise;
}

function dkZ0(%cl)
{
   return dkStageZ(%cl.dkStage);
}

function dkPark(%obj)
{
   %obj.setTransform($Dk::Park);
}

function dkFreeSeat()
{
   for (%s = 0; %s < $Dk::Seats; %s++)
   {
      %used = false;
      for (%i = 0; %i < ClientGroup.getCount(); %i++)
         if (ClientGroup.getObject(%i).dkSeat $= %s)
            %used = true;
      if (!%used)
         return %s;
   }
   return "";
}

// the view: the client's own board, or the middle of the pair in a race (the two rails stand a little apart so they do not
// push each other). The seated player is parked out of sight behind it. The backdrop is lined up with the view.
function dkView(%cl)
{
   %seat = %cl.dkSeat;
   %z = dkZ0(%cl) + $Dk::Height / 2 + $Dk::CamZShift;
   if (dkVsOpp(%cl) !$= "")
   {
      %x = (dkBoardX(0) + dkBoardX(1)) / 2;
      %dist = $Dk::VsCamDist;
      %y = 0 - %dist - %seat * 2;
   }
   else
   {
      %x = dkBoardX(%seat);
      %dist = $Dk::CamDist;
      %y = 0 - %dist;
   }
   %a = %x SPC %y SPC %z;
   if (%a $= %cl.dkViewAt && isObject(%cl.retroRail))
      return;
   %cl.dkViewAt = %a;
   retroAttachRail(%cl, %x, %y, %z, %x + %seat * 3, %y - $Dk::ParkBack - %seat * 3, %z);
   dkBackdrop(%cl, %x, 0 - %y);
}

// one pale panel behind the board, scaled up about the view to line up with it
function dkBackdrop(%cl, %camX, %dist)
{
   if (isObject(%cl.dkBack))
      %cl.dkBack.delete();
   %bx = dkBoardX(%cl.dkSeat);
   %k = (%dist + $Dk::BackY + 0.25) / (%dist - 1);
   %vc = $Dk::Height / 2 + $Dk::CamZShift;
   %cl.dkBack = dkField(DkBack, %camX + (%bx - 16 - %camX) * %k, $Dk::BackY, dkZ0(%cl) + %vc + (-1 - %vc) * %k, 32 * %k, 0.5, 34 * %k);
   %cl.dkGroup.add(%cl.dkBack);
   dkPurgeZones();
}

// ---------------------------------------------------------------------------------------------------------
// one board

function dkMakeBoard(%cl)
{
   %seat = %cl.dkSeat;
   %g = new SimGroup();
   MissionCleanup.add(%g);
   %cl.dkGroup = %g;
   %bx = dkBoardX(%seat);
   %z = dkStageZ(0);
   // the stage's models come from the mission file (or dkBuildStage); only the people are made here, from the stock armors
   %cl.dkApe = dkActor("HeavyMaleBiodermArmor", $Dk::ApeScale, %bx - 12, 0, %z + $Dk::PV[5] + 0.05, 1.5708);
   %g.add(%cl.dkApe);
   // the brute carries a mortar and fires the barrels with it (no ammo, so the weapon never shoots a real shell)
   %cl.dkApe.mountImage(MortarImage, 0);
   %cl.dkLady = dkActor("MediumFemaleHumanArmor", $Dk::ManScale, %bx - 3, 0, %z + $Dk::PV[6] + 0.05, 1.5708);
   %g.add(%cl.dkLady);
   %cl.dkMan = dkActor("MediumMaleHumanArmor", $Dk::ManScale, %bx - 5, 0, %z + $Dk::PV[0] + 0.05, 1.5708);
   %g.add(%cl.dkMan);
   for (%i = 0; %i < $Dk::MaxBarrels; %i++)
   {
      %o = new StaticShape() {
         dataBlock = "DkBomb";
         position = $Dk::Park;
         rotation = "1 0 0 0";
      };
      %o.dkProp = true;
      %o.setScale($Dk::BarrelScale SPC $Dk::BarrelScale SPC $Dk::BarrelScale);
      %g.add(%o);
      $Dk::BObj[%seat, %i] = %o;
      $Dk::BOn[%seat, %i] = 0;
      dkPark(%o);
   }
   // the shock lances: the stock weapon item, spinning where it hangs (nobody picks it up: ItemData::onCollision below)
   for (%i = 0; %i < 2; %i++)
   {
      %o = new Item() {
         dataBlock = ShockLance;
         position = $Dk::Park;
         rotation = "1 0 0 0";
         static = true;
         rotate = true;
      };
      %o.dkProp = true;
      %o.setScale($Dk::LanceScale SPC $Dk::LanceScale SPC $Dk::LanceScale);
      %g.add(%o);
      %cl.dkLanceObj[%i] = %o;
   }
   %cl.dkStage = "";
   %cl.dkStageGroup = "";
   %cl.dkViewAt = "";
}

// move a board to stage %s: build its models (the first stage's are in the mission file), and move the people, the
// no-gravity zone, the view and the backdrop up to it
function dkSetStage(%cl, %s)
{
   if (%cl.dkStage $= %s)
   {
      dkView(%cl);
      return;
   }
   %cl.dkStage = %s;
   dkBuildStage(%cl);
   %bx = dkBoardX(%cl.dkSeat);
   %z = dkZ0(%cl);
   %cl.dkApe.setTransform((%bx - 12) SPC 0 SPC (%z + $Dk::PV[5] + 0.05) SPC "0 0 1 1.5708");
   %cl.dkLady.setTransform((%bx - 3) SPC 0 SPC (%z + $Dk::PV[6] + 0.05) SPC "0 0 1 1.5708");
   // a zone with no gravity over the board: a client simulates a ghost player between server updates, and with nothing under
   // him the climber would sag and snap back with every update. The zone is a stock object (the force fields make them too).
   if (isObject(%cl.dkZone))
      %cl.dkZone.delete();
   %cl.dkZone = new PhysicalZone() {
      position = (%bx - 16) SPC -3 SPC (%z - 2);
      rotation = "1 0 0 0";
      scale = "32 6 40";
      polyhedron = "0.000000 1.0000000 0.0000000 1.0000000 0.0000000 0.0000000 0.0000000 -1.0000000 0.0000000 0.0000000 0.0000000 1.0000000";
      velocityMod = 1.0;
      gravityMod = 0.0;
      appliedForce = "0 0 0";
   };
   %cl.dkGroup.add(%cl.dkZone);
   %cl.dkViewAt = "";
   dkView(%cl);
}

// every section standing again; for a built stage, its models made
function dkBuildStage(%cl)
{
   %seat = %cl.dkSeat;
   %s = %cl.dkStage;
   if (isObject(%cl.dkStageGroup))
      %cl.dkStageGroup.delete();
   %cl.dkStageGroup = "";
   for (%k = 0; %k < $Dk::Girders; %k++)
      for (%j = 0; %j < $Dk::SegN[%s, %k]; %j++)
      {
         $Dk::SegOn[%seat, %k, %j] = 1;
         $Dk::SegLoad[%seat, %k, %j] = 0;
      }
   if (%s == 0)
      return;
   %g = new SimGroup();
   %cl.dkGroup.add(%g);
   %cl.dkStageGroup = %g;
   %bx = dkBoardX(%seat);
   %z = dkZ0(%cl);
   for (%k = 0; %k < $Dk::Girders; %k++)
      for (%j = 0; %j < $Dk::SegN[%s, %k]; %j++)
         dkMakeSeg(%cl, %k, %j);
   // the ladders, as the mission file's: two poles (21 tall, 1.5 across) and three rungs, each two halves of a pole lying on
   // its side, turned opposite ways to meet in the middle
   %h = $Dk::GirderGap - $Dk::Thick;
   for (%j = 0; %j < $Dk::Ladders[%s]; %j++)
   {
      %x = %bx + $Dk::LU[%s, %j];
      %z0 = %z + $Dk::PV[$Dk::LK[%s, %j]];
      dkStatic(%g, "silver_pole.dts", %x - 0.55, $Dk::LadderY, %z0, "1 0 0 0", 0.1, 0.1, %h / 21);
      dkStatic(%g, "silver_pole.dts", %x + 0.55, $Dk::LadderY, %z0, "1 0 0 0", 0.1, 0.1, %h / 21);
      for (%r = 1; %r <= 3; %r++)
      {
         dkStatic(%g, "silver_pole.dts", %x, $Dk::LadderY, %z0 + %r * %h / 4, "0 1 0 90", 0.07, 0.07, 0.55 / 21);
         dkStatic(%g, "silver_pole.dts", %x, $Dk::LadderY, %z0 + %r * %h / 4, "0 1 0 -90", 0.07, 0.07, 0.55 / 21);
      }
   }
   dkStatic(%g, "stackable2m.dts", %bx + $Dk::DrumU, 0, %z + $Dk::GirderV0, "1 0 0 0", 1.4, 1.4, 1.5);
}

// one girder section: a cargo container (5.1 x 2.1 x 2.05, origin at the bottom centre) stretched out and flattened, with an
// orange face if it crumbles
function dkMakeSeg(%cl, %k, %j)
{
   %seat = %cl.dkSeat;
   %s = %cl.dkStage;
   %a = $Dk::SegA[%s, %k, %j];
   %b = $Dk::SegB[%s, %k, %j];
   %bx = dkBoardX(%seat);
   %top = dkZ0(%cl) + $Dk::PV[%k];
   $Dk::SegObj[%seat, %k, %j] = dkStatic(%cl.dkStageGroup, "stackable1l.dts", %bx + (%a + %b) / 2, 0, %top - $Dk::Thick, "1 0 0 0",
      (%b - %a) / 5.1, 1, $Dk::Thick / 2.05);
   $Dk::SegMark[%seat, %k, %j] = "";
   if ($Dk::SegF[%s, %k, %j])
   {
      %m = dkField(DkCrack, %bx + %a + 0.1, -1.12, %top - $Dk::Thick - 0.02, %b - %a - 0.2, 0.06, $Dk::Thick + 0.06);
      %cl.dkStageGroup.add(%m);
      $Dk::SegMark[%seat, %k, %j] = %m;
      dkPurgeZones();
   }
}

// a section gives way
function dkCrumble(%cl, %k, %j)
{
   %seat = %cl.dkSeat;
   %s = %cl.dkStage;
   $Dk::SegOn[%seat, %k, %j] = 0;
   if (isObject($Dk::SegObj[%seat, %k, %j]))
      $Dk::SegObj[%seat, %k, %j].delete();
   if (isObject($Dk::SegMark[%seat, %k, %j]))
      $Dk::SegMark[%seat, %k, %j].delete();
   $Dk::SegObj[%seat, %k, %j] = "";
   $Dk::SegMark[%seat, %k, %j] = "";
   %bx = dkBoardX(%seat);
   %z = dkZ0(%cl) + $Dk::PV[%k] - $Dk::Thick / 2;
   %a = $Dk::SegA[%s, %k, %j];
   %b = $Dk::SegB[%s, %k, %j];
   for (%f = 0; %f <= 4; %f++)
      dkSpark(%bx + %a + (%b - %a) * %f / 4, %z);
}

// the sections that crumbled stand again
function dkRestoreSegs(%cl)
{
   %seat = %cl.dkSeat;
   %s = %cl.dkStage;
   for (%k = 0; %k < $Dk::Girders; %k++)
      for (%j = 0; %j < $Dk::SegN[%s, %k]; %j++)
      {
         $Dk::SegLoad[%seat, %k, %j] = 0;
         if (!$Dk::SegOn[%seat, %k, %j])
         {
            $Dk::SegOn[%seat, %k, %j] = 1;
            if (%s > 0)
               dkMakeSeg(%cl, %k, %j);
         }
      }
}

// a barrel's shape and flame at (%u, %v): lying along the girder, or nose down while it falls or climbs down
function dkPlaceBarrel(%cl, %i, %u, %v, %dir, %falling)
{
   %seat = %cl.dkSeat;
   %x = dkBoardX(%seat) + %u;
   %z = dkZ0(%cl) + %v - $Dk::BarrelDrop;
   %o = $Dk::BObj[%seat, %i];
   // the shell's nose is its +y: rolling it points the way it travels, falling it points down (this engine's angles turn the
   // other way round: +90 degrees about z faces right, about x it points the nose down)
   if (%falling)
      %o.setTransform(%x SPC 0 SPC %z SPC "1 0 0 1.5708");
   else if (%dir > 0)
      %o.setTransform(%x SPC 0 SPC %z SPC "0 0 1 1.5708");
   else
      %o.setTransform(%x SPC 0 SPC %z SPC "0 0 1 -1.5708");
   // the flame, on the bomb itself: a particle emitter cannot be moved once a client has it, so a short-lived one is created at
   // the bomb every so often (a little ahead of it, as the bomb moves while the emitter lives) and deletes itself
   %now = getSimTime();
   if (%now >= $Dk::BSpark[%seat, %i])
   {
      $Dk::BSpark[%seat, %i] = %now + $Dk::SparkMs;
      if (%falling)
         dkSpark(%x, %z - 0.3);
      else
         dkSpark(%x + %dir * 0.3, %z);
   }
}

function dkPuff(%emitter, %x, %z, %lifeMs)
{
   %e = new ParticleEmissionDummy() {
      dataBlock = "defaultEmissionDummy";
      emitter = %emitter;
      position = %x SPC -0.3 SPC %z;
      rotation = "1 0 0 0";
      scale = "1 1 1";
   };
   MissionCleanup.add(%e);
   %e.schedule(%lifeMs, "delete");
}

function dkSpark(%x, %z)
{
   dkPuff("DkFlameEmitter", %x, %z, $Dk::SparkLifeMs);
}

function dkParkBarrel(%cl, %i)
{
   $Dk::BOn[%cl.dkSeat, %i] = 0;
   dkPark($Dk::BObj[%cl.dkSeat, %i]);
}

// the climber's model at his position, moving at the velocity that makes it run, climb or fall
function dkPlaceMan(%cl)
{
   %feet = %cl.dkMV - $Dk::ManSize / 2;
   %yaw = 1.5708;                       // this engine turns the other way round: +90 degrees faces right
   if (%cl.dkFace < 0)
      %yaw = -1.5708;
   if (%cl.dkMode $= "climb")
      %yaw = 0;
   // The engine moves him by his velocity, which a client interpolates smoothly; a teleport every tick would make it snap
   // instead. So he is only placed when he turns, when he is sent back to the start, or when he has drifted off the spot he
   // should be at (nothing is solid under him, so gravity is cancelled in the velocity below).
   %gx = dkBoardX(%cl.dkSeat) + %cl.dkU;
   %gz = dkZ0(%cl) + %feet + 0.03;
   %t = %cl.dkMan.getTransform();
   if (%cl.dkYaw !$= %yaw || mAbs(getWord(%t, 0) - %gx) > $Dk::ManSlack || mAbs(getWord(%t, 2) - %gz) > $Dk::ManSlack)
   {
      %cl.dkMan.setTransform(%gx SPC 0 SPC %gz SPC "0 0 1" SPC %yaw);
      %cl.dkYaw = %yaw;
   }
   %cl.dkMan.setVelocity(%cl.dkVX SPC 0 SPC (%cl.dkVZ + $Dk::GravComp));
   // a standalone player has nothing solid under it, so the engine never picks a walk cycle, and its own thread would not
   // stride even when set by name. A script thread (slot 0) plays the run cycle at full speed whatever the velocity is.
   %anim = "root";
   if (%cl.dkMode $= "jump" || %cl.dkVX != 0 || %cl.dkVZ != 0)
      %anim = "run";
   if (%anim !$= %cl.dkAnim)
   {
      %cl.dkAnim = %anim;
      if (%anim $= "run")
         %cl.dkMan.playThread(0, "run");
      else
         %cl.dkMan.stopThread(0);
   }
   if (%anim $= "run" && isFunction("arcadeActorKeepLoop"))
      arcadeActorKeepLoop(%cl.dkMan);
}

// ---------------------------------------------------------------------------------------------------------
// the game

function dkStartGame(%cl)
{
   %cl.dkScore = 0;
   %cl.dkLives = $Dk::Lives;
   %cl.dkLevel = 1;
   %cl.dkRecorded = false;
   dkNewLevel(%cl);
}

// the stage for the current level: 1 2 3 1 2 3 ...
function dkNewLevel(%cl)
{
   dkSetStage(%cl, (%cl.dkLevel - 1) % $Dk::Stages);
   %cl.dkBonus = 3000;
   %cl.dkBonusAt = getSimTime() + 1500;
   dkRespawn(%cl);
   %cl.dkState = "play";
   dkHud(%cl);
}

// the climber back at the start; the barrels, fireballs and lance cleared, the crumbled sections standing again
function dkRespawn(%cl)
{
   %seat = %cl.dkSeat;
   %now = getSimTime();
   for (%i = 0; %i < $Dk::MaxBarrels; %i++)
      dkParkBarrel(%cl, %i);
   for (%f = 0; %f < $Dk::MaxFire; %f++)
      $Dk::FOn[%seat, %f] = 0;
   %cl.dkDrumLit = false;
   %cl.dkFirePending = $Dk::StageFires[%cl.dkStage];
   %cl.dkFireAt = %now + 2500;
   dkRestoreSegs(%cl);
   dkLanceDrop(%cl);
   for (%i = 0; %i < 2; %i++)
   {
      %cl.dkLanceTaken[%i] = false;
      %o = %cl.dkLanceObj[%i];
      if (%i < $Dk::Lances[%cl.dkStage])
      {
         %k = $Dk::LanceK[%cl.dkStage, %i];
         %o.setTransform((dkBoardX(%seat) + $Dk::LanceU[%cl.dkStage, %i]) SPC 0 SPC (dkZ0(%cl) + $Dk::PV[%k] + $Dk::LanceLift - 0.5) SPC "1 0 0 0");
      }
      else
         dkPark(%o);
   }
   %cl.dkU = -5;
   %cl.dkFace = 1;
   %cl.dkVX = 0;
   %cl.dkVZ = 0;
   %cl.dkPl = 0;
   %cl.dkMode = "ground";
   %cl.dkMV = $Dk::PV[0] + $Dk::ManSize / 2;
   %cl.dkAnim = "";
   %cl.dkYaw = "";
   %cl.dkMan.stopThread(0);
   %cl.dkMan.setActionThread("root", false, false);        // lets go of the held death pose
   dkPlaceMan(%cl);
   %cl.dkJump = false;
   %cl.dkThrowAt = %now + 1800;
}

function dkHud(%cl)
{
   %opp = dkVsOpp(%cl);
   if (%opp !$= "")
   {
      %lance = "";
      if (%cl.dkLanceUntil > getSimTime())
         %lance = "    LANCE " @ mCeil((%cl.dkLanceUntil - getSimTime()) / 1000);
      bottomPrint(%cl, "RACE  " @ $Dk::StageName[%cl.dkStage] @ "    YOU " @ %cl.dkWins @ " - " @ %opp.dkWins @ " " @ %opp.nameBase
         @ "    SCORE " @ %cl.dkScore @ "    BONUS " @ %cl.dkBonus @ %lance, 0, 1);
      return;
   }
   if (%cl.dkState $= "over")
   {
      bottomPrint(%cl, "GAME OVER    SCORE " @ %cl.dkScore, 0, 1);
      return;
   }
   if (%cl.dkState $= "win")
   {
      bottomPrint(%cl, "RESCUED!    BONUS " @ %cl.dkBonus @ "    SCORE " @ %cl.dkScore, 0, 1);
      return;
   }
   %lance = "";
   if (%cl.dkLanceUntil > getSimTime())
      %lance = "    LANCE " @ mCeil((%cl.dkLanceUntil - getSimTime()) / 1000);
   bottomPrint(%cl, $Dk::StageName[%cl.dkStage] @ "    SCORE " @ %cl.dkScore @ "    LIVES " @ %cl.dkLives @ "    LEVEL " @ %cl.dkLevel
      @ "    BONUS " @ %cl.dkBonus @ %lance @ "    HIGH " @ dkHighBest(), 0, 1);
}

function dkDie(%cl)
{
   if (%cl.dkState !$= "play")
      return;
   %cl.dkVX = 0;
   %cl.dkVZ = 0;
   dkLanceDrop(%cl);
   %cl.dkMan.setVelocity("0 0 0");
   %cl.dkMan.setActionThread("death1", true);
   if (dkVsOpp(%cl) !$= "")
   {
      // a race: back to the bottom, no life lost
      %cl.dkState = "dead";
      %cl.dkRespawnAt = getSimTime() + $Dk::RespawnMs;
      return;
   }
   %cl.dkLives--;
   if (%cl.dkLives <= 0)
   {
      %cl.dkState = "over";
      %cl.dkOverAt = getSimTime() + $Dk::GameOverMs;
      %rank = dkHighRecord(%cl);
      dkHighShow(%cl, %rank, $Dk::GameOverMs / 1000);
      messageAll('MsgDonkey', '\c1%1 is done (%2 points, level %3).', %cl.name, %cl.dkScore, %cl.dkLevel);
   }
   else
   {
      %cl.dkState = "dead";
      %cl.dkRespawnAt = getSimTime() + $Dk::RespawnMs;
   }
   dkHud(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// the climber: on a girder, on a ladder, in the air, or falling through a gap

function dkMan(%cl, %dt, %now)
{
   %m = %cl.dkPadMask;
   %walk = 0;
   if (%m & 4)
      %walk = -1;
   else if (%m & 8)
      %walk = 1;
   if (%walk != 0)
      %cl.dkFace = %walk;
   %cl.dkVX = 0;
   %cl.dkVZ = 0;
   %k = %cl.dkPl;
   %armed = %cl.dkLanceUntil > %now;           // holding the lance: no jumping or climbing
   if (%cl.dkMode $= "ground")
   {
      %cl.dkU += %walk * $Dk::WalkSpeed * %dt;
      %cl.dkVX = %walk * $Dk::WalkSpeed;
      %x0 = dkWallLo(%cl, %k);
      %x1 = dkWallHi(%cl, %k);
      if (%cl.dkU < %x0) %cl.dkU = %x0;
      if (%cl.dkU > %x1) %cl.dkU = %x1;
      if (%cl.dkU == %x0 || %cl.dkU == %x1)
         %cl.dkVX = 0;                              // at the end of the girder he stands, so he does not run on the spot
      %under = dkFloorAt(%cl, %k, %cl.dkU, $Dk::StandSlack);
      if (%under < 0)
         dkStartFall(%cl);
      else
      {
         // a crumbling section gives way a moment after he stands on it
         %s = %cl.dkStage;
         %seat = %cl.dkSeat;
         if ($Dk::SegF[%s, %k, %under])
         {
            $Dk::SegLoad[%seat, %k, %under] += %dt * 1000;
            if ($Dk::SegLoad[%seat, %k, %under] >= $Dk::CrumbleMs)
            {
               dkCrumble(%cl, %k, %under);
               if (dkFloorAt(%cl, %k, %cl.dkU, $Dk::StandSlack) < 0)
                  dkStartFall(%cl);
            }
         }
      }
      if (%cl.dkMode !$= "ground")
         %cl.dkJump = false;
      else if (%cl.dkJump && !%armed)
      {
         %cl.dkMode = "jump";
         %cl.dkT = 0;
         %cl.dkJumpVX = %cl.dkVX;
         %cl.dkJumpN++;
      }
      else if ((%m & 1) && !%armed)
      {
         %j = dkLadderUp(%cl, %k, %cl.dkU, 0.8);
         if (%j >= 0)
         {
            %cl.dkMode = "climb";
            %cl.dkLad = %j;
            %cl.dkU = $Dk::LU[%cl.dkStage, %j];
            %cl.dkV = $Dk::PV[%k];
         }
      }
      else if ((%m & 2) && %k > 0 && !%armed)
      {
         %j = dkLadderUp(%cl, %k - 1, %cl.dkU, 0.8);
         if (%j >= 0)
         {
            %cl.dkMode = "climb";
            %cl.dkLad = %j;
            %cl.dkU = $Dk::LU[%cl.dkStage, %j];
            %cl.dkV = $Dk::PV[%k];
         }
      }
      %cl.dkJump = false;
   }
   else if (%cl.dkMode $= "climb")
   {
      %lo = $Dk::LK[%cl.dkStage, %cl.dkLad];
      %v0 = $Dk::PV[%lo];
      %v1 = $Dk::PV[%lo + 1];
      if (%m & 1)
      {
         %cl.dkV += $Dk::ClimbSpeed * %dt;
         %cl.dkVZ = $Dk::ClimbSpeed;
      }
      else if (%m & 2)
      {
         %cl.dkV -= $Dk::ClimbSpeed * %dt;
         %cl.dkVZ = -$Dk::ClimbSpeed;
      }
      if (%cl.dkV >= %v1)
      {
         %cl.dkPl = %lo + 1;
         %cl.dkMode = "ground";
      }
      else if (%cl.dkV <= %v0)
      {
         %cl.dkPl = %lo;
         %cl.dkMode = "ground";
      }
      %cl.dkJump = false;
   }
   else if (%cl.dkMode $= "jump")
   {
      // in the air: carry on sideways, up and down along an arc; he lands on the girder he left, or drops through a gap
      %cl.dkT += %dt;
      %cl.dkU += %cl.dkJumpVX * %dt;
      %cl.dkVX = %cl.dkJumpVX;
      %cl.dkVZ = $Dk::JumpHeight * 4 * (1 - 2 * %cl.dkT / $Dk::JumpSecs) / $Dk::JumpSecs;
      %x0 = dkWallLo(%cl, %k);
      %x1 = dkWallHi(%cl, %k);
      if (%cl.dkU < %x0) %cl.dkU = %x0;
      if (%cl.dkU > %x1) %cl.dkU = %x1;
      if (%cl.dkU == %x0 || %cl.dkU == %x1)
      {
         %cl.dkJumpVX = 0;
         %cl.dkVX = 0;
      }
      if (%cl.dkT >= $Dk::JumpSecs)
      {
         %cl.dkMode = "ground";
         if (dkFloorAt(%cl, %k, %cl.dkU, $Dk::StandSlack) < 0)
            dkStartFall(%cl);
      }
      %cl.dkJump = false;
   }
   else
   {
      // falling through a gap: the fall itself is fatal, on whatever girder he hits
      %cl.dkFallVel += $Dk::FallG * %dt;
      %cl.dkV -= %cl.dkFallVel * %dt;
      %cl.dkVZ = 0 - %cl.dkFallVel;
      %land = $Dk::PV[%cl.dkFallTo];
      if (%cl.dkV <= %land)
      {
         %cl.dkV = %land;
         %cl.dkPl = %cl.dkFallTo;
         %cl.dkMV = %cl.dkV + $Dk::ManSize / 2;
         dkDie(%cl);
         return;
      }
      %cl.dkJump = false;
   }
   // where he is: the height of his middle above the stage's floor
   if (%cl.dkMode $= "climb" || %cl.dkMode $= "fall")
      %cl.dkMV = %cl.dkV + $Dk::ManSize / 2;
   else if (%cl.dkMode $= "jump")
   {
      %s = %cl.dkT / $Dk::JumpSecs;
      %cl.dkMV = $Dk::PV[%cl.dkPl] + $Dk::ManSize / 2 + $Dk::JumpHeight * 4 * %s * (1 - %s);
   }
   else
      %cl.dkMV = $Dk::PV[%cl.dkPl] + $Dk::ManSize / 2;
   // the goal
   if (%cl.dkPl == 6 && %cl.dkMode $= "ground" && %cl.dkU < -1)
   {
      if (dkVsOpp(%cl) !$= "")
      {
         dkVsRoundOver(%cl);
         return;
      }
      %cl.dkScore += 1000 + %cl.dkBonus;
      %cl.dkState = "win";
      %cl.dkWinAt = %now + $Dk::WinMs;
      dkLanceDrop(%cl);
      %cl.dkVX = 0;
      %cl.dkVZ = 0;
      %cl.dkMan.setVelocity("0 0 0");
      dkHud(%cl);
   }
}

function dkStartFall(%cl)
{
   %cl.dkMode = "fall";
   %cl.dkV = $Dk::PV[%cl.dkPl];
   %cl.dkFallVel = 0;
   %cl.dkFallTo = dkLandLevel(%cl, %cl.dkPl, %cl.dkU);
   dkLanceDrop(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// the barrels: on a girder (1), falling to the girder below (2), down a ladder (3), out of the mortar (4)

// which ladders a barrel will take, decided when it is thrown so the two boards of a race get the same barrels
function dkRolls(%s)
{
   %r = "";
   for (%j = 0; %j < $Dk::Ladders[%s]; %j++)
      %r = %r SPC (getRandom() < $Dk::LadderChance ? 1 : 0);
   return trim(%r);
}

function dkThrowGap(%level)
{
   %gap = 2700 - %level * 250;
   if (%gap < 1200)
      %gap = 1200;
   return %gap * (0.7 + getRandom() * 0.6);
}

function dkThrow(%cl, %rolls)
{
   %seat = %cl.dkSeat;
   // the mortar stays level, and fires: a flash of flame at its muzzle as the barrel leaves
   dkSpark(dkBoardX(%seat) + $Dk::MuzzleU, dkZ0(%cl) + $Dk::PV[5] + $Dk::MuzzleV);
   for (%i = 0; %i < $Dk::MaxBarrels; %i++)
      if ($Dk::BOn[%seat, %i] == 0)
      {
         // out of the mortar's muzzle in a short arc, landing on the girder and rolling from there (state 4)
         $Dk::BOn[%seat, %i] = 4;
         $Dk::BU[%seat, %i] = $Dk::MuzzleU;
         $Dk::BPl[%seat, %i] = 5;
         $Dk::BD[%seat, %i] = 1;
         $Dk::BV[%seat, %i] = $Dk::PV[5] + $Dk::MuzzleV;
         $Dk::BVy[%seat, %i] = -$Dk::MuzzleUp;
         $Dk::BLast[%seat, %i] = -1;
         $Dk::BScored[%seat, %i] = false;
         $Dk::BRoll[%seat, %i] = %rolls;
         return;
      }
}

function dkBarrels(%cl, %dt, %now)
{
   %seat = %cl.dkSeat;
   %speed = $Dk::BarrelSpeed * (1 + (%cl.dkLevel - 1) * 0.12);
   if (%speed > 9)
      %speed = 9;
   for (%i = 0; %i < $Dk::MaxBarrels; %i++)
   {
      %st = $Dk::BOn[%seat, %i];
      if (%st == 0)
         continue;
      %k = $Dk::BPl[%seat, %i];
      if (%st == 1)
      {
         $Dk::BU[%seat, %i] += $Dk::BD[%seat, %i] * %speed * %dt;
         %u = $Dk::BU[%seat, %i];
         if (%k == 0)
         {
            // along the bottom: into the drum on the left, off the board on the right
            if (%u < $Dk::DrumU + 0.6)
            {
               dkParkBarrel(%cl, %i);
               dkDrumHit(%cl, %now);
               continue;
            }
            if (%u > 14.5)
            {
               dkParkBarrel(%cl, %i);
               continue;
            }
         }
         else if (dkFloorAt(%cl, %k, %u, 0) < 0)
         {
            // off the end or into a gap: fall to the girder below and come back the other way
            $Dk::BOn[%seat, %i] = 2;
            $Dk::BVy[%seat, %i] = 0;
            $Dk::BD[%seat, %i] = -$Dk::BD[%seat, %i];
            $Dk::BPl[%seat, %i] = dkLandLevel(%cl, %k, %u);
         }
         else
         {
            // maybe take a ladder down
            %j = dkLadderUp(%cl, %k - 1, %u, 0.25);
            if (%j >= 0 && $Dk::BLast[%seat, %i] != %j)
            {
               $Dk::BLast[%seat, %i] = %j;
               if (getWord($Dk::BRoll[%seat, %i], %j) == 1)
               {
                  $Dk::BOn[%seat, %i] = 3;
                  $Dk::BU[%seat, %i] = $Dk::LU[%cl.dkStage, %j];
                  $Dk::BPl[%seat, %i] = %k - 1;
               }
            }
         }
      }
      else if (%st == 4)
      {
         $Dk::BVy[%seat, %i] += $Dk::BarrelFall * %dt;
         $Dk::BV[%seat, %i] -= $Dk::BVy[%seat, %i] * %dt;
         $Dk::BU[%seat, %i] += $Dk::MuzzleSpeed * %dt;
         %land = $Dk::PV[5] + $Dk::BarrelSize / 2;
         if ($Dk::BV[%seat, %i] <= %land)
         {
            $Dk::BV[%seat, %i] = %land;
            $Dk::BOn[%seat, %i] = 1;
         }
      }
      else if (%st == 2)
      {
         $Dk::BVy[%seat, %i] += $Dk::BarrelFall * %dt;
         $Dk::BV[%seat, %i] -= $Dk::BVy[%seat, %i] * %dt;
         $Dk::BU[%seat, %i] += $Dk::BD[%seat, %i] * 1.5 * %dt;
         %land = $Dk::PV[$Dk::BPl[%seat, %i]] + $Dk::BarrelSize / 2;
         if ($Dk::BV[%seat, %i] <= %land)
         {
            $Dk::BV[%seat, %i] = %land;
            $Dk::BOn[%seat, %i] = 1;
         }
      }
      else
      {
         %land = $Dk::PV[$Dk::BPl[%seat, %i]] + $Dk::BarrelSize / 2;
         $Dk::BV[%seat, %i] -= 4 * %dt;
         if ($Dk::BV[%seat, %i] <= %land)
         {
            $Dk::BV[%seat, %i] = %land;
            $Dk::BOn[%seat, %i] = 1;
         }
      }
      if ($Dk::BOn[%seat, %i] == 1)
         $Dk::BV[%seat, %i] = $Dk::PV[$Dk::BPl[%seat, %i]] + $Dk::BarrelSize / 2;
      // the lance smashes it; otherwise touching it is a death, and under him while he jumps is a clean jump
      if (dkLanceHits(%cl, $Dk::BU[%seat, %i], $Dk::BV[%seat, %i], %now))
      {
         dkSmash(%cl, $Dk::BU[%seat, %i], $Dk::BV[%seat, %i], 300);
         dkParkBarrel(%cl, %i);
         continue;
      }
      %du = mAbs($Dk::BU[%seat, %i] - %cl.dkU);
      %dv = %cl.dkMV - $Dk::BV[%seat, %i];
      if (%du < 1.0)
      {
         if (mAbs(%dv) < 1.2)
         {
            dkDie(%cl);
            return;
         }
         if (%dv > 1.2 && %dv < 3.8 && %cl.dkMode $= "jump" && !$Dk::BScored[%seat, %i])
         {
            $Dk::BScored[%seat, %i] = true;
            %cl.dkScore += 100;
            dkHud(%cl);
         }
      }
      %b = $Dk::BOn[%seat, %i];
      dkPlaceBarrel(%cl, %i, $Dk::BU[%seat, %i], $Dk::BV[%seat, %i], $Dk::BD[%seat, %i], %b == 2 || %b == 3);
   }
}

// ---------------------------------------------------------------------------------------------------------
// the drum and the fireballs: walking a girder (1), on a ladder (2), leaping out of the drum (3)

function dkFireCap(%cl)
{
   %c = 1 + mFloor((%cl.dkLevel - 1) / 2);
   if (%c > $Dk::MaxFire)
      %c = $Dk::MaxFire;
   return %c;
}

// a barrel in the drum lights it, and a fireball leaps out (as many as the level allows)
function dkDrumHit(%cl, %now)
{
   %cl.dkDrumLit = true;
   dkFireSpawn(%cl);
}

function dkFireSpawn(%cl)
{
   %seat = %cl.dkSeat;
   %n = 0;
   %free = -1;
   for (%f = 0; %f < $Dk::MaxFire; %f++)
   {
      if ($Dk::FOn[%seat, %f])
         %n++;
      else if (%free < 0)
         %free = %f;
   }
   if (%free < 0 || %n >= dkFireCap(%cl))
      return;
   $Dk::FOn[%seat, %free] = 3;
   $Dk::FU[%seat, %free] = $Dk::DrumU;
   $Dk::FV[%seat, %free] = $Dk::PV[0] + 2.6;
   $Dk::FVy[%seat, %free] = -5;
   $Dk::FD[%seat, %free] = 1;
   $Dk::FK[%seat, %free] = 0;
   $Dk::FLast[%seat, %free] = -1;
   $Dk::FScored[%seat, %free] = "";
   $Dk::FPuff[%seat, %free] = 0;
}

function dkFires(%cl, %dt, %now)
{
   %seat = %cl.dkSeat;
   %s = %cl.dkStage;
   // the fireballs this stage starts with leap out of the drum one after another
   if (%cl.dkFirePending > 0 && %now >= %cl.dkFireAt)
   {
      %cl.dkFirePending--;
      %cl.dkFireAt = %now + 3000;
      %cl.dkDrumLit = true;
      dkFireSpawn(%cl);
   }
   // the lit drum burns
   if (%cl.dkDrumLit && %now >= %cl.dkDrumPuff)
   {
      %cl.dkDrumPuff = %now + 120;
      dkPuff("DkBlazeEmitter", dkBoardX(%seat) + $Dk::DrumU, dkZ0(%cl) + $Dk::GirderV0 + 3.1, 150);
   }
   %speed = $Dk::FireSpeed + (%cl.dkLevel - 1) * 0.2;
   if (%speed > 3.6)
      %speed = 3.6;
   for (%f = 0; %f < $Dk::MaxFire; %f++)
   {
      %st = $Dk::FOn[%seat, %f];
      if (!%st)
         continue;
      %k = $Dk::FK[%seat, %f];
      if (%st == 3)
      {
         $Dk::FVy[%seat, %f] += $Dk::BarrelFall * %dt;
         $Dk::FV[%seat, %f] -= $Dk::FVy[%seat, %f] * %dt;
         $Dk::FU[%seat, %f] += 2.5 * %dt;
         %land = $Dk::PV[0] + $Dk::FireHeight;
         if ($Dk::FVy[%seat, %f] > 0 && $Dk::FV[%seat, %f] <= %land)
         {
            $Dk::FV[%seat, %f] = %land;
            $Dk::FOn[%seat, %f] = 1;
         }
      }
      else if (%st == 1)
      {
         // the section under it crumbled: it drops to the girder below
         if (dkFloorAt(%cl, %k, $Dk::FU[%seat, %f], $Dk::StandSlack) < 0)
         {
            %k = dkLandLevel(%cl, %k, $Dk::FU[%seat, %f]);
            $Dk::FK[%seat, %f] = %k;
         }
         if (getRandom() < $Dk::FireTurn * %dt)
            $Dk::FD[%seat, %f] = -$Dk::FD[%seat, %f];
         %d = $Dk::FD[%seat, %f];
         %nu = $Dk::FU[%seat, %f] + %d * %speed * %dt;
         // turn round at a wall or the edge of a gap
         if (%nu < dkWallLo(%cl, %k) || %nu > dkWallHi(%cl, %k) || dkFloorAt(%cl, %k, %nu + %d * 0.4, 0) < 0)
            $Dk::FD[%seat, %f] = -%d;
         else
            $Dk::FU[%seat, %f] = %nu;
         %u = $Dk::FU[%seat, %f];
         // maybe take a ladder, more often towards the climber (never up to the captive)
         %up = -1;
         if (%k < 5)
            %up = dkLadderUp(%cl, %k, %u, 0.15);
         %down = -1;
         if (%k > 0)
            %down = dkLadderUp(%cl, %k - 1, %u, 0.15);
         %j = %up >= 0 ? %up : %down;
         if (%j >= 0 && $Dk::FLast[%seat, %f] != %j)
         {
            $Dk::FLast[%seat, %f] = %j;
            %chance = $Dk::FireLadder;
            if ((%j == %up && %cl.dkPl > %k) || (%j == %down && %cl.dkPl < %k))
               %chance = 0.6;
            if (getRandom() < %chance)
            {
               $Dk::FOn[%seat, %f] = 2;
               $Dk::FU[%seat, %f] = $Dk::LU[%s, %j];
               $Dk::FTo[%seat, %f] = %j == %up ? %k + 1 : %k - 1;
            }
         }
         if ($Dk::FOn[%seat, %f] == 1)
            $Dk::FV[%seat, %f] = $Dk::PV[%k] + $Dk::FireHeight;
      }
      else
      {
         %to = $Dk::FTo[%seat, %f];
         %target = $Dk::PV[%to] + $Dk::FireHeight;
         if (%to > %k)
         {
            $Dk::FV[%seat, %f] += $Dk::FireClimb * %dt;
            if ($Dk::FV[%seat, %f] >= %target)
               %arrived = true;
            else
               %arrived = false;
         }
         else
         {
            $Dk::FV[%seat, %f] -= $Dk::FireClimb * %dt;
            if ($Dk::FV[%seat, %f] <= %target)
               %arrived = true;
            else
               %arrived = false;
         }
         if (%arrived)
         {
            $Dk::FV[%seat, %f] = %target;
            $Dk::FK[%seat, %f] = %to;
            $Dk::FOn[%seat, %f] = 1;
         }
      }
      %fu = $Dk::FU[%seat, %f];
      %fv = $Dk::FV[%seat, %f];
      if (dkLanceHits(%cl, %fu, %fv, %now))
      {
         dkSmash(%cl, %fu, %fv, 500);
         $Dk::FOn[%seat, %f] = 0;
         continue;
      }
      %du = mAbs(%fu - %cl.dkU);
      %dv = %cl.dkMV - %fv;
      if (%du < 0.8 && mAbs(%dv) < 1.1)
      {
         dkDie(%cl);
         return;
      }
      if (%du < 1.0 && %dv > 1.1 && %dv < 3.8 && %cl.dkMode $= "jump" && $Dk::FScored[%seat, %f] !$= %cl.dkJumpN)
      {
         $Dk::FScored[%seat, %f] = %cl.dkJumpN;
         %cl.dkScore += 100;
         dkHud(%cl);
      }
      if (%now >= $Dk::FPuff[%seat, %f])
      {
         $Dk::FPuff[%seat, %f] = %now + $Dk::SparkMs;
         dkPuff("DkBlazeEmitter", dkBoardX(%seat) + %fu, dkZ0(%cl) + %fv, $Dk::SparkLifeMs + 20);
      }
   }
}

// ---------------------------------------------------------------------------------------------------------
// the shock lance

// take a lance by jumping up to it; while it lasts the climber holds it, and it flickers before it runs out
function dkLances(%cl, %now)
{
   %s = %cl.dkStage;
   for (%i = 0; %i < $Dk::Lances[%s]; %i++)
   {
      if (%cl.dkLanceTaken[%i] || %cl.dkPl != $Dk::LanceK[%s, %i] || %cl.dkMode $= "climb" || %cl.dkMode $= "fall")
         continue;
      if (mAbs(%cl.dkU - $Dk::LanceU[%s, %i]) < 1.0 && mAbs(%cl.dkMV - ($Dk::PV[%cl.dkPl] + $Dk::LanceLift)) < 1.0)
      {
         %cl.dkLanceTaken[%i] = true;
         dkPark(%cl.dkLanceObj[%i]);
         %cl.dkLanceUntil = %now + $Dk::LanceMs;
         %cl.dkLanceShownS = "";
         // he lands from the jump that took it and keeps it from there
      }
   }
   if (%cl.dkLanceUntil > %now)
   {
      %left = %cl.dkLanceUntil - %now;
      %show = 1;
      if (%left < $Dk::LanceWarnMs && mFloor(%left / 250) % 2 == 1)
         %show = 0;
      if (%show != %cl.dkLanceShown)
      {
         %cl.dkLanceShown = %show;
         if (%show)
            %cl.dkMan.mountImage(ShockLanceImage, 0);
         else
            %cl.dkMan.unmountImage(0);
      }
      %secs = mCeil(%left / 1000);
      if (%secs !$= %cl.dkLanceShownS)
      {
         %cl.dkLanceShownS = %secs;
         dkHud(%cl);
      }
   }
   else if (%cl.dkLanceShown || %cl.dkLanceShownS !$= "")
   {
      dkLanceDrop(%cl);
      dkHud(%cl);
   }
}

function dkLanceDrop(%cl)
{
   %cl.dkLanceUntil = 0;
   %cl.dkLanceShownS = "";
   if (%cl.dkLanceShown)
      %cl.dkMan.unmountImage(0);
   %cl.dkLanceShown = 0;
}

// a barrel or fireball at (%u, %v) right in front of a climber who holds the lance
function dkLanceHits(%cl, %u, %v, %now)
{
   if (%cl.dkLanceUntil <= %now || %cl.dkMode $= "fall")
      return false;
   %ahead = (%u - %cl.dkU) * %cl.dkFace;
   return %ahead > -0.5 && %ahead < $Dk::LanceReach && mAbs(%cl.dkMV - %v) < 1.6;
}

function dkSmash(%cl, %u, %v, %points)
{
   %x = dkBoardX(%cl.dkSeat) + %u;
   %z = dkZ0(%cl) + %v;
   dkSpark(%x - 0.4, %z);
   dkSpark(%x + 0.4, %z);
   dkSpark(%x, %z + 0.5);
   %cl.dkScore += %points;
   dkHud(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// one tick of a board

function dkPhysics(%cl, %dt, %now)
{
   if (%cl.dkState $= "over")
   {
      if (%now >= %cl.dkOverAt)
         dkStartGame(%cl);
      return;
   }
   if (%cl.dkState $= "count" || %cl.dkState $= "done")
      return;                                   // a race round about to start, or over
   if (%cl.dkState $= "dead")
   {
      if (%now >= %cl.dkRespawnAt)
      {
         dkRespawn(%cl);
         %cl.dkState = "play";
         dkHud(%cl);
      }
      return;
   }
   if (%cl.dkState $= "win")
   {
      if (%now >= %cl.dkWinAt)
      {
         %cl.dkLevel++;
         dkNewLevel(%cl);
      }
      return;
   }
   dkMan(%cl, %dt, %now);
   if (%cl.dkState !$= "play")
      return;
   // the brute throws (in a race both boards throw together, in dkVsUpdate), the bonus shrinks
   if (dkVsOpp(%cl) $= "" && %now >= %cl.dkThrowAt)
   {
      dkThrow(%cl, dkRolls(%cl.dkStage));
      %cl.dkThrowAt = %now + dkThrowGap(%cl.dkLevel);
   }
   if (%now >= %cl.dkBonusAt)
   {
      %cl.dkBonusAt = %now + 1500;
      if (%cl.dkBonus > 0)
      {
         %cl.dkBonus -= 100;
         dkHud(%cl);
      }
   }
   dkLances(%cl, %now);
   dkBarrels(%cl, %dt, %now);
   if (%cl.dkState !$= "play")
      return;
   dkFires(%cl, %dt, %now);
   if (%cl.dkState !$= "play")
      return;
   dkPlaceMan(%cl);
   dkApeLife(%cl, %now);
}

// the captive waves now and then
function dkApeLife(%cl, %now)
{
   if (%now >= %cl.dkLadyAt)
   {
      %cl.dkLadyAt = %now + $Dk::LadyLoopMs;
      %cl.dkLady.setActionThread("cel2");         // a wave, started again as it ends so she waves all the time
   }
}

// ---------------------------------------------------------------------------------------------------------
// high scores, kept in the server's prefs folder across restarts

function dkHighLoad()
{
   if ($Dk::HighLoaded)
      return;
   $Dk::HighLoaded = true;
   if (isFile($Dk::HighFile))
      exec($Dk::HighFile);
   if ($DkHigh::Count $= "")
      $DkHigh::Count = 0;
}

// add a finished game to the table; returns its rank (1 = best) or 0 when it did not make the table
function dkHighRecord(%cl)
{
   if (%cl.dkRecorded || %cl.dkScore <= 0)
      return 0;
   %cl.dkRecorded = true;
   dkHighLoad();
   %name = %cl.nameBase !$= "" ? %cl.nameBase : %cl.name;
   %n = $DkHigh::Count;
   %at = %n;
   for (%i = 0; %i < %n; %i++)
      if (%cl.dkScore > $DkHigh::Score[%i])
      {
         %at = %i;
         break;
      }
   if (%at >= $Dk::HighCount)
      return 0;
   if (%n < $Dk::HighCount)
      %n++;
   for (%i = %n - 1; %i > %at; %i--)
   {
      $DkHigh::Name[%i] = $DkHigh::Name[%i - 1];
      $DkHigh::Score[%i] = $DkHigh::Score[%i - 1];
      $DkHigh::Level[%i] = $DkHigh::Level[%i - 1];
   }
   $DkHigh::Name[%at] = %name;
   $DkHigh::Score[%at] = %cl.dkScore;
   $DkHigh::Level[%at] = %cl.dkLevel;
   $DkHigh::Count = %n;
   export("$DkHigh::*", $Dk::HighFile, false);
   if (%at == 0)
      messageAll('MsgDonkeyHigh', '\c2%1 set a new high score: %2.', %name, %cl.dkScore);
   return %at + 1;
}

function dkHighBest()
{
   dkHighLoad();
   if ($DkHigh::Count > 0)
      return $DkHigh::Score[0];
   return 0;
}

// the table as centre-print lines
function dkHighShow(%cl, %rank, %secs)
{
   dkHighLoad();
   %text = %rank > 0 ? "NEW HIGH SCORE  #" @ %rank : "HIGH SCORES";
   %rows = $DkHigh::Count < 5 ? $DkHigh::Count : 5;
   for (%i = 0; %i < %rows; %i++)
      %text = %text NL (%i + 1) @ ".  " @ $DkHigh::Name[%i] @ "   " @ $DkHigh::Score[%i] @ "   (level " @ $DkHigh::Level[%i] @ ")";
   if (%rows > 0)
      centerPrint(%cl, %text, %secs, %rows + 1);
}

// ---------------------------------------------------------------------------------------------------------
// the race: the clients in seats 0 and 1

function dkSeated(%seat)
{
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (%cl.dkSeat $= %seat && isObject(%cl.player) && isObject(%cl.dkGroup))
         return %cl;
   }
   return "";
}

// the opponent of a client in the running race, or ""
function dkVsOpp(%cl)
{
   if ($Dk::VsA $= "" || $Dk::VsB $= "")
      return "";
   if (%cl == $Dk::VsA)
      return $Dk::VsB;
   if (%cl == $Dk::VsB)
      return $Dk::VsA;
   return "";
}

// form or break the race whenever the pair in seats 0 and 1 changes; run the countdown, the shared throws and the pause
// between rounds
function dkVsUpdate(%now)
{
   %a = dkSeated(0);
   %b = dkSeated(1);
   if (%a !$= "" && %b !$= "")
   {
      if (%a != $Dk::VsA || %b != $Dk::VsB)
      {
         $Dk::VsA = %a;
         $Dk::VsB = %b;
         $Dk::VsRound = 0;
         $Dk::VsNewMatch = true;
         messageAll('MsgDonkeyVs', '\c2Race: %1 against %2, first to %3 rounds.', %a.name, %b.name, $Dk::VsRounds);
         dkVsStartRound(%now);
      }
   }
   else if ($Dk::VsA !$= "")
   {
      // the pair broke up: whoever is left plays on alone, with the view on their own board
      %left = isObject($Dk::VsA) && $Dk::VsA.dkSeat !$= "" ? $Dk::VsA : $Dk::VsB;
      $Dk::VsA = "";
      $Dk::VsB = "";
      $Dk::VsPhase = "";
      if (isObject(%left) && %left.dkSeat !$= "" && isObject(%left.dkGroup))
      {
         dkHighRecord(%left);
         dkStartGame(%left);
         dkView(%left);
         centerPrint(%left, "Your opponent left. Playing solo.", 3, 1);
      }
   }
   if ($Dk::VsA $= "")
      return;
   %a = $Dk::VsA;
   %b = $Dk::VsB;
   if ($Dk::VsPhase $= "count")
   {
      %left = $Dk::VsAt - %now;
      %sec = mCeil(%left / 1000);
      if (%left <= 0)
      {
         $Dk::VsPhase = "play";
         $Dk::VsThrowAt = %now + 1200;
         %a.dkState = "play";
         %b.dkState = "play";
         centerPrint(%a, "GO", 1, 1);
         centerPrint(%b, "GO", 1, 1);
      }
      else if (%sec != $Dk::VsShown)
      {
         $Dk::VsShown = %sec;
         centerPrint(%a, %sec, 1, 1);
         centerPrint(%b, %sec, 1, 1);
      }
   }
   else if ($Dk::VsPhase $= "play")
   {
      if (%now >= $Dk::VsThrowAt)
      {
         // the same barrel on both boards (a board where the climber is down still gets it)
         %rolls = dkRolls(%a.dkStage);
         dkThrow(%a, %rolls);
         dkThrow(%b, %rolls);
         $Dk::VsThrowAt = %now + dkThrowGap(%a.dkLevel);
      }
   }
   else if ($Dk::VsPhase $= "over" && %now >= $Dk::VsAt)
      dkVsStartRound(%now);
}

// both boards on the round's stage, empty, counting down
function dkVsStartRound(%now)
{
   %a = $Dk::VsA;
   %b = $Dk::VsB;
   if ($Dk::VsNewMatch)
   {
      $Dk::VsNewMatch = false;
      $Dk::VsRound = 0;
      for (%p = 0; %p < 2; %p++)
      {
         %cl = %p == 0 ? %a : %b;
         %cl.dkWins = 0;
         %cl.dkScore = 0;
         %cl.dkRecorded = false;
      }
   }
   $Dk::VsRound++;
   $Dk::VsPhase = "count";
   $Dk::VsAt = %now + $Dk::CountMs;
   $Dk::VsShown = "";
   for (%p = 0; %p < 2; %p++)
   {
      %cl = %p == 0 ? %a : %b;
      %cl.dkLevel = $Dk::VsRound;
      %cl.dkLives = $Dk::Lives;
      dkSetStage(%cl, ($Dk::VsRound - 1) % $Dk::Stages);
      dkView(%cl);
      %cl.dkBonus = 3000;
      %cl.dkBonusAt = %now + $Dk::CountMs + 1500;
      dkRespawn(%cl);
      %cl.dkFireAt = %now + $Dk::CountMs + 2500;
      %cl.dkState = "count";
   }
   dkHud(%a);
   dkHud(%b);
}

function dkVsRoundOver(%winner)
{
   if ($Dk::VsPhase !$= "play")
      return;
   %loser = dkVsOpp(%winner);
   $Dk::VsPhase = "over";
   $Dk::VsAt = getSimTime() + $Dk::RoundGapMs;
   %winner.dkScore += 1000 + %winner.dkBonus;
   %winner.dkWins++;
   for (%p = 0; %p < 2; %p++)
   {
      %cl = %p == 0 ? %winner : %loser;
      %cl.dkState = "done";
      dkLanceDrop(%cl);
      %cl.dkVX = 0;
      %cl.dkVZ = 0;
      %cl.dkMan.setVelocity("0 0 0");
      %cl.dkMan.stopThread(0);
      %cl.dkAnim = "";
   }
   if (%winner.dkWins >= $Dk::VsRounds)
   {
      messageAll('MsgDonkeyVs', '\c2%1 wins the race %2 - %3 against %4.', %winner.name, %winner.dkWins, %loser.dkWins, %loser.name);
      centerPrint(%winner, "YOU WIN THE RACE", 3, 1);
      centerPrint(%loser, %winner.nameBase @ " WINS THE RACE", 3, 1);
      dkHighRecord(%winner);
      dkHighRecord(%loser);
      $Dk::VsNewMatch = true;
      $Dk::VsAt = getSimTime() + $Dk::RoundGapMs + 1500;
   }
   else
   {
      centerPrint(%winner, "ROUND WON", 2, 1);
      centerPrint(%loser, %winner.nameBase @ " GOT THERE FIRST", 2, 1);
   }
   dkHud(%winner);
   dkHud(%loser);
}

// ---------------------------------------------------------------------------------------------------------
// input: the player's keys, read by Retro.cs from the stock Move; a jump arrives as a trigger press

function dkTick()
{
   cancel($Dk::TickThread);
   $Dk::TickThread = schedule($Dk::TickMs, 0, dkTick);
   if (!isObject(MissionCleanup))
      return;
   $Dk::TickN++;
   %now = getSimTime();
   %dt = $Dk::LastTick $= "" ? 0.032 : (%now - $Dk::LastTick) / 1000;
   $Dk::LastTick = %now;
   if (%dt > 0.1) %dt = 0.1;
   dkVsUpdate(%now);
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (!%cl.dkJoined || !isObject(%cl.player))
         continue;
      if (%cl.dkSeat $= "")
      {
         // a spectator takes a board as soon as one is free
         if (dkFreeSeat() !$= "")
         {
            dkInitPlayer(%cl);
            continue;
         }
         // meanwhile the stock free-fly camera; the stand-in Player is parked out of the way
         %cl.player.setVelocity("0 0 0");
         if ($Dk::TickN % 30 == 0)
            %cl.player.setTransform("0 -150 300 1 0 0 0");
         if (isObject(%cl.camera) && %cl.getControlObject() != %cl.camera)
            %cl.setControlObject(%cl.camera);
         continue;
      }
      %cl.dkPadMask = retroPad(%cl);
      dkPhysics(%cl, %dt, %now);
   }
}

function dkInitPlayer(%cl)
{
   %cl.dkJoined = true;
   if (%cl.dkSeat $= "")
   {
      %seat = dkFreeSeat();
      if (%seat !$= "")
      {
         %cl.dkSeat = %seat;
         dkMakeBoard(%cl);
      }
   }
   if (%cl.dkSeat $= "")
   {
      // a spectator: the free-fly camera, parked player
      %cam = %cl.camera;
      %cam.setFlyMode();
      %cam.setTransform(dkBoardX(0) SPC (0 - $Dk::CamDist) SPC ($Dk::Z0 + $Dk::Height / 2 + $Dk::CamZShift) SPC "1 0 0 0");
      %cl.setControlObject(%cam);
      commandToClient(%cl, 'setHudMode', 'Observer');
      %cl.schedule(100, "setControlObject", %cam);
      if (isObject(%cl.player))
      {
         %cl.player.setTransform("0 -150 300 1 0 0 0");
         %cl.player.setVelocity("0 0 0");
      }
      bottomPrint(%cl, "Watching: every board is taken. You get one when it frees up.", 8, 1);
      return;
   }
   commandToClient(%cl, 'setHudMode', 'Standard');
   dkStartGame(%cl);
   dkHighShow(%cl, 0, 5);
}

function dkFreeClient(%cl)
{
   if (%cl.dkSeat !$= "" && %cl.dkState !$= "over")
      dkHighRecord(%cl);
   retroDetach(%cl);
   if (isObject(%cl.dkGroup))
      %cl.dkGroup.delete();
   %cl.dkGroup = "";
   %cl.dkStageGroup = "";
   %cl.dkZone = "";
   %cl.dkBack = "";
   %cl.dkStage = "";
   %cl.dkViewAt = "";
   %cl.dkLanceUntil = 0;
   %cl.dkLanceShown = 0;
   %cl.dkLanceShownS = "";
   %cl.dkSeat = "";
   %cl.dkState = "";
   %cl.dkJoined = false;
}

// Switch the package on and off with the mission, so stock DM missions are untouched.
function dkWatch()
{
   cancel($Dk::WatchThread);
   $Dk::WatchThread = schedule(250, 0, dkWatch);
   %on = ($CurrentMission $= $Dk::Mission && isObject(MissionCleanup));
   if (%on && !$Dk::PkgOn)
   {
      activatePackage(T2LaunchDonkey);
      $Dk::PkgOn = true;
      $Dk::LastTick = "";
      $Dk::VsA = "";
      $Dk::VsB = "";
      $Dk::VsPhase = "";
      dkTick();
      echo("Donkey ruleset on");
   }
   else if (!%on && $Dk::PkgOn)
   {
      deactivatePackage(T2LaunchDonkey);
      $Dk::PkgOn = false;
      cancel($Dk::TickThread);
      echo("Donkey ruleset off");
   }
}

package T2LaunchDonkeyBoot
{
   function CreateServer(%mission, %missionType)
   {
      Parent::CreateServer(%mission, %missionType);
      dkDatablocks();
   }
};

package T2LaunchDonkey
{
   // the lances (and anything else of ours) are not for picking up
   function ItemData::onCollision(%data, %obj, %col)
   {
      if (%obj.dkProp)
         return;
      Parent::onCollision(%data, %obj, %col);
   }

   function DMGame::equip(%game, %player)
   {
      // nobody carries anything
   }

   function DMGame::createPlayer(%game, %client, %spawnLoc, %respawn)
   {
      Parent::createPlayer(%game, %client, %spawnLoc, %respawn);
      dkInitPlayer(%client);
   }

   function DMGame::onClientKilled(%game, %clVictim, %clKiller, %damageType, %implement, %damageLoc)
   {
      // the stand-in Player is not part of the game: no respawn timer or orbit camera
      %clVictim.deaths++;
   }

   function DMGame::ObserverOnTrigger(%game, %data, %obj, %trigger, %state)
   {
      %client = %obj.getControllingClient();
      if (%client && %client.dkJoined)
         return false;
      return Parent::ObserverOnTrigger(%game, %data, %obj, %trigger, %state);
   }

   // a seated player is a Player, so its triggers arrive here: fire, jump and jet jump
   function Armor::onTrigger(%data, %player, %trigger, %val)
   {
      %client = %player.getControllingClient();
      if (%client && %client.dkJoined)
      {
         if (%val && (%trigger == 0 || %trigger == 2 || %trigger == 3) && %client.dkSeat !$= "")
            %client.dkJump = true;
         return;
      }
      Parent::onTrigger(%data, %player, %trigger, %val);
   }

   // item keys arrive as serverCmdUse, which stock sends to the client's control object; for a seated client that is its
   // view rail, which carries nothing, so the command stops here
   function serverCmdUse(%client, %data)
   {
      if (%client.dkSeat !$= "" && isObject(%client.retroRail))
         return;
      Parent::serverCmdUse(%client, %data);
   }

   // going to observer (or being forced there) gives up the board: the score goes to the table, the board is cleared and
   // the stock observer camera takes over; spawning again takes a board and starts a new game
   function DMGame::forceObserver(%game, %client, %reason)
   {
      if (%client > 0 && %client.dkJoined)
         dkFreeClient(%client);
      DefaultGame::forceObserver(%game, %client, %reason);   // DMGame has no forceObserver of its own
   }

   function DMGame::onClientLeaveGame(%game, %client)
   {
      dkFreeClient(%client);
      Parent::onClientLeaveGame(%game, %client);
   }
};

if (!$Dk::Installed)
{
   $Dk::Installed = true;
   dkTables();
   activatePackage(T2LaunchDonkeyBoot);
   dkDatablocks();
   dkHighLoad();
   dkWatch();
   echo("Donkey gametype script loaded");
}
