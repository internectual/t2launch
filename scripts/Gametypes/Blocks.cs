// Blocks: server-side falling-block ruleset for the MatrixBlocks mission.
// Evaluated in memory by the t2launch hook (server.gametype_script); stock clients download nothing.
// The package is active only while $CurrentMission is MatrixBlocks.
//
// Rules follow the modern guideline: 10x20 board, SRS rotation and wall kicks, 7-bag, hold, ghost piece,
// lock delay, soft/hard drop scoring, T-spins, back-to-back, combos.
//
// Two players: the first two seats play a versus match side by side in one shared view. Both get the same piece
// sequence, line clears send garbage to the opponent, a top-out loses the round, first to $Tet::VsRounds wins the
// match and a new one starts. Further players get solo boards beyond the pair (their garbage goes to each other).
// A lone player plays solo with the view centred on their own board.
//
// Block styles, all non-animated force fields: "3d" (cubes with depth) or "2d" (flat tiles). $Tet::Style is the
// default; the beacon key (stock B) or the mine key switches your own board.
//
// Controls (stock keybinds): strafe = move (with DAS/ARR), forward = hard drop, back = soft drop,
// fire = rotate counter-clockwise, jump or jet = rotate clockwise, alt-fire or throw = hold, beacon (B) or mine = block style.
// The view is a Retro.cs rail (retroAttachRail): the client looks through a hidden Player that takes no moves, and the
// seated player, parked out of sight, takes the keys, so neither the keys nor the mouse move the view. With the
// dedicated hook the keys come straight from the stock Move (t2launch_getArcadePad); presses arrive through
// Armor::onTrigger.

$Tet::Mission = "MatrixBlocks";
$Tet::Cell = 3;                      // metres per block
$Tet::Cols = 10;
$Tet::Rows = 20;                     // visible rows; pieces spawn in hidden rows 20-21
$Tet::Z0 = 300;                      // bottom of the board
$Tet::CamDist = 70;                  // camera distance in front of the board plane
$Tet::CamZShift = -3;                // camera below the board centre, so the board sits above the HUD
$Tet::TickMs = 32;
$Tet::KeyGraceMs = 110;              // a key counts as held this long after its last sample
$Tet::DasMs = 210;                   // delay before auto-repeat
$Tet::ArrMs = 40;                    // auto-repeat interval
$Tet::LockMs = 500;
$Tet::LockResets = 15;
$Tet::HardDropGapMs = 220;           // forward must be released this long before it hard-drops again
$Tet::NextCount = 5;
$Tet::RespawnMs = 3500;
$Tet::Debug = 0;
$Tet::Style = "3d";                  // default block style: "3d" cubes or "2d" flat tiles
$Tet::VsSpacing = 62;                // between the two versus boards (centre to centre), room for both previews
$Tet::VsCamDist = 78;                // shared versus view, in front of the board plane
$Tet::VsRounds = 3;                  // round wins that take a versus match
$Tet::CountMs = 3000;                // countdown before a versus round
$Tet::RoundGapMs = 3500;             // pause after a versus round
$Tet::HighFile = "prefs/blocksHighScores.cs";   // the server's saved high-score table (in its prefs folder)
$Tet::HighCount = 10;
$Tet::ParkBack = 6;                  // seated players stand this far behind their view (out of sight, but close
                                     // enough to stay in the client's scope: a far one crashed the client)

// piece kinds: 0 I, 1 O, 2 T, 3 S, 4 Z, 5 J, 6 L
$Tet::Color[0] = "0.00 0.90 0.95";
$Tet::Color[1] = "0.95 0.90 0.10";
$Tet::Color[2] = "0.70 0.20 0.90";
$Tet::Color[3] = "0.20 0.90 0.20";
$Tet::Color[4] = "0.95 0.15 0.15";
$Tet::Color[5] = "0.15 0.30 0.98";
$Tet::Color[6] = "0.98 0.55 0.05";

// SRS shapes as "col row" pairs inside the piece box (row 0 is the top). States: 0, R, 2, L.
$Tet::S[0,0] = "0 1 1 1 2 1 3 1";  $Tet::S[0,1] = "2 0 2 1 2 2 2 3";  $Tet::S[0,2] = "0 2 1 2 2 2 3 2";  $Tet::S[0,3] = "1 0 1 1 1 2 1 3";
$Tet::S[1,0] = "1 0 2 0 1 1 2 1";  $Tet::S[1,1] = "1 0 2 0 1 1 2 1";  $Tet::S[1,2] = "1 0 2 0 1 1 2 1";  $Tet::S[1,3] = "1 0 2 0 1 1 2 1";
$Tet::S[2,0] = "1 0 0 1 1 1 2 1";  $Tet::S[2,1] = "1 0 1 1 2 1 1 2";  $Tet::S[2,2] = "0 1 1 1 2 1 1 2";  $Tet::S[2,3] = "1 0 0 1 1 1 1 2";
$Tet::S[3,0] = "1 0 2 0 0 1 1 1";  $Tet::S[3,1] = "1 0 1 1 2 1 2 2";  $Tet::S[3,2] = "1 1 2 1 0 2 1 2";  $Tet::S[3,3] = "0 0 0 1 1 1 1 2";
$Tet::S[4,0] = "0 0 1 0 1 1 2 1";  $Tet::S[4,1] = "2 0 1 1 2 1 1 2";  $Tet::S[4,2] = "0 1 1 1 1 2 2 2";  $Tet::S[4,3] = "1 0 0 1 1 1 0 2";
$Tet::S[5,0] = "0 0 0 1 1 1 2 1";  $Tet::S[5,1] = "1 0 2 0 1 1 1 2";  $Tet::S[5,2] = "0 1 1 1 2 1 2 2";  $Tet::S[5,3] = "1 0 1 1 0 2 1 2";
$Tet::S[6,0] = "2 0 0 1 1 1 2 1";  $Tet::S[6,1] = "1 0 1 1 1 2 2 2";  $Tet::S[6,2] = "0 1 1 1 2 1 0 2";  $Tet::S[6,3] = "0 0 1 0 1 1 1 2";

// SRS wall kicks as "x y" pairs (y up). Group 0 = J L S T Z, group 1 = I. O does not kick.
$Tet::K[0,0,1] = "0 0 -1 0 -1 1 0 -2 -1 -2";  $Tet::K[0,1,0] = "0 0 1 0 1 -1 0 2 1 2";
$Tet::K[0,1,2] = "0 0 1 0 1 -1 0 2 1 2";      $Tet::K[0,2,1] = "0 0 -1 0 -1 1 0 -2 -1 -2";
$Tet::K[0,2,3] = "0 0 1 0 1 1 0 -2 1 -2";     $Tet::K[0,3,2] = "0 0 -1 0 -1 -1 0 2 -1 2";
$Tet::K[0,3,0] = "0 0 -1 0 -1 -1 0 2 -1 2";   $Tet::K[0,0,3] = "0 0 1 0 1 1 0 -2 1 -2";
$Tet::K[1,0,1] = "0 0 -2 0 1 0 -2 -1 1 2";    $Tet::K[1,1,0] = "0 0 2 0 -1 0 2 1 -1 -2";
$Tet::K[1,1,2] = "0 0 -1 0 2 0 -1 2 2 -1";    $Tet::K[1,2,1] = "0 0 1 0 -2 0 1 -2 -2 1";
$Tet::K[1,2,3] = "0 0 2 0 -1 0 2 1 -1 -2";    $Tet::K[1,3,2] = "0 0 -2 0 1 0 -2 -1 1 2";
$Tet::K[1,3,0] = "0 0 1 0 -2 0 1 -2 -2 1";    $Tet::K[1,0,3] = "0 0 -1 0 2 0 -1 2 2 -1";

$Tet::Seats = 8;                     // 0 and 1 the versus pair, 2-7 solo boards

// garbage lines sent per combo count
$Tet::ComboGarbage[0] = 0; $Tet::ComboGarbage[1] = 0; $Tet::ComboGarbage[2] = 1; $Tet::ComboGarbage[3] = 1;
$Tet::ComboGarbage[4] = 2; $Tet::ComboGarbage[5] = 2; $Tet::ComboGarbage[6] = 3; $Tet::ComboGarbage[7] = 3;
$Tet::ComboGarbage[8] = 4; $Tet::ComboGarbage[9] = 4; $Tet::ComboGarbage[10] = 4; $Tet::ComboGarbage[11] = 5;

// ---------------------------------------------------------------------------------------------------------
// datablocks: deleted by DestroyServer, so defined at install and again after every CreateServer

// Two looks, both single-frame force fields that never scroll: "3d" keeps the stock force-field texture, whose shading
// shows the faces of a cube; "2d" uses a plain white texture on thin tiles, so each block reads as a flat square.
// Kinds 0-6 are the pieces, 7 garbage, 8 the ghost.
function tetDatablocks()
{
   if (isObject(TetCol0))
      return;
   %still = " framesPerSec = 1; numFrames = 1; scrollSpeed = 0; needsNoPower = true;";
   %flat = %still @ " texture[0] = \"special/whiteAlpha255\"; umapping = 0; vmapping = 0;";
   for (%i = 0; %i < 7; %i++)
   {
      eval("datablock ForceFieldBareData(TetCol" @ %i @ ") : defaultForceFieldBare {" @ %still
         @ " color = \"" @ $Tet::Color[%i] @ "\"; baseTranslucency = 0.6; };");
      eval("datablock ForceFieldBareData(TetFlat" @ %i @ ") : defaultForceFieldBare {" @ %flat
         @ " color = \"" @ $Tet::Color[%i] @ "\"; baseTranslucency = 0.85; };");
   }
   eval("datablock ForceFieldBareData(TetCol8) : defaultForceFieldBare {" @ %still
      @ " color = \"0.95 0.95 0.95\"; baseTranslucency = 0.3; };");
   eval("datablock ForceFieldBareData(TetFlat8) : defaultForceFieldBare {" @ %flat
      @ " color = \"0.95 0.95 0.95\"; baseTranslucency = 0.25; };");
   eval("datablock ForceFieldBareData(TetCol7) : defaultForceFieldBare {" @ %still
      @ " color = \"0.55 0.55 0.60\"; baseTranslucency = 0.6; };");
   eval("datablock ForceFieldBareData(TetFlat7) : defaultForceFieldBare {" @ %flat
      @ " color = \"0.55 0.55 0.60\"; baseTranslucency = 0.85; };");
   eval("datablock ForceFieldBareData(TetFrame) : defaultForceFieldBare { framesPerSec = 1; numFrames = 1; scrollSpeed = 0;"
      @ " color = \"0.9 0.9 0.9\"; baseTranslucency = 0.35; needsNoPower = true; };");
}

function tetField(%datablock, %x, %y, %z, %sx, %sy, %sz)
{
   return new ForceFieldBare() {
      dataBlock = %datablock;
      position = %x SPC %y SPC %z;
      rotation = "1 0 0 0";
      scale = %sx SPC %sy SPC %sz;
   };
}

// every force field adds a PhysicalZone in MissionCleanup/PZones; they are useless here, so drop them
function tetPurgeZones()
{
   %zones = nameToID("MissionCleanup/PZones");
   if (%zones > 0)
      %zones.delete();
}

// ---------------------------------------------------------------------------------------------------------
// geometry helpers

// Seats 0 and 1 are the versus pair, left and right of x = 0; seats 2 and up are solo boards further out, alternating
// right and left.
function tetBoardCentre(%seat)
{
   if (%seat == 0)
      return 0 - $Tet::VsSpacing / 2;
   if (%seat == 1)
      return $Tet::VsSpacing / 2;
   %k = mFloor((%seat - 2) / 2) + 1;
   %x = $Tet::VsSpacing * (%k + 0.5);
   if (%seat % 2 == 1)
      %x = 0 - %x;
   return %x;
}

function tetBoardX(%seat)
{
   return tetBoardCentre(%seat) - $Tet::Cols * $Tet::Cell / 2;
}

function tetCellX(%seat, %col)
{
   return tetBoardX(%seat) + %col * $Tet::Cell;
}

function tetCellZ(%row)
{
   return $Tet::Z0 + %row * $Tet::Cell;
}

// the eye point of a client's view: its own board, or the middle of the pair in a versus match (the two rails stand a
// little apart so they do not push each other)
function tetAnchor(%cl)
{
   %z = $Tet::Z0 + $Tet::Rows * $Tet::Cell / 2 + $Tet::CamZShift;
   if (tetVsOpp(%cl) !$= "")
      return "0" SPC (0 - $Tet::VsCamDist - %cl.tetSeat * 2) SPC %z;
   return tetBoardCentre(%cl.tetSeat) SPC (0 - $Tet::CamDist) SPC %z;
}

// (re)seat a client's view and park its player out of sight behind its board
function tetView(%cl)
{
   %a = tetAnchor(%cl);
   if (%a $= %cl.tetViewAt && isObject(%cl.retroRail))
      return;
   %cl.tetViewAt = %a;
   retroAttachRail(%cl, getWord(%a, 0), getWord(%a, 1), getWord(%a, 2),
      getWord(%a, 0) + %cl.tetSeat * 3, getWord(%a, 1) - $Tet::ParkBack - %cl.tetSeat * 3, getWord(%a, 2));
}

// -- blocks: one look per style, the same cells ---------------------------------------------------------------

function tetStyleOf(%cl)
{
   if (%cl.tetStyle $= "")
      %cl.tetStyle = $Tet::Style;
   return %cl.tetStyle;
}

// a block of kind %kind (0-6 piece, 7 garbage, 8 ghost) for this client's style, %size metres across; not yet placed
function tetBlock(%cl, %kind, %size, %group)
{
   %flat = tetStyleOf(%cl) $= "2d";
   %ghost = %kind == 8;
   if (%flat)
   {
      %db = "TetFlat" @ %kind;
      %inset = %ghost ? 0.25 * %size / $Tet::Cell : 0.15 * %size / $Tet::Cell;
      %depth = 0.1;
   }
   else
   {
      %db = "TetCol" @ %kind;
      %inset = %ghost ? 0.3 * %size / $Tet::Cell : 0.1 * %size / $Tet::Cell;
      %depth = %ghost ? %size * 0.8 : %size - 2 * %inset;
   }
   %b = tetField(%db, 0, 0, 0, %size - 2 * %inset, %depth, %size - 2 * %inset);
   %b.tetK = %kind;
   %b.tetInset = %inset;
   // flat tiles sit on the board's front face (the ghost just behind them); cubes are centred on y = 0
   if (%flat && %ghost)
      %b.tetY = 0 - 1.3;
   else if (%flat)
      %b.tetY = 0 - 1.5;
   else
      %b.tetY = 0 - %depth / 2;
   %group.add(%b);
   return %b;
}

// put a block at a board cell
function tetPut(%o, %seat, %c, %r)
{
   if (isObject(%o))
      %o.setTransform((tetCellX(%seat, %c) + %o.tetInset) SPC %o.tetY SPC (tetCellZ(%r) + %o.tetInset));
}

// switch a client's board to the other style: every block is rebuilt (a force field cannot change shape)
function tetSetStyle(%cl, %style)
{
   if (%style !$= "2d")
      %style = "3d";
   if (tetStyleOf(%cl) $= %style)
      return;
   %cl.tetStyle = %style;
   %seat = %cl.tetSeat;
   if (%seat $= "" || !isObject(%cl.tetGroup))
      return;
   for (%r = 0; %r < 40; %r++)
      for (%c = 0; %c < $Tet::Cols; %c++)
      {
         %o = $Tet::O[%seat, %r, %c];
         if (!isObject(%o))
            continue;
         %n = tetBlock(%cl, %o.tetK, $Tet::Cell, %cl.tetGroup);
         %o.delete();
         $Tet::O[%seat, %r, %c] = %n;
         tetPut(%n, %seat, %c, %r);
      }
   if (%cl.tetAlive && %cl.tetAct !$= "")
   {
      tetMakePiece(%cl);
      tetPlace(%cl);
   }
   tetDrawPreviews(%cl);
   tetPurgeZones();
   centerPrint(%cl, %style $= "2d" ? "FLAT BLOCKS" : "3D BLOCKS", 1, 1);
}

// "c r c r c r c r" board cells of a piece whose box top-left is at (col, row)
function tetCells(%kind, %rot, %col, %row)
{
   %shape = $Tet::S[%kind, %rot];
   %out = "";
   for (%i = 0; %i < 4; %i++)
      %out = %out SPC (%col + getWord(%shape, %i * 2)) SPC (%row - getWord(%shape, %i * 2 + 1));
   return trim(%out);
}

function tetFits(%seat, %cells)
{
   for (%i = 0; %i < 4; %i++)
   {
      %c = getWord(%cells, %i * 2);
      %r = getWord(%cells, %i * 2 + 1);
      if (%c < 0 || %c >= $Tet::Cols || %r < 0 || %r > 39)
         return false;
      if ($Tet::O[%seat, %r, %c] !$= "")
         return false;
   }
   return true;
}

function tetFilled(%seat, %c, %r)
{
   if (%c < 0 || %c >= $Tet::Cols || %r < 0)
      return true;
   return $Tet::O[%seat, %r, %c] !$= "";
}

// seconds per row for a level, as milliseconds: (0.8 - (level - 1) * 0.007) ^ (level - 1)
function tetGravityMs(%level)
{
   %base = 0.8 - (%level - 1) * 0.007;
   %t = 1.0;
   for (%i = 1; %i < %level; %i++)
      %t = %t * %base;
   %ms = %t * 1000;
   if (%ms < 17)
      %ms = 17;
   return %ms;
}

// ---------------------------------------------------------------------------------------------------------
// seats and frames

function tetFreeSeat()
{
   for (%s = 0; %s < $Tet::Seats; %s++)
   {
      %used = false;
      for (%i = 0; %i < ClientGroup.getCount(); %i++)
         if (ClientGroup.getObject(%i).tetSeat $= %s)
            %used = true;
      if (!%used)
         return %s;
   }
   return -1;
}

function tetMakeFrame(%cl)
{
   %seat = %cl.tetSeat;
   %bx = tetBoardX(%seat);
   %w = $Tet::Cols * $Tet::Cell;
   %h = $Tet::Rows * $Tet::Cell;
   %t = 1.2;
   %g = new SimGroup();
   MissionCleanup.add(%g);
   %g.add(tetField(TetFrame, %bx - %t, -1.5, $Tet::Z0 - %t, %t, 3, %h + %t));
   %g.add(tetField(TetFrame, %bx + %w, -1.5, $Tet::Z0 - %t, %t, 3, %h + %t));
   %g.add(tetField(TetFrame, %bx - %t, -1.5, $Tet::Z0 - %t, %w + %t * 2, 3, %t));
   %g.add(tetField(TetFrame, %bx - %t, -1.5, $Tet::Z0 + %h, %w + %t * 2, 3, 0.4));   // top of the visible field
   %cl.tetFrame = %g;
}

function tetFreeBoard(%cl)
{
   if (isObject(%cl.tetGroup))
      %cl.tetGroup.delete();
   if (isObject(%cl.tetPrev))
      %cl.tetPrev.delete();
   %cl.tetGroup = "";
   %cl.tetPrev = "";
   %cl.tetAct = "";
   %cl.tetGhost = "";
   if (%cl.tetSeat !$= "")
      for (%r = 0; %r < 40; %r++)
         for (%c = 0; %c < $Tet::Cols; %c++)
            $Tet::O[%cl.tetSeat, %r, %c] = "";
}

// ---------------------------------------------------------------------------------------------------------
// the game for one player

// In a versus match every bag goes to both players, so they get the same sequence.
function tetRefill(%cl)
{
   %opp = tetVsOpp(%cl);
   while (getWordCount(%cl.tetQ) < $Tet::NextCount + 7)
   {
      %bag = "0 1 2 3 4 5 6";
      for (%i = 6; %i > 0; %i--)
      {
         %j = mFloor(getRandom() * (%i + 1));
         %a = getWord(%bag, %i);
         %bag = setWord(%bag, %i, getWord(%bag, %j));
         %bag = setWord(%bag, %j, %a);
      }
      %cl.tetQ = %cl.tetQ $= "" ? %bag : %cl.tetQ SPC %bag;
      if (%opp !$= "")
         %opp.tetQ = %opp.tetQ $= "" ? %bag : %opp.tetQ SPC %bag;
   }
}

function tetPopNext(%cl)
{
   tetRefill(%cl);
   %k = getWord(%cl.tetQ, 0);
   %cl.tetQ = getWords(%cl.tetQ, 1);
   return %k;
}

function tetStartBoard(%cl, %queue)
{
   tetFreeBoard(%cl);
   %cl.tetGroup = new SimGroup();
   MissionCleanup.add(%cl.tetGroup);
   %cl.tetScore = 0;
   %cl.tetLines = 0;
   %cl.tetLevel = 1;
   %cl.tetCombo = -1;
   %cl.tetB2B = false;
   %cl.tetPending = 0;
   %cl.tetHold = "";
   %cl.tetQ = %queue;
   %cl.tetAlive = true;
   %cl.tetRecorded = false;
   %cl.tetQueueIn = "";
   %cl.tetLastCam = "";
   %cl.tetDir = 0;
   tetSpawn(%cl, tetPopNext(%cl));
   tetHud(%cl);
}

function tetHud(%cl)
{
   %text = "SCORE " @ %cl.tetScore @ "    LINES " @ %cl.tetLines @ "    LEVEL " @ %cl.tetLevel;
   if (%cl.tetPending > 0)
      %text = %text @ "    INCOMING " @ %cl.tetPending;
   %opp = tetVsOpp(%cl);
   if (%opp !$= "")
   {
      %you = "YOU " @ %cl.tetWins @ " - " @ %opp.tetWins @ " " @ %opp.name @ "    (first to " @ $Tet::VsRounds @ ")";
      if (%cl.tetSeat == 1)
         %you = %opp.name @ " " @ %opp.tetWins @ " - " @ %cl.tetWins @ " YOU    (first to " @ $Tet::VsRounds @ ")";
      bottomPrint(%cl, %you NL %text, 0, 2);
   }
   else
      bottomPrint(%cl, %text @ "    BEST " @ tetHighBest(), 0, 1);
}

function tetDeleteList(%list)
{
   for (%i = 0; %i < getWordCount(%list); %i++)
   {
      %o = getWord(%list, %i);
      if (isObject(%o))
         %o.delete();
   }
}

// create the four blocks of the falling piece and its ghost
function tetMakePiece(%cl)
{
   tetDeleteList(%cl.tetAct);
   tetDeleteList(%cl.tetGhost);
   %cl.tetAct = "";
   %cl.tetGhost = "";
   for (%i = 0; %i < 4; %i++)
   {
      %cl.tetAct = %cl.tetAct SPC tetBlock(%cl, %cl.tetKind, $Tet::Cell, %cl.tetGroup);
      %cl.tetGhost = %cl.tetGhost SPC tetBlock(%cl, 8, $Tet::Cell, %cl.tetGroup);
   }
   %cl.tetAct = trim(%cl.tetAct);
   %cl.tetGhost = trim(%cl.tetGhost);
}

function tetGhostRow(%cl)
{
   %row = %cl.tetRow;
   while (tetFits(%cl.tetSeat, tetCells(%cl.tetKind, %cl.tetRot, %cl.tetCol, %row - 1)))
      %row--;
   return %row;
}

// move the blocks and ghost to where the piece is
function tetPlace(%cl)
{
   %seat = %cl.tetSeat;
   %cells = tetCells(%cl.tetKind, %cl.tetRot, %cl.tetCol, %cl.tetRow);
   %gcells = tetCells(%cl.tetKind, %cl.tetRot, %cl.tetCol, tetGhostRow(%cl));
   for (%i = 0; %i < 4; %i++)
   {
      tetPut(getWord(%cl.tetAct, %i), %seat, getWord(%cells, %i * 2), getWord(%cells, %i * 2 + 1));
      tetPut(getWord(%cl.tetGhost, %i), %seat, getWord(%gcells, %i * 2), getWord(%gcells, %i * 2 + 1));
   }
}

// small piece previews: held piece on the left, the next few on the right. The blocks already drawn are reused (moved)
// wherever a block of the same look is needed, so a new piece costs the client four new objects, not twenty-odd (the
// whole set used to be rebuilt on every spawn and popped in over a few frames).
function tetDrawPreviews(%cl)
{
   if (!isObject(%cl.tetPrev))
   {
      %cl.tetPrev = new SimGroup();
      MissionCleanup.add(%cl.tetPrev);
   }
   %g = %cl.tetPrev;
   %cl.tetPoolKeys = "";
   for (%i = 0; %i < %g.getCount(); %i++)
   {
      %o = %g.getObject(%i);
      %key = %o.getDataBlock().getName();
      if (%cl.tetPool[%key] $= "")
         %cl.tetPoolKeys = %cl.tetPoolKeys SPC %key;
      %cl.tetPool[%key] = %cl.tetPool[%key] SPC %o;
   }
   %bx = tetBoardX(%cl.tetSeat);
   %s = 2;
   %top = $Tet::Z0 + $Tet::Rows * $Tet::Cell - 2;
   if (%cl.tetHold !$= "")
      tetPreviewPiece(%cl, %g, %cl.tetHold, %bx - 14, %top, %s, %cl.tetHoldUsed);
   for (%n = 0; %n < $Tet::NextCount; %n++)
      tetPreviewPiece(%cl, %g, getWord(%cl.tetQ, %n), %bx + $Tet::Cols * $Tet::Cell + 5, %top - %n * 9, %s, false);
   // whatever was not reused goes
   for (%i = 0; %i < getWordCount(%cl.tetPoolKeys); %i++)
   {
      %key = getWord(%cl.tetPoolKeys, %i);
      tetDeleteList(trim(%cl.tetPool[%key]));
      %cl.tetPool[%key] = "";
   }
   %cl.tetPoolKeys = "";
}

function tetPreviewPiece(%cl, %group, %kind, %x, %z, %size, %dim)
{
   %shape = $Tet::S[%kind, 0];
   %k = %dim ? 7 : %kind;
   %key = (tetStyleOf(%cl) $= "2d" ? "TetFlat" : "TetCol") @ %k;
   for (%i = 0; %i < 4; %i++)
   {
      %list = trim(%cl.tetPool[%key]);
      if (%list !$= "")
      {
         %b = getWord(%list, 0);
         %cl.tetPool[%key] = getWords(%list, 1);
      }
      else
         %b = tetBlock(%cl, %k, %size, %group);
      %b.setTransform((%x + getWord(%shape, %i * 2) * %size + %b.tetInset) SPC %b.tetY SPC (%z - getWord(%shape, %i * 2 + 1) * %size + %b.tetInset));
   }
}

function tetSpawn(%cl, %kind)
{
   %cl.tetKind = %kind;
   %cl.tetRot = 0;
   %cl.tetCol = 3;
   %cl.tetRow = 21;
   %cl.tetFall = 0;
   %cl.tetLock = 0;
   %cl.tetResets = 0;
   %cl.tetLowest = 21;
   %cl.tetRotated = false;
   %cl.tetKick = 0;
   %cl.tetHoldUsed = false;
   if (!tetFits(%cl.tetSeat, tetCells(%kind, 0, 3, 21)))
   {
      tetTopOut(%cl);
      return;
   }
   // guideline: the piece drops one row at once if it can
   if (tetFits(%cl.tetSeat, tetCells(%kind, 0, 3, 20)))
   {
      %cl.tetRow = 20;
      %cl.tetLowest = 20;
   }
   tetMakePiece(%cl);
   tetPlace(%cl);
   tetDrawPreviews(%cl);
   tetPurgeZones();
}

function tetTopOut(%cl)
{
   %cl.tetAlive = false;
   %cl.tetRespawnAt = getSimTime() + $Tet::RespawnMs;
   tetDeleteList(%cl.tetAct);
   tetDeleteList(%cl.tetGhost);
   %cl.tetAct = "";
   %cl.tetGhost = "";
   %rank = tetHighRecord(%cl);
   if (tetVsOpp(%cl) !$= "")
   {
      tetVsRoundOver(%cl);
      return;
   }
   bottomPrint(%cl, "TOP OUT    SCORE " @ %cl.tetScore @ "    LINES " @ %cl.tetLines, 0, 1);
   tetHighShow(%cl, %rank, $Tet::RespawnMs / 1000);
   messageAll('MsgTetOut', '\c1%1 topped out with %2 points.', %cl.name, %cl.tetScore);
}

// -- high scores, kept in the server's prefs folder across restarts ------------------------------------------

function tetHighLoad()
{
   if ($Tet::HighLoaded)
      return;
   $Tet::HighLoaded = true;
   if (isFile($Tet::HighFile))
      exec($Tet::HighFile);
   else if (isFile("prefs/tetHighScores.cs"))
      exec("prefs/tetHighScores.cs");   // the table from before the rename; saved under the new name from now on
   if ($TetHigh::Count $= "")
      $TetHigh::Count = 0;
}

// add a finished board to the table; returns its rank (1 = best) or 0 when it did not make the table
function tetHighRecord(%cl)
{
   if (%cl.tetRecorded || %cl.tetScore <= 0)
      return 0;
   %cl.tetRecorded = true;
   tetHighLoad();
   %name = %cl.nameBase !$= "" ? %cl.nameBase : %cl.name;
   %n = $TetHigh::Count;
   %at = %n;
   for (%i = 0; %i < %n; %i++)
      if (%cl.tetScore > $TetHigh::Score[%i])
      {
         %at = %i;
         break;
      }
   if (%at >= $Tet::HighCount)
      return 0;
   if (%n < $Tet::HighCount)
      %n++;
   for (%i = %n - 1; %i > %at; %i--)
   {
      $TetHigh::Name[%i] = $TetHigh::Name[%i - 1];
      $TetHigh::Score[%i] = $TetHigh::Score[%i - 1];
      $TetHigh::Lines[%i] = $TetHigh::Lines[%i - 1];
   }
   $TetHigh::Name[%at] = %name;
   $TetHigh::Score[%at] = %cl.tetScore;
   $TetHigh::Lines[%at] = %cl.tetLines;
   $TetHigh::Count = %n;
   export("$TetHigh::*", $Tet::HighFile, false);
   if (%at == 0)
      messageAll('MsgTetHigh', '\c2%1 set a new high score: %2.', %name, %cl.tetScore);
   return %at + 1;
}

function tetHighBest()
{
   tetHighLoad();
   if ($TetHigh::Count > 0)
      return $TetHigh::Score[0];
   return 0;
}

// the table as centre-print lines
function tetHighShow(%cl, %rank, %secs)
{
   tetHighLoad();
   %text = %rank > 0 ? "NEW HIGH SCORE  #" @ %rank : "HIGH SCORES";
   %rows = $TetHigh::Count < 5 ? $TetHigh::Count : 5;
   for (%i = 0; %i < %rows; %i++)
      %text = %text NL (%i + 1) @ ".  " @ $TetHigh::Name[%i] @ "   " @ $TetHigh::Score[%i] @ "   (" @ $TetHigh::Lines[%i] @ " lines)";
   if (%rows > 0)
      centerPrint(%cl, %text, %secs, %rows + 1);
}

// a seated client whose player is still alive (a killed player object lingers as a corpse)
function tetLive(%cl)
{
   return isObject(%cl.player) && %cl.player.getState() !$= "Dead";
}

// -- versus: the clients in seats 0 and 1 --------------------------------------------------------------------

function tetSeated(%seat)
{
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (%cl.tetSeat $= %seat && tetLive(%cl))
         return %cl;
   }
   return "";
}

// the opponent of a client in the running versus match, or ""
function tetVsOpp(%cl)
{
   if ($Tet::VsA $= "" || $Tet::VsB $= "")
      return "";
   if (%cl == $Tet::VsA)
      return $Tet::VsB;
   if (%cl == $Tet::VsB)
      return $Tet::VsA;
   return "";
}

// form or break the match whenever the pair in seats 0 and 1 changes; run the countdown and the pause between rounds
function tetVsUpdate(%now)
{
   %a = tetSeated(0);
   %b = tetSeated(1);
   if (%a !$= "" && %b !$= "")
   {
      if (%a != $Tet::VsA || %b != $Tet::VsB)
      {
         $Tet::VsA = %a;
         $Tet::VsB = %b;
         %a.tetWins = 0;
         %b.tetWins = 0;
         tetView(%a);
         tetView(%b);
         messageAll('MsgTetVs', '\c2Versus: %1 against %2, first to %3 rounds.', %a.name, %b.name, $Tet::VsRounds);
         tetVsStartRound(%now);
      }
   }
   else if ($Tet::VsA !$= "")
   {
      // the pair broke up: whoever is left plays on alone, with the view on their own board
      %left = isObject($Tet::VsA) && $Tet::VsA.tetSeat !$= "" ? $Tet::VsA : $Tet::VsB;
      $Tet::VsA = "";
      $Tet::VsB = "";
      $Tet::VsPhase = "";
      if (isObject(%left) && %left.tetSeat !$= "")
      {
         tetView(%left);
         if (!%left.tetAlive)
            tetStartBoard(%left);
         else
            tetHud(%left);
         centerPrint(%left, "Your opponent left. Playing solo.", 3, 1);
      }
   }
   if ($Tet::VsA $= "")
      return;
   if ($Tet::VsPhase $= "count")
   {
      %left = $Tet::VsAt - %now;
      %sec = mCeil(%left / 1000);
      if (%left <= 0)
      {
         $Tet::VsPhase = "play";
         centerPrint($Tet::VsA, "GO", 1, 1);
         centerPrint($Tet::VsB, "GO", 1, 1);
      }
      else if (%sec != $Tet::VsShown)
      {
         $Tet::VsShown = %sec;
         centerPrint($Tet::VsA, %sec, 1, 1);
         centerPrint($Tet::VsB, %sec, 1, 1);
      }
   }
   else if ($Tet::VsPhase $= "over" && %now >= $Tet::VsAt)
      tetVsStartRound(%now);
}

// both boards start empty from the same bag
function tetVsStartRound(%now)
{
   %a = $Tet::VsA;
   %b = $Tet::VsB;
   $Tet::VsPhase = "count";
   $Tet::VsAt = %now + $Tet::CountMs;
   $Tet::VsShown = "";
   %b.tetQ = "";
   tetStartBoard(%a, "");
   // the first refill above already gave B the same bags; start B from them
   tetStartBoard(%b, %b.tetQ);
   tetHud(%a);
   tetHud(%b);
   if ($Tet::Debug)
      echo("TET VS round " @ %a.name @ " " @ %a.tetWins @ " - " @ %b.tetWins @ " " @ %b.name @ " queue " @ getWords(%a.tetQ, 0, 4) @ " / " @ getWords(%b.tetQ, 0, 4));
}

function tetVsRoundOver(%loser)
{
   if ($Tet::VsPhase !$= "play")
      return;
   %winner = tetVsOpp(%loser);
   $Tet::VsPhase = "over";
   $Tet::VsAt = getSimTime() + $Tet::RoundGapMs;
   // freeze the winner's board where it is
   %winner.tetAlive = false;
   tetDeleteList(%winner.tetAct);
   tetDeleteList(%winner.tetGhost);
   %winner.tetAct = "";
   %winner.tetGhost = "";
   %winner.tetWins++;
   tetHighRecord(%winner);
   if (%winner.tetWins >= $Tet::VsRounds)
   {
      messageAll('MsgTetVs', '\c2%1 wins the match %2 - %3 against %4.', %winner.name, %winner.tetWins, %loser.tetWins, %loser.name);
      centerPrint(%winner, "YOU WIN THE MATCH", 3, 1);
      centerPrint(%loser, %winner.name @ " WINS THE MATCH", 3, 1);
      tetHud(%winner);
      tetHud(%loser);
      %winner.tetWins = 0;
      %loser.tetWins = 0;
      $Tet::VsAt = getSimTime() + $Tet::RoundGapMs + 1500;
   }
   else
   {
      centerPrint(%winner, "ROUND WON", 2, 1);
      centerPrint(%loser, "TOPPED OUT", 2, 1);
      tetHud(%winner);
      tetHud(%loser);
   }
   if ($Tet::Debug)
      echo("TET VS round over: " @ %winner.name @ " beat " @ %loser.name);
}

// -- moves ------------------------------------------------------------------------------------------------

function tetGrounded(%cl)
{
   return !tetFits(%cl.tetSeat, tetCells(%cl.tetKind, %cl.tetRot, %cl.tetCol, %cl.tetRow - 1));
}

// a successful move or rotation of a resting piece restarts the lock delay, a limited number of times
function tetMoved(%cl)
{
   if (tetGrounded(%cl) && %cl.tetResets < $Tet::LockResets)
   {
      %cl.tetLock = 0;
      %cl.tetResets++;
   }
}

function tetTryMove(%cl, %dc, %dr)
{
   %col = %cl.tetCol + %dc;
   %row = %cl.tetRow + %dr;
   if (!tetFits(%cl.tetSeat, tetCells(%cl.tetKind, %cl.tetRot, %col, %row)))
      return false;
   %cl.tetCol = %col;
   %cl.tetRow = %row;
   %cl.tetRotated = false;
   if (%row < %cl.tetLowest)
   {
      %cl.tetLowest = %row;
      %cl.tetResets = 0;
      %cl.tetLock = 0;
   }
   else if (%dr == 0)
      tetMoved(%cl);
   %cl.tetDirty = true;
   return true;
}

function tetRotate(%cl, %dir)
{
   if (%cl.tetKind == 1)
      return;
   %from = %cl.tetRot;
   %to = (%from + %dir + 4) % 4;
   %kicks = $Tet::K[%cl.tetKind == 0 ? 1 : 0, %from, %to];
   for (%i = 0; %i < getWordCount(%kicks) / 2; %i++)
   {
      %col = %cl.tetCol + getWord(%kicks, %i * 2);
      %row = %cl.tetRow + getWord(%kicks, %i * 2 + 1);
      if (tetFits(%cl.tetSeat, tetCells(%cl.tetKind, %to, %col, %row)))
      {
         %cl.tetRot = %to;
         %cl.tetCol = %col;
         %cl.tetRow = %row;
         %cl.tetRotated = true;
         %cl.tetKick = %i;
         if (%row < %cl.tetLowest)
         {
            %cl.tetLowest = %row;
            %cl.tetResets = 0;
            %cl.tetLock = 0;
         }
         else
            tetMoved(%cl);
         %cl.tetDirty = true;
         return;
      }
   }
}

function tetHoldPiece(%cl)
{
   if (%cl.tetHoldUsed)
      return;
   %cur = %cl.tetKind;
   if (%cl.tetHold $= "")
   {
      %cl.tetHold = %cur;
      tetSpawn(%cl, tetPopNext(%cl));
   }
   else
   {
      %next = %cl.tetHold;
      %cl.tetHold = %cur;
      tetSpawn(%cl, %next);
   }
   %cl.tetHoldUsed = true;
   tetDrawPreviews(%cl);
}

function tetHardDrop(%cl)
{
   %n = 0;
   while (tetTryMove(%cl, 0, -1))
      %n++;
   %cl.tetScore += %n * 2;
   tetLock(%cl);
}

// -- locking, line clears, scoring ------------------------------------------------------------------------

// 0 none, 1 mini, 2 full: three of the four corners around the T's centre must be filled
function tetTSpin(%cl)
{
   if (%cl.tetKind != 2 || !%cl.tetRotated)
      return 0;
   %cx = %cl.tetCol + 1;
   %cy = %cl.tetRow - 1;
   %a = tetFilled(%cl.tetSeat, %cx - 1, %cy + 1);   // top-left
   %b = tetFilled(%cl.tetSeat, %cx + 1, %cy + 1);   // top-right
   %c = tetFilled(%cl.tetSeat, %cx - 1, %cy - 1);   // bottom-left
   %d = tetFilled(%cl.tetSeat, %cx + 1, %cy - 1);   // bottom-right
   %n = (%a ? 1 : 0) + (%b ? 1 : 0) + (%c ? 1 : 0) + (%d ? 1 : 0);
   if (%n < 3)
      return 0;
   // the two corners the T points to are the "front" ones
   switch (%cl.tetRot)
   {
      case 0: %front = (%a ? 1 : 0) + (%b ? 1 : 0);
      case 1: %front = (%b ? 1 : 0) + (%d ? 1 : 0);
      case 2: %front = (%c ? 1 : 0) + (%d ? 1 : 0);
      case 3: %front = (%a ? 1 : 0) + (%c ? 1 : 0);
   }
   if (%front == 2 || %cl.tetKick == 4)
      return 2;
   return 1;
}

function tetLock(%cl)
{
   tetPlace(%cl);   // make sure the blocks are where the piece ended up before they become board cells
   %seat = %cl.tetSeat;
   %cells = tetCells(%cl.tetKind, %cl.tetRot, %cl.tetCol, %cl.tetRow);
   %tspin = tetTSpin(%cl);
   %allHigh = true;
   %rows = "";
   for (%i = 0; %i < 4; %i++)
   {
      %c = getWord(%cells, %i * 2);
      %r = getWord(%cells, %i * 2 + 1);
      $Tet::O[%seat, %r, %c] = getWord(%cl.tetAct, %i);
      if (%r < $Tet::Rows)
         %allHigh = false;
      if (strstr(" " @ %rows @ " ", " " @ %r @ " ") < 0)
         %rows = %rows SPC %r;
   }
   tetDeleteList(%cl.tetGhost);
   %cl.tetAct = "";
   %cl.tetGhost = "";
   // full rows among those just touched
   %cleared = "";
   %lines = 0;
   for (%i = 0; %i < getWordCount(%rows); %i++)
   {
      %r = getWord(%rows, %i);
      %full = true;
      for (%c = 0; %c < $Tet::Cols; %c++)
         if ($Tet::O[%seat, %r, %c] $= "")
            %full = false;
      if (%full)
      {
         %cleared = %cleared SPC %r;
         %lines++;
      }
   }
   if (%allHigh && %lines == 0)
   {
      tetTopOut(%cl);
      return;
   }
   if (%lines > 0)
      tetClearRows(%cl, trim(%cleared));
   tetScoreLock(%cl, %lines, %tspin);
   // incoming garbage lands when a piece locks without clearing
   if (%lines == 0 && %cl.tetPending > 0)
   {
      %n = %cl.tetPending > 8 ? 8 : %cl.tetPending;
      %cl.tetPending -= %n;
      tetAddGarbage(%cl, %n);
   }
   %cl.tetLevel = 1 + mFloor(%cl.tetLines / 10);
   tetHud(%cl);
   if (%cl.tetOverflow)
   {
      %cl.tetOverflow = false;
      tetTopOut(%cl);
   }
   if (%cl.tetAlive)
      tetSpawn(%cl, tetPopNext(%cl));
}

function tetClearRows(%cl, %cleared)
{
   %seat = %cl.tetSeat;
   // sort ascending
   %n = getWordCount(%cleared);
   for (%i = 0; %i < %n; %i++)
      for (%j = %i + 1; %j < %n; %j++)
         if (getWord(%cleared, %j) < getWord(%cleared, %i))
         {
            %t = getWord(%cleared, %i);
            %cleared = setWord(%cleared, %i, getWord(%cleared, %j));
            %cleared = setWord(%cleared, %j, %t);
         }
   for (%i = 0; %i < %n; %i++)
   {
      %r = getWord(%cleared, %i);
      for (%c = 0; %c < $Tet::Cols; %c++)
      {
         %o = $Tet::O[%seat, %r, %c];
         if (isObject(%o))
            %o.delete();
         $Tet::O[%seat, %r, %c] = "";
      }
   }
   // drop everything above the cleared rows
   for (%r = 0; %r < 40; %r++)
   {
      %skip = false;
      %below = 0;
      for (%i = 0; %i < %n; %i++)
      {
         if (getWord(%cleared, %i) == %r)
            %skip = true;
         if (getWord(%cleared, %i) < %r)
            %below++;
      }
      if (%skip || %below == 0)
         continue;
      for (%c = 0; %c < $Tet::Cols; %c++)
      {
         %o = $Tet::O[%seat, %r, %c];
         if (%o $= "")
            continue;
         $Tet::O[%seat, %r - %below, %c] = %o;
         $Tet::O[%seat, %r, %c] = "";
         tetPut(%o, %seat, %c, %r - %below);
      }
   }
}

function tetAddGarbage(%cl, %n)
{
   %seat = %cl.tetSeat;
   %hole = mFloor(getRandom() * $Tet::Cols);
   for (%r = 39; %r >= 0; %r--)
      for (%c = 0; %c < $Tet::Cols; %c++)
      {
         %o = $Tet::O[%seat, %r, %c];
         if (%o $= "")
            continue;
         $Tet::O[%seat, %r, %c] = "";
         if (%r + %n > 39)
         {
            if (isObject(%o))
               %o.delete();
            %cl.tetOverflow = true;
            continue;
         }
         $Tet::O[%seat, %r + %n, %c] = %o;
         tetPut(%o, %seat, %c, %r + %n);
      }
   for (%r = 0; %r < %n; %r++)
      for (%c = 0; %c < $Tet::Cols; %c++)
         if (%c != %hole)
         {
            %b = tetBlock(%cl, 7, $Tet::Cell, %cl.tetGroup);
            tetPut(%b, %seat, %c, %r);
            $Tet::O[%seat, %r, %c] = %b;
         }
   tetPurgeZones();
}

function tetScoreLock(%cl, %lines, %tspin)
{
   %level = %cl.tetLevel;
   %points = 0;
   if (%tspin == 2)
      %points = getWord("400 800 1200 1600", %lines);
   else if (%tspin == 1)
      %points = getWord("100 200 400 400", %lines);
   else if (%lines > 0)
      %points = getWord("0 100 300 500 800", %lines);
   %points = %points * %level;
   %difficult = %lines == 4 || (%tspin > 0 && %lines > 0);
   %attack = 0;
   if (%lines > 0)
   {
      %cl.tetCombo++;
      %points += 50 * %cl.tetCombo * %level;
      if (%tspin == 2)
         %attack = getWord("0 2 4 6", %lines);
      else if (%tspin == 1)
         %attack = %lines;
      else
         %attack = getWord("0 0 1 2 4", %lines);
      if (%difficult && %cl.tetB2B)
      {
         %points = mFloor(%points * 1.5);
         %attack++;
      }
      %cl.tetB2B = %difficult;
      %combo = %cl.tetCombo > 11 ? 11 : %cl.tetCombo;
      %attack += $Tet::ComboGarbage[%combo];
      %cl.tetLines += %lines;
      %label = %lines == 4 ? "QUAD" : getWord("X SINGLE DOUBLE TRIPLE", %lines);
      if (%tspin == 2)
         %label = "T-SPIN " @ %label;
      else if (%tspin == 1)
         %label = "T-SPIN MINI " @ %label;
      if (%cl.tetB2B && %difficult && %points > 0)
         %label = %label @ "  (BACK-TO-BACK)";
      if (%cl.tetCombo > 0)
         %label = %label @ "  " @ %cl.tetCombo @ " COMBO";
      centerPrint(%cl, %label, 2, 1);
   }
   else
   {
      %cl.tetCombo = -1;
      if (%tspin > 0)
      {
         %points += (%tspin == 2 ? 400 : 100) * %level;
         centerPrint(%cl, %tspin == 2 ? "T-SPIN" : "T-SPIN MINI", 2, 1);
      }
   }
   %cl.tetScore += %points;
   // cancel our own pending garbage first, then send the rest to a random opponent
   if (%attack > 0)
   {
      %cancel = %attack < %cl.tetPending ? %attack : %cl.tetPending;
      %cl.tetPending -= %cancel;
      %attack -= %cancel;
      if (%attack > 0)
         tetSendGarbage(%cl, %attack);
   }
}

function tetSendGarbage(%cl, %n)
{
   %opp = tetVsOpp(%cl);
   if (%opp !$= "")
   {
      %opp.tetPending += %n;
      tetHud(%opp);
      return;
   }
   // solo boards trade garbage among themselves, never with the versus pair
   %list = "";
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %o = ClientGroup.getObject(%i);
      if (%o != %cl && %o.tetAlive && %o.tetSeat !$= "" && tetVsOpp(%o) $= "")
         %list = %list SPC %o;
   }
   %list = trim(%list);
   if (%list $= "")
      return;
   %target = getWord(%list, mFloor(getRandom() * getWordCount(%list)));
   %target.tetPending += %n;
   tetHud(%target);
}

// ---------------------------------------------------------------------------------------------------------
// the loop

function tetInput(%cl, %now)
{
   // the keys are read by Retro.cs from the player's tiny velocity; a held key refreshes its timestamp
   %m = retroPad(%cl);
   if (%m & 4) %cl.tetKeyL = %now;
   if (%m & 8) %cl.tetKeyR = %now;
   if (%m & 2) %cl.tetKeyB = %now;
   if (%m & 1)
   {
      if (%now - %cl.tetKeyF > $Tet::HardDropGapMs)
         %cl.tetHardDrop = true;
      %cl.tetKeyF = %now;
   }
}

function tetStep(%cl, %dt, %now)
{
   %vs = tetVsOpp(%cl) !$= "";
   if (%vs && $Tet::VsPhase !$= "play")
   {
      // countdown or pause between rounds: nothing moves, and presses made now are dropped
      %cl.tetActions = "";
      %cl.tetHardDrop = false;
      return;
   }
   if (!%cl.tetAlive)
   {
      if (!%vs && %now >= %cl.tetRespawnAt)
         tetStartBoard(%cl);
      return;
   }
   // press events (rotate, hold) queued by the trigger handler
   %q = %cl.tetActions;
   %cl.tetActions = "";
   for (%i = 0; %i < getWordCount(%q) && %cl.tetAlive; %i++)
   {
      %a = getWord(%q, %i);
      if (%a $= "cw")
         tetRotate(%cl, 1);
      else if (%a $= "ccw")
         tetRotate(%cl, 3);
      else if (%a $= "hold")
         tetHoldPiece(%cl);
   }
   if (!%cl.tetAlive)
      return;
   if (%cl.tetHardDrop)
   {
      %cl.tetHardDrop = false;
      tetHardDrop(%cl);
      return;
   }
   // left/right with DAS and ARR
   %heldL = %now - %cl.tetKeyL < $Tet::KeyGraceMs;
   %heldR = %now - %cl.tetKeyR < $Tet::KeyGraceMs;
   %dir = 0;
   if (%heldR && !%heldL)
      %dir = 1;
   else if (%heldL && !%heldR)
      %dir = -1;
   else if (%heldL && %heldR)
   {
      // both held: the later press wins
      %dir = -1;
      if (%cl.tetKeyR > %cl.tetKeyL)
         %dir = 1;
   }
   if (%dir != %cl.tetDir)
   {
      %cl.tetDir = %dir;
      if (%dir != 0)
      {
         tetTryMove(%cl, %dir, 0);
         %cl.tetDas = %now + $Tet::DasMs;
      }
   }
   else if (%dir != 0 && %now >= %cl.tetDas)
   {
      tetTryMove(%cl, %dir, 0);
      %cl.tetDas = %now + $Tet::ArrMs;
   }
   // gravity, faster while back is held
   %interval = tetGravityMs(%cl.tetLevel);
   %soft = %now - %cl.tetKeyB < $Tet::KeyGraceMs;
   if (%soft)
   {
      %interval = %interval / 20;
      if (%interval < 17)
         %interval = 17;
   }
   %cl.tetFall += %dt;
   %guard = 0;
   while (%cl.tetFall >= %interval && %guard < 25)
   {
      %cl.tetFall -= %interval;
      %guard++;
      if (tetTryMove(%cl, 0, -1))
      {
         if (%soft)
            %cl.tetScore++;
      }
      else
      {
         %cl.tetFall = 0;
         break;
      }
   }
   // lock delay while resting on something
   if (tetGrounded(%cl))
   {
      %cl.tetLock += %dt;
      if (%cl.tetLock >= $Tet::LockMs)
      {
         tetLock(%cl);
         return;
      }
   }
   else
      %cl.tetLock = 0;
   if (%cl.tetDirty)
   {
      %cl.tetDirty = false;
      tetPlace(%cl);
   }
}

function tetTick()
{
   cancel($Tet::TickThread);
   $Tet::TickThread = schedule($Tet::TickMs, 0, tetTick);
   if (!isObject(MissionCleanup))
      return;
   $Tet::TickN++;
   %now = getSimTime();
   %dt = $Tet::LastTick $= "" ? 32 : %now - $Tet::LastTick;
   $Tet::LastTick = %now;
   if (%dt > 200)
      %dt = 200;
   tetVsUpdate(%now);
   for (%i = 0; %i < ClientGroup.getCount(); %i++)
   {
      %cl = ClientGroup.getObject(%i);
      if (%cl.tetSeat $= "" || !tetLive(%cl))
         continue;
      tetInput(%cl, %now);
      tetStep(%cl, %dt, %now);
   }
}

function tetInitPlayer(%cl)
{
   if (%cl.tetSeat $= "")
   {
      %seat = tetFreeSeat();
      if (%seat < 0)
         return;
      %cl.tetSeat = %seat;
      tetMakeFrame(%cl);
   }
   %cl.tetViewAt = "";
   tetView(%cl);
   commandToClient(%cl, 'setHudMode', 'Standard');
   if (!%cl.tetAlive && !isObject(%cl.tetGroup))
   {
      tetStartBoard(%cl);
      tetHighShow(%cl, 0, 5);
   }
}

function tetFreeClient(%cl)
{
   if (%cl.tetAlive)
      tetHighRecord(%cl);
   retroDetach(%cl);
   tetFreeBoard(%cl);
   if (isObject(%cl.tetFrame))
      %cl.tetFrame.delete();
   %cl.tetFrame = "";
   %cl.tetSeat = "";
   %cl.tetAlive = false;
   %cl.tetViewAt = "";
}

// Switch the package on and off with the mission, so stock DM missions are untouched.
function tetWatch()
{
   cancel($Tet::WatchThread);
   $Tet::WatchThread = schedule(250, 0, tetWatch);
   %on = ($CurrentMission $= $Tet::Mission);
   if (%on && !$Tet::PkgOn)
   {
      activatePackage(T2LaunchBlocks);
      $Tet::PkgOn = true;
      $Tet::LastTick = "";
      tetTick();
      echo("Blocks ruleset on");
   }
   else if (!%on && $Tet::PkgOn)
   {
      deactivatePackage(T2LaunchBlocks);
      $Tet::PkgOn = false;
      cancel($Tet::TickThread);
      echo("Blocks ruleset off");
   }
}

package T2LaunchBlocksBoot
{
   function CreateServer(%mission, %missionType)
   {
      Parent::CreateServer(%mission, %missionType);
      tetDatablocks();
   }
};

package T2LaunchBlocks
{
   function DMGame::equip(%game, %player)
   {
      // blocks carry nothing
   }

   function DMGame::createPlayer(%game, %client, %spawnLoc, %respawn)
   {
      Parent::createPlayer(%game, %client, %spawnLoc, %respawn);
      tetInitPlayer(%client);
   }

   function DMGame::onClientKilled(%game, %clVictim, %clKiller, %damageType, %implement, %damageLoc)
   {
      // the stand-in Player is not part of the game: no respawn timer or orbit camera
      %clVictim.deaths++;
   }

   // press events: fire = counter-clockwise, jump and jet = clockwise, alt-fire and throw = hold, mine = block style
   function DMGame::ObserverOnTrigger(%game, %data, %obj, %trigger, %state)
   {
      %client = %obj.getControllingClient();
      if (%client && %client.tetSeat !$= "")
      {
         if (%state)
         {
            if (%trigger == 0)
               %client.tetActions = %client.tetActions SPC "ccw";
            else if (%trigger == 2 || %trigger == 3)
               %client.tetActions = %client.tetActions SPC "cw";
            else if (%trigger == 1 || %trigger == 4)
               %client.tetActions = %client.tetActions SPC "hold";
            else if (%trigger == 5)
               tetSetStyle(%client, tetStyleOf(%client) $= "2d" ? "3d" : "2d");
            %client.tetActions = trim(%client.tetActions);
         }
         return false;
      }
      return Parent::ObserverOnTrigger(%game, %data, %obj, %trigger, %state);
   }

   // the beacon key (stock B) also switches the block style: the mine trigger is often unbound. Item keys arrive as
   // serverCmdUse, which stock sends to the client's control object; for a seated client that is its view rail, so the
   // command is caught here, before it reaches any object
   function serverCmdUse(%client, %data)
   {
      if (%client.tetSeat !$= "" && isObject(%client.retroRail))
      {
         if (%data $= "Beacon")
            tetSetStyle(%client, tetStyleOf(%client) $= "2d" ? "3d" : "2d");
         return;
      }
      Parent::serverCmdUse(%client, %data);
   }

   // a seated player is a Player now: its triggers go through the same handler
   function Armor::onTrigger(%data, %player, %trigger, %val)
   {
      %client = %player.getControllingClient();
      if (%client && %client.tetSeat !$= "")
      {
         DMGame::ObserverOnTrigger(Game, %data, %player, %trigger, %val);
         return;
      }
      Parent::onTrigger(%data, %player, %trigger, %val);
   }

   // going to observer (or being forced there) gives up the seat: the board stops and is cleared, the high score is
   // kept, and the stock observer camera takes over; spawning again takes a seat and starts a new board
   function DMGame::forceObserver(%game, %client, %reason)
   {
      if (%client > 0 && %client.tetSeat !$= "")
         tetFreeClient(%client);
      DefaultGame::forceObserver(%game, %client, %reason);   // DMGame has no forceObserver of its own
   }

   function DMGame::onClientLeaveGame(%game, %client)
   {
      tetFreeClient(%client);
      Parent::onClientLeaveGame(%game, %client);
   }
};

if (!$Tet::Installed)
{
   $Tet::Installed = true;
   activatePackage(T2LaunchBlocksBoot);
   tetDatablocks();
   tetHighLoad();
   tetWatch();
   echo("Blocks gametype script loaded");
}
