"""Write MatrixGirders.mis: the Matrix mission plus the first stage of the Matrix Girders boards as real game models.

Models are placed in the mission file (TSStatic), which needs no datablock at all (shape datablocks defined by a script
need retroRefreshCrc() from Retro.cs). Girders.cs builds the later stages the same way at run time and keeps its own copy
of these numbers (stage 0 in girTables). Rotations here are in degrees.
"""

from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TEMPLATE = ROOT / "missions" / "MatrixInvaders.mis"
OUTPUT = ROOT / "missions" / "MatrixGirders.mis"

Z0 = 300.0
SEAT_X = [0, 40, -40, 80]               # board centres (Girders.cs SeatOffset * Spacing)
GIRDERS = [(-15, 15), (-15, 11), (-11, 15), (-15, 11), (-11, 15), (-15, 11), (-6, 2)]
GAP = 4.6
V0 = 1.0
THICK = 0.6
LADDERS = [(0, -9), (0, 4), (1, -6), (1, 8), (2, -7), (2, 4), (3, -4), (3, 9), (4, -8), (4, 6), (5, -1)]
LADDER_Y = 1.6
RAIL = 0.2                   # ladder rail and rung thickness
RUNG = 0.15
BARRELS = 7
PARK = (0, -300, 316)       # behind the camera: in scope but out of sight


def obj(name, shape, pos, rot, scale):
    return (
        f'\tnew TSStatic({name}) {{\n\t\tshapeName = "{shape}";\n\t\tposition = "{pos[0]:.3f} {pos[1]:.3f} {pos[2]:.3f}";\n'
        f'\t\trotation = "{rot}";\n\t\tscale = "{scale[0]:.4f} {scale[1]:.4f} {scale[2]:.4f}";\n\t}};\n'
    )


def main() -> None:
    text = TEMPLATE.read_text()
    text = text.replace("Matrix Invaders", "Matrix Girders").replace(
        "Space Invaders, one board per player", "Climb the girders past barrels and fireballs, built from game models"
    )
    parts = []
    for seat, bx in enumerate(SEAT_X):
        for k, (x0, x1) in enumerate(GIRDERS):
            sv = V0 + k * GAP
            # a cargo container (5.1 x 2.1 x 2.05, origin at the bottom centre) stretched out and flattened
            parts.append(obj(f"GirG_{seat}_{k}", "stackable1l.dts", (bx + (x0 + x1) / 2, 0, Z0 + sv - THICK), "1 0 0 0",
                             ((x1 - x0) / 5.1, 1, THICK / 2.05)))
        for j, (k, u) in enumerate(LADDERS):
            z0 = Z0 + V0 + k * GAP
            h = GAP - THICK
            # the same cargo container as the girders (origin at the bottom centre), thinned to two rails and three rungs
            # (the game has no pole model)
            for side in (-0.55, 0.55):
                parts.append(obj(f"GirP_{seat}_{j}_{int(side > 0)}", "stackable1l.dts", (bx + u + side, LADDER_Y, z0), "1 0 0 0",
                                 (RAIL / 5.1, RAIL / 2.1, h / 2.05)))
            for r in (1, 2, 3):
                parts.append(obj(f"GirR_{seat}_{j}_{r}", "stackable1l.dts", (bx + u, LADDER_Y, z0 + r * h / 4 - RUNG / 2), "1 0 0 0",
                                 (1.3 / 5.1, RUNG / 2.1, RUNG / 2.05)))
        parts.append(obj(f"GirD_{seat}", "stackable2m.dts", (bx - 13.2, 0, Z0 + V0), "1 0 0 0", (1.4, 1.4, 1.5)))
    end = text.rindex("};")
    OUTPUT.write_text(text[:end] + "".join(parts) + text[end:])


if __name__ == "__main__":
    main()
