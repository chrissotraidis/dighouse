"""List the words a person sees in the Mac app that the Windows app does not have yet.

    uv run python scripts/words_parity.py              # how many are missing, file by file
    uv run python scripts/words_parity.py HomeView     # the missing words of one Swift file
    uv run python scripts/words_parity.py --check      # fail when anything is missing that is not allowed

The two apps say the same things. Every piece of text in the Swift views (two words or more, in quotes) is looked for
in the C# of the Windows app. Words that differ on purpose are in WORDS (the Mac's word and the Windows word), and
Mac-only sentences are in ALLOWED with the reason. Use the list as the to-do list for a screen."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SWIFT = ROOT / "app" / "Sources" / "Dighouse"
WINDOWS = ROOT / "windows"

# The Mac's word, and the word Windows uses for the same thing. Applied to the Mac's text before it is looked for.
WORDS = [
    (r"\bthis Mac\b", "this PC"), (r"\bthe Mac\b", "the PC"), (r"\byour Mac\b", "your PC"), (r"\bMac\b", "PC"),
    ("Show in Finder", "Show in File Explorer"), ("In Terminal", "In PowerShell"), ("⌘", "Ctrl+"),
    ("iCloud", "OneDrive"), ("the Trash", "the Recycle Bin"), ("VoiceOver", "Narrator"),
]
# Text that belongs to the Mac alone: the start of the text, and why Windows has no twin for it.
ALLOWED: dict[str, str] = {
}

STRING = re.compile(r'"((?:[^"\\\n]|\\.)*)"')
# Text that is not for a person: icon names, keys, paths, formats, tool names.
NOT_WORDS = re.compile(r"^[a-z0-9_.\-/:%@#]+$|^\W*$")


def texts(source: str) -> list[str]:
    """The quoted text of a Swift file that a person could read: two words or more, starting like a sentence or a label."""
    found = []
    for line in source.split("\n"):
        code = line.split("//")[0] if not line.strip().startswith("///") else ""
        for match in STRING.finditer(code):
            text = match.group(1)
            if " " not in text.strip() or NOT_WORDS.match(text) or len(text) < 6:
                continue
            found.append(text)
    return found


def pieces(text: str) -> list[str]:
    r"""The fixed parts of a text, between the values put into it: "Tile \(tile): \(verdict)" has "Tile " and ": "."""
    parts, depth, piece, i = [], 0, "", 0
    while i < len(text):
        if text.startswith("\\(", i):
            depth += 1
            if depth == 1:
                parts.append(piece)
                piece = ""
            i += 2
            continue
        if depth:
            depth += (text[i] == "(") - (text[i] == ")")
        else:
            piece += text[i]
        i += 1
    parts.append(piece)
    return [p.replace('\\"', '"').replace("\\n", "\n") for p in parts if len(p.strip()) >= 8]


def as_windows(text: str) -> str:
    for old, new in WORDS:
        text = re.sub(old, new, text)
    return text


def missing() -> dict[str, list[str]]:
    corpus = "\n".join(f.read_text(encoding="utf-8") for f in WINDOWS.rglob("*.cs") if "obj" not in f.parts and "bin" not in f.parts)
    corpus = corpus.replace('\\"', '"').replace("\\n", "\n")
    out: dict[str, list[str]] = {}
    for f in sorted(SWIFT.glob("*.swift")):
        gone = []
        for text in dict.fromkeys(texts(f.read_text(encoding="utf-8"))):
            if any(text.startswith(start) for start in ALLOWED):
                continue
            if any(as_windows(part) not in corpus and part not in corpus for part in pieces(text)):
                gone.append(text)
        if gone:
            out[f.stem] = gone
    return out


def main() -> int:
    gone = missing()
    wanted = [a for a in sys.argv[1:] if not a.startswith("--")]
    if wanted:
        for name in wanted:
            for text in gone.get(name, []):
                print(text)
        return 0
    total = sum(len(v) for v in gone.values())
    for name, words in gone.items():
        print(f"{len(words):5}  {name}")
    print(f"{total:5}  in all")
    return 1 if "--check" in sys.argv and total else 0


if __name__ == "__main__":
    sys.exit(main())
