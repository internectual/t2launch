// Optional server-only showcase. Load after SideScroll.cs to replay the run
// through the ordinary physics, including both stomps and the first pit.
$Ms::DemoEnabled = true;
// Pairs: count of 32 ms simulation steps, then input bits (1 right, 2 jump pressed,
// 4 jump held, 8 sprint, 16 crouch). Inputs only; no teleports or scripted outcomes.
$Ms::DemoRoute = "62 5 7 4 43 20 43 4 1 6 3 4 17 0 47 13 1 15 39 13 1 15 55 13 1 15 50 13 1 15 57 13 1 15 69 13";

function msDemoInput(%step)
{
   for (%i = 0; %i < getWordCount($Ms::DemoRoute); %i += 2)
   {
      %n = getWord($Ms::DemoRoute, %i);
      if (%step < %n)
         return getWord($Ms::DemoRoute, %i + 1);
      %step -= %n;
   }
   return -1;
}

function msDemoStep(%p, %step)
{
   %input = msDemoInput(%step);
   if (%input < 0)
      return false;
   msPhysics(%p, %input & 1, (%input & 2) != 0, (%input & 4) != 0, (%input & 8) != 0, 0.032, (%input & 16) != 0);
   return true;
}

function msDemoTick(%cl)
{
   %now = getSimTime();
   if (%now < %cl.msDemoWaitUntil)
      return;
   if (%cl.msFinished || %cl.msDead)
   {
      if (%cl.msDemoDoneAt $= "")
      {
         %cl.msDemoDoneAt = %now;
         echo("SIDESCROLL DEMO: finished=" @ %cl.msFinished @
            " stomped first=" @ %cl.msEK[0] @ " second=" @ %cl.msEK[1] @
            " camera resets=" @ %cl.msCamWarps @ " runner resets=" @ %cl.msRunner.msWarps @
            " runner=" @ %cl.msRunner @ " run sequence=" @ %cl.msRunner.msSawAnim["run"]);
      }
      else if (%now - %cl.msDemoDoneAt >= 4300)
         msRestart(%cl);
      return;
   }
   %wasFirst = %cl.msEK[0];
   %wasSecond = %cl.msEK[1];
   if (msDemoStep(%cl, %cl.msDemoStep))
   {
      %cl.msDemoStep++;
      if ((%cl.msEK[0] && !%wasFirst) || (%cl.msEK[1] && !%wasSecond))
         echo("SIDESCROLL STOMP: " @ (%cl.msEK[1] ? "second" : "first") @
            " stride=" @ %cl.msRunner.msAnim @ " animation starts=" @ %cl.msRunner.msAnimStarts);
   }
   else
   {
      %cl.msDemoOn = false;
      error("SIDESCROLL DEMO: route ended before the finish");
      msHud(%cl);
   }
}
