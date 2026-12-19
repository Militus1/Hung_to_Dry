"""Check that a release really shows up on Thunderstore or Nexus Mods. Used by the upload workflows after the upload.

Usage: python verify_published.py thunderstore|nexus <version> [timeout_seconds]

Polls until the site reports <version> as the mod's latest version, or fails when the timeout (default 600 s) runs out.
Nexus needs the NEXUSMODS_API_KEY environment variable.
"""

import json
import os
import sys
import time
import urllib.request

SITES = {
    "thunderstore": (
        "https://thunderstore.io/api/experimental/package/Militus/Hung_to_Dry/",
        {},
        lambda d: d["latest"]["version_number"],
    ),
    "nexus": (
        "https://api.nexusmods.com/v1/games/lethalcompany/mods/325.json",
        {"apikey": os.environ.get("NEXUSMODS_API_KEY", "")},
        lambda d: d["version"],
    ),
}


def latest(site: str) -> str:
    url, headers, pick = SITES[site]
    req = urllib.request.Request(url, headers={"User-Agent": "hung-to-dry-release-gate", **headers})
    with urllib.request.urlopen(req, timeout=30) as resp:
        return pick(json.load(resp))


def main() -> None:
    site, version = sys.argv[1], sys.argv[2]
    timeout = int(sys.argv[3]) if len(sys.argv) > 3 else 600
    deadline = time.time() + timeout
    seen = "nothing yet"
    while True:
        try:
            seen = latest(site)
            if seen == version:
                print(f"{site} shows {version}.")
                return
        except Exception as e:  # network or API hiccup: keep polling until the deadline
            seen = f"error: {e}"
        if time.time() > deadline:
            sys.exit(f"{site} did not show {version} within {timeout} s (last seen: {seen}).")
        time.sleep(30)


if __name__ == "__main__":
    main()
