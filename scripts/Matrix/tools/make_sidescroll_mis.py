"""Generate the World 1-1 opening as stock Tribes 2 meshes plus collision data."""

from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TEMPLATE = ROOT / "missions/MatrixInvaders.mis"
OUTPUT = ROOT / "missions/MatrixSideScroll.mis"
TILE = 2.4
BASE = 300.0
END = 82
# Original main-area layout through its first pit; coordinates are in NES metatiles.
GROUND = ((0, 69), (71, END))
PIPES = ((28, 2), (38, 3), (46, 4), (57, 4))
BLOCKS = ((16, 3, 1), (20, 3, 0), (21, 3, 1), (22, 3, 0),
          (23, 3, 1), (24, 3, 0), (22, 7, 1), (77, 3, 0),
          (78, 3, 0), (79, 3, 0))
ENEMIES = (22, 40)
FINISH = 81.0
BACKDROP = "outside"
# Stock forcefields add light, so the sky beneath the panel is a darker
# solid shade of the same color, without clouds or a horizon.
SKY = {
    "outside": "0.22 0.33 0.43",
    "water": "0.068 0.225 0.38",
    "underground": "0 0 0",
    "castle": "0 0 0",
}


def mesh(name, model, x, y, z, sx, sy, sz):
    return (
        f'\tnew TSStatic({name}) {{\n'
        f'\t\tshapeName = "{model}.dts";\n'
        f'\t\tposition = "{x:.3f} {y:.3f} {z:.3f}";\n'
        f'\t\trotation = "1 0 0 0";\n'
        f'\t\tscale = "{sx:.4f} {sy:.4f} {sz:.4f}";\n'
        f'\t}};\n'
    )


def make(backdrop=BACKDROP):
    text = TEMPLATE.read_text()
    text = text.replace("Matrix Invaders", "Matrix Side Scroll")
    lo = text.index("//--- MISSION QUOTE BEGIN ---")
    hi = text.index("//--- OBJECT WRITE BEGIN ---")
    text = text[:lo] + (
        "//--- MISSION QUOTE BEGIN ---\n//One more jump.\n//--- MISSION QUOTE END ---\n\n"
        "//--- MISSION STRING BEGIN ---\n"
        "//[DM]A stock-model sidescroller based on the opening of World 1-1.\n"
        "//Cross the first pit and pass the final bricks to finish.\n"
        "//--- MISSION STRING END ---\n\n"
    ) + text[hi:]
    text = text.replace("sky_ice_starrynight.dml", "sky_lush_blue.dml")
    text = text.replace('"sky_badlands_starrynight.dml"', '"sky_lush_blue.dml"')
    text = text.replace('"0 -60 322"', '"12 -24 309"')
    sky = SKY[backdrop]
    text = text.replace('useSkyTextures = "1";', 'useSkyTextures = "0";')
    text = text.replace('renderBottomTexture = "1";', 'renderBottomTexture = "0";')
    text = text.replace('SkySolidColor = "0.000000 0.020000 0.000000 0.000000";',
                        f'SkySolidColor = "{sky} 1";')
    text = text.replace('"0.000000 0.040000 0.000000 1.000000"', f'"{sky} 1"')
    text = text.replace('direction = "0.3 0.3 -0.9";', 'direction = "0.25 0.80 -0.55";')
    text = text.replace('ambient = "0.450000 0.600000 0.450000 1.000000";', 'ambient = "0.72 0.72 0.72 1";')

    # min-x, max-x, bottom, top, reward tag (legacy), native tile kind.
    boxes = [(start, end, -2, 0, 0) for start, end in GROUND]
    boxes += [(x, x + 2, 0, h, 0) for x, h in PIPES]
    boxes += [(x, x + 1, z, z + 1, i + 1 if q else 0, "reward" if q else "brick")
              for i, (x, z, q) in enumerate(BLOCKS)]

    script = [
        "// Level data emitted by tools/make_sidescroll_mis.py.",
        f"$Ms::Tile = {TILE};",
        f"$Ms::Base = {BASE};",
        f"$Ms::End = {END};",
        f"$Ms::Finish = {FINISH};",
        f"$Ms::BoxCount = {len(boxes)};",
        f'$Ms::Backdrop = "{backdrop}";',
        '$Ms::EnemyStarts = "' + " ".join(map(str, ENEMIES)) + '";',
    ]
    for i, vals in enumerate(boxes):
        script.append(f'$Ms::Box[{i}] = "' + " ".join(map(str, vals)) + '";')
    parts = []
    for start, end in GROUND:
        # Merge the solid ground into scenery spans; keep tile-perfect pit edges.
        for x in range(start, end, 3):
            w = min(3, end - x)
            cx = (x + w / 2) * TILE
            parts.append(mesh(f"MsGround{x}", "stackable1l", cx, 5.0,
                              BASE - 2 * TILE, w * TILE / 5.10, 1.6, (2 * TILE - .24) / 2.05))
            parts.append(mesh(f"MsDeck{x}", "stackable1l", cx, 4.82, BASE - .24,
                              w * TILE / 5.10, 1.65, .24 / 2.05))
    for i, (x, h) in enumerate(PIPES):
        cx = (x + 1) * TILE
        # Keep the entire Nexus collision mesh behind the lane. One straight
        # native tile box, not a curved cap or seam, supports the player.
        pipe_y = 4.75
        parts.append(mesh(f"MsPipe{i}", "nexusbase", cx, pipe_y, BASE, 1.04, 1.04,
                          (h * TILE - 0.40) / 0.401))
        parts.append(mesh(f"MsLip{i}", "nexusbase", cx, pipe_y, BASE + h * TILE - .52,
                          1.15, 1.15, .52 / .401))
        parts.append(mesh(f"MsCollar{i}", "nexusbase", cx, pipe_y, BASE + .21, 1.10, 1.10, .75))
    for i, (x, z, q) in enumerate(BLOCKS):
        parts.append(mesh(f"MsBlock{i}", "stackable2m" if q else "stackable1l",
                          (x + 0.5) * TILE, 3.45, BASE + z * TILE,
                          TILE / (1.1 if q else 5.1), 1.4,
                          TILE / (1.05 if q else 2.05)))
        if q:
            parts.append(mesh(f"MsBadge{i}", "octahedron", (x + .5) * TILE,
                              1.55, BASE + (z + .54) * TILE, .62, .12, .62))
    # Sparse background infrastructure gives depth without cluttering the play lane.
    for i, x in enumerate((34, 63, 79)):
        parts.append(mesh(f"MsBackdrop{i}", "stackable1l", x * TILE, 11, BASE - 1.5, 2.9, 2, 2.5))
    parts.append(mesh("MsExitMarker", "banner_unity", FINISH * TILE, 1.5, BASE, .8, .8, .8))

    end = text.rindex("};")
    text = text[:end] + "".join(parts) + text[end:]
    return text.replace("//--- OBJECT WRITE BEGIN ---", "\n".join(script) + "\n\n//--- OBJECT WRITE BEGIN ---", 1)


if __name__ == "__main__":
    OUTPUT.write_text(make())
