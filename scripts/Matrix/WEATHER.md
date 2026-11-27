# Matrix weather

A server-side environment controller, independent of Deathmatch. The original
Matrix arena starts in clear daylight with a stock clouded blue sky. The map
clock normally runs one in-game day every 24 real minutes, starting at 10:00.
Conditions change automatically every few minutes. These are simulated local
conditions, not a live weather service.

## Host controls

Rebuild with `python3 scripts/Matrix/build_vl2.py`, install `zMatrix.vl2` in
the **server's** `base/`, and host `Matrix DM`. There is no client package,
patched binary, T2Launch hook or `-mod` flag required. The script is
`scripts/MatrixWeather.cs` inside the pack. Matrix starts it at mission load
and the controller is removed at mission teardown. The other Matrix arcade
missions are unchanged.

From the server console after loading the map:

```ts
matrixWeatherClock(6.25, 86400);  // Start at 06:15 and advance at real-time speed.
matrixWeatherClock(18, 0);       // Hold at 18:00.
matrixWeatherSet("rain");        // Hold rain until manually changed.
matrixWeatherSet("auto");        // Return to the simulated condition cycle.
matrixWeatherApply(12, 1440, "clear"); // Set clock and conditions together.
```

Conditions are `clear`, `overcast`, `fog`, `rain`, `snow`, or `auto`.
Before loading Matrix, hosts may set `$MatrixWeather::StartHour`,
`$MatrixWeather::DaySeconds`, or `$MatrixWeather::AutoWeather`. Set
`$MatrixWeather::Disabled = true;` to keep just the static stock daylight sky
and bypass the controller. For a real-world local clock, seed the hour at
server startup and use a length of 86,400 seconds; no time-zone or forecast
lookup runs inside the game.

## Spectator showcase

On an isolated preview server, after loading `Matrix DM`:

```ts
exec("scripts/MatrixWeatherDemo.cs");
matrixWeatherDemoStart(9);
```

This loops clear midday, rain, snow, fog, dusk, moonless night, and dawn.
Spectator framing stays fixed through the four daytime conditions and then
changes angle for the evening views. The demonstration affects all viewers
and overrides the map clock and weather. Do not start it in an active match.
Changing missions stops it.

## What the stock client receives

The sky material is sent when the server creates the networked Sky object.
The controller replaces that object at phase or weather boundaries, rather
than just changing a server-side field. That makes the sky transition a cut,
not a texture dissolve, but there is no map reload or reconnect. The night
profile uses a solid deep-blue sky with stock moving cloud layers: the stock
starfields have a celestial body painted into at least one face. There is no
new lightmap or moving sun. Rain and snow use the game's existing precipitation
datablocks, and player graphics preferences can hide precipitation.
