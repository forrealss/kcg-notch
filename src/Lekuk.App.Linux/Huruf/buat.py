"""Membuat ketiga huruf bawaan versi Linux. Hanya dijalankan bila ikon baru dipakai; hasilnya ikut disimpan di repo.

Pakai: pip install fonttools, lalu python buat.py <folder unduhan>
Isi folder unduhan:
  Regular.ttf, Regular.json, Filled.ttf, Filled.json  github.com/microsoft/fluentui-system-icons, folder fonts (MIT)
  selawk.ttf, selawksb.ttf, selawkb.ttf, selawkl.ttf  github.com/microsoft/Selawik, rilis 1.01 (OFL 1.1)
  Caveat.ttf                                          github.com/google/fonts, ofl/caveat (OFL 1.1)
"""
import json
import os
import re
import sys

from fontTools import subset
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

SOURCE = sys.argv[1]
HERE = os.path.dirname(os.path.abspath(__file__))
EM = 2048

# Kode Segoe Fluent Icons yang dipakai KCG Notch -> nama di Fluent UI System Icons. Awalan "!" berarti versi yang terisi.
ICONS = {
    "E115": "settings", "E700": "navigation", "E701": "wifi_1", "E702": "bluetooth", "E706": "brightness_high", "E708": "weather_moon",
    "E709": "airplane", "E70B": "note", "E70D": "chevron_down", "E70E": "chevron_up", "E70F": "edit", "E710": "add", "E711": "dismiss",
    "E713": "settings", "E718": "pin", "E71D": "apps_list", "E721": "search", "E722": "camera", "E724": "send", "E72B": "arrow_left",
    "E72C": "arrow_clockwise", "E72E": "lock_closed", "E737": "window", "E738": "subtract", "E73E": "checkmark", "E740": "arrow_maximize",
    "E74D": "delete", "E74F": "speaker_mute", "E753": "cloud", "E756": "window_console", "E765": "keyboard", "E768": "play", "E769": "pause",
    "E76B": "chevron_left", "E76C": "chevron_right", "E76F": "line_horizontal_3", "E770": "laptop", "E774": "globe", "E777": "arrow_counterclockwise",
    "E77A": "pin_off", "E77B": "person", "E77F": "clipboard_paste", "E783": "error_circle", "E787": "calendar_ltr", "E78B": "window_arrow_up",
    "E790": "color", "E793": "dark_theme", "E7A7": "arrow_undo", "E7BA": "warning", "E7C1": "flag", "E7C9": "cursor_click", "E7E8": "power",
    "E7F4": "desktop", "E7F5": "speaker_box", "E7F6": "headphones", "E7F8": "laptop", "E7FC": "games", "E80A": "table", "E80F": "home",
    "E823": "clock", "E838": "folder_open", "E839": "network_adapter", "E83E": "battery_charge_9", "E83F": "battery_10", "E84B": "keyboard_shift_uppercase",
    "E872": "wifi_4", "E873": "wifi_3", "E874": "wifi_2", "E88A": "live", "E890": "eye", "E892": "previous", "E893": "next",
    "E896": "arrow_download", "E898": "arrow_upload", "E8A1": "preview_link", "E8A5": "document", "E8A7": "open", "E8A9": "grid", "E8AB": "arrow_swap",
    "E8AC": "rename", "E8B7": "folder", "E8B9": "image_multiple", "E8BB": "dismiss", "E8C1": "translate", "E8C7": "payment", "E8C8": "copy",
    "E8D2": "text_font", "E8D6": "music_note_2", "E8E4": "text_align_left", "E8E5": "folder_open", "E8E7": "font_decrease", "E8E8": "font_increase",
    "E8EE": "arrow_repeat_all", "E8EF": "calculator", "E8F2": "chat_multiple", "E8FC": "desktop", "E90A": "comment", "E90C": "panel_left",
    "E90D": "panel_right", "E90E": "panel_bottom", "E90F": "wrench", "E916": "timer", "E91B": "image", "E91C": "comment", "E921": "subtract",
    "E922": "maximize", "E923": "square_multiple", "E943": "braces", "E945": "flash", "E946": "info", "E950": "developer_board", "E964": "ram",
    "E992": "speaker_0", "E993": "speaker_0", "E994": "speaker_1", "E995": "speaker_2", "E9CA": "temperature", "E9D5": "task_list_ltr",
    "E9D9": "pulse_square", "E9E9": "options", "E9F5": "settings_cog_multiple", "EA8F": "alert", "EA93": "battery_charge_10", "EB42": "!drop", "EB55": "globe_off",
    "EB9F": "image", "EBC6": "share_screen_start", "EC0A": "leaf_one", "EC15": "cast", "ECA5": "glance", "ECAA": "app_generic", "ED1A": "eye_off", "EE95": "!stop",
    "F168": "app_folder", "F384": "globe_off", "F3B1": "sign_out",
    **{f"E85{i}": f"battery_{i}" for i in range(10)}, **{f"E8{0x5A + i:02X}": f"battery_charge_{i}" for i in range(9)},
}


def named(kind):
    """Nama ikon -> kode, memilih ukuran 20 supaya tebal garisnya sama di semua ikon."""
    found = {}
    for key, code in json.load(open(os.path.join(SOURCE, kind + ".json"))).items():
        match = re.fullmatch(rf"ic_fluent_(.+)_(\d+)_{kind.lower()}", key)
        if match:
            found.setdefault(match[1], {})[int(match[2])] = code
    return {name: (sizes.get(20) or sizes[min(sizes, key=lambda s: abs(s - 20))]) for name, sizes in found.items()}


def icons():
    sets = {"": (TTFont(os.path.join(SOURCE, "Regular.ttf")), named("Regular")), "!": (TTFont(os.path.join(SOURCE, "Filled.ttf")), named("Filled"))}
    missing = [f"{c} {n}" for c, n in ICONS.items() if n.lstrip("!") not in sets["!" if n[0] == "!" else ""][1]]
    if missing:
        raise SystemExit("Tidak ada: " + ", ".join(missing))
    glyphs, widths, cmap = {".notdef": TTGlyphPen(None).glyph()}, {".notdef": (EM, 0)}, {}
    for code, name in sorted(ICONS.items()):
        font, codes = sets["!" if name[0] == "!" else ""]
        # Ikon Fluent menyisakan tepi kosong, ikon Segoe hampir memenuhi kotaknya. Baterai justru sebaliknya.
        fit = 0.86 if name.startswith("battery") else 1.17
        scale = EM / font["head"].unitsPerEm
        inner, shift = scale * fit, EM * (1 - fit) / 2
        drawn = font.getBestCmap()[codes[name.lstrip("!")]]
        pen = TTGlyphPen(None)
        font.getGlyphSet()[drawn].draw(TransformPen(pen, (inner, 0, 0, inner, shift, shift)))
        glyphs["u" + code] = pen.glyph()
        widths["u" + code] = (round(font["hmtx"][drawn][0] * scale), 0)
        cmap[int(code, 16)] = "u" + code
    build = FontBuilder(EM, isTTF=True)
    build.setupGlyphOrder(list(glyphs))
    build.setupCharacterMap(cmap)
    build.setupGlyf(glyphs)
    build.setupHorizontalMetrics({n: (w, build.font["glyf"][n].xMin if build.font["glyf"][n].numberOfContours else 0) for n, (w, _) in widths.items()})
    build.setupHorizontalHeader(ascent=EM, descent=0)
    build.setupNameTable({"familyName": "KCG Notch Ikon", "styleName": "Regular", "copyright": "Copyright (c) 2020 Microsoft Corporation. Fluent UI System Icons, MIT License."})
    build.setupOS2(sTypoAscender=EM, sTypoDescender=0, usWinAscent=EM, usWinDescent=0)
    build.setupPost()
    build.save(os.path.join(HERE, "KcgNotchIkon.ttf"))


def rename(font, family, style, weight):
    """Lisensi OFL meminta nama lain untuk versi yang diubah."""
    names, kept = font["name"], {i: font["name"].getDebugName(i) for i in (0, 13, 14)}
    names.names = []
    basic = style in ("Regular", "Bold")
    for index, text in {0: kept[0], 1: family if basic else f"{family} {style}", 2: style if basic else "Regular", 3: f"{family} {style}", 4: f"{family} {style}",
                        5: "Version 1.0", 6: f"{family} {style}".replace(" ", ""), 13: kept[13], 14: kept[14], 16: family, 17: style}.items():
        if text:
            names.setName(text, index, 3, 1, 0x409)
    font["OS/2"].usWeightClass = weight


def texts():
    # Selawik lebarnya sama dengan Segoe UI; tinggi barisnya di sini juga disamakan, supaya tata letaknya sama dengan versi Windows.
    for file, style, weight in (("selawkl", "Light", 300), ("selawk", "Regular", 400), ("selawksb", "Semibold", 600), ("selawkb", "Bold", 700)):
        font = TTFont(os.path.join(SOURCE, file + ".ttf"))
        font["hhea"].ascent, font["hhea"].descent, font["hhea"].lineGap = 2210, -514, 0
        # J pada Selawik menjorok ke bawah dan menyisakan celah di kirinya; digeser supaya jaraknya seperti huruf lain.
        letter, (wide, side) = font["glyf"]["J"], font["hmtx"]["J"]
        letter.coordinates.translate((-90, 0))
        letter.recalcBounds(font["glyf"])
        font["hmtx"]["J"] = (wide - 60, side - 90)
        rename(font, "KCG Notch Sans", style, weight)
        font.save(os.path.join(HERE, f"KcgNotchSans-{style}.ttf"))


def hello():
    font = instancer.instantiateVariableFont(TTFont(os.path.join(SOURCE, "Caveat.ttf")), {"wght": 500})
    options = subset.Options()
    options.name_IDs, options.layout_features = ["*"], ["*"]
    cut = subset.Subsetter(options)
    cut.populate(unicodes=[*range(0x20, 0x7F), *range(0xA0, 0x180), *range(0x400, 0x460)])
    cut.subset(font)
    # Hurufnya kecil untuk ukurannya; satuan yang lebih kecil membuatnya setinggi huruf tulis di versi Windows.
    font["head"].unitsPerEm = round(font["head"].unitsPerEm * 0.8)
    rename(font, "KCG Notch Tulis", "Regular", 400)
    font.save(os.path.join(HERE, "KcgNotchTulis.ttf"))


icons()
texts()
hello()
