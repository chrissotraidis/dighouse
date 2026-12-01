"""Dighouse for Mac and Dighouse for Windows stay the same app (docs/loops/WINDOWS_LOOP.md). These checks read the
source of both and fail when they have drifted apart."""

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def test_the_windows_copy_of_the_macs_lists_is_up_to_date():
    """The tools in plain words, the workflows and their prompts, and the open data sources live in ToolGuide.swift.
    The C# copy is written from it, so a change there that was not carried over fails here."""
    check = subprocess.run([sys.executable, str(ROOT / "scripts" / "port_swift_data.py"), "--check"], capture_output=True, text=True, encoding="utf-8")
    assert check.returncode == 0, check.stdout + check.stderr


def test_every_swift_file_of_logic_has_its_windows_twin():
    """Files in Dighouse.Core keep the names of their Swift twins, so a change on one side is easy to find on the other.
    Core.swift is split in three, and four files have no Swift twin: they do what Foundation does for the Mac."""
    swift = {f.stem for f in (ROOT / "app" / "Sources" / "Dighouse").glob("*.swift")}
    core = {f.name.split(".")[0] for f in (ROOT / "windows" / "Dighouse.Core").glob("*.cs")}
    from_core_swift = {"Paths", "Shell", "Finds"}
    windows_only = {"Json", "Settings", "Observable"}
    assert core - swift - from_core_swift - windows_only == set()
