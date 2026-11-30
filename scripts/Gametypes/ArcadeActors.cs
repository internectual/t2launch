// Server-side driver for the stock ShapeBase script thread and Player action
// thread. No client assets or modified client required. Visible arcade actors
// own slot zero; do not call these helpers on a player's controller object.
// $ArcadeActors::Loaded tells other scripts the helpers are here (this engine has no isFunction()).

$ArcadeActors::Loaded = true;

function arcadeActorFreeze(%obj, %token)
{
   if (isObject(%obj) && %obj.arcadePoseToken == %token && %obj.arcadeAnimMode $= "pose")
      %obj.pauseThread(0);
}

function arcadeActorSequence(%obj, %mode, %sequence, %poseMs, %restart)
{
   if (!isObject(%obj))
      return false;
   if (!%restart && %obj.arcadeAnimMode $= %mode && %obj.arcadeSequence $= %sequence)
      return true;

   %oldNative = %obj.arcadeNative;
   %native = false;
   %obj.arcadePoseToken++;
   if (%restart && %oldNative)
      %obj.setActionThread("root", false, false);
   else if (%restart)
      %obj.stopThread(0);
   if (%mode $= "action" || %mode $= "hold")
   {
      %obj.stopThread(0);
      // The same stock native path Matrix Girders uses for the barrel death.
      %ok = %obj.setActionThread(%sequence, %mode $= "hold");
      %native = %ok;
   }
   else
   {
      if (%oldNative)
         %obj.setActionThread("root", false, false);
      if (%mode $= "idle")
      {
         %obj.stopThread(0);
         %ok = true;
      }
      else if (%mode $= "loop" || %mode $= "pose")
      {
         %ok = %obj.playThread(0, %sequence);
         if (%ok && %mode $= "pose")
            schedule(%poseMs, %obj, "arcadeActorFreeze", %obj, %obj.arcadePoseToken);
         else if (!%ok)
         {
            // Retail script-thread packets only have five bits for the
            // sequence index; Player's native action thread reaches later
            // stock poses such as ski. Hold the final frame of a native pose.
            %obj.stopThread(0);
            %ok = %obj.setActionThread(%sequence, %mode $= "pose");
            %native = %ok;
         }
      }
      else
         return false;
   }
   if (%ok)
   {
      %obj.arcadeNative = %native;
      %obj.arcadeAnimMode = %mode;
      %obj.arcadeSequence = %sequence;
   }
   return %ok;
}

// Re-send the playing state of an already-cyclic sequence without resetting
// its phase. The two changes occur in one server tick; clients see only the
// final forward state. Never call this for a pose or a one-shot.
function arcadeActorKeepLoop(%obj)
{
   %now = getSimTime();
   if (%now < %obj.arcadeRefreshAt)
      return;
   %obj.arcadeRefreshAt = %now + 320;
   %obj.setThreadDir(0, false);
   %obj.setThreadDir(0, true);
}
