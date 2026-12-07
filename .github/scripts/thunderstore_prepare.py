"""Get a release ready for Thunderstore. Used by .github/workflows/thunderstore.yml.

Usage: python thunderstore_prepare.py <version> <zip> <out_toml>

- Checks the zip's manifest.json has the same name and version as the release.
- Reads the base tags from thunderstore.toml and adds "bug-fixes" when that
  version's CHANGELOG section has a **Fixes** (or **Other fixes**) heading.
- Writes a copy of thunderstore.toml with the real version and final tags to
  <out_toml>, and prints the final tags as JSON on the last line.
"""

import json
import re
import sys
import tomllib
import zipfile

COMMUNITY = "lethal-company"
FIXES_TAG = "bug-fixes"


def changelog_section(changelog: str, version: str) -> str:
    """Text between '## <version>' and the next '## ' heading."""
    match = re.search(
        rf"^## {re.escape(version)}[ \t]*$(.*?)(?=^## |\Z)",
        changelog,
        re.MULTILINE | re.DOTALL,
    )
    if not match:
        sys.exit(f"CHANGELOG.md has no '## {version}' section.")
    return match.group(1)


def has_fixes(section: str) -> bool:
    """True when the section has a bold heading ending in 'fixes', e.g. **Fixes** or **Other fixes**."""
    return (
        re.search(r"^\*\*[^*\n]*\bfixes\*\*[ \t]*$", section, re.MULTILINE | re.IGNORECASE)
        is not None
    )


def check_zip(zip_path: str, name: str, version: str) -> None:
    with zipfile.ZipFile(zip_path) as zf:
        manifest = json.loads(zf.read("manifest.json").decode("utf-8-sig"))
    if manifest.get("name") != name:
        sys.exit(f"Zip manifest name is {manifest.get('name')!r}, expected {name!r}.")
    if manifest.get("version_number") != version:
        sys.exit(
            f"Zip manifest version is {manifest.get('version_number')!r}, "
            f"but the release is {version!r}."
        )


def toml_list(values: list[str]) -> str:
    return "[" + ", ".join(json.dumps(v) for v in values) + "]"


def main() -> None:
    version, zip_path, out_toml = sys.argv[1:4]
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        sys.exit(f"Release version {version!r} is not X.Y.Z.")

    with open("thunderstore.toml", "rb") as f:
        project = tomllib.load(f)
    package = project["package"]
    publish = project["publish"]

    check_zip(zip_path, package["name"], version)

    with open("CHANGELOG.md", encoding="utf-8") as f:
        section = changelog_section(f.read(), version)

    tags = [t for t in publish["categories"][COMMUNITY] if t != FIXES_TAG]
    if has_fixes(section):
        tags.append(FIXES_TAG)

    with open(out_toml, "w", encoding="utf-8") as f:
        f.write(
            "[config]\n"
            f'schemaVersion = {json.dumps(project["config"]["schemaVersion"])}\n\n'
            "[package]\n"
            f"namespace = {json.dumps(package['namespace'])}\n"
            f"name = {json.dumps(package['name'])}\n"
            f"versionNumber = {json.dumps(version)}\n\n"
            "[build]\n"
            f"outdir = {json.dumps(project['build']['outdir'])}\n\n"
            "[publish]\n"
            f"repository = {json.dumps(publish['repository'])}\n"
            f"communities = {toml_list(publish['communities'])}\n\n"
            "[publish.categories]\n"
            f"{COMMUNITY} = {toml_list(tags)}\n"
        )

    print(json.dumps(tags))


if __name__ == "__main__":
    main()
