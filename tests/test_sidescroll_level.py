import re
import runpy
import unittest
from pathlib import Path
from zipfile import ZipFile

MATRIX = Path(__file__).resolve().parents[1] / "scripts" / "Matrix"
MISSION = "missions/MatrixSideScroll.mis"
GENERATE = runpy.run_path(str(MATRIX / "tools" / "make_sidescroll_mis.py"))["make"]


class SideScrollLevelTests(unittest.TestCase):
    def test_generated_mission_and_pack_match(self):
        mission = GENERATE()
        self.assertEqual((MATRIX / MISSION).read_text(), mission)
        with ZipFile(MATRIX / "zMatrix.vl2") as volume:
            self.assertEqual(volume.read(MISSION), mission.encode())

    def test_dark_art_profiles_have_black_sky_and_fog(self):
        for profile in ("underground", "castle"):
            mission = GENERATE(profile)
            self.assertIn(f'$Ms::Backdrop = "{profile}";', mission)
            self.assertIn('useSkyTextures = "0";', mission)
            self.assertIn('SkySolidColor = "0 0 0 1";', mission)
            self.assertIn('fogColor = "0 0 0 1";', mission)

    def test_pipe_art_cannot_overlap_player_lane(self):
        mission = GENERATE()
        pipes = re.findall(
            r'new TSStatic\(Ms(?:Pipe|Lip|Collar)\d+\) \{[^}]*?'
            r'position = "([^"]+)";[^}]*?scale = "([^"]+)";',
            mission,
            re.S,
        )
        self.assertEqual(len(pipes), 12)
        for position, scale in pipes:
            # The stock Nexus base's frontmost point is y=-2.068.
            near_edge = float(position.split()[1]) - 2.068 * float(scale.split()[1])
            self.assertGreater(near_edge, 2.0)

    def test_bricks_and_reward_markers_match_logical_tiles(self):
        mission = (MATRIX / MISSION).read_text()
        boxes = re.findall(r'^\$Ms::Box\[\d+\] = "([^"]+)";', mission, re.M)
        self.assertEqual(len(boxes), 16)
        for i, box in enumerate(boxes[6:]):
            left, right, bottom, top, tag, kind = box.split()
            self.assertEqual((int(right) - int(left), int(top) - int(bottom)), (1, 1))
            self.assertIn(kind, {"brick", "reward"})
            self.assertIn(f"new TSStatic(MsBlock{i})", mission)
            self.assertEqual(f"new TSStatic(MsBadge{i})" in mission, kind == "reward")
            self.assertEqual(int(tag) > 0, kind == "reward")

    def test_finish_leaves_every_block_in_play(self):
        mission = GENERATE()
        finish = float(re.search(r'^\$Ms::Finish = ([\d.]+);', mission, re.M)[1])
        end = float(re.search(r'^\$Ms::End = ([\d.]+);', mission, re.M)[1])
        boxes = re.findall(r'^\$Ms::Box\[\d+\] = "([^"]+)";', mission, re.M)
        self.assertGreater(finish, max(int(box.split()[1]) for box in boxes[6:]))
        self.assertLess(finish, end)
