// Stock Tribes 2 environment controller; no gametype or client code.
// An instance lives under the current mission and owns its scheduled ticks.
function matrixWeatherStart(%group, %sky)
{
   if (!isObject(%group) || !isObject(%sky) || isObject(MatrixWeather))
      return 0;

   %env = new ScriptObject(MatrixWeather) {
      class = "MatrixWeatherController";
      condition = "clear";
      automatic = true;
      hour = 10;
      daySeconds = 1440;
      lastTick = 0;
   };
   %group.add(%env);
   %env.group = %group;
   %env.sky = %sky;
   if ($MatrixWeather::StartHour !$= "")
      %env.hour = $MatrixWeather::StartHour - mFloor($MatrixWeather::StartHour / 24) * 24;
   if ($MatrixWeather::DaySeconds !$= "")
      %env.daySeconds = ($MatrixWeather::DaySeconds > 0 ? $MatrixWeather::DaySeconds : 0);
   %env.lastTick = getRealTime();
   %env.weatherDue = %env.lastTick + 120000;
   if ($MatrixWeather::AutoWeather !$= "")
      %env.automatic = $MatrixWeather::AutoWeather;
   %env.render();
   %env.tickEvent = %env.schedule(1000, "tick");
   return %env;
}

function MatrixWeatherController::onRemove(%env)
{
   cancel(%env.tickEvent);
}

function MatrixWeatherController::tick(%env)
{
   %now = getRealTime();
   if (%env.daySeconds > 0)
      %env.hour += 24 * (%now - %env.lastTick) / (1000 * %env.daySeconds);
   %env.hour -= mFloor(%env.hour / 24) * 24;
   %env.lastTick = %now;
   if (%env.automatic && %now >= %env.weatherDue)
      %env.nextWeather(%now);
   %env.render();
   %env.tickEvent = %env.schedule(1000, "tick");
}

function MatrixWeatherController::nextWeather(%env, %now)
{
   // A dry window always follows a spell of weather. Otherwise use a
   // weighted rotation; snow is uncommon, not a literal weather forecast.
   if (%env.condition $= "rain" || %env.condition $= "snow" || %env.condition $= "fog")
   {
      %env.condition = "overcast";
      %env.weatherDue = %now + getRandom(50, 90) * 1000;
      return;
   }
   %roll = getRandom(1, 100);
   if (%roll <= 40)
      %env.condition = "clear";
   else if (%roll <= 65)
      %env.condition = "overcast";
   else if (%roll <= 83)
      %env.condition = "rain";
   else if (%roll <= 94)
      %env.condition = "fog";
   else
      %env.condition = "snow";
   %env.weatherDue = %now + getRandom(90, 180) * 1000;
}

// Server console only. Omit a value to keep it unchanged. A length of
// 0 holds the specified hour; 86400 gives a real-time day.
function matrixWeatherApply(%hour, %daySeconds, %condition)
{
   %env = MatrixWeather;
   if (!isObject(%env) || (%hour !$= "" && (%hour < 0 || %hour >= 24)))
      return false;
   if (%condition !$= "" && %condition !$= "auto" &&
       %condition !$= "clear" && %condition !$= "fog" &&
       %condition !$= "overcast" && %condition !$= "rain" && %condition !$= "snow")
      return false;

   if (%hour !$= "")
   {
      %env.hour = %hour;
      %env.lastTick = getRealTime();
   }
   if (%daySeconds !$= "")
      %env.daySeconds = (%daySeconds > 0 ? %daySeconds : 0);
   if (%condition !$= "")
   {
      %env.automatic = (%condition $= "auto");
      if (%env.automatic)
         %env.weatherDue = getRealTime();
      else
         %env.condition = %condition;
   }
   %env.render();
   return true;
}

function matrixWeatherClock(%hour, %daySeconds)
{
   return matrixWeatherApply(%hour, %daySeconds, "");
}

function matrixWeatherSet(%condition)
{
   return matrixWeatherApply("", "", %condition);
}

function MatrixWeatherController::render(%env)
{
   %hour = %env.hour;
   %condition = %env.condition;
   if (%hour < 5 || %hour >= 20)
      %phase = "night";
   else if (%hour < 7)
      %phase = "dawn";
   else if (%hour >= 17.5)
      %phase = "dusk";
   else
      %phase = "day";

   %key = %phase SPC %condition;
   if (%key $= %env.visualKey)
      return;

   %material = "sky_lush_blue.dml";
   %textures = true;
   %color = "0.59 0.65 0.78";
   %fog = 800;
   %range = 1400;
   %wind = "1 0.4 0";
   if (%condition !$= "clear")
   {
      %material = "sky_badlands_cloudy.dml";
      %color = "0.34 0.44 0.49";
      %wind = "3 1 0";
      switch$ (%condition)
      {
         case "fog":
            %color = "0.53 0.58 0.62";
            %fog = 45;
            %range = 195;
         case "rain":
            %fog = 130;
            %range = 480;
            %wind = "6 2 0";
         case "snow":
            %color = "0.55 0.62 0.68";
            %fog = 75;
            %range = 290;
      }
   }
   switch$ (%phase)
   {
      case "dawn":
         if (%condition $= "clear")
         {
            %material = "sky_desert_brown.dml";
            %color = "0.60 0.42 0.39";
         }
      case "dusk":
         if (%condition $= "clear")
         {
            %material = "sky_desert_brown.dml";
            %color = "0.57 0.32 0.23";
         }
      case "night":
         // All stock starfield cubemaps have a baked celestial body.
         %textures = false;
         %color = "0.025 0.041 0.095";
         if (%condition !$= "clear")
            %color = "0.095 0.12 0.17";
   }

   %env.replaceSky(%material, %textures, %color, %fog, %range, %wind);
   %env.updatePrecipitation(%condition);
   %env.visualKey = %key;
   echo("MATRIX WEATHER: " @ %key SPC %material);
}

function MatrixWeatherController::replaceSky(%env, %material, %textures, %color, %fog, %range, %wind)
{
   // The sky material is in the initial ghost packet. Assigning materialList
   // on the server's existing object does not tell already connected clients.
   if (isObject(%env.sky))
      %env.sky.delete();

   %sky = new Sky(Sky) {
      position = "0 0 0";
      rotation = "1 0 0 0";
      materialList = %material;
      useSkyTextures = %textures;
      renderBottomTexture = %textures;
      skySolidColor = %color SPC "1";
      fogColor = %color SPC "1";
      visibleDistance = %range;
      fogDistance = %fog;
      high_visibleDistance = "-1";
      high_fogDistance = "-1";
      fogVolume1 = "0 0 0";
      fogVolume2 = "0 0 0";
      fogVolume3 = "0 0 0";
      windVelocity = %wind;
      windEffectPrecipitation = "1";
      cloudHeightPer[0] = "0.35";
      cloudHeightPer[1] = "0.26";
      cloudHeightPer[2] = "0.20";
      cloudSpeed1 = "0.00012";
      cloudSpeed2 = "0.00024";
      cloudSpeed3 = "0.00036";
   };
   %env.group.add(%sky);
   %env.sky = %sky;
}

function MatrixWeatherController::makePrecipitation(%env, %name)
{
   if (%name $= "rain")
   {
      %data = Rain;
      %color = "0.66 0.72 0.82 1";
      %min = 1.25;
      %max = 4;
      %radius = 80;
   }
   else
   {
      %data = Snow;
      %color = "1 1 1 1";
      %min = 0.25;
      %max = 1.5;
      %radius = 100;
   }
   %object = new Precipitation() {
      dataBlock = %data;
      position = "0 0 0";
      percentage = "1";
      color1 = %color;
      color2 = "-1 0 0 1";
      color3 = "-1 0 0 1";
      offsetSpeed = "0.25";
      minVelocity = %min;
      maxVelocity = %max;
      maxNumDrops = "2000";
      maxRadius = %radius;
   };
   %env.group.add(%object);
   return %object;
}

function MatrixWeatherController::updatePrecipitation(%env, %condition)
{
   if (%env.precipCondition $= %condition)
      return;

   // Only one stock emitter at a time. Deleting rain also stops its loop.
   if (isObject(%env.precipitation))
      %env.precipitation.delete();
   %env.precipCondition = %condition;
   if (%condition $= "rain" || %condition $= "snow")
   {
      %object = %env.makePrecipitation(%condition);
      %object.setPercentage(1);
      %object.stormShow(true);
      %env.precipitation = %object;
   }
}
