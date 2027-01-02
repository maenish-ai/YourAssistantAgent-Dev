import unittest

from scripts.discover_tools import candidates


class CatalogTest(unittest.TestCase):
    def test_candidates(self):
        topic = "text-to-image"
        row = dict(full_name="test/project", archived=False, private=False,
                   topics=[topic], html_url="https://github.com/test/project")
        def parse(**changes):
            data = {"incomplete_results": False, "items": [dict(row, **changes)]}
            return list(candidates(topic, data))
        self.assertEqual(parse(), [("test/project", "NOASSERTION")])
        self.assertEqual(parse(license={"spdx_id": "MIT"}), [("test/project", "MIT")])
        self.assertEqual(parse(license={"spdx_id": "MIT\nextra"}), parse())
        for changes in [dict(private=True), dict(archived=True), dict(topics=[]),
                        dict(html_url="https://example.org"), dict(full_name="test/project\n")]:
            self.assertEqual(parse(**changes), [])
        with self.assertRaises(ValueError):
            list(candidates(topic, {"incomplete_results": True, "items": [row]}))
