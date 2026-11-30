// Optional dedicated-server test: exec("scripts/sideScrollSmoke.cs") after the stage starts.
function msSmokeAssert(%ok, %name)
{
   if (%ok)
      echo("SIDESCROLL PASS: " @ %name);
   else
   {
      $MsSmoke::Failures++;
      error("SIDESCROLL FAIL: " @ %name);
   }
}
function msSmokeReset(%p, %x)
{
   msReset(%p, %x);
   for (%i = 0; %i < getWordCount($Ms::EnemyStarts); %i++)
      %p.msEK[%i] = true;
}
function msSmoke()
{
   $MsSmoke::Failures = 0;
   %p = new ScriptObject();
   msSmokeReset(%p, 16.5);
   for (%i = 0; %i < 26; %i++)
      msPhysics(%p, 0, %i == 0, true, false, 0.032);
   msSmokeAssert(%p.msCoins == 1, "coin block");
   for (%i = 0; %i < 28; %i++)
      msPhysics(%p, 0, %i == 0, true, false, 0.032);
   msSmokeAssert(%p.msCoins == 1, "coin pays only once");
   msSmokeReset(%p, 43);
   %p.msVX = $Ms::Sprint;
   for (%i = 0; %i < 38; %i++)
      msPhysics(%p, 1, %i == 0, true, true, 0.032);
   msSmokeAssert(%p.msX > 48 && !%p.msDead, "four-tile pipe jump");
   msSmokeReset(%p, 70);
   for (%i = 0; %i < 25; %i++)
      msPhysics(%p, 0, false, false, false, 0.032);
   msSmokeAssert(%p.msDead, "fall into first pit");
   msSmokeReset(%p, 67);
   %p.msVX = $Ms::Sprint;
   for (%i = 0; %i < 55; %i++)
      msPhysics(%p, 1, %i == 0, true, true, 0.032);
   msSmokeAssert(%p.msFinished && !%p.msDead && %p.msCam > 70,
      "scroll through first pit to finish");
   msSmokeReset(%p, 8);
   for (%i = 0; %i < 18; %i++)
      msPhysics(%p, 1, false, false, true, 0.032, true);
   msSmokeAssert(%p.msCrouched && %p.msHeight == $Ms::Duck && %p.msVX <= $Ms::Crawl + 0.001,
      "stock back action crouches, shrinks the collider and caps crawl speed");
   msPhysics(%p, 0, false, false, false, 0.032, false);
   msSmokeAssert(!%p.msCrouched && %p.msHeight == $Ms::Tall, "releasing crouch stands when clear");
   %n = $Ms::BoxCount;
   $Ms::Box[%n] = "7 14 0.65 1.1 0";
   $Ms::BoxCount++;
   %p.msCrouched = true;
   msPhysics(%p, 0, false, false, false, 0.032, false);
   msSmokeAssert(%p.msCrouched, "low ceiling prevents standing");
   $Ms::BoxCount = %n;
   msSmokeAssert(msZoomTarget(90, "prev") == 84 && msZoomTarget(90, "next") == 96 &&
      msZoomTarget(55, "prev") == $Ms::MinFov && msZoomTarget(103, "next") == $Ms::MaxFov,
      "stock weapon-cycle zoom is directional and clamped");
   msReset(%p, 22);
   %p.msZ = 0.73;
   %p.msVZ = -5;
   %p.msGround = false;
   msPhysics(%p, 0, false, false, false, 0.032);
   msSmokeAssert(%p.msEK[0] && %p.msVZ > 0 && !%p.msDead, "enemy stomp and bounce");
   %x = %p.msX;
   for (%i = 0; %i < 46; %i++)
      msPhysics(%p, 1, false, false, false, 0.032);
   msSmokeAssert(%p.msGround && !%p.msDead && %p.msX > %x + 4, "land and keep moving after stomp");
   if ($Ms::DemoEnabled)
   {
      msReset(%p, $Ms::Start);
      for (%i = 0; !%p.msFinished && !%p.msDead && msDemoStep(%p, %i); %i++) {}
      msSmokeAssert(%p.msFinished && %p.msEK[0] && %p.msEK[1], "full demo route through both stomps and the pit");
   }
   // Exercise the native Player visibility change, not just the logical state.
   msStage(%p);
   msNewActors(%p);
   %p.msEK[0] = true;
   msDrawEnemies(%p, true);
   msSmokeAssert(%p.msEnemy[0].msParked && !%p.msEnemy[0].isHidden(), "stomp parks the native actor without removing it");
   schedule(500, 0, "msSmokeAfterParking", %p);
}
function msSmokeAfterParking(%p)
{
   %p.msEK[0] = false;
   msDrawEnemies(%p, true);
   msSmokeAssert(!%p.msEnemy[0].msParked && !%p.msEnemy[0].isHidden(), "server survived; replay restores the parked actor");
   %view = %p.msCam * $Ms::Tile;
   msPose(%p.msRunner, 5, 0, 1, 5, 0, true, true, %view, 0);
   msPose(%p.msEnemy[0], 18, 0, -1, -1.7, 0, true, true, %view, 0);
   msSmokeAssert(%p.msRunner.msAnim $= "run" && %p.msEnemy[0].msAnim $= "run",
      "human and Bioderm accept the stock run sequence");
   %strideStarts = %p.msRunner.msAnimStarts;
   msPose(%p.msRunner, 6, 1, 1, 5, 7, false, false, %view, 0);
   msPose(%p.msRunner, 6.1, 0.9, 1, 5, -5, false, false, %view, 0);
   msPose(%p.msRunner, 6.2, 0.63, 1, 0, 8, false, false, %view, 0);
   msPose(%p.msRunner, 6.2, 0, 1, 0, 0, true, false, %view, 0);
   msPose(%p.msRunner, 6.4, 0, 1, 5, 0, true, false, %view, 0);
   msSmokeAssert(%p.msRunner.msAnim $= "run" && %p.msRunner.msAnimStarts == %strideStarts,
      "run thread stays continuous across fall, stomp bounce, brief brake and landing");
   msPose(%p.msRunner, 6.4, 0, 1, 0, 0, true, false, %view, 0, "crouch");
   msSmokeAssert(%p.msRunner.msAnim $= "crouch" &&
      (%p.msRunner.arcadeSequence $= "ski" || %p.msRunner.arcadeSequence $= "sitting"),
      "stock ski or sitting sequence supplies the held crouch pose");
   msPose(%p.msRunner, 6.4, 0, 1, 0, 0, true, false, %view, 0, "death");
   msSmokeAssert(%p.msRunner.msAnim $= "death" && %p.msRunner.arcadeSequence $= "death1" &&
      %p.msRunner.arcadeAnimMode $= "hold", "Matrix Girders native death path is accepted");
   msPose(%p.msRunner, 6.4, 0, 1, 5, 0, true, false, %view, 0, "");
   msSmokeAssert(%p.msRunner.msAnim $= "run", "normal stride resumes after a held action");
   msWeightless(%p.msGroup, "-5 -18 298", "210 12 21");
   %p.msRail = msActor(%p.msGroup, "LightMaleHumanArmor", 1);
   %p.msCam = 8;
   msView(%p, true);
   schedule(32, 0, "msSmokeRailStep", %p, 0);
}

function msSmokeRailStep(%p, %step)
{
   if (%step < 21)
   {
      %p.msCam += 14 * 0.032 / $Ms::Tile;
      msView(%p, false);
      schedule(32, 0, "msSmokeRailStep", %p, %step + 1);
      return;
   }
   %t = %p.msRail.getTransform();
   echo("SIDESCROLL RAIL SAMPLE: " @ %t);
   msSmokeAssert(getWord(%t, 0) > 25 && %p.msCamWarps == 1 && mAbs(getWord(%t, 2) - ($Ms::CamEye - $Retro::Eye)) < 0.2,
      "camera rail coasts without position resets or gravity drift");
   %oldRunner = %p.msRunner;
   %oldCast = %p.msCast;
   %sameRail = %p.msRail;
   msNewActors(%p);
   msAnimate(%p.msRunner, "root");
   msAnimate(%p.msRunner, "run");
   msSmokeAssert(%p.msRunner != %oldRunner && %p.msRunner.msSawAnim["run"] && %p.msRail == %sameRail,
      "replay uses fresh actors and preserves the camera rail");
   schedule(250, 0, "msSmokeCastRetired", %p, %oldCast);
}

function msSmokeCastRetired(%p, %oldCast)
{
   msSmokeAssert(!isObject(%oldCast) && isObject(%p.msRunner),
      "previous cast retires safely while the new runner stays alive");
   %p.msGroup.delete();
   %p.delete();
   echo("SIDESCROLL SMOKE FAILURES: " @ $MsSmoke::Failures);
}
msSmoke();
