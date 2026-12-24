"""Get a release ready for Nexus Mods. Used by .github/workflows/nexus.yml.

Usage: python nexus_prepare.py <version> <thunderstore_zip> <out_zip> <out_changelog>

- Repacks the Thunderstore zip so its files sit in BepInEx/plugins/Hung_to_Dry/
  (unzip into the game folder). manifest.json and icon.png are left out; every other file is packed.
- Writes that version's CHANGELOG section as plain text, one entry per line
  (Nexus's changelog takes one line per entry). Drop-downs are written out;
  one with "spoiler" in its title is left out.
"""

import re
import sys
import zipfile

PLUGIN_DIR = "BepInEx/plugins/Hung_to_Dry/"
REQUIRED = ["HungToDry.dll", "README.md", "CHANGELOG.md", "LICENSE"]
LEFT_OUT = {"manifest.json", "icon.png"}   # Thunderstore only


def repack(src: str, dst: str) -> None:
    with zipfile.ZipFile(src) as zin:
        names = [n for n in zin.namelist() if not n.endswith("/") and n not in LEFT_OUT]
        missing = [n for n in REQUIRED if n not in names]
        if missing:
            sys.exit(f"Thunderstore zip is missing: {', '.join(missing)}")
        with zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as zout:
            for name in names:   # every file in the zip (models, asset bundles, ...), so a new asset needs no edit here
                zout.writestr(PLUGIN_DIR + name, zin.read(name))


def without_spoilers(section: str) -> str:
    """The section without its spoiler drop-downs (a <summary> with "spoiler" in it), drop-downs inside them included."""
    kept, inside = [], 0
    lines = section.split("\n")
    for i, line in enumerate(lines):
        if line.strip() == "<details>" and (inside or "spoiler" in "".join(lines[i + 1:i + 2]).lower()):
            inside += 1
        if not inside:
            kept.append(line)
        if line.strip() == "</details>" and inside:
            inside -= 1
    if inside:
        sys.exit("CHANGELOG.md: a spoiler drop-down is not closed.")
    return "\n".join(kept)


def changelog_lines(changelog: str, version: str) -> list[str]:
    match = re.search(
        rf"^## {re.escape(version)}[ \t]*$(.*?)(?=^## |\Z)",
        changelog,
        re.MULTILINE | re.DOTALL,
    )
    if not match:
        sys.exit(f"CHANGELOG.md has no '## {version}' section.")
    # drop-downs are written out below, but Nexus cannot fold: one with "spoiler" in its title is left out
    section = without_spoilers(match.group(1))
    lines = []
    group = ""
    for raw in section.splitlines():
        line = raw.strip()
        if not line:
            continue
        if line in ("<details>", "</details>"):
            group = ""
            continue
        heading = re.fullmatch(r"\*\*([^*]+)\*\*|<summary>(.+?)</summary>", line)
        if heading:  # group headings like **Jumping spider** become a prefix on each entry
            group = (heading.group(1) or heading.group(2)).strip()
            continue
        bullet = re.match(r"^[-*]\s+", line)
        line = line[bullet.end():] if bullet else line
        line = line.replace("**", "").replace("`", "")
        if bullet and group:
            line = f"{group} - {line}"
        lines.append(line)
    return lines


def main() -> None:
    version, src_zip, out_zip, out_changelog = sys.argv[1:5]
    repack(src_zip, out_zip)
    with open("CHANGELOG.md", encoding="utf-8") as f:
        lines = changelog_lines(f.read(), version)
    with open(out_changelog, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print(f"Repacked {out_zip}; {len(lines)} changelog lines.")


if __name__ == "__main__":
    main()
