"""Get a release ready for Nexus Mods. Used by .github/workflows/nexus.yml.

Usage: python nexus_prepare.py <version> <thunderstore_zip> <out_zip> <out_changelog>

- Repacks the Thunderstore zip so its files sit in BepInEx/plugins/Hung_to_Dry/
  (unzip into the game folder). manifest.json and icon.png are left out.
- Writes that version's CHANGELOG section as plain text, one entry per line
  (Nexus's changelog takes one line per entry).
"""

import re
import sys
import zipfile

PLUGIN_DIR = "BepInEx/plugins/Hung_to_Dry/"
FILES = [
    "HungToDry.dll",
    "jumper_spider.obj",
    "jumper_parts.txt",
    "jumper_skin.png",
    "jumper_cards.png",
    "htd_eyes",
    "jumper_classic_spider.obj",
    "jumper_classic_parts.txt",
    "tarantula_spider.obj",
    "tarantula_parts.txt",
    "tarantula_skin.png",
    "tarantula_cards.png",
    "tarantula_burrow.obj",
    "tarantula_burrow.txt",
    "tarantula_burrow.png",
    "trapdoor_burrow.obj",
    "trapdoor_spots.txt",
    "README.md",
    "CHANGELOG.md",
    "LICENSE",
]


def repack(src: str, dst: str) -> None:
    with zipfile.ZipFile(src) as zin:
        missing = [n for n in FILES if n not in zin.namelist()]
        if missing:
            sys.exit(f"Thunderstore zip is missing: {', '.join(missing)}")
        with zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as zout:
            for name in FILES:
                zout.writestr(PLUGIN_DIR + name, zin.read(name))


def changelog_lines(changelog: str, version: str) -> list[str]:
    match = re.search(
        rf"^## {re.escape(version)}[ \t]*$(.*?)(?=^## |\Z)",
        changelog,
        re.MULTILINE | re.DOTALL,
    )
    if not match:
        sys.exit(f"CHANGELOG.md has no '## {version}' section.")
    lines = []
    group = ""
    for raw in match.group(1).splitlines():
        line = raw.strip()
        if not line:
            continue
        heading = re.fullmatch(r"\*\*([^*]+)\*\*", line)
        if heading:  # group headings like **Jumping spider** become a prefix on each entry
            group = heading.group(1).strip()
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
