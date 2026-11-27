// Optional spectator showcase. Only run this on a dedicated preview server:
// it puts joined viewers in observer mode and sets the map-wide weather.
function matrixWeatherDemoStart(%seconds)
{
   if (!isObject(MatrixWeather) || $CurrentMission !$= "Matrix")
      return false;
   if (isObject(MatrixWeatherDemo))
      MatrixWeatherDemo.delete();
   if (%seconds < 5)
      %seconds = 9;

   %demo = new ScriptObject(MatrixWeatherDemo) {
      class = MatrixWeatherShowcase;
      hold = %seconds * 1000;
      scene = 0;
   };
   MissionGroup.add(%demo);
   %demo.advance();
   return true;
}

function MatrixWeatherShowcase::advance(%demo)
{
   // Height is above the arena walls. Keep the first four views identical
   // for comparison, then cut to the other side of the platform.
   %view = "0 -122 414 1 0 0 0.32";
   switch (%demo.scene)
   {
      case 0:
         %time = 12; %condition = "clear"; %caption = "12:00  |  CLEAR";
      case 1:
         %time = 13; %condition = "rain"; %caption = "13:00  |  RAIN";
      case 2:
         %time = 15; %condition = "snow"; %caption = "15:00  |  SNOW";
      case 3:
         %time = 16; %condition = "fog"; %caption = "16:00  |  FOG";
      case 4:
         %time = 18; %condition = "clear"; %caption = "18:00  |  DUSK";
         %view = "0 148 430 0 0.157 -0.988 3.142";
      case 5:
         %time = 22; %condition = "clear"; %caption = "22:00  |  NIGHT";
         %view = "0 148 430 0 0.157 -0.988 3.142";
      case 6:
         %time = 6; %condition = "clear"; %caption = "06:00  |  DAWN";
         %view = "0 -122 414 1 0 0 0.20";
   }
   matrixWeatherApply(%time, 0, %condition);
   %demo.caption = %caption;
   %demo.view = %view;
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
      %demo.show(ClientGroup.getObject(%i));
   %demo.scene = (%demo.scene + 1) % 7;
   %demo.schedule(%demo.hold, "advance");
}

function MatrixWeatherShowcase::show(%demo, %client)
{
   if (%client.isAIControlled() || !%client.matchStartReady || !isObject(%client.camera))
      return;
   %cam = %client.camera;
   %cam.setFlyMode();
   %cam.mode = "observerFly";
   %cam.setTransform(%demo.view);
   %client.setControlObject(%cam);
   centerPrint(%client, %demo.caption, mFloor(%demo.hold / 1000), 1);
}
