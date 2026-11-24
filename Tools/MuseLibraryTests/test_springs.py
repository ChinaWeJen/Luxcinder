from pathlib import Path
import unittest


PLAN = Path(__file__).resolve().parents[2] / "Content/World/MuseLibrary/MuseCavern.plan"


class SpringTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        lines = [s for s in PLAN.read_text(encoding="ascii").splitlines() if not s.startswith("#")]
        width, height = map(int, lines[0].split())
        cls.rows = [row.ljust(width) for row in lines[1:]]
        assert len(cls.rows) == height
        assert (width, height) == (909, 379)

    def test_pool_beds_and_banks_hold_water(self):
        banks = "rKDANm~"
        levels = set()
        for y, row in enumerate(self.rows):
            for x, cell in enumerate(row):
                if cell != "u":
                    continue
                if self.rows[y - 1][x] == "c":
                    levels.add(y)
                for dx, dy in ((-1, 0), (1, 0), (0, 1)):
                    neighbor = self.rows[y + dy][x + dx]
                    self.assertIn(neighbor, banks + "u", f"Open spring basin at {x + dx},{y + dy}")
        self.assertEqual(len(levels), 7)

    def test_former_west_wall_is_open_from_the_roof_to_the_shore(self):
        # These old wall heights span both the forecourt and the listening gallery.
        for y in range(84, 263):
            self.assertEqual(self.rows[y][465:548], "c" * 83, f"Barrier at height {y}")

    def test_travertine_lips_stay_low_and_west_of_the_gallery(self):
        lips = [(x, y) for y, row in enumerate(self.rows) for x, cell in enumerate(row) if cell == "~"]
        gallery_left = min(row.index("e") for row in self.rows if "e" in row)
        self.assertGreaterEqual(gallery_left - max(x for x, _ in lips), 310)
        self.assertLessEqual(max(y for _, y in lips) - min(y for _, y in lips), 35)

    def test_the_small_western_arch_has_an_open_throat_under_the_spring(self):
        self.assertTrue(all(cell in "rKDN" for cell in self.rows[274][195:202]))
        for y in range(280, 290):
            self.assertEqual(self.rows[y][195:202], "c" * 7)

    def test_each_native_waterfall_reaches_the_next_pool(self):
        lips = [(x, y) for y, row in enumerate(self.rows) for x, cell in enumerate(row) if cell == "~"]
        self.assertEqual(len(lips), 5)
        for x, y in lips:
            self.assertEqual(self.rows[y - 1][x], "c")
            self.assertEqual(self.rows[y][x - 1:x + 2], "u~c")
            below = next(row[x + 1] for row in self.rows[y + 1:] if row[x + 1] != "c")
            self.assertEqual(below, "u", f"Spillway at {x},{y} misses its receiving pool")


if __name__ == "__main__":
    unittest.main()
