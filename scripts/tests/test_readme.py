# Copyright (c) 2026 Devexperts LLC.
# SPDX-License-Identifier: MPL-2.0

"""Tests of README.md: python3 -m unittest discover -s scripts/tests."""

import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parent.parent.parent
README = ROOT / "README.md"
PROJECT = ROOT / "src" / "DxFeed.Graal.Net" / "DxFeed.Graal.Net.csproj"

NATIVE_REFERENCE = re.compile(r'<PackageReference\s+Include="DxFeed\.Graal\.Native"\s+Version="([^"]+)"')
SDK_BADGE = re.compile(r"\[!\[Graal Native SDK\]\(https://img\.shields\.io/badge/Graal%20Native%20SDK-v(\S+?)-yellow\)\]"
                       r"\(https://www\.nuget\.org/packages/DxFeed\.Graal\.Native/([^)\s]+)\)")


class SdkBadgeTest(unittest.TestCase):
    def test_badge_shows_the_version_of_the_native_package(self):
        # The badge is static: it shows the version that the package depends on, not the newest one on nuget.org.
        versions = NATIVE_REFERENCE.findall(PROJECT.read_text(encoding="utf-8-sig"))
        self.assertEqual(len(versions), 1, f"one reference to DxFeed.Graal.Native in {PROJECT.name}: {versions}")
        version = versions[0]

        badges = SDK_BADGE.findall(README.read_text(encoding="utf-8-sig"))

        # In the URL of a shields.io badge a dash is "--".
        self.assertEqual(badges, [(version.replace("-", "--"), version)],
                         f"the Graal Native SDK badge of README.md must show {version}")


if __name__ == "__main__":
    unittest.main()
