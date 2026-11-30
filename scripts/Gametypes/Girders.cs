// Girders (Matrix Girders): server-side ruleset for the MatrixGirders mission, a barrel-and-ladder climbing game built from real game models:
// cargo containers for the girders, poles for the ladders, a heavy Bioderm carrying a mortar as the brute, a small human as
// the climber, a human captive at the top, and round grenade shells with a fire on them for the barrels. The first stage's
// girders, ladders and drum are TSStatic shapes in the mission file (scripts/Matrix/tools/make_girders_mis.py writes it);
// the later stages are built the same way at run time, one stage per board at a time, a stage height above the first. The
// people are standalone players of the stock armors. The barrels are static shapes of a shape datablock defined here
// (GirBomb, the stock grenade shell), which needs retroRefreshCrc() from Retro.cs: the server's CRC challenge is computed
// before the script runs, so without the refresh every client is dropped a few seconds after joining. A particle emitter
// cannot be moved once a client has it, so each barrel's fire (and each fireball) is a short-lived emitter created at its
// spot every few tens of milliseconds. A pale force-field backdrop makes the dark models stand out. The climber's walk cycle
// is chosen here, because nothing is solid under a standalone player and the engine would never pick one.
// Evaluated in memory by the t2launch hook (server.gametype_script, after Retro.cs); clients download nothing.
// The package is active only while $CurrentMission is MatrixGirders.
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
// to the captive takes the round, the first to $Gir::VsRounds rounds the match, and a new match starts. Each round is the
// next stage. Further players get solo boards beyond the pair, four boards in all; anyone past that watches with the stock
// free-fly camera and takes a board as soon as one is free.
//
// Controls (stock keybinds): strafe walks, forward / back climbs a ladder you are standing at, jump, jet or fire jumps.
// The view is a Retro.cs rail (retroAttachRail): the client looks through a hidden Player that takes no moves, and the
// seated player, parked out of sight, takes the keys, so neither the keys nor the mouse move the view. With the dedicated
// hook the keys come straight from the stock Move (t2launch_getArcadePad); presses arrive through Armor::onTrigger.
// Going to observer gives up the board. A top-10 table is kept in the server's prefs folder ($Gir::HighFile).

$Gir::Mission = "MatrixGirders";
$Gir::Height = 32;
$Gir::Z0 = 300;                       // world height of the first stage's floor (the mission file's models)
$Gir::StageRise = 100;                // each later stage stands this much higher than the one before
$Gir::Stages = 3;
$Gir::Spacing = 40;                   // between boards
$Gir::Seats = 4;
$Gir::SeatOffset[0] = 0;  $Gir::SeatOffset[1] = 1;  $Gir::SeatOffset[2] = -1; $Gir::SeatOffset[3] = 2;
$Gir::Girders = 7;                    // 0 bottom .. 5 the brute's, 6 the captive's
$Gir::GirderGap = 4.6;                // height between girders
$Gir::GirderV0 = 1.0;                 // surface of the bottom girder
$Gir::Thick = 0.6;
$Gir::ClimberSize = 1.4;
$Gir::WalkSpeed = 6;
$Gir::ClimbSpeed = 4;
$Gir::JumpSecs = 0.7;
$Gir::JumpHeight = 2.6;
$Gir::FallG = 22;                     // gravity for the climber falling through a gap
$Gir::StandSlack = 0.3;               // the climber stands on a girder while his middle is this close to its end
$Gir::BarrelSize = 1.2;
$Gir::BarrelScale = 5;                // the grenade shell is a few centimetres across
$Gir::BarrelDrop = 0;                 // from the shell's origin to its middle
$Gir::BarrelSpeed = 5.5;
$Gir::BarrelFall = 22;                // gravity for a falling barrel
$Gir::MaxBarrels = 7;
$Gir::DrumU = -13.2;                  // the drum at the left end of the bottom girder
$Gir::MaxFire = 3;                    // fireballs per board
$Gir::FireSpeed = 2.2;
$Gir::FireClimb = 1.6;
$Gir::FireTurn = 0.15;                // chance per second that a fireball turns round
$Gir::FireLadder = 0.35;              // chance that a fireball takes a ladder it passes
$Gir::FireHeight = 0.6;               // a fireball's middle above the girder
$Gir::LanceMs = 9000;                 // how long the shock lance lasts
$Gir::LanceWarnMs = 2000;             // it flickers for this long before it runs out
$Gir::LanceLift = 2.2;                // it hangs this high over its girder: jump to take it
$Gir::LanceReach = 2.4;               // it smashes what is this close in front of the climber
$Gir::LanceScale = 1.3;
$Gir::CrumbleMs = 700;                // a crumbling section gives way after this long under the climber
$Gir::CaptiveLoopMs = 2400;              // the captive's wave is started again this often
$Gir::ClimberSlack = 0.3;                 // metres the climber may drift from where the game says he is before he is put back
$Gir::GravComp = 0;                   // gravity over one tick, added to his upward velocity (none: the board has a no-gravity zone)
$Gir::MuzzleU = -9.6;                 // where the brute's mortar points out, across from the centre line
$Gir::MuzzleV = 1.7;                  // and how far above the girder
$Gir::MuzzleUp = 3;                   // a barrel leaves the muzzle going up a little...
$Gir::MuzzleSpeed = 7;                // ...and forward
$Gir::SparkMs = 40;                   // a new flame puff behind each barrel this often
$Gir::SparkLifeMs = 60;               // and it burns this long
$Gir::LadderChance = 0.22;
$Gir::Lives = 3;
$Gir::RespawnMs = 1500;
$Gir::GameOverMs = 4500;
$Gir::WinMs = 2500;
$Gir::CamDist = 46;
$Gir::CamZShift = -0.5;
$Gir::VsCamDist = 52;                 // the shared race view, in front of the board plane (both boards fit)
$Gir::VsRounds = 3;                   // round wins that take a race match
$Gir::CountMs = 3000;                 // countdown before a race round
$Gir::RoundGapMs = 3500;              // pause after a race round
$Gir::ParkBack = 6;                   // seated players stand this far behind their view (out of sight, in scope)
$Gir::LadderY = 1.6;                  // the ladders stand just behind the walkway
$Gir::HumanScale = 0.56;                // a human is 2.5 m tall
$Gir::BruteScale = 1.25;                // the heavy Bioderm is 3 m tall
$Gir::BackY = 4;                      // the backdrop sits well behind everything: a force field draws white where it is close in depth
                                     // to another one behind it
$Gir::TickMs = 32;
$Gir::Park = "0 -300 316";            // unused barrels and lances wait behind the camera: in scope (so the client has them) but out
                                     // of sight; far away they would never be sent
$Gir::HighFile = "prefs/girdersHighScores.cs";   // the server's saved high-score table (in its prefs folder)
$Gir::HighCount = 10;

// ---------------------------------------------------------------------------------------------------------
// the stages: girders as sections (left end, right end, crumbles), ladders (lower girder, position), lance spots

function girTables()
{
   for (%k = 0; %k < $Gir::Girders; %k++)
      $Gir::PV[%k] = $Gir::GirderV0 + %k * $Gir::GirderGap;

   // 1: the plain girders (these are the mission file's models: make_girders_mis.py has the same numbers)
   girStage(0, "BARREL STACK", 0);
   girSeg(0, 0, -15, 15, 0);
   girSeg(0, 1, -15, 11, 0);
   girSeg(0, 2, -11, 15, 0);
   girSeg(0, 3, -15, 11, 0);
   girSeg(0, 4, -11, 15, 0);
   girSeg(0, 5, -15, 11, 0);
   girSeg(0, 6, -6, 2, 0);
   girLad(0, 0, -9);  girLad(0, 0, 4);
   girLad(0, 1, -6);  girLad(0, 1, 8);
   girLad(0, 2, -7);  girLad(0, 2, 4);
   girLad(0, 3, -4);  girLad(0, 3, 9);
   girLad(0, 4, -8);  girLad(0, 4, 6);
   girLad(0, 5, -1);
   girLanceSpot(0, 2, 11);
   girLanceSpot(0, 4, 1);

   // 2: gaps of 2.5 m to jump; the left-hand way up needs a jump on girder 3
   girStage(1, "BROKEN GIRDERS", 1);
   girSeg(1, 0, -15, 15, 0);
   girSeg(1, 1, -15, -4, 0);   girSeg(1, 1, -1.5, 11, 0);
   girSeg(1, 2, -11, 3, 0);    girSeg(1, 2, 5.5, 15, 0);
   girSeg(1, 3, -15, -6, 0);   girSeg(1, 3, -3.5, 4, 0);   girSeg(1, 3, 6.5, 11, 0);
   girSeg(1, 4, -11, 0, 0);    girSeg(1, 4, 2.5, 15, 0);
   girSeg(1, 5, -15, 11, 0);
   girSeg(1, 6, -6, 2, 0);
   girLad(1, 0, -9);  girLad(1, 0, 6);
   girLad(1, 1, -7);  girLad(1, 1, 9);
   girLad(1, 2, -8);  girLad(1, 2, 1);
   girLad(1, 3, -1);  girLad(1, 3, 9);
   girLad(1, 4, -5);  girLad(1, 4, 7);
   girLad(1, 5, -1);
   girLanceSpot(1, 1, -12);
   girLanceSpot(1, 4, 10);

   // 3: whole girders, but the marked sections crumble
   girStage(2, "CRUMBLING GIRDERS", 0);
   girSeg(2, 0, -15, 15, 0);
   girSeg(2, 1, -15, -5, 0);   girSeg(2, 1, -5, 0, 1);     girSeg(2, 1, 0, 11, 0);
   girSeg(2, 2, -11, -2, 0);   girSeg(2, 2, -2, 4, 1);     girSeg(2, 2, 4, 15, 0);
   girSeg(2, 3, -15, -6, 1);   girSeg(2, 3, -6, 3, 0);     girSeg(2, 3, 3, 11, 0);
   girSeg(2, 4, -11, -3, 0);   girSeg(2, 4, -3, 3, 1);     girSeg(2, 4, 3, 15, 0);
   girSeg(2, 5, -15, 11, 0);
   girSeg(2, 6, -6, 2, 0);
   girLad(2, 0, -9);  girLad(2, 0, 5);
   girLad(2, 1, -8);  girLad(2, 1, 8);
   girLad(2, 2, -4);  girLad(2, 2, 10);
   girLad(2, 3, -5);  girLad(2, 3, 6);
   girLad(2, 4, -7);  girLad(2, 4, 9);
   girLad(2, 5, -1);
   girLanceSpot(2, 2, 12);
   girLanceSpot(2, 3, 0);
}

function girStage(%s, %name, %fires)
{
   $Gir::StageName[%s] = %name;
   $Gir::StageFires[%s] = %fires;
   $Gir::Ladders[%s] = 0;
   $Gir::Lances[%s] = 0;
   for (%k = 0; %k < $Gir::Girders; %k++)
      $Gir::SegN[%s, %k] = 0;
}

function girSeg(%s, %k, %a, %b, %crumbles)
{
   %j = $Gir::SegN[%s, %k];
   $Gir::SegA[%s, %k, %j] = %a;
   $Gir::SegB[%s, %k, %j] = %b;
   $Gir::SegF[%s, %k, %j] = %crumbles;
   $Gir::SegN[%s, %k] = %j + 1;
   // the girder's outer ends, where the climber meets a wall
   if (%j == 0 || %a < $Gir::PX0[%s, %k])
      $Gir::PX0[%s, %k] = %a;
   if (%j == 0 || %b > $Gir::PX1[%s, %k])
      $Gir::PX1[%s, %k] = %b;
}

function girLad(%s, %k, %u)
{
   %j = $Gir::Ladders[%s];
   $Gir::LK[%s, %j] = %k;
   $Gir::LU[%s, %j] = %u;
   $Gir::Ladders[%s] = %j + 1;
}

function girLanceSpot(%s, %k, %u)
{
   %i = $Gir::Lances[%s];
   $Gir::LanceK[%s, %i] = %k;
   $Gir::LanceU[%s, %i] = %u;
   $Gir::Lances[%s] = %i + 1;
}

// the section of girder %k under %u on this client's board (counting only sections still standing), or -1
function girFloorAt(%cl, %k, %u, %slack)
{
   %s = %cl.girStage;
   %seat = %cl.girSeat;
   for (%j = 0; %j < $Gir::SegN[%s, %k]; %j++)
      if ($Gir::SegOn[%seat, %k, %j] && %u >= $Gir::SegA[%s, %k, %j] - %slack && %u <= $Gir::SegB[%s, %k, %j] + %slack)
         return %j;
   return -1;
}

// the girder something falling from girder %k at %u lands on (the bottom one runs the whole width)
function girLandLevel(%cl, %k, %u)
{
   for (%kk = %k - 1; %kk > 0; %kk--)
      if (girFloorAt(%cl, %kk, %u, 0) >= 0)
         return %kk;
   return 0;
}

// the ladder from girder %k (going up) that is within %tol of %u, or -1
function girLadderUp(%cl, %k, %u, %tol)
{
   %s = %cl.girStage;
   for (%j = 0; %j < $Gir::Ladders[%s]; %j++)
      if ($Gir::LK[%s, %j] == %k && mAbs($Gir::LU[%s, %j] - %u) <= %tol)
         return %j;
   return -1;
}

// where the climber meets a wall on girder %k
function girWallLo(%cl, %k)
{
   %x0 = $Gir::PX0[%cl.girStage, %k] + 0.7;
   if (%k == 5 && %x0 < -9)
      %x0 = -9;                                  // the brute's corner
   return %x0;
}

function girWallHi(%cl, %k)
{
   return $Gir::PX1[%cl.girStage, %k] - 0.7;
}

// ---------------------------------------------------------------------------------------------------------
// datablocks: deleted by DestroyServer, so defined at install and again after every CreateServer

function girDatablocks()
{
   if (!isObject(GirBomb))
   {
      // the barrels are the grenade shell, a round dot from any side (an item cannot be tipped over, a static shape can); a new
      // shape datablock needs the server's CRC challenge recomputed or every client is dropped a few seconds later
      eval("datablock StaticShapeData(GirBomb) { shapeFile = \"grenade_projectile.dts\"; };");
      retroRefreshCrc();
   }
   // a short, dense flame: the stock debris fire, living a third as long and ejecting twice as often
   if (!isObject(GirFlame))
      eval("datablock ParticleData(GirFlame) : DebrisFireParticle { lifetimeMS = 100; sizes[0] = 0.6; sizes[1] = 1.1; sizes[2] = 0.6; };");
   if (!isObject(GirFlameEmitter))
      eval("datablock ParticleEmitterData(GirFlameEmitter) : DebrisFireEmitter { ejectionPeriodMS = 8; particles = \"GirFlame\"; };");
   // a fireball: a bigger flame, blue so it reads apart from the barrels
   if (!isObject(GirBlaze))
      eval("datablock ParticleData(GirBlaze) : DebrisFireParticle { lifetimeMS = 130; sizes[0] = 1.0; sizes[1] = 1.6; sizes[2] = 0.7;"
         @ " colors[0] = \"0.55 0.75 1.0 1.0\"; colors[1] = \"0.3 0.5 1.0 0.8\"; colors[2] = \"0.1 0.2 0.9 0.0\"; };");
   if (!isObject(GirBlazeEmitter))
      eval("datablock ParticleEmitterData(GirBlazeEmitter) : DebrisFireEmitter { ejectionPeriodMS = 6; particles = \"GirBlaze\"; };");
   // force fields (no shape file, so they are safe to define from a script): a pale backdrop so the dark models stand out,
   // and an orange face on the sections that crumble
   if (!isObject(GirBack))
      eval("datablock ForceFieldBareData(GirBack) : defaultForceFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0; color = \"0.72 0.8 0.95\"; baseTranslucency = 0.22;"
         @ " needsNoPower = true; };");
   if (!isObject(GirCrack))
      eval("datablock ForceFieldBareData(GirCrack) : defaultForceFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0; color = \"1.0 0.45 0.1\"; baseTranslucency = 0.55;"
         @ " needsNoPower = true; };");
}

function girField(%db, %x, %y, %z, %sx, %sy, %sz)
{
   return new ForceFieldBare() {
      dataBlock = %db;
      position = %x SPC %y SPC %z;
      rotation = "1 0 0 0";
      scale = %sx SPC %sy SPC %sz;
   };
}

function girPurgeZones()
{
   %z = nameToID("MissionCleanup/PZones");
   if (%z > 0)
      %z.delete();
}

// a player model standing still: %armor on %x %y %z, scaled, facing along %yaw
function girActor(%armor, %scale, %x, %y, %z, %yaw)
{
   %p = new Player() {
      dataBlock = %armor;
   };
   %p.girActor = true;                          // no client: the weapon HUD calls are skipped (WeaponImage::onMount below)
   %p.setScale(%scale SPC %scale SPC %scale);
   %p.setTransform(%x SPC %y SPC %z SPC "0 0 1" SPC %yaw);
   %p.setVelocity("0 0 0");
   return %p;
}

// a stock model placed at run time (no datablock, like the mission file's)
function girStatic(%g, %shape, %x, %y, %z, %rot, %sx, %sy, %sz)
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

function girBoardX(%seat)
{
   return $Gir::SeatOffset[%seat] * $Gir::Spacing;
}

function girStageZ(%s)
{
   return $Gir::Z0 + %s * $Gir::StageRise;
}

function girZ0(%cl)
{
   return girStageZ(%cl.girStage);
}

function girPark(%obj)
{
   %obj.setTransform($Gir::Park);
}

function girFreeSeat()
{
   for (%s = 0; %s < $Gir::Seats; %s++)
   {
      %used = false;
      for (%i = 0; %i < ClientGroup.getCount(); %i++)
         if (ClientGroup.getObject(%i).girSeat $= %s)
            %used = true;
      if (!%used)
         return %s;
   }
   return "";
}

// the view: the client's own board, or the middle of the pair in a race (the two rails stand a little apart so they do not
// push each other). The seated player is parked out of sight behind it. The backdrop is lined up with the view.
function girView(%cl)
{
   %seat = %cl.girSeat;
   %z = girZ0(%cl) + $Gir::Height / 2 + $Gir::CamZShift;
   if (girVsOpp(%cl) !$= "")
   {
      %x = (girBoardX(0) + girBoardX(1)) / 2;
      %dist = $Gir::VsCamDist;
      %y = 0 - %dist - %seat * 2;
   }
   else
   {
      %x = girBoardX(%seat);
      %dist = $Gir::CamDist;
      %y = 0 - %dist;
   }
   %a = %x SPC %y SPC %z;
   if (%a $= %cl.girViewAt && isObject(%cl.retroRail))
      return;
   %cl.girViewAt = %a;
   retroAttachRail(%cl, %x, %y, %z, %x + %seat * 3, %y - $Gir::ParkBack - %seat * 3, %z);
   girBackdrop(%cl, %x, 0 - %y);
}

// one pale panel behind the board, scaled up about the view to line up with it
function girBackdrop(%cl, %camX, %dist)
{
   if (isObject(%cl.girBack))
      %cl.girBack.delete();
   %bx = girBoardX(%cl.girSeat);
   %k = (%dist + $Gir::BackY + 0.25) / (%dist - 1);
   %vc = $Gir::Height / 2 + $Gir::CamZShift;
   %cl.girBack = girField(GirBack, %camX + (%bx - 16 - %camX) * %k, $Gir::BackY, girZ0(%cl) + %vc + (-1 - %vc) * %k, 32 * %k, 0.5, 34 * %k);
   %cl.girGroup.add(%cl.girBack);
   girPurgeZones();
}

// ---------------------------------------------------------------------------------------------------------
// one board

function girMakeBoard(%cl)
{
   %seat = %cl.girSeat;
   %g = new SimGroup();
   MissionCleanup.add(%g);
   %cl.girGroup = %g;
   %bx = girBoardX(%seat);
   %z = girStageZ(0);
   // the stage's models come from the mission file (or girBuildStage); only the people are made here, from the stock armors
   %cl.girBrute = girActor("HeavyMaleBiodermArmor", $Gir::BruteScale, %bx - 12, 0, %z + $Gir::PV[5] + 0.05, 1.5708);
   %g.add(%cl.girBrute);
   // the brute carries a mortar and fires the barrels with it (no ammo, so the weapon never shoots a real shell)
   %cl.girBrute.mountImage(MortarImage, 0);
   %cl.girCaptive = girActor("MediumFemaleHumanArmor", $Gir::HumanScale, %bx - 3, 0, %z + $Gir::PV[6] + 0.05, 1.5708);
   %g.add(%cl.girCaptive);
   %cl.girClimber = girActor("MediumMaleHumanArmor", $Gir::HumanScale, %bx - 5, 0, %z + $Gir::PV[0] + 0.05, 1.5708);
   %g.add(%cl.girClimber);
   for (%i = 0; %i < $Gir::MaxBarrels; %i++)
   {
      %o = new StaticShape() {
         dataBlock = "GirBomb";
         position = $Gir::Park;
         rotation = "1 0 0 0";
      };
      %o.girProp = true;
      %o.setScale($Gir::BarrelScale SPC $Gir::BarrelScale SPC $Gir::BarrelScale);
      %g.add(%o);
      $Gir::BObj[%seat, %i] = %o;
      $Gir::BOn[%seat, %i] = 0;
      girPark(%o);
   }
   // the shock lances: the stock weapon item, spinning where it hangs (nobody picks it up: ItemData::onCollision below)
   for (%i = 0; %i < 2; %i++)
   {
      %o = new Item() {
         dataBlock = ShockLance;
         position = $Gir::Park;
         rotation = "1 0 0 0";
         static = true;
         rotate = true;
      };
      %o.girProp = true;
      %o.setScale($Gir::LanceScale SPC $Gir::LanceScale SPC $Gir::LanceScale);
      %g.add(%o);
      %cl.girLanceObj[%i] = %o;
   }
   %cl.girStage = "";
   %cl.girStageGroup = "";
   %cl.girViewAt = "";
}

// move a board to stage %s: build its models (the first stage's are in the mission file), and move the people, the
// no-gravity zone, the view and the backdrop up to it
function girSetStage(%cl, %s)
{
   if (%cl.girStage $= %s)
   {
      girView(%cl);
      return;
   }
   %cl.girStage = %s;
   girBuildStage(%cl);
   %bx = girBoardX(%cl.girSeat);
   %z = girZ0(%cl);
   %cl.girBrute.setTransform((%bx - 12) SPC 0 SPC (%z + $Gir::PV[5] + 0.05) SPC "0 0 1 1.5708");
   %cl.girCaptive.setTransform((%bx - 3) SPC 0 SPC (%z + $Gir::PV[6] + 0.05) SPC "0 0 1 1.5708");
   // a zone with no gravity over the board: a client simulates a ghost player between server updates, and with nothing under
   // him the climber would sag and snap back with every update. The zone is a stock object (the force fields make them too).
   if (isObject(%cl.girZone))
      %cl.girZone.delete();
   %cl.girZone = new PhysicalZone() {
      position = (%bx - 16) SPC -3 SPC (%z - 2);
      rotation = "1 0 0 0";
      scale = "32 6 40";
      polyhedron = "0.000000 1.0000000 0.0000000 1.0000000 0.0000000 0.0000000 0.0000000 -1.0000000 0.0000000 0.0000000 0.0000000 1.0000000";
      velocityMod = 1.0;
      gravityMod = 0.0;
      appliedForce = "0 0 0";
   };
   %cl.girGroup.add(%cl.girZone);
   %cl.girViewAt = "";
   girView(%cl);
}

// every section standing again; for a built stage, its models made
function girBuildStage(%cl)
{
   %seat = %cl.girSeat;
   %s = %cl.girStage;
   if (isObject(%cl.girStageGroup))
      %cl.girStageGroup.delete();
   %cl.girStageGroup = "";
   for (%k = 0; %k < $Gir::Girders; %k++)
      for (%j = 0; %j < $Gir::SegN[%s, %k]; %j++)
      {
         $Gir::SegOn[%seat, %k, %j] = 1;
         $Gir::SegLoad[%seat, %k, %j] = 0;
      }
   if (%s == 0)
      return;
   %g = new SimGroup();
   %cl.girGroup.add(%g);
   %cl.girStageGroup = %g;
   %bx = girBoardX(%seat);
   %z = girZ0(%cl);
   for (%k = 0; %k < $Gir::Girders; %k++)
      for (%j = 0; %j < $Gir::SegN[%s, %k]; %j++)
         girMakeSeg(%cl, %k, %j);
   // the ladders, as the mission file's: the girders' container thinned to two rails and three rungs (the game has no pole
   // model)
   %h = $Gir::GirderGap - $Gir::Thick;
   for (%j = 0; %j < $Gir::Ladders[%s]; %j++)
   {
      %x = %bx + $Gir::LU[%s, %j];
      %z0 = %z + $Gir::PV[$Gir::LK[%s, %j]];
      girStatic(%g, "stackable1l.dts", %x - 0.55, $Gir::LadderY, %z0, "1 0 0 0", 0.2 / 5.1, 0.2 / 2.1, %h / 2.05);
      girStatic(%g, "stackable1l.dts", %x + 0.55, $Gir::LadderY, %z0, "1 0 0 0", 0.2 / 5.1, 0.2 / 2.1, %h / 2.05);
      for (%r = 1; %r <= 3; %r++)
         girStatic(%g, "stackable1l.dts", %x, $Gir::LadderY, %z0 + %r * %h / 4 - 0.075, "1 0 0 0", 1.3 / 5.1, 0.15 / 2.1, 0.15 / 2.05);
   }
   girStatic(%g, "stackable2m.dts", %bx + $Gir::DrumU, 0, %z + $Gir::GirderV0, "1 0 0 0", 1.4, 1.4, 1.5);
}

// one girder section: a cargo container (5.1 x 2.1 x 2.05, origin at the bottom centre) stretched out and flattened, with an
// orange face if it crumbles
function girMakeSeg(%cl, %k, %j)
{
   %seat = %cl.girSeat;
   %s = %cl.girStage;
   %a = $Gir::SegA[%s, %k, %j];
   %b = $Gir::SegB[%s, %k, %j];
   %bx = girBoardX(%seat);
   %top = girZ0(%cl) + $Gir::PV[%k];
   $Gir::SegObj[%seat, %k, %j] = girStatic(%cl.girStageGroup, "stackable1l.dts", %bx + (%a + %b) / 2, 0, %top - $Gir::Thick, "1 0 0 0",
      (%b - %a) / 5.1, 1, $Gir::Thick / 2.05);
   $Gir::SegMark[%seat, %k, %j] = "";
   if ($Gir::SegF[%s, %k, %j])
   {
      %m = girField(GirCrack, %bx + %a + 0.1, -1.12, %top - $Gir::Thick - 0.02, %b - %a - 0.2, 0.06, $Gir::Thick + 0.06);
      %cl.girStageGroup.add(%m);
      $Gir::SegMark[%seat, %k, %j] = %m;
      girPurgeZones();
   }
}

// a section gives way
function girCrumble(%cl, %k, %j)
{
   %seat = %cl.girSeat;
   %s = %cl.girStage;
   $Gir::SegOn[%seat, %k, %j] = 0;
   if (isObject($Gir::SegObj[%seat, %k, %j]))
      $Gir::SegObj[%seat, %k, %j].delete();
   if (isObject($Gir::SegMark[%seat, %k, %j]))
      $Gir::SegMark[%seat, %k, %j].delete();
   $Gir::SegObj[%seat, %k, %j] = "";
   $Gir::SegMark[%seat, %k, %j] = "";
   %bx = girBoardX(%seat);
   %z = girZ0(%cl) + $Gir::PV[%k] - $Gir::Thick / 2;
   %a = $Gir::SegA[%s, %k, %j];
   %b = $Gir::SegB[%s, %k, %j];
   for (%f = 0; %f <= 4; %f++)
      girSpark(%bx + %a + (%b - %a) * %f / 4, %z);
}

// the sections that crumbled stand again
function girRestoreSegs(%cl)
{
   %seat = %cl.girSeat;
   %s = %cl.girStage;
   for (%k = 0; %k < $Gir::Girders; %k++)
      for (%j = 0; %j < $Gir::SegN[%s, %k]; %j++)
      {
         $Gir::SegLoad[%seat, %k, %j] = 0;
         if (!$Gir::SegOn[%seat, %k, %j])
         {
            $Gir::SegOn[%seat, %k, %j] = 1;
            if (%s > 0)
               girMakeSeg(%cl, %k, %j);
         }
      }
}

// a barrel's shape and flame at (%u, %v): lying along the girder, or nose down while it falls or climbs down
function girPlaceBarrel(%cl, %i, %u, %v, %dir, %falling)
{
   %seat = %cl.girSeat;
   %x = girBoardX(%seat) + %u;
   %z = girZ0(%cl) + %v - $Gir::BarrelDrop;
   %o = $Gir::BObj[%seat, %i];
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
   if (%now >= $Gir::BSpark[%seat, %i])
   {
      $Gir::BSpark[%seat, %i] = %now + $Gir::SparkMs;
      if (%falling)
         girSpark(%x, %z - 0.3);
      else
         girSpark(%x + %dir * 0.3, %z);
   }
}

function girPuff(%emitter, %x, %z, %lifeMs)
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

function girSpark(%x, %z)
{
   girPuff("GirFlameEmitter", %x, %z, $Gir::SparkLifeMs);
}

function girParkBarrel(%cl, %i)
{
   $Gir::BOn[%cl.girSeat, %i] = 0;
   girPark($Gir::BObj[%cl.girSeat, %i]);
}

// the climber's model at his position, moving at the velocity that makes it run, climb or fall
function girPlaceClimber(%cl)
{
   %feet = %cl.girMV - $Gir::ClimberSize / 2;
   %yaw = 1.5708;                       // this engine turns the other way round: +90 degrees faces right
   if (%cl.girFace < 0)
      %yaw = -1.5708;
   if (%cl.girMode $= "climb")
      %yaw = 0;
   // The engine moves him by his velocity, which a client interpolates smoothly; a teleport every tick would make it snap
   // instead. So he is only placed when he turns, when he is sent back to the start, or when he has drifted off the spot he
   // should be at (nothing is solid under him, so gravity is cancelled in the velocity below).
   %gx = girBoardX(%cl.girSeat) + %cl.girU;
   %gz = girZ0(%cl) + %feet + 0.03;
   %t = %cl.girClimber.getTransform();
   if (%cl.girYaw !$= %yaw || mAbs(getWord(%t, 0) - %gx) > $Gir::ClimberSlack || mAbs(getWord(%t, 2) - %gz) > $Gir::ClimberSlack)
   {
      %cl.girClimber.setTransform(%gx SPC 0 SPC %gz SPC "0 0 1" SPC %yaw);
      %cl.girYaw = %yaw;
   }
   %cl.girClimber.setVelocity(%cl.girVX SPC 0 SPC (%cl.girVZ + $Gir::GravComp));
   // a standalone player has nothing solid under it, so the engine never picks a walk cycle, and its own thread would not
   // stride even when set by name. A script thread (slot 0) plays the run cycle at full speed whatever the velocity is.
   %anim = "root";
   if (%cl.girMode $= "jump" || %cl.girVX != 0 || %cl.girVZ != 0)
      %anim = "run";
   if (%anim !$= %cl.girAnim)
   {
      %cl.girAnim = %anim;
      if (%anim $= "run")
         %cl.girClimber.playThread(0, "run");
      else
         %cl.girClimber.stopThread(0);
   }
   if (%anim $= "run" && $ArcadeActors::Loaded)            // this engine has no isFunction()
      arcadeActorKeepLoop(%cl.girClimber);
}

// ---------------------------------------------------------------------------------------------------------
// the game

function girStartGame(%cl)
{
   %cl.girScore = 0;
   %cl.girLives = $Gir::Lives;
   %cl.girLevel = 1;
   %cl.girRecorded = false;
   girNewLevel(%cl);
}

// the stage for the current level: 1 2 3 1 2 3 ...
function girNewLevel(%cl)
{
   girSetStage(%cl, (%cl.girLevel - 1) % $Gir::Stages);
   %cl.girBonus = 3000;
   %cl.girBonusAt = getSimTime() + 1500;
   girRespawn(%cl);
   %cl.girState = "play";
   girHud(%cl);
}

// the climber back at the start; the barrels, fireballs and lance cleared, the crumbled sections standing again
function girRespawn(%cl)
{
   %seat = %cl.girSeat;
   %now = getSimTime();
   for (%i = 0; %i < $Gir::MaxBarrels; %i++)
      girParkBarrel(%cl, %i);
   for (%f = 0; %f < $Gir::MaxFire; %f++)
      $Gir::FOn[%seat, %f] = 0;
   %cl.girDrumLit = false;
   %cl.girFirePending = $Gir::StageFires[%cl.girStage];
   %cl.girFireAt = %now + 2500;
   girRestoreSegs(%cl);
   girLanceDrop(%cl);
   for (%i = 0; %i < 2; %i++)
   {
      %cl.girLanceTaken[%i] = false;
      %o = %cl.girLanceObj[%i];
      if (%i < $Gir::Lances[%cl.girStage])
      {
         %k = $Gir::LanceK[%cl.girStage, %i];
         %o.setTransform((girBoardX(%seat) + $Gir::LanceU[%cl.girStage, %i]) SPC 0 SPC (girZ0(%cl) + $Gir::PV[%k] + $Gir::LanceLift - 0.5) SPC "1 0 0 0");
      }
      else
         girPark(%o);
   }
   %cl.girU = -5;
   %cl.girFace = 1;
   %cl.girVX = 0;
   %cl.girVZ = 0;
   %cl.girPl = 0;
   %cl.girMode = "ground";
   %cl.girMV = $Gir::PV[0] + $Gir::ClimberSize / 2;
   %cl.girAnim = "";
   %cl.girYaw = "";
   %cl.girClimber.stopThread(0);
   %cl.girClimber.setActionThread("root", false, false);        // lets go of the held death pose
   girPlaceClimber(%cl);
   %cl.girJump = false;
   %cl.girThrowAt = %now + 1800;
}

function girHud(%cl)
{
   %opp = girVsOpp(%cl);
   if (%opp !$= "")
   {
      %lance = "";
      if (%cl.girLanceUntil > getSimTime())
         %lance = "    LANCE " @ mCeil((%cl.girLanceUntil - getSimTime()) / 1000);
      bottomPrint(%cl, "RACE  " @ $Gir::StageName[%cl.girStage] @ "    YOU " @ %cl.girWins @ " - " @ %opp.girWins @ " " @ %opp.nameBase
         @ "    SCORE " @ %cl.girScore @ "    BONUS " @ %cl.girBonus @ %lance, 0, 1);
      return;
   }
   if (%cl.girState $= "over")
   {
      bottomPrint(%cl, "GAME OVER    SCORE " @ %cl.girScore, 0, 1);
      return;
   }
   if (%cl.girState $= "win")
   {
      bottomPrint(%cl, "RESCUED!    BONUS " @ %cl.girBonus @ "    SCORE " @ %cl.girScore, 0, 1);
      return;
   }
   %lance = "";
   if (%cl.girLanceUntil > getSimTime())
      %lance = "    LANCE " @ mCeil((%cl.girLanceUntil - getSimTime()) / 1000);
   bottomPrint(%cl, $Gir::StageName[%cl.girStage] @ "    SCORE " @ %cl.girScore @ "    LIVES " @ %cl.girLives @ "    LEVEL " @ %cl.girLevel
      @ "    BONUS " @ %cl.girBonus @ %lance @ "    HIGH " @ girHighBest(), 0, 1);
}

function girDie(%cl)
{
   if (%cl.girState !$= "play")
      return;
   %cl.girVX = 0;
   %cl.girVZ = 0;
   girLanceDrop(%cl);
   %cl.girClimber.setVelocity("0 0 0");
   %cl.girClimber.setActionThread("death1", true);
   if (girVsOpp(%cl) !$= "")
   {
      // a race: back to the bottom, no life lost
      %cl.girState = "dead";
      %cl.girRespawnAt = getSimTime() + $Gir::RespawnMs;
      return;
   }
   %cl.girLives--;
   if (%cl.girLives <= 0)
   {
      %cl.girState = "over";
      %cl.girOverAt = getSimTime() + $Gir::GameOverMs;
      %rank = girHighRecord(%cl);
      girHighShow(%cl, %rank, $Gir::GameOverMs / 1000);
      messageAll('MsgGirders', '\c1%1 is done (%2 points, level %3).', %cl.name, %cl.girScore, %cl.girLevel);
   }
   else
   {
      %cl.girState = "dead";
      %cl.girRespawnAt = getSimTime() + $Gir::RespawnMs;
   }
   girHud(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// the climber: on a girder, on a ladder, in the air, or falling through a gap

function girMoveClimber(%cl, %dt, %now)
{
   %m = %cl.girPadMask;
   %walk = 0;
   if (%m & 4)
      %walk = -1;
   else if (%m & 8)
      %walk = 1;
   if (%walk != 0)
      %cl.girFace = %walk;
   %cl.girVX = 0;
   %cl.girVZ = 0;
   %k = %cl.girPl;
   %armed = %cl.girLanceUntil > %now;           // holding the lance: no jumping or climbing
   if (%cl.girMode $= "ground")
   {
      %cl.girU += %walk * $Gir::WalkSpeed * %dt;
      %cl.girVX = %walk * $Gir::WalkSpeed;
      %x0 = girWallLo(%cl, %k);
      %x1 = girWallHi(%cl, %k);
      if (%cl.girU < %x0) %cl.girU = %x0;
      if (%cl.girU > %x1) %cl.girU = %x1;
      if (%cl.girU == %x0 || %cl.girU == %x1)
         %cl.girVX = 0;                              // at the end of the girder he stands, so he does not run on the spot
      %under = girFloorAt(%cl, %k, %cl.girU, $Gir::StandSlack);
      if (%under < 0)
         girStartFall(%cl);
      else
      {
         // a crumbling section gives way a moment after he stands on it
         %s = %cl.girStage;
         %seat = %cl.girSeat;
         if ($Gir::SegF[%s, %k, %under])
         {
            $Gir::SegLoad[%seat, %k, %under] += %dt * 1000;
            if ($Gir::SegLoad[%seat, %k, %under] >= $Gir::CrumbleMs)
            {
               girCrumble(%cl, %k, %under);
               if (girFloorAt(%cl, %k, %cl.girU, $Gir::StandSlack) < 0)
                  girStartFall(%cl);
            }
         }
      }
      if (%cl.girMode !$= "ground")
         %cl.girJump = false;
      else if (%cl.girJump && !%armed)
      {
         %cl.girMode = "jump";
         %cl.girT = 0;
         %cl.girJumpVX = %cl.girVX;
         %cl.girJumpN++;
      }
      else if ((%m & 1) && !%armed)
      {
         %j = girLadderUp(%cl, %k, %cl.girU, 0.8);
         if (%j >= 0)
         {
            %cl.girMode = "climb";
            %cl.girLad = %j;
            %cl.girU = $Gir::LU[%cl.girStage, %j];
            %cl.girV = $Gir::PV[%k];
         }
      }
      else if ((%m & 2) && %k > 0 && !%armed)
      {
         %j = girLadderUp(%cl, %k - 1, %cl.girU, 0.8);
         if (%j >= 0)
         {
            %cl.girMode = "climb";
            %cl.girLad = %j;
            %cl.girU = $Gir::LU[%cl.girStage, %j];
            %cl.girV = $Gir::PV[%k];
         }
      }
      %cl.girJump = false;
   }
   else if (%cl.girMode $= "climb")
   {
      %lo = $Gir::LK[%cl.girStage, %cl.girLad];
      %v0 = $Gir::PV[%lo];
      %v1 = $Gir::PV[%lo + 1];
      if (%m & 1)
      {
         %cl.girV += $Gir::ClimbSpeed * %dt;
         %cl.girVZ = $Gir::ClimbSpeed;
      }
      else if (%m & 2)
      {
         %cl.girV -= $Gir::ClimbSpeed * %dt;
         %cl.girVZ = -$Gir::ClimbSpeed;
      }
      if (%cl.girV >= %v1)
      {
         %cl.girPl = %lo + 1;
         %cl.girMode = "ground";
      }
      else if (%cl.girV <= %v0)
      {
         %cl.girPl = %lo;
         %cl.girMode = "ground";
      }
      %cl.girJump = false;
   }
   else if (%cl.girMode $= "jump")
   {
      // in the air: carry on sideways, up and down along an arc; he lands on the girder he left, or drops through a gap
      %cl.girT += %dt;
      %cl.girU += %cl.girJumpVX * %dt;
      %cl.girVX = %cl.girJumpVX;
      %cl.girVZ = $Gir::JumpHeight * 4 * (1 - 2 * %cl.girT / $Gir::JumpSecs) / $Gir::JumpSecs;
      %x0 = girWallLo(%cl, %k);
      %x1 = girWallHi(%cl, %k);
      if (%cl.girU < %x0) %cl.girU = %x0;
      if (%cl.girU > %x1) %cl.girU = %x1;
      if (%cl.girU == %x0 || %cl.girU == %x1)
      {
         %cl.girJumpVX = 0;
         %cl.girVX = 0;
      }
      if (%cl.girT >= $Gir::JumpSecs)
      {
         %cl.girMode = "ground";
         if (girFloorAt(%cl, %k, %cl.girU, $Gir::StandSlack) < 0)
            girStartFall(%cl);
      }
      %cl.girJump = false;
   }
   else
   {
      // falling through a gap: the fall itself is fatal, on whatever girder he hits
      %cl.girFallVel += $Gir::FallG * %dt;
      %cl.girV -= %cl.girFallVel * %dt;
      %cl.girVZ = 0 - %cl.girFallVel;
      %land = $Gir::PV[%cl.girFallTo];
      if (%cl.girV <= %land)
      {
         %cl.girV = %land;
         %cl.girPl = %cl.girFallTo;
         %cl.girMV = %cl.girV + $Gir::ClimberSize / 2;
         girDie(%cl);
         return;
      }
      %cl.girJump = false;
   }
   // where he is: the height of his middle above the stage's floor
   if (%cl.girMode $= "climb" || %cl.girMode $= "fall")
      %cl.girMV = %cl.girV + $Gir::ClimberSize / 2;
   else if (%cl.girMode $= "jump")
   {
      %s = %cl.girT / $Gir::JumpSecs;
      %cl.girMV = $Gir::PV[%cl.girPl] + $Gir::ClimberSize / 2 + $Gir::JumpHeight * 4 * %s * (1 - %s);
   }
   else
      %cl.girMV = $Gir::PV[%cl.girPl] + $Gir::ClimberSize / 2;
   // the goal
   if (%cl.girPl == 6 && %cl.girMode $= "ground" && %cl.girU < -1)
   {
      if (girVsOpp(%cl) !$= "")
      {
         girVsRoundOver(%cl);
         return;
      }
      %cl.girScore += 1000 + %cl.girBonus;
      %cl.girState = "win";
      %cl.girWinAt = %now + $Gir::WinMs;
      girLanceDrop(%cl);
      %cl.girVX = 0;
      %cl.girVZ = 0;
      %cl.girClimber.setVelocity("0 0 0");
      girHud(%cl);
   }
}

function girStartFall(%cl)
{
   %cl.girMode = "fall";
   %cl.girV = $Gir::PV[%cl.girPl];
   %cl.girFallVel = 0;
   %cl.girFallTo = girLandLevel(%cl, %cl.girPl, %cl.girU);
   girLanceDrop(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// the barrels: on a girder (1), falling to the girder below (2), down a ladder (3), out of the mortar (4)

// which ladders a barrel will take, decided when it is thrown so the two boards of a race get the same barrels
function girRolls(%s)
{
   %r = "";
   for (%j = 0; %j < $Gir::Ladders[%s]; %j++)
      %r = %r SPC (getRandom() < $Gir::LadderChance ? 1 : 0);
   return trim(%r);
}

function girThrowGap(%level)
{
   %gap = 2700 - %level * 250;
   if (%gap < 1200)
      %gap = 1200;
   return %gap * (0.7 + getRandom() * 0.6);
}

function girThrow(%cl, %rolls)
{
   %seat = %cl.girSeat;
   // the mortar stays level, and fires: a flash of flame at its muzzle as the barrel leaves
   girSpark(girBoardX(%seat) + $Gir::MuzzleU, girZ0(%cl) + $Gir::PV[5] + $Gir::MuzzleV);
   for (%i = 0; %i < $Gir::MaxBarrels; %i++)
      if ($Gir::BOn[%seat, %i] == 0)
      {
         // out of the mortar's muzzle in a short arc, landing on the girder and rolling from there (state 4)
         $Gir::BOn[%seat, %i] = 4;
         $Gir::BU[%seat, %i] = $Gir::MuzzleU;
         $Gir::BPl[%seat, %i] = 5;
         $Gir::BD[%seat, %i] = 1;
         $Gir::BV[%seat, %i] = $Gir::PV[5] + $Gir::MuzzleV;
         $Gir::BVy[%seat, %i] = -$Gir::MuzzleUp;
         $Gir::BLast[%seat, %i] = -1;
         $Gir::BScored[%seat, %i] = false;
         $Gir::BRoll[%seat, %i] = %rolls;
         return;
      }
}

function girBarrels(%cl, %dt, %now)
{
   %seat = %cl.girSeat;
   %speed = $Gir::BarrelSpeed * (1 + (%cl.girLevel - 1) * 0.12);
   if (%speed > 9)
      %speed = 9;
   for (%i = 0; %i < $Gir::MaxBarrels; %i++)
   {
      %st = $Gir::BOn[%seat, %i];
      if (%st == 0)
         continue;
      %k = $Gir::BPl[%seat, %i];
      if (%st == 1)
      {
         $Gir::BU[%seat, %i] += $Gir::BD[%seat, %i] * %speed * %dt;
         %u = $Gir::BU[%seat, %i];
         if (%k == 0)
         {
            // along the bottom: into the drum on the left, off the board on the right
            if (%u < $Gir::DrumU + 0.6)
            {
               girParkBarrel(%cl, %i);
               girDrumHit(%cl, %now);
               continue;
            }
            if (%u > 14.5)
            {
               girParkBarrel(%cl, %i);
               continue;
            }
         }
         else if (girFloorAt(%cl, %k, %u, 0) < 0)
         {
            // off the end or into a gap: fall to the girder below and come back the other way
            $Gir::BOn[%seat, %i] = 2;
            $Gir::BVy[%seat, %i] = 0;
            $Gir::BD[%seat, %i] = -$Gir::BD[%seat, %i];
            $Gir::BPl[%seat, %i] = girLandLevel(%cl, %k, %u);
         }
         else
         {
            // maybe take a ladder down
            %j = girLadderUp(%cl, %k - 1, %u, 0.25);
            if (%j >= 0 && $Gir::BLast[%seat, %i] != %j)
            {
               $Gir::BLast[%seat, %i] = %j;
               if (getWord($Gir::BRoll[%seat, %i], %j) == 1)
               {
                  $Gir::BOn[%seat, %i] = 3;
                  $Gir::BU[%seat, %i] = $Gir::LU[%cl.girStage, %j];
                  $Gir::BPl[%seat, %i] = %k - 1;
               }
            }
         }
      }
      else if (%st == 4)
      {
         $Gir::BVy[%seat, %i] += $Gir::BarrelFall * %dt;
         $Gir::BV[%seat, %i] -= $Gir::BVy[%seat, %i] * %dt;
         $Gir::BU[%seat, %i] += $Gir::MuzzleSpeed * %dt;
         %land = $Gir::PV[5] + $Gir::BarrelSize / 2;
         if ($Gir::BV[%seat, %i] <= %land)
         {
            $Gir::BV[%seat, %i] = %land;
            $Gir::BOn[%seat, %i] = 1;
         }
      }
      else if (%st == 2)
      {
         $Gir::BVy[%seat, %i] += $Gir::BarrelFall * %dt;
         $Gir::BV[%seat, %i] -= $Gir::BVy[%seat, %i] * %dt;
         $Gir::BU[%seat, %i] += $Gir::BD[%seat, %i] * 1.5 * %dt;
         %land = $Gir::PV[$Gir::BPl[%seat, %i]] + $Gir::BarrelSize / 2;
         if ($Gir::BV[%seat, %i] <= %land)
         {
            $Gir::BV[%seat, %i] = %land;
            $Gir::BOn[%seat, %i] = 1;
         }
      }
      else
      {
         %land = $Gir::PV[$Gir::BPl[%seat, %i]] + $Gir::BarrelSize / 2;
         $Gir::BV[%seat, %i] -= 4 * %dt;
         if ($Gir::BV[%seat, %i] <= %land)
         {
            $Gir::BV[%seat, %i] = %land;
            $Gir::BOn[%seat, %i] = 1;
         }
      }
      if ($Gir::BOn[%seat, %i] == 1)
         $Gir::BV[%seat, %i] = $Gir::PV[$Gir::BPl[%seat, %i]] + $Gir::BarrelSize / 2;
      // the lance smashes it; otherwise touching it is a death, and under him while he jumps is a clean jump
      if (girLanceHits(%cl, $Gir::BU[%seat, %i], $Gir::BV[%seat, %i], %now))
      {
         girSmash(%cl, $Gir::BU[%seat, %i], $Gir::BV[%seat, %i], 300);
         girParkBarrel(%cl, %i);
         continue;
      }
      %du = mAbs($Gir::BU[%seat, %i] - %cl.girU);
      %dv = %cl.girMV - $Gir::BV[%seat, %i];
      if (%du < 1.0)
      {
         if (mAbs(%dv) < 1.2)
         {
            girDie(%cl);
            return;
         }
         if (%dv > 1.2 && %dv < 3.8 && %cl.girMode $= "jump" && !$Gir::BScored[%seat, %i])
         {
            $Gir::BScored[%seat, %i] = true;
            %cl.girScore += 100;
            girHud(%cl);
         }
      }
      %b = $Gir::BOn[%seat, %i];
      girPlaceBarrel(%cl, %i, $Gir::BU[%seat, %i], $Gir::BV[%seat, %i], $Gir::BD[%seat, %i], %b == 2 || %b == 3);
   }
}

// ---------------------------------------------------------------------------------------------------------
// the drum and the fireballs: walking a girder (1), on a ladder (2), leaping out of the drum (3)

function girFireCap(%cl)
{
   %c = 1 + mFloor((%cl.girLevel - 1) / 2);
   if (%c > $Gir::MaxFire)
      %c = $Gir::MaxFire;
   return %c;
}

// a barrel in the drum lights it, and a fireball leaps out (as many as the level allows)
function girDrumHit(%cl, %now)
{
   %cl.girDrumLit = true;
   girFireSpawn(%cl);
}

function girFireSpawn(%cl)
{
   %seat = %cl.girSeat;
   %n = 0;
   %free = -1;
   for (%f = 0; %f < $Gir::MaxFire; %f++)
   {
      if ($Gir::FOn[%seat, %f])
         %n++;
      else if (%free < 0)
         %free = %f;
   }
   if (%free < 0 || %n >= girFireCap(%cl))
      return;
   $Gir::FOn[%seat, %free] = 3;
   $Gir::FU[%seat, %free] = $Gir::DrumU;
   $Gir::FV[%seat, %free] = $Gir::PV[0] + 2.6;
   $Gir::FVy[%seat, %free] = -5;
   $Gir::FD[%seat, %free] = 1;
   $Gir::FK[%seat, %free] = 0;
   $Gir::FLast[%seat, %free] = -1;
   $Gir::FScored[%seat, %free] = "";
   $Gir::FPuff[%seat, %free] = 0;
}

function girFires(%cl, %dt, %now)
{
   %seat = %cl.girSeat;
   %s = %cl.girStage;
   // the fireballs this stage starts with leap out of the drum one after another
   if (%cl.girFirePending > 0 && %now >= %cl.girFireAt)
   {
      %cl.girFirePending--;
      %cl.girFireAt = %now + 3000;
      %cl.girDrumLit = true;
      girFireSpawn(%cl);
   }
   // the lit drum burns
   if (%cl.girDrumLit && %now >= %cl.girDrumPuff)
   {
      %cl.girDrumPuff = %now + 120;
      girPuff("GirBlazeEmitter", girBoardX(%seat) + $Gir::DrumU, girZ0(%cl) + $Gir::GirderV0 + 3.1, 150);
   }
   %speed = $Gir::FireSpeed + (%cl.girLevel - 1) * 0.2;
   if (%speed > 3.6)
      %speed = 3.6;
   for (%f = 0; %f < $Gir::MaxFire; %f++)
   {
      %st = $Gir::FOn[%seat, %f];
      if (!%st)
         continue;
      %k = $Gir::FK[%seat, %f];
      if (%st == 3)
      {
         $Gir::FVy[%seat, %f] += $Gir::BarrelFall * %dt;
         $Gir::FV[%seat, %f] -= $Gir::FVy[%seat, %f] * %dt;
         $Gir::FU[%seat, %f] += 2.5 * %dt;
         %land = $Gir::PV[0] + $Gir::FireHeight;
         if ($Gir::FVy[%seat, %f] > 0 && $Gir::FV[%seat, %f] <= %land)
         {
            $Gir::FV[%seat, %f] = %land;
            $Gir::FOn[%seat, %f] = 1;
         }
      }
      else if (%st == 1)
      {
         // the section under it crumbled: it drops to the girder below
         if (girFloorAt(%cl, %k, $Gir::FU[%seat, %f], $Gir::StandSlack) < 0)
         {
            %k = girLandLevel(%cl, %k, $Gir::FU[%seat, %f]);
            $Gir::FK[%seat, %f] = %k;
         }
         if (getRandom() < $Gir::FireTurn * %dt)
            $Gir::FD[%seat, %f] = -$Gir::FD[%seat, %f];
         %d = $Gir::FD[%seat, %f];
         %nu = $Gir::FU[%seat, %f] + %d * %speed * %dt;
         // turn round at a wall or the edge of a gap
         if (%nu < girWallLo(%cl, %k) || %nu > girWallHi(%cl, %k) || girFloorAt(%cl, %k, %nu + %d * 0.4, 0) < 0)
            $Gir::FD[%seat, %f] = -%d;
         else
            $Gir::FU[%seat, %f] = %nu;
         %u = $Gir::FU[%seat, %f];
         // maybe take a ladder, more often towards the climber (never up to the captive)
         %up = -1;
         if (%k < 5)
            %up = girLadderUp(%cl, %k, %u, 0.15);
         %down = -1;
         if (%k > 0)
            %down = girLadderUp(%cl, %k - 1, %u, 0.15);
         %j = %up >= 0 ? %up : %down;
         if (%j >= 0 && $Gir::FLast[%seat, %f] != %j)
         {
            $Gir::FLast[%seat, %f] = %j;
            %chance = $Gir::FireLadder;
            if ((%j == %up && %cl.girPl > %k) || (%j == %down && %cl.girPl < %k))
               %chance = 0.6;
            if (getRandom() < %chance)
            {
               $Gir::FOn[%seat, %f] = 2;
               $Gir::FU[%seat, %f] = $Gir::LU[%s, %j];
               $Gir::FTo[%seat, %f] = %j == %up ? %k + 1 : %k - 1;
            }
         }
         if ($Gir::FOn[%seat, %f] == 1)
            $Gir::FV[%seat, %f] = $Gir::PV[%k] + $Gir::FireHeight;
      }
      else
      {
         %to = $Gir::FTo[%seat, %f];
         %target = $Gir::PV[%to] + $Gir::FireHeight;
         if (%to > %k)
         {
            $Gir::FV[%seat, %f] += $Gir::FireClimb * %dt;
            if ($Gir::FV[%seat, %f] >= %target)
               %arrived = true;
            else
               %arrived = false;
         }
         else
         {
            $Gir::FV[%seat, %f] -= $Gir::FireClimb * %dt;
            if ($Gir::FV[%seat, %f] <= %target)
               %arrived = true;
            else
               %arrived = false;
         }
         if (%arrived)
         {
            $Gir::FV[%seat, %f] = %target;
            $Gir::FK[%seat, %f] = %to;
            $Gir::FOn[%seat, %f] = 1;
         }
      }
      %fu = $Gir::FU[%seat, %f];
      %fv = $Gir::FV[%seat, %f];
      if (girLanceHits(%cl, %fu, %fv, %now))
      {
         girSmash(%cl, %fu, %fv, 500);
         $Gir::FOn[%seat, %f] = 0;
         continue;
      }
      %du = mAbs(%fu - %cl.girU);
      %dv = %cl.girMV - %fv;
      if (%du < 0.8 && mAbs(%dv) < 1.1)
      {
         girDie(%cl);
         return;
      }
      if (%du < 1.0 && %dv > 1.1 && %dv < 3.8 && %cl.girMode $= "jump" && $Gir::FScored[%seat, %f] !$= %cl.girJumpN)
      {
         $Gir::FScored[%seat, %f] = %cl.girJumpN;
         %cl.girScore += 100;
         girHud(%cl);
      }
      if (%now >= $Gir::FPuff[%seat, %f])
      {
         $Gir::FPuff[%seat, %f] = %now + $Gir::SparkMs;
         girPuff("GirBlazeEmitter", girBoardX(%seat) + %fu, girZ0(%cl) + %fv, $Gir::SparkLifeMs + 20);
      }
   }
}

// ---------------------------------------------------------------------------------------------------------
// the shock lance

// take a lance by jumping up to it; while it lasts the climber holds it, and it flickers before it runs out
function girLances(%cl, %now)
{
   %s = %cl.girStage;
   for (%i = 0; %i < $Gir::Lances[%s]; %i++)
   {
      if (%cl.girLanceTaken[%i] || %cl.girPl != $Gir::LanceK[%s, %i] || %cl.girMode $= "climb" || %cl.girMode $= "fall")
         continue;
      if (mAbs(%cl.girU - $Gir::LanceU[%s, %i]) < 1.0 && mAbs(%cl.girMV - ($Gir::PV[%cl.girPl] + $Gir::LanceLift)) < 1.0)
      {
         %cl.girLanceTaken[%i] = true;
         girPark(%cl.girLanceObj[%i]);
         %cl.girLanceUntil = %now + $Gir::LanceMs;
         %cl.girLanceShownS = "";
         // he lands from the jump that took it and keeps it from there
      }
   }
   if (%cl.girLanceUntil > %now)
   {
      %left = %cl.girLanceUntil - %now;
      %show = 1;
      if (%left < $Gir::LanceWarnMs && mFloor(%left / 250) % 2 == 1)
         %show = 0;
      if (%show != %cl.girLanceShown)
      {
         %cl.girLanceShown = %show;
         if (%show)
            %cl.girClimber.mountImage(ShockLanceImage, 0);
         else
            %cl.girClimber.unmountImage(0);
      }
      %secs = mCeil(%left / 1000);
      if (%secs !$= %cl.girLanceShownS)
      {
         %cl.girLanceShownS = %secs;
         girHud(%cl);
      }
   }
   else if (%cl.girLanceShown || %cl.girLanceShownS !$= "")
   {
      girLanceDrop(%cl);
      girHud(%cl);
   }
}

function girLanceDrop(%cl)
{
   %cl.girLanceUntil = 0;
   %cl.girLanceShownS = "";
   if (%cl.girLanceShown)
      %cl.girClimber.unmountImage(0);
   %cl.girLanceShown = 0;
}

// a barrel or fireball at (%u, %v) right in front of a climber who holds the lance
function girLanceHits(%cl, %u, %v, %now)
{
   if (%cl.girLanceUntil <= %now || %cl.girMode $= "fall")
      return false;
   %ahead = (%u - %cl.girU) * %cl.girFace;
   return %ahead > -0.5 && %ahead < $Gir::LanceReach && mAbs(%cl.girMV - %v) < 1.6;
}

function girSmash(%cl, %u, %v, %points)
{
   %x = girBoardX(%cl.girSeat) + %u;
   %z = girZ0(%cl) + %v;
   girSpark(%x - 0.4, %z);
   girSpark(%x + 0.4, %z);
   girSpark(%x, %z + 0.5);
   %cl.girScore += %points;
   girHud(%cl);
}

// ---------------------------------------------------------------------------------------------------------
// one tick of a board

function girPhysics(%cl, %dt, %now)
{
   if (%cl.girState $= "over")
   {
      if (%now >= %cl.girOverAt)
         girStartGame(%cl);
      return;
   }
   if (%cl.girState $= "count" || %cl.girState $= "done")
      return;                                   // a race round about to start, or over
   if (%cl.girState $= "dead")
   {
      if (%now >= %cl.girRespawnAt)
      {
         girRespawn(%cl);
         %cl.girState = "play";
         girHud(%cl);
      }
      return;
   }
   if (%cl.girState $= "win")
   {
      if (%now >= %cl.girWinAt)
      {
         %cl.girLevel++;
         girNewLevel(%cl);
      }
      return;
   }
   girMoveClimber(%cl, %dt, %now);
   if (%cl.girState !$= "play")
      return;
   // the brute throws (in a race both boards throw together, in girVsUpdate), the bonus shrinks
   if (girVsOpp(%cl) $= "" && %now >= %cl.girThrowAt)
   {
      girThrow(%cl, girRolls(%cl.girStage));
      %cl.girThrowAt = %now + girThrowGap(%cl.girLevel);
   }
   if (%now >= %cl.girBonusAt)
   {
      %cl.girBonusAt = %now + 1500;
      if (%cl.girBonus > 0)
      {
         %cl.girBonus -= 100;
         girHud(%cl);
      }
   }
   girLances(%cl, %now);
   girBarrels(%cl, %dt, %now);
   if (%cl.girState !$= "play")
      return;
   girFires(%cl, %dt, %now);
   if (%cl.girState !$= "play")
      return;
   girPlaceClimber(%cl);
   girCastLife(%cl, %now);
}

// the captive waves now and then
function girCastLife(%cl, %now)
{
   if (%now >= %cl.girCaptiveAt)
   {
      %cl.girCaptiveAt = %now + $Gir::CaptiveLoopMs;
      %cl.girCaptive.setActionThread("cel2");         // a wave, started again as it ends so she waves all the time
   }
}

// ---------------------------------------------------------------------------------------------------------
// high scores, kept in the server's prefs folder across restarts

function girHighLoad()
{
   if ($Gir::HighLoaded)
      return;
   $Gir::HighLoaded = true;
   if (isFile($Gir::HighFile))
      exec($Gir::HighFile);
   else if (isFile("prefs/girHighScores.cs"))
      exec("prefs/girHighScores.cs");   // the first night's table, under a misspelt name; saved under the right one from now on
   if ($GirHigh::Count $= "")
      $GirHigh::Count = 0;
}

// add a finished game to the table; returns its rank (1 = best) or 0 when it did not make the table
function girHighRecord(%cl)
{
   if (%cl.girRecorded || %cl.girScore <= 0)
      return 0;
   %cl.girRecorded = true;
   girHighLoad();
   %name = %cl.nameBase !$= "" ? %cl.nameBase : %cl.name;
   %n = $GirHigh::Count;
   %at = %n;
   for (%i = 0; %i < %n; %i++)
      if (%cl.girScore > $GirHigh::Score[%i])
      {
         %at = %i;
         break;
      }
   if (%at >= $Gir::HighCount)
      return 0;
   if (%n < $Gir::HighCount)
      %n++;
   for (%i = %n - 1; %i > %at; %i--)
   {
      $GirHigh::Name[%i] = $GirHigh::Name[%i - 1];
      $GirHigh::Score[%i] = $GirHigh::Score[%i - 1];
      $GirHigh::Level[%i] = $GirHigh::Level[%i - 1];
   }
   $GirHigh::Name[%at] = %name;
   $GirHigh::Score[%at] = %cl.girScore;
   $GirHigh::Level[%at] = %cl.girLevel;
   $GirHigh::Count = %n;
   export("$GirHigh::*", $Gir::HighFile, false);
   if (%at == 0)
      messageAll('MsgGirdersHigh', '\c2%1 set a new high score: %2.', %name, %cl.girScore);
   return %at + 1;
}

function girHighBest()
{
   girHighLoad();
   if ($GirHigh::Count > 0)
      return $GirHigh::Score[0];
   return 0;
}

// the table as centre-print lines
function girHighShow(%cl, %rank, %secs)
{
   girHighLoad();
   %text = %rank > 0 ? "NEW HIGH SCORE  #" @ %rank : "HIGH SCORES";
   %rows = $GirHigh::Count < 5 ? $GirHigh::Count : 5;
   for (%i = 0; %i < %rows; %i++)
      %text = %text NL (%i + 1) @ ".  " @ $GirHigh::Name[%i] @ "   " @ $GirHigh::Score[%i] @ "   (level " @ $GirHigh::Level[%i] @ ")";
   if (%rows > 0)
      centerPrint(%cl, %text, %secs, %rows + 1);
}

// ---------------------------------------------------------------------------------------------------------
// the race: the clients in seats 0 and 1

function girSeated(%seat)
{
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (%cl.girSeat $= %seat && isObject(%cl.player) && isObject(%cl.girGroup))
         return %cl;
   }
   return "";
}

// the opponent of a client in the running race, or ""
function girVsOpp(%cl)
{
   if ($Gir::VsA $= "" || $Gir::VsB $= "")
      return "";
   if (%cl == $Gir::VsA)
      return $Gir::VsB;
   if (%cl == $Gir::VsB)
      return $Gir::VsA;
   return "";
}

// form or break the race whenever the pair in seats 0 and 1 changes; run the countdown, the shared throws and the pause
// between rounds
function girVsUpdate(%now)
{
   %a = girSeated(0);
   %b = girSeated(1);
   if (%a !$= "" && %b !$= "")
   {
      if (%a != $Gir::VsA || %b != $Gir::VsB)
      {
         $Gir::VsA = %a;
         $Gir::VsB = %b;
         $Gir::VsRound = 0;
         $Gir::VsNewMatch = true;
         messageAll('MsgGirdersVs', '\c2Race: %1 against %2, first to %3 rounds.', %a.name, %b.name, $Gir::VsRounds);
         girVsStartRound(%now);
      }
   }
   else if ($Gir::VsA !$= "")
   {
      // the pair broke up: whoever is left plays on alone, with the view on their own board
      %left = isObject($Gir::VsA) && $Gir::VsA.girSeat !$= "" ? $Gir::VsA : $Gir::VsB;
      $Gir::VsA = "";
      $Gir::VsB = "";
      $Gir::VsPhase = "";
      if (isObject(%left) && %left.girSeat !$= "" && isObject(%left.girGroup))
      {
         girHighRecord(%left);
         girStartGame(%left);
         girView(%left);
         centerPrint(%left, "Your opponent left. Playing solo.", 3, 1);
      }
   }
   if ($Gir::VsA $= "")
      return;
   %a = $Gir::VsA;
   %b = $Gir::VsB;
   if ($Gir::VsPhase $= "count")
   {
      %left = $Gir::VsAt - %now;
      %sec = mCeil(%left / 1000);
      if (%left <= 0)
      {
         $Gir::VsPhase = "play";
         $Gir::VsThrowAt = %now + 1200;
         %a.girState = "play";
         %b.girState = "play";
         centerPrint(%a, "GO", 1, 1);
         centerPrint(%b, "GO", 1, 1);
      }
      else if (%sec != $Gir::VsShown)
      {
         $Gir::VsShown = %sec;
         centerPrint(%a, %sec, 1, 1);
         centerPrint(%b, %sec, 1, 1);
      }
   }
   else if ($Gir::VsPhase $= "play")
   {
      if (%now >= $Gir::VsThrowAt)
      {
         // the same barrel on both boards (a board where the climber is down still gets it)
         %rolls = girRolls(%a.girStage);
         girThrow(%a, %rolls);
         girThrow(%b, %rolls);
         $Gir::VsThrowAt = %now + girThrowGap(%a.girLevel);
      }
   }
   else if ($Gir::VsPhase $= "over" && %now >= $Gir::VsAt)
      girVsStartRound(%now);
}

// both boards on the round's stage, empty, counting down
function girVsStartRound(%now)
{
   %a = $Gir::VsA;
   %b = $Gir::VsB;
   if ($Gir::VsNewMatch)
   {
      $Gir::VsNewMatch = false;
      $Gir::VsRound = 0;
      for (%p = 0; %p < 2; %p++)
      {
         %cl = %p == 0 ? %a : %b;
         %cl.girWins = 0;
         %cl.girScore = 0;
         %cl.girRecorded = false;
      }
   }
   $Gir::VsRound++;
   $Gir::VsPhase = "count";
   $Gir::VsAt = %now + $Gir::CountMs;
   $Gir::VsShown = "";
   for (%p = 0; %p < 2; %p++)
   {
      %cl = %p == 0 ? %a : %b;
      %cl.girLevel = $Gir::VsRound;
      %cl.girLives = $Gir::Lives;
      girSetStage(%cl, ($Gir::VsRound - 1) % $Gir::Stages);
      girView(%cl);
      %cl.girBonus = 3000;
      %cl.girBonusAt = %now + $Gir::CountMs + 1500;
      girRespawn(%cl);
      %cl.girFireAt = %now + $Gir::CountMs + 2500;
      %cl.girState = "count";
   }
   girHud(%a);
   girHud(%b);
}

function girVsRoundOver(%winner)
{
   if ($Gir::VsPhase !$= "play")
      return;
   %loser = girVsOpp(%winner);
   $Gir::VsPhase = "over";
   $Gir::VsAt = getSimTime() + $Gir::RoundGapMs;
   %winner.girScore += 1000 + %winner.girBonus;
   %winner.girWins++;
   for (%p = 0; %p < 2; %p++)
   {
      %cl = %p == 0 ? %winner : %loser;
      %cl.girState = "done";
      girLanceDrop(%cl);
      %cl.girVX = 0;
      %cl.girVZ = 0;
      %cl.girClimber.setVelocity("0 0 0");
      %cl.girClimber.stopThread(0);
      %cl.girAnim = "";
   }
   if (%winner.girWins >= $Gir::VsRounds)
   {
      messageAll('MsgGirdersVs', '\c2%1 wins the race %2 - %3 against %4.', %winner.name, %winner.girWins, %loser.girWins, %loser.name);
      centerPrint(%winner, "YOU WIN THE RACE", 3, 1);
      centerPrint(%loser, %winner.nameBase @ " WINS THE RACE", 3, 1);
      girHighRecord(%winner);
      girHighRecord(%loser);
      $Gir::VsNewMatch = true;
      $Gir::VsAt = getSimTime() + $Gir::RoundGapMs + 1500;
   }
   else
   {
      centerPrint(%winner, "ROUND WON", 2, 1);
      centerPrint(%loser, %winner.nameBase @ " GOT THERE FIRST", 2, 1);
   }
   girHud(%winner);
   girHud(%loser);
}

// ---------------------------------------------------------------------------------------------------------
// input: the player's keys, read by Retro.cs from the stock Move; a jump arrives as a trigger press

function girTick()
{
   cancel($Gir::TickThread);
   $Gir::TickThread = schedule($Gir::TickMs, 0, girTick);
   if (!isObject(MissionCleanup))
      return;
   $Gir::TickN++;
   %now = getSimTime();
   %dt = $Gir::LastTick $= "" ? 0.032 : (%now - $Gir::LastTick) / 1000;
   $Gir::LastTick = %now;
   if (%dt > 0.1) %dt = 0.1;
   girVsUpdate(%now);
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (!%cl.girJoined || !isObject(%cl.player))
         continue;
      if (%cl.girSeat $= "")
      {
         // a spectator takes a board as soon as one is free
         if (girFreeSeat() !$= "")
         {
            girInitPlayer(%cl);
            continue;
         }
         // meanwhile the stock free-fly camera; the stand-in Player is parked out of the way
         %cl.player.setVelocity("0 0 0");
         if ($Gir::TickN % 30 == 0)
            %cl.player.setTransform("0 -150 300 1 0 0 0");
         if (isObject(%cl.camera) && %cl.getControlObject() != %cl.camera)
            %cl.setControlObject(%cl.camera);
         continue;
      }
      %cl.girPadMask = retroPad(%cl);
      girPhysics(%cl, %dt, %now);
   }
}

function girInitPlayer(%cl)
{
   %cl.girJoined = true;
   if (%cl.girSeat $= "")
   {
      %seat = girFreeSeat();
      if (%seat !$= "")
      {
         %cl.girSeat = %seat;
         girMakeBoard(%cl);
      }
   }
   if (%cl.girSeat $= "")
   {
      // a spectator: the free-fly camera, parked player
      %cam = %cl.camera;
      %cam.setFlyMode();
      %cam.setTransform(girBoardX(0) SPC (0 - $Gir::CamDist) SPC ($Gir::Z0 + $Gir::Height / 2 + $Gir::CamZShift) SPC "1 0 0 0");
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
   girStartGame(%cl);
   girHighShow(%cl, 0, 5);
}

function girFreeClient(%cl)
{
   if (%cl.girSeat !$= "" && %cl.girState !$= "over")
      girHighRecord(%cl);
   retroDetach(%cl);
   if (isObject(%cl.girGroup))
      %cl.girGroup.delete();
   %cl.girGroup = "";
   %cl.girStageGroup = "";
   %cl.girZone = "";
   %cl.girBack = "";
   %cl.girStage = "";
   %cl.girViewAt = "";
   %cl.girLanceUntil = 0;
   %cl.girLanceShown = 0;
   %cl.girLanceShownS = "";
   %cl.girSeat = "";
   %cl.girState = "";
   %cl.girJoined = false;
}

// Switch the package on and off with the mission, so stock DM missions are untouched.
function girWatch()
{
   cancel($Gir::WatchThread);
   $Gir::WatchThread = schedule(250, 0, girWatch);
   %on = ($CurrentMission $= $Gir::Mission && isObject(MissionCleanup));
   if (%on && !$Gir::PkgOn)
   {
      activatePackage(T2LaunchGirders);
      $Gir::PkgOn = true;
      $Gir::LastTick = "";
      $Gir::VsA = "";
      $Gir::VsB = "";
      $Gir::VsPhase = "";
      girTick();
      echo("Girders ruleset on");
   }
   else if (!%on && $Gir::PkgOn)
   {
      deactivatePackage(T2LaunchGirders);
      $Gir::PkgOn = false;
      cancel($Gir::TickThread);
      echo("Girders ruleset off");
   }
}

package T2LaunchGirdersBoot
{
   function CreateServer(%mission, %missionType)
   {
      Parent::CreateServer(%mission, %missionType);
      girDatablocks();
   }
};

package T2LaunchGirders
{
   // the lances (and anything else of ours) are not for picking up
   function ItemData::onCollision(%data, %obj, %col)
   {
      if (%obj.girProp)
         return;
      Parent::onCollision(%data, %obj, %col);
   }

   // the brute's mortar and the climber's lance are mounted on players with no client, so the stock HUD updates in
   // onMount / onUnmount would call a missing object; only the arm pose is kept
   function WeaponImage::onMount(%this, %obj, %slot)
   {
      if (%obj.girActor)
      {
         %obj.setArmThread(%this.armThread $= "" ? "look" : %this.armThread);
         return;
      }
      Parent::onMount(%this, %obj, %slot);
   }

   function WeaponImage::onUnmount(%this, %obj, %slot)
   {
      if (%obj.girActor)
      {
         %obj.setArmThread("look");
         return;
      }
      Parent::onUnmount(%this, %obj, %slot);
   }

   function DMGame::equip(%game, %player)
   {
      // nobody carries anything
   }

   function DMGame::createPlayer(%game, %client, %spawnLoc, %respawn)
   {
      Parent::createPlayer(%game, %client, %spawnLoc, %respawn);
      girInitPlayer(%client);
   }

   function DMGame::onClientKilled(%game, %clVictim, %clKiller, %damageType, %implement, %damageLoc)
   {
      // the stand-in Player is not part of the game: no respawn timer or orbit camera
      %clVictim.deaths++;
   }

   function DMGame::ObserverOnTrigger(%game, %data, %obj, %trigger, %state)
   {
      %client = %obj.getControllingClient();
      if (%client && %client.girJoined)
         return false;
      return Parent::ObserverOnTrigger(%game, %data, %obj, %trigger, %state);
   }

   // a seated player is a Player, so its triggers arrive here: fire, jump and jet jump
   function Armor::onTrigger(%data, %player, %trigger, %val)
   {
      %client = %player.getControllingClient();
      if (%client && %client.girJoined)
      {
         if (%val && (%trigger == 0 || %trigger == 2 || %trigger == 3) && %client.girSeat !$= "")
            %client.girJump = true;
         return;
      }
      Parent::onTrigger(%data, %player, %trigger, %val);
   }

   // item keys arrive as serverCmdUse, which stock sends to the client's control object; for a seated client that is its
   // view rail, which carries nothing, so the command stops here
   function serverCmdUse(%client, %data)
   {
      if (%client.girSeat !$= "" && isObject(%client.retroRail))
         return;
      Parent::serverCmdUse(%client, %data);
   }

   // going to observer (or being forced there) gives up the board: the score goes to the table, the board is cleared and
   // the stock observer camera takes over; spawning again takes a board and starts a new game
   function DMGame::forceObserver(%game, %client, %reason)
   {
      if (%client > 0 && %client.girJoined)
         girFreeClient(%client);
      DefaultGame::forceObserver(%game, %client, %reason);   // DMGame has no forceObserver of its own
   }

   function DMGame::onClientLeaveGame(%game, %client)
   {
      girFreeClient(%client);
      Parent::onClientLeaveGame(%game, %client);
   }
};

if (!$Gir::Installed)
{
   $Gir::Installed = true;
   girTables();
   activatePackage(T2LaunchGirdersBoot);
   girDatablocks();
   girHighLoad();
   girWatch();
   echo("Girders gametype script loaded");
}
