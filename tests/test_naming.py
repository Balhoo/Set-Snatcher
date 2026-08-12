import unittest

from set_snatcher.app import (
    _sanitize_name,
    normalize_spaces,
    sanitize_folder_name,
    strip_leading_numbering,
)


class NamingHelpersTests(unittest.TestCase):
    def test_strip_leading_numbering(self) -> None:
        self.assertEqual(strip_leading_numbering("01 - Artist - Track"), "Artist - Track")

    def test_normalize_spaces(self) -> None:
        self.assertEqual(normalize_spaces("Artist   -   Track"), "Artist - Track")

    def test_sanitize_windows_filename(self) -> None:
        self.assertEqual(_sanitize_name('Track: "Live"?'), "Track Live")

    def test_sanitize_folder_name(self) -> None:
        self.assertEqual(sanitize_folder_name("  My/Set:*  "), "MySet")


if __name__ == "__main__":
    unittest.main()
