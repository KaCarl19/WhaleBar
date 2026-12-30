"""Keep embedded dictionaries in sync with literal keys and each other."""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def unique_pairs(pairs):
    if len(dict(pairs)) != len(pairs):
        raise ValueError("Duplicate translation key")
    return dict(pairs)


class LocalizationTests(unittest.TestCase):
    def test_catalogs(self):
        keys = set()
        for code in ("en", "ja", "ko", "zh-TW"):
            path = ROOT / "locales" / (code + ".json")
            catalog = json.loads(path.read_text("utf-8"), object_pairs_hook=unique_pairs)
            if not keys:
                keys.update(catalog)
            self.assertEqual(keys, set(catalog), code)
            for key, value in catalog.items():
                with self.subTest(language=code, key=key):
                    self.assertTrue(value.strip())
                    self.assertEqual(key.count("\n"), value.count("\n"))
                    self.assertNotIn("\ufffd", value)
                    if code == "en":
                        self.assertNotRegex(value, r"[\u4e00-\u9fff]")

    def test_literal_keys(self):
        catalog = json.loads((ROOT / "locales/en.json").read_text("utf-8"))
        for path in (ROOT / "src").glob("*.cs"):
            source = path.read_text("utf-8-sig")
            for literal in re.findall(r'\bL\.T\(("(?:[^"\\]|\\.)*")\)', source):
                self.assertIn(json.loads(literal), catalog, path.name)
        for identifier in ("tabs", "SortLabels", "styleNames", "origins", "friendly"):
            source = "\n".join(p.read_text("utf-8-sig") for p in (ROOT / "src").glob("*.cs"))
            body = re.search(r"\b" + identifier + r"\s*=\s*\{([^}]+)\}", source)[1]
            for name in re.findall(r'"([^"]+)"', body):
                if name != "CPU":
                    self.assertIn(name, catalog)
