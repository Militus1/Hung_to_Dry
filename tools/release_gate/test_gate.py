"""Run: python3 -I -m unittest discover -s tools/release_gate -v"""
import copy
import json
import unittest

import gate

V = "2.0.0"
DLL = b"MZ" + V.encode("utf-16le") + b"FunnelWebSpiderAI"
FILES = {
    "HungToDry.dll": DLL,
    "manifest.json": json.dumps({"version_number": V}).encode(),
    "CHANGELOG.md": f"# Changelog\n\n## {V}\nText `TarantulaSeeStill` and `OrbWeaverEnabled`.\n".encode(),
    "bob_skin.png": b"b" * 100,
    "funnel_skin.png": b"f" * 100,
}
BINDS = {"FunnelWeb/FunnelWebs": "false", "General/Hold": "60"}


def manifest(funnel_status="ship-off", ship_assets=False):
    return {
        "version": V, "approved": True, "size_budget_percent": 10, "previous_zip_bytes": None,
        "features": [{"id": "funnel", "status": funnel_status, "toggle": "FunnelWeb/FunnelWebs", "ship_assets": ship_assets,
                      "forbidden_types": ["FunnelWebSpiderAI"]}],
        "files": {
            "HungToDry.dll": {"sha256": gate.sha256(DLL)},
            "manifest.json": {"pin": False}, "CHANGELOG.md": {"pin": False},
            "bob_skin.png": {"sha256": gate.sha256(b"b" * 100), "max_bytes": 100},
            "funnel_skin.png": {"feature": "funnel", "sha256": gate.sha256(b"f" * 100), "max_bytes": 100},
        },
        "config": dict(BINDS),
    }


def run(m, files=FILES, binds=BINDS, settings="`FunnelWebs` `Hold`"):
    return gate.check(m, files, binds, settings)


def without(files, name):
    return {k: v for k, v in files.items() if k != name}


class GateTests(unittest.TestCase):
    def test_ship_off_assets_in_zip_fail(self):
        self.assertTrue(any("funnel_skin.png" in f and "assets not shipped" in f for f in run(manifest()).fails))

    def test_clean_ship_off_without_assets_passes(self):
        r = run(manifest(), without(FILES, "funnel_skin.png"))
        self.assertEqual(r.fails, [])

    def test_ship_off_with_assets_allowed_passes_file_check(self):
        r = run(manifest(ship_assets=True))
        self.assertFalse(any("funnel_skin.png" in f for f in r.fails))

    def test_hold_feature_type_and_key_fail(self):
        fails = run(manifest("hold"), without(FILES, "funnel_skin.png")).fails
        self.assertTrue(any("on hold" in f and "FunnelWebSpiderAI" in f for f in fails))
        self.assertTrue(any("setting FunnelWeb/FunnelWebs exists" in f for f in fails))

    def test_unshrunk_texture_fails_on_hash_and_size(self):
        files = dict(FILES, **{"bob_skin.png": b"b" * 500})
        fails = run(manifest(), files).fails
        self.assertTrue(any("bob_skin.png: sha256 differs" in f for f in fails))
        self.assertTrue(any("bob_skin.png" in f and "over the approved max" in f for f in fails))

    def test_unlisted_and_missing_files_fail(self):
        fails = run(manifest(), dict(without(FILES, "bob_skin.png"), **{"new_spider.obj": b"x"})).fails
        self.assertTrue(any("new_spider.obj: in the zip but not in the manifest" in f for f in fails))
        self.assertTrue(any("bob_skin.png: in the manifest but missing" in f for f in fails))

    def test_size_budget(self):
        m = manifest()
        m["previous_zip_bytes"] = 100
        self.assertTrue(any("over the +10% budget" in f for f in run(m).fails))
        m["budget_exception"] = "new spider approved by Militus"
        self.assertFalse(any("budget" in f for f in run(m).fails))

    def test_config_default_change_and_new_key_fail(self):
        fails = run(manifest(), binds={"FunnelWeb/FunnelWebs": "true", "General/Hold": "60", "X/New": "1"}).fails
        self.assertTrue(any("default is 'true', approved 'false'" in f for f in fails))
        self.assertTrue(any("X/New" in f and "not in the manifest" in f for f in fails))
        self.assertTrue(any("must default to false" in f for f in fails))

    def test_unapproved_manifest_and_wrong_version_fail(self):
        m = manifest(); m["approved"] = False
        self.assertTrue(any("not approved" in f for f in run(m).fails))
        m = manifest(); m["version"] = "2.0.1"
        self.assertTrue(any("version" in f for f in run(m).fails))

    def test_settings_row_missing_and_allowlist(self):
        self.assertTrue(any("setting Hold has no row" in f for f in run(manifest(), settings="`FunnelWebs`").fails))
        m = manifest(); m["undocumented_settings"] = ["Hold"]
        self.assertFalse(any("has no row" in f for f in run(m, settings="`FunnelWebs`").fails))

    def test_changelog_names_missing_setting_warns(self):
        self.assertTrue(any("OrbWeaverEnabled" in w for w in run(manifest()).warns))

    def test_parse_binds_handles_strings_with_commas_and_floats(self):
        src = 'Config.Bind(\n "A", "B", 60f,\n "d");\nConfig.Bind("A","C","x,y, z", new ConfigDescription("d", new AcceptableValueRange<int>(0, 6)));'
        self.assertEqual(gate.parse_binds(src), {"A/B": "60", "A/C": "x,y, z"})

    def test_parse_binds_reads_binddoc_and_const_sections(self):
        src = 'const string s = "J"; Config.BindDoc("A", "B", 1.5f, "t"); c.Bind(s, "C", true, "t"); c.BindDoc<int>("A", "D", 2, "t");'
        self.assertEqual(gate.parse_binds(src), {"A/B": "1.5", "J/C": "true", "A/D": "2"})

    def test_parse_binds_unknown_section_name_raises(self):
        with self.assertRaises(ValueError):
            gate.parse_binds('c.Bind(section, "C", true, "t");')

    def test_no_settings_found_fails(self):
        r = gate.check({"version": "1", "config": {}}, {}, binds={})
        self.assertTrue(any("no settings found" in f for f in r.fails))

    def test_parse_cfg(self):
        cfg = "[A]\n\n## d\n# Setting type: Single\n# Default value: 60\nB = 45\n"
        self.assertEqual(gate.parse_cfg(cfg), {"A/B": "60"})


if __name__ == "__main__":
    unittest.main()
