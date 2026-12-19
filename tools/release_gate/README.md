# Release gate

Stops a release that does not match what was approved. The approved state is `release_manifest.json` (repo root).

## Per release
1. Build the zip. Run `python3 tools/release_gate/gate.py snapshot --zip NEW.zip --source src/Plugin.cs --version X.Y.Z --previous-zip OLD.zip > release_manifest.json`
   (keeps your `features` and `undocumented_settings` by hand: copy them over). It pins every file's sha256 and max size, every setting's default, and last release's sizes.
2. Set every feature to `ship`, `ship-off` or `hold` (see below). Open a PR with the manifest; **merging it is the approval**. Then set `"approved": true`.
3. Run `python3 tools/release_gate/gate.py check --manifest release_manifest.json --zip NEW.zip --source src/Plugin.cs --settings SETTINGS.md` before asking for the release yes. Any `FAIL` blocks.
4. Publishing the GitHub release runs the gate again (`.github/workflows/release-gate.yml`); the Thunderstore and Nexus uploads only start if it passes, and afterwards `verify_published.py` checks both sites show the version.

## Statuses
- `ship`: in the zip, its `toggle` setting defaults to true.
- `ship-off`: code ships, toggle defaults to false. Its files are left out of the zip unless `"ship_assets": true` (set that only if players are meant to switch it on).
- `hold`: not in the build. No files, no toggle setting, no `forbidden_types` names in the DLL.

## What FAILs
Unapproved manifest; zip version differs; a file in the zip that is not in the manifest, missing, or owned by a held / ship-off feature; sha256 or size not as approved (an unshrunk texture); unpacked size over +10% of last release (unless `budget_exception` gives a reason);
DLL missing the version string or containing a held type; any setting added, removed or with a changed default; a toggle with the wrong default for its status; a setting with no SETTINGS.md row (unless in `undocumented_settings`); no CHANGELOG section.
WARNs: size change, new or grown files, CHANGELOG naming a setting that is not in the build.

## Limits
The DLL checks look for strings in the file, not a full decompile. Defaults come from `Config.Bind(...)` in the source (or `--cfg` from a generated config), so the source given must be the source the DLL was built from.
`verify_published.py` uses Thunderstore's experimental package API and Nexus's v1 mod API; neither call was tested from the cloud (hosts blocked), check the first real run.
Tests: `python3 -I -m unittest discover -s tools/release_gate`.
