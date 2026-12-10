"""Make the Windows app's icon fonts and the list that names each icon as the Mac names it.

    uv run --with fonttools python windows/scripts/make_icons.py

The Mac draws its icons from SF Symbols, which only Apple systems have. Windows draws the same icons from Microsoft's
Fluent System Icons (MIT licence, https://github.com/microsoft/fluentui-system-icons). This script takes just the icons
the app uses out of those fonts, so the app carries a few kilobytes, and writes Controls/Icons.Data.cs: for each SF
Symbols name used in the Swift code, the character that draws its Fluent twin. A new icon in the Swift code gets a line
in ICONS and a run of this script. tests/test_windows_parity.py checks that none is missing."""

from __future__ import annotations

import json
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
APP = ROOT / "windows" / "Dighouse.App"
# The fonts as they were on the day this was written, so a later change upstream cannot move a character.
SOURCE = "https://raw.githubusercontent.com/microsoft/fluentui-system-icons/main/fonts/"
CACHE = Path.home() / ".cache" / "dighouse-icons"

# SF Symbols name -> Fluent icon name. A name ending in "!" is drawn filled.
ICONS = {
    "desktopcomputer": "desktop", "shield.lefthalf.filled": "shield!",
    "bubble.left.and.text.bubble.right": "chat_multiple",
    "checkmark.square.fill": "checkbox_checked!",
    "key.fill": "key!",
    "circle.dotted": "circle_hint", "square.3.layers.3d": "layer",
    "circle.dotted": "circle_hint", "square.3.layers.3d": "layer",
    "books.vertical": "library", "circle.dotted.circle": "circle_hint", "circle.grid.3x3": "grid_dots",
    "exclamationmark.circle.fill": "error_circle!", "list.bullet.rectangle": "apps_list_detail", "lock.fill": "lock_closed!",
    "archivebox": "archive", "arrow.clockwise": "arrow_clockwise", "arrow.down.circle": "arrow_circle_down",
    "arrow.down.right.and.arrow.up.left": "arrow_minimize", "arrow.left.and.right": "arrow_bidirectional_left_right",
    "arrow.right": "arrow_right", "arrow.right.circle": "arrow_circle_right", "arrow.triangle.2.circlepath": "arrow_sync",
    "arrow.triangle.branch": "branch", "arrow.up": "arrow_up", "arrow.up.circle": "arrow_circle_up",
    "arrow.up.forward.square": "open", "arrow.up.right": "arrow_up_right", "arrow.uturn.backward": "arrow_undo",
    "asterisk": "star_emphasis", "binoculars": "eye_tracking", "book": "book", "book.closed": "book", "bubble.left": "chat",
    "building.2": "building", "building.columns": "building_bank", "calendar": "calendar_ltr", "chart.xyaxis.line": "data_line",
    "checkmark": "checkmark", "checkmark.circle.fill": "checkmark_circle!", "checkmark.seal": "checkmark_starburst",
    "checkmark.seal.fill": "checkmark_starburst!", "checkmark.shield": "shield_checkmark", "checklist": "task_list_ltr",
    "chevron.down": "chevron_down", "chevron.left": "chevron_left", "chevron.right": "chevron_right",
    "chevron.right.2": "chevron_double_right", "circle": "circle", "clock": "clock", "clock.arrow.circlepath": "history",
    "cpu": "developer_board", "cube": "cube", "diamond.fill": "diamond!", "doc": "document", "doc.on.doc": "copy",
    "doc.richtext": "document_text", "doc.text": "document_text", "doc.text.magnifyingglass": "document_search",
    "ellipsis": "more_horizontal", "envelope": "mail", "exclamationmark.triangle": "warning",
    "exclamationmark.triangle.fill": "warning!", "eye": "eye", "eye.slash": "eye_off", "figure.stand": "person_standing",
    "film": "video_clip", "flag": "flag", "folder": "folder", "folder.badge.plus": "folder_add", "gauge": "gauge",
    "gearshape": "settings", "globe": "globe", "hand.draw": "hand_draw", "house": "home", "icloud.slash": "cloud_off",
    "info.circle": "info", "lightbulb": "lightbulb", "line.diagonal": "line", "list.bullet": "list", "list.number": "text_number_list_ltr", "text.bubble": "chat",
    "list.bullet.clipboard": "clipboard_bullet_list_ltr", "lock": "lock_closed", "magnifyingglass": "search", "map": "map",
    "mappin": "location", "mappin.and.ellipse": "location", "mappin.circle": "location", "mappin.circle.fill": "location!",
    "minus": "subtract", "minus.circle": "subtract_circle", "note.text": "note", "paperclip": "attach",
    "pause.circle": "pause_circle", "pencil": "edit", "person.2": "people", "person.badge.plus": "person_add",
    "photo": "image", "plus": "add", "plus.square": "add_square", "puzzlepiece.extension": "puzzle_piece",
    "questionmark.folder": "folder_search", "rectangle.on.rectangle": "square_multiple", "rectangle.split.2x1": "layout_column_two",
    "return": "arrow_enter_left", "rotate.3d": "cube_rotate", "scope": "target", "sidebar.left": "panel_left",
    "smallcircle.filled.circle": "record", "sparkle.magnifyingglass": "search_sparkle", "square.and.arrow.up": "share",
    "square.and.pencil": "compose", "square.grid.3x3": "grid", "square.grid.3x3.topleft.filled": "grid",
    "square.stack.3d.up": "stack", "stop.fill": "stop!", "tablecells": "table", "target": "target", "terminal": "window_console",
    "text.book.closed": "book", "tray.and.arrow.down": "arrow_download", "tray.full": "mail_inbox", "water.waves": "water",
    "waveform": "sound_wave_circle", "wrench.and.screwdriver": "wrench_screwdriver", "xmark": "dismiss",
    "xmark.circle.fill": "dismiss_circle!", "brain": "brain_circuit", "person.2.fill": "people!", "play.fill": "play!",
    "arrow.up.circle.fill": "arrow_circle_up!", "sun.max": "weather_sunny", "moon": "weather_moon", "trash": "delete",
    "link": "link", "key": "key", "bell": "alert", "star": "star", "star.fill": "star!", "square": "square", "checkmark.square": "checkbox_checked",
    "questionmark.circle": "question_circle", "arrow.left": "arrow_left", "arrow.down": "arrow_down", "chevron.up": "chevron_up",
    "slider.horizontal.3": "options", "textformat.size": "text_font_size", "paintpalette": "color", "externaldrive": "hard_drive",
    "person.crop.circle": "person_circle", "exclamationmark.circle": "error_circle", "xmark.circle": "dismiss_circle",
    "checkmark.circle": "checkmark_circle", "circle.fill": "circle!", "mountain.2": "mountain_trail", "ruler": "ruler",
    "plus.circle": "add_circle", "arrow.counterclockwise": "arrow_counterclockwise", "hourglass": "hourglass", "timer": "timer",
    "person": "person", "bolt": "flash", "shippingbox": "box", "hammer": "wrench", "square.on.square": "square_multiple",
}
SIZES = (20, 24, 16, 28, 32, 48, 12)


def fetch(name: str) -> Path:
    CACHE.mkdir(parents=True, exist_ok=True)
    f = CACHE / name
    if not f.exists():
        urllib.request.urlretrieve(SOURCE + name, f)
    return f


def main() -> int:
    from fontTools import subset
    from fontTools.ttLib import TTFont

    maps = {style: json.loads(fetch(f"FluentSystemIcons-{style.capitalize()}.json").read_text(encoding="utf-8")) for style in ("regular", "filled")}
    chosen, missing = {}, []
    for sf, fluent in sorted(ICONS.items()):
        style = "filled" if fluent.endswith("!") else "regular"
        base = fluent.rstrip("!")
        code = next((maps[style][f"ic_fluent_{base}_{size}_{style}"] for size in SIZES if f"ic_fluent_{base}_{size}_{style}" in maps[style]), None)
        if code is None:
            missing.append(f"{sf} -> {fluent}")
        else:
            chosen[sf] = (code, style)
    if missing:
        print("No such Fluent icon:\n  " + "\n  ".join(missing))
        return 1
    for style in ("regular", "filled"):
        font = TTFont(fetch(f"FluentSystemIcons-{style.capitalize()}.ttf"))
        options = subset.Options(layout_features=[], name_IDs=[1, 2, 4, 6], notdef_outline=True, glyph_names=False)
        picker = subset.Subsetter(options)
        picker.populate(unicodes=sorted({code for code, s in chosen.values() if s == style}))
        picker.subset(font)
        target = APP / "Assets" / f"DighouseIcons-{style.capitalize()}.ttf"
        target.parent.mkdir(parents=True, exist_ok=True)
        font.save(target)
        print("wrote", target.relative_to(ROOT), target.stat().st_size, "bytes")
    lines = ["// Written by windows/scripts/make_icons.py. Do not edit it here: add the icon to ICONS there and run it.",
             "", "namespace Dighouse;", "", "public static partial class Icons", "{",
             "    /// For each SF Symbols name the Mac uses: the character that draws the same icon, and whether it is the filled font.",
             "    public static readonly Dictionary<string, (int code, bool filled)> Known = new()", "    {"]
    lines += [f'        ["{sf}"] = (0x{code:X}, {"true" if style == "filled" else "false"}),' for sf, (code, style) in sorted(chosen.items())]
    lines += ["    };", "}", ""]
    (APP / "Controls" / "Icons.Data.cs").write_text("\n".join(lines), encoding="utf-8", newline="\n")
    print("wrote Controls/Icons.Data.cs with", len(chosen), "icons")
    return 0


if __name__ == "__main__":
    sys.exit(main())
