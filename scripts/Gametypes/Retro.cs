// Retro: shared input and view helpers for the server-side gametypes (load it first in server.gametype_script).
//
// The gametypes need the player's keys as a d-pad and a view that stays put. They used to read the fly camera,
// but a camera moves at the CLIENT's own speed (stock 40 m/s, which the server cannot change), so the view slid and
// jittered with every key press. A Player is different: its speeds come from its datablock, which the client
// receives, so client and server agree exactly. Here each seated player is patched to creep at a few tenths of a
// metre per second with its pitch locked, stands on an invisible solid floor in front of its board and is hidden:
// WASD becomes a tiny velocity that is read and reset every tick, and the view moves by centimetres at most. The
// mouse can still turn the view until the server turns it back.
//
// Triggers (fire, alt-fire, jump, jet, throw) reach the games through Armor::onTrigger, with presses and releases.
//
// Rail view (retroAttachRail, opt-in per game): the control chain from Matrix Side Scroll. The client controls a second,
// hidden Player (the rail) that only supplies the eye point; the rail's own control object is the seated player, so the
// stock moves (keys and mouse) reach the seated player and never the view. The mouse can no longer turn the view, and the
// seated player can stand anywhere out of sight. With the dedicated hook's t2launch_getArcadePad the keys are read
// straight from the last stock Move (no velocity sniffing, no hold window); without it they are read from the velocity.
// Keys come back as a mask: 1 forward, 2 back, 4 strafe left, 8 strafe right.

$Retro::Speed = 0.06;                // the patched armors' top speed in every direction, metres/second
$Retro::Eye = 2.12;                  // eye height above the feet (measured on the light armor)
$Retro::VelMin = 0.02;               // velocity that counts as a held key
$Retro::HoldEps = 0.03;              // put the player back when it has crept this far
$Retro::HoldMs = 130;                // a key stays held this long after the last tick it was seen on (readings come and go while a key is down)
$Retro::YawEps = 0.02;               // radians of turn before the view is put back
$Retro::FloorSize = 8;
$Retro::Debug = 0;
// A second PlayerData datablock makes the server drop every client about twelve seconds after it joins, so the
// stock light armors are changed in place instead. The games that read keys from the creep need it, and so do the
// rail games: their view does not move, but a seated player with stock values runs, jumps and jets out of sight and
// its footsteps and jet sound are heard. So the armors crawl only while an arcade mission is loaded and are put back
// for every other mission (ordinary maps). Clients receive datablocks while a mission
// loads, so the switch happens in loadMission, before they are sent. player.cs recreates the armors on the next
// CreateServer.
$Retro::Armors = "LightMaleHumanArmor LightFemaleHumanArmor LightMaleBiodermArmor";
$Retro::ArmorFields = "maxForwardSpeed maxBackwardSpeed maxSideSpeed maxUnderwaterForwardSpeed maxUnderwaterBackwardSpeed"
   @ " maxUnderwaterSideSpeed jumpForce jetForce underwaterJetForce minJumpEnergy minJetEnergy minLookAngle maxLookAngle"
   @ " maxFreelookAngle minImpactSpeed";
$Retro::CrawlMissions = "MatrixTron MatrixSnake MatrixPong MatrixBreakout MatrixInvaders MatrixGalaga MatrixGalagaReal"
   @ " MatrixPacman MatrixFrogger MatrixGirders MatrixSideScroll MatrixBlocks";

// datablocks are deleted by DestroyServer, so this runs at install and again after every CreateServer
function retroDatablocks()
{
   if (!isObject(RetroFloor))
      eval("datablock ForceFieldBareData(RetroFloor) : defaultSolidFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0;"
         @ " baseTranslucency = 0.01; needsNoPower = true; };");
}

function retroNeedsCrawl(%mission)
{
   return %mission !$= "" && strstr(" " @ $Retro::CrawlMissions @ " ", " " @ %mission @ " ") >= 0;
}

// make the light armors crawl for a crawl mission, or put back their stock values for any other mission
function retroArmorsFor(%mission)
{
   %crawl = retroNeedsCrawl(%mission);
   if (%crawl == $Retro::Patched)
      return;
   for (%i = 0; %i < getWordCount($Retro::Armors); %i++)
   {
      %a = getWord($Retro::Armors, %i);
      if (!isObject(%a))
         continue;
      for (%f = 0; %f < getWordCount($Retro::ArmorFields); %f++)
      {
         %field = getWord($Retro::ArmorFields, %f);
         // fields named at run time go through eval
         if (%crawl)
         {
            eval("$Retro::Orig[\"" @ %a @ "\", \"" @ %field @ "\"] = " @ %a @ "." @ %field @ ";");
            eval(%a @ "." @ %field @ " = " @ retroCrawlValue(%field) @ ";");
         }
         else if ($Retro::Orig[%a, %field] !$= "")
            eval(%a @ "." @ %field @ " = " @ $Retro::Orig[%a, %field] @ ";");
      }
   }
   $Retro::Patched = %crawl;
   echo("Retro: light armors " @ (%crawl ? "crawl" : "stock") @ " for " @ %mission);
}

function retroCrawlValue(%field)
{
   switch$ (%field)
   {
      case "jumpForce" or "jetForce" or "underwaterJetForce" or "minLookAngle" or "maxLookAngle" or "maxFreelookAngle":
         return 0;
      case "minJumpEnergy" or "minJetEnergy" or "minImpactSpeed":
         return 99999;
   }
   return $Retro::Speed;
}

// Put a client's player at (%x, %y) with its eye at height %zEye, facing +Y, and give it control. The player must
// already exist (call this after the stock createPlayer). Two players must not share a spot: give them different %y.
function retroAttach(%cl, %x, %y, %zEye)
{
   %pl = %cl.player;
   if (!isObject(%pl))
      return false;
   retroDatablocks();
   %zFeet = %zEye - $Retro::Eye;
   if (isObject(%cl.retroFloor))
      %cl.retroFloor.delete();
   %half = $Retro::FloorSize / 2;
   %cl.retroFloor = new ForceFieldBare() {
      dataBlock = RetroFloor;
      position = (%x - %half) SPC (%y - %half) SPC (%zFeet - 1);
      rotation = "1 0 0 0";
      scale = $Retro::FloorSize SPC $Retro::FloorSize SPC 1;
   };
   MissionCleanup.add(%cl.retroFloor);
   %cl.retroAnchor = %x SPC %y SPC (%zFeet + 0.05);
   %pl.setTransform(%cl.retroAnchor SPC "0 0 1 0");
   %pl.setVelocity("0 0 0");
   %pl.startFade(0, 0, true);               // the body is not meant to be seen by anyone
   %cl.setControlObject(%pl);
   %cl.retroEyeLogged = false;
   return true;
}

// Seat a client with a rail view: its eye at (%x, %y, %zEye) facing +Y, the seated player parked at (%px, %py, %pzEye).
// Every seated client needs its own %x/%y spot (two rails on one spot would push each other) and its own parking spot.
// Calling it again moves the view and the parking spot.
function retroAttachRail(%cl, %x, %y, %zEye, %px, %py, %pzEye)
{
   if (!retroAttach(%cl, %px, %py, %pzEye))
      return false;
   %zFeet = %zEye - $Retro::Eye;
   if (isObject(%cl.retroRailFloor))
      %cl.retroRailFloor.delete();
   %half = 1.5;
   %cl.retroRailFloor = new ForceFieldBare() {
      dataBlock = RetroFloor;
      position = (%x - %half) SPC (%y - %half) SPC (%zFeet - 1);
      rotation = "1 0 0 0";
      scale = (%half * 2) SPC (%half * 2) SPC 1;
   };
   MissionCleanup.add(%cl.retroRailFloor);
   if (!isObject(%cl.retroRail))
   {
      %cl.retroRail = new Player() { dataBlock = LightMaleHumanArmor; };
      MissionCleanup.add(%cl.retroRail);
   }
   %cl.retroRailAnchor = %x SPC %y SPC (%zFeet + 0.05);
   %cl.retroRail.setTransform(%cl.retroRailAnchor SPC "0 0 1 0");
   %cl.retroRail.setVelocity("0 0 0");
   %cl.retroRail.startFade(0, 0, true);
   retroChain(%cl);
   return true;
}

// keep the client looking through its rail while the seated player takes the moves
function retroChain(%cl)
{
   %rail = %cl.retroRail;
   if (%cl.getControlObject() != %rail)
      %cl.setControlObject(%rail);
   if (%rail.getControlObject() != %cl.player)
      %rail.setControlObject(%cl.player);
}

function retroDetach(%cl)
{
   if (isObject(%cl.retroRail))
   {
      %cl.retroRail.setControlObject(0);
      if (isObject(%cl.player))
         %cl.setControlObject(%cl.player);
      %cl.retroRail.delete();
   }
   if (isObject(%cl.retroRailFloor))
      %cl.retroRailFloor.delete();
   %cl.retroRail = "";
   %cl.retroRailFloor = "";
   %cl.retroRailAnchor = "";
   if (isObject(%cl.retroFloor))
      %cl.retroFloor.delete();
   %cl.retroFloor = "";
   %cl.retroAnchor = "";
   %cl.retroHeldMask = 0;
}

// Direction keys held this tick (1 forward, 2 back, 4 left, 8 right). Also keeps the player still and facing the
// board, so call it once per tick for a seated client.
function retroPad(%cl)
{
   %pl = %cl.player;
   if (!isObject(%pl) || %cl.retroAnchor $= "")
      return 0;
   %rail = isObject(%cl.retroRail);
   if (%rail)
   {
      retroChain(%cl);
      // the rail takes no moves, but put it back if anything has pushed or turned it
      %t = %cl.retroRail.getTransform();
      if (mAbs(getWord(%t, 6)) > $Retro::YawEps || VectorDist(getWords(%t, 0, 2), %cl.retroRailAnchor) > 0.05)
      {
         %cl.retroRail.setTransform(%cl.retroRailAnchor SPC "0 0 1 0");
         %cl.retroRail.setVelocity("0 0 0");
      }
   }
   else if (%cl.getControlObject() != %pl)
      %cl.setControlObject(%pl);
   if (%rail && $T2Launch::ArcadePad)
   {
      // the last stock Move the seated player received: strafe axis, forward axis, trigger flags
      %pad = %pl.t2launch_getArcadePad();
      %ax = getWord(%pad, 0);
      %ay = getWord(%pad, 1);
      %mask = 0;
      if (%ay > 0.3) %mask = %mask | 1;
      if (%ay < -0.3) %mask = %mask | 2;
      if (%ax < -0.3) %mask = %mask | 4;
      if (%ax > 0.3) %mask = %mask | 8;
      %pl.setVelocity("0 0 0");
      %t = %pl.getTransform();
      if (VectorDist(getWords(%t, 0, 2), %cl.retroAnchor) > 0.5)
         %pl.setTransform(%cl.retroAnchor SPC "0 0 1 0");
      return %mask;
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
   // While a key is down the player is not moved on every tick (the client's moves reach the server in bursts), so a held key
   // reads as on, off, on. Hold the last reading for a few ticks so it reads as held.
   %now = getSimTime();
   if (%mask)
   {
      %cl.retroHeldMask = %mask;
      %cl.retroHeldAt = %now;
   }
   else if (%cl.retroHeldMask && %now - %cl.retroHeldAt < $Retro::HoldMs)
      %mask = %cl.retroHeldMask;
   else
      %cl.retroHeldMask = 0;
   // put the player back if it has crept off its spot or the mouse has turned it
   %t = %pl.getTransform();
   %dx = getWord(%t, 0) - getWord(%cl.retroAnchor, 0);
   %dy = getWord(%t, 1) - getWord(%cl.retroAnchor, 1);
   %dz = getWord(%t, 2) - getWord(%cl.retroAnchor, 2);
   if (mAbs(getWord(%t, 6)) > $Retro::YawEps || mAbs(%dx) > $Retro::HoldEps || mAbs(%dy) > $Retro::HoldEps || mAbs(%dz) > 0.6)
      %pl.setTransform(%cl.retroAnchor SPC "0 0 1 0");
   if ($Retro::Debug && !%cl.retroEyeLogged)
   {
      %cl.retroEyeLogged = true;
      echo("RETRO eye=" @ %pl.getEyeTransform() @ " feet=" @ %t @ " anchor=" @ %cl.retroAnchor);
   }
   return %mask;
}

// the keys that went down since the last call (for games that turn on a key press): remembers the last mask
function retroPressed(%cl, %mask)
{
   %new = %mask & ~%cl.retroLastMask;
   %cl.retroLastMask = %mask;
   return %new;
}

// A gametype that defines SHAPE datablocks must call this after it has defined them (and again after every CreateServer
// that redefines them). The dedicated server's anti-cheat challenge compares a client's reply with values it computed once
// at startup over the stock shapes; without a refresh, a client that has received the new shapes answers differently and is
// dropped 12 to 25 seconds after joining. Official servers never add datablocks late, so they never meet this. The hook
// recomputes the stored values with the engine's own routine (t2launch_refreshCrcChallenge, dedicated server only).
function retroRefreshCrc()
{
   t2launch_refreshCrcChallenge();
}

package T2LaunchRetroBoot
{
   function CreateServer(%mission, %missionType)
   {
      // player.cs recreates the armors with their stock values
      $Retro::Patched = false;
      Parent::CreateServer(%mission, %missionType);
      retroDatablocks();
      retroArmorsFor($CurrentMission);
   }

   function loadMission(%missionName, %missionType, %firstMission)
   {
      retroArmorsFor(%missionName);
      Parent::loadMission(%missionName, %missionType, %firstMission);
   }
};

if (!$Retro::Installed)
{
   $Retro::Installed = true;
   activatePackage(T2LaunchRetroBoot);
   retroDatablocks();
   echo("Retro helpers loaded");
}
