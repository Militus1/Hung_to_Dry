"""Release gate: compares a built release zip with release_manifest.json (what Matthew approved).

Usage:
  gate.py check    --manifest release_manifest.json --zip Militus-Hung_to_Dry-X.Y.Z.zip
                   [--source src | --cfg Militus.HungToDry.cfg] [--settings SETTINGS.md]
  gate.py snapshot --zip NEW.zip --source src --version X.Y.Z [--previous-zip OLD.zip]
                   prints a draft manifest (approved=false) for a person to edit and approve.

Exit 0 = pass (warnings allowed), 1 = at least one FAIL. Default deny: anything not in the manifest fails.
Standard library only.
"""

import argparse
import hashlib
import json
import os
import re
import sys
import zipfile

STATUSES = ("ship", "ship-off", "hold")
BIND_RE = re.compile(r'\.Bind(?:Doc)?(?:<[^>(]+>)?\(\s*(?:"([^"]+)"|(\w+))\s*,\s*"([^"]+)"\s*,\s*')


class Report:
    def __init__(self):
        self.fails = []
        self.warns = []

    def fail(self, msg):
        self.fails.append(msg)

    def warn(self, msg):
        self.warns.append(msg)


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def read_zip(path):
    """name -> bytes for every file in the zip."""
    with zipfile.ZipFile(path) as zf:
        return {i.filename: zf.read(i.filename) for i in zf.infolist() if not i.is_dir()}


def normalize(value: str) -> str:
    v = value.strip()
    if len(v) >= 2 and v[0] == '"' and v[-1] == '"':
        return v[1:-1]
    v = re.sub(r"^(-?\d+(?:\.\d+)?)[fFdDmM]$", r"\1", v)
    if v.lower() in ("true", "false"):
        return v.lower()
    if re.fullmatch(r"-?\d+\.0+", v):
        v = v.split(".")[0]
    return v


def _default_literal(text: str, start: int):
    """The third Config.Bind argument starting at `start`: a string literal, or text up to the next top-level comma."""
    if text[start] == '"':
        i = start + 1
        while i < len(text) and text[i] != '"':
            i += 2 if text[i] == "\\" else 1
        return text[start : i + 1]
    depth, i = 0, start
    while i < len(text):
        c = text[i]
        if c in "(<":
            depth += 1
        elif c in ")>":
            if depth == 0:
                break
            depth -= 1
        elif c == "," and depth == 0:
            break
        i += 1
    return text[start:i]


def parse_binds(source: str):
    """'Section/Key' -> normalized default, read from Bind("Section", "Key", default, ...) and BindDoc(...) calls.

    The section may also be a `const string` of the same file."""
    out = {}
    for m in BIND_RE.finditer(source):
        section = m.group(1)
        if section is None:
            consts = set(re.findall(rf'\bconst\s+string\s+{m.group(2)}\s*=\s*"([^"]+)"', source))
            if len(consts) != 1:
                raise ValueError(f"cannot tell the section of setting {m.group(3)!r} (section name {m.group(2)})")
            section = consts.pop()
        out[f"{section}/{m.group(3)}"] = normalize(_default_literal(source, m.end()))
    return out


def read_binds(path):
    """parse_binds over one .cs file, or over every .cs file of a source folder (settings are bound in many files)."""
    names = [path]
    if os.path.isdir(path):
        names = [os.path.join(path, n) for n in sorted(os.listdir(path)) if n.endswith(".cs") and not n.endswith("Test.cs")]
    out = {}
    for name in names:
        with open(name, encoding="utf-8-sig") as f:
            out.update(parse_binds(f.read()))
    return out


def parse_cfg(text: str):
    """Same map from a BepInEx .cfg file (uses its '# Default value:' comment lines)."""
    out, section, default = {}, None, None
    for line in text.splitlines():
        line = line.strip()
        m = re.fullmatch(r"\[(.+)\]", line)
        if m:
            section = m.group(1)
        elif line.startswith("# Default value:"):
            default = line.split(":", 1)[1].strip()
        elif "=" in line and not line.startswith("#") and section:
            out[f"{section}/{line.split('=', 1)[0].strip()}"] = normalize(default or "")
            default = None
    return out


def feature_assets_allowed(feature):
    status = feature["status"]
    return status == "ship" or (status == "ship-off" and feature.get("ship_assets", False))


def check(manifest, files, binds=None, settings_text=None, report=None):
    r = report or Report()
    version = manifest.get("version", "")
    features = {f["id"]: f for f in manifest.get("features", [])}
    for f in features.values():
        if f["status"] not in STATUSES:
            r.fail(f"feature {f['id']}: status {f['status']!r} is not one of {STATUSES}")

    if not manifest.get("approved"):
        r.fail("manifest is not approved (approved must be true, set when Matthew merges the manifest)")

    # zip manifest.json matches the release version
    try:
        zm = json.loads(files["manifest.json"].decode("utf-8-sig"))
        if zm.get("version_number") != version:
            r.fail(f"zip manifest.json version {zm.get('version_number')!r} != manifest version {version!r}")
    except (KeyError, ValueError):
        r.fail("zip has no readable manifest.json")

    # file list: default deny
    listed = manifest.get("files", {})
    expected = set()
    for name, entry in listed.items():
        feat = features.get(entry.get("feature"))
        if entry.get("feature") and feat is None:
            r.fail(f"{name}: belongs to unknown feature {entry['feature']!r}")
        if feat is None or feature_assets_allowed(feat):
            expected.add(name)
        elif name in files:
            r.fail(f"{name}: belongs to {feat['id']} ({feat['status']}, assets not shipped) but is in the zip")
    for name in sorted(set(files) - set(listed)):
        r.fail(f"{name}: in the zip but not in the manifest")
    for name in sorted(expected - set(files)):
        r.fail(f"{name}: in the manifest but missing from the zip")

    for name in sorted(expected & set(files)):
        entry, data = listed[name], files[name]
        if entry.get("pin", True):
            if entry.get("sha256") != sha256(data):
                r.fail(f"{name}: sha256 differs from the approved file (size {len(data)}, approved max {entry.get('max_bytes')})")
        if entry.get("max_bytes") is not None and len(data) > entry["max_bytes"]:
            r.fail(f"{name}: {len(data)} bytes is over the approved max {entry['max_bytes']}")

    # total size budget
    total = sum(len(d) for d in files.values())
    prev = manifest.get("previous_zip_bytes")
    if prev:
        pct = manifest.get("size_budget_percent", 10)
        limit = prev * (1 + pct / 100)
        growth = (total - prev) / prev * 100
        r.warn(f"unpacked size {total} vs previous {prev} ({growth:+.1f}%, limit +{pct}%)")
        if total > limit:
            if manifest.get("budget_exception"):
                r.warn(f"over the size budget, allowed by: {manifest['budget_exception']}")
            else:
                r.fail(f"unpacked size {total} is over the +{pct}% budget ({int(limit)}); add budget_exception with a reason if intended")
        old = manifest.get("previous_files", {})
        for name, data in sorted(files.items()):
            if name not in old:
                r.warn(f"new file {name}: {len(data)} bytes")
            elif len(data) > old[name] * 1.1 and len(data) - old[name] > 100_000:
                r.warn(f"grown {name}: {old[name]} -> {len(data)}")

    # DLL: version string and held feature types
    dll = files.get("HungToDry.dll", b"")
    if dll:
        if version.encode("utf-16le") not in dll and version.encode() not in dll:
            r.fail(f"HungToDry.dll does not contain the version string {version!r}")
        for f in features.values():
            if f["status"] == "hold":
                for t in f.get("forbidden_types", []):
                    if t.encode() in dll:
                        r.fail(f"HungToDry.dll contains {t!r} but feature {f['id']} is on hold")

    # config keys and defaults
    if binds is None:
        r.warn("config not checked (no --source or --cfg given)")
    else:
        approved = manifest.get("config", {})
        if not binds:
            r.fail("no settings found in the source or cfg: the config check would prove nothing")
        for key in sorted(set(binds) - set(approved)):
            r.fail(f"config key {key} (default {binds[key]!r}) is not in the manifest")
        for key in sorted(set(approved) - set(binds)):
            r.fail(f"config key {key} is in the manifest but not in the build")
        for key in sorted(set(binds) & set(approved)):
            if binds[key] != approved[key]:
                r.fail(f"config {key}: default is {binds[key]!r}, approved {approved[key]!r}")
        for f in features.values():
            toggle = f.get("toggle")
            if not toggle:
                continue
            if f["status"] == "hold":
                if toggle in binds:
                    r.fail(f"{f['id']} is on hold but its setting {toggle} exists in the build")
            elif toggle not in binds:
                r.fail(f"{f['id']}: toggle {toggle} not found in the build")
            else:
                want = "true" if f["status"] == "ship" else "false"
                if binds[toggle] != want:
                    r.fail(f"{f['id']} is {f['status']} so {toggle} must default to {want}, build has {binds[toggle]!r}")
        if settings_text is not None:
            skip = set(manifest.get("undocumented_settings", []))
            for key in sorted(binds):
                name = key.split("/", 1)[1]
                if f"`{name}`" not in settings_text and name not in skip:
                    r.fail(f"setting {name} has no row in SETTINGS.md (or list it in undocumented_settings)")

    # changelog in the zip
    changelog = files.get("CHANGELOG.md", b"").decode("utf-8", "replace")
    if not re.search(rf"^## {re.escape(version)}[ \t]*$", changelog, re.MULTILINE):
        r.fail(f"zip CHANGELOG.md has no '## {version}' section")
    elif binds is not None:
        section = re.search(rf"^## {re.escape(version)}[ \t]*$(.*?)(?=^## |\Z)", changelog, re.MULTILINE | re.DOTALL).group(1)
        names = {k.split("/", 1)[1] for k in binds}
        for token in sorted(set(re.findall(r"`([A-Z][A-Za-z]+)`", section)) - names):
            r.warn(f"CHANGELOG {version} names `{token}` which is not a setting in the build (typo, or a setting that does not exist?)")
    return r


def snapshot(files, binds, version, previous=None):
    total_prev = sum(len(d) for d in previous.values()) if previous else None
    unpinned = {"manifest.json", "README.md", "CHANGELOG.md", "LICENSE", "icon.png"}
    return {
        "version": version,
        "approved": False,
        "size_budget_percent": 10,
        "previous_zip_bytes": total_prev,
        "previous_files": {n: len(d) for n, d in sorted(previous.items())} if previous else {},
        "features": [],
        "files": {
            n: ({"pin": False} if n in unpinned else {"sha256": sha256(d), "max_bytes": len(d)})
            for n, d in sorted(files.items())
        },
        "config": dict(sorted(binds.items())),
    }


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    c = sub.add_parser("check")
    c.add_argument("--manifest", required=True)
    c.add_argument("--zip", required=True)
    c.add_argument("--source")
    c.add_argument("--cfg")
    c.add_argument("--settings")
    s = sub.add_parser("snapshot")
    s.add_argument("--zip", required=True)
    s.add_argument("--source", required=True)
    s.add_argument("--version", required=True)
    s.add_argument("--previous-zip")
    a = p.parse_args(argv)

    files = read_zip(a.zip)
    if a.cmd == "snapshot":
        binds = read_binds(a.source)
        prev = read_zip(a.previous_zip) if a.previous_zip else None
        print(json.dumps(snapshot(files, binds, a.version, prev), indent=2))
        return 0

    with open(a.manifest, encoding="utf-8") as f:
        manifest = json.load(f)
    binds = None
    if a.source:
        binds = read_binds(a.source)
    elif a.cfg:
        binds = parse_cfg(open(a.cfg, encoding="utf-8-sig").read())
    settings = open(a.settings, encoding="utf-8-sig").read() if a.settings else None
    r = check(manifest, files, binds, settings)
    for w in r.warns:
        print("WARN ", w)
    for x in r.fails:
        print("FAIL ", x)
    print("RELEASE GATE " + ("FAIL: stop the release" if r.fails else "PASS"))
    return 1 if r.fails else 0


if __name__ == "__main__":
    sys.exit(main())
