#!/usr/bin/env python3
"""Korjaa MainWindow.xaml.cs:n todennetut preset-nimet (HA-integraatiolähde).
Ajetaan kerran; check_presets.py on pysyvä regressiotarkistus."""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
XAML_CS = ROOT / "FairyRgbController" / "MainWindow.xaml.cs"

FIXES = {
    8:  "Sininen pinkki kimmely",   # Blue with Pink Sparkle (HA EFFECT_PRESETS)
    17: "Ilotulite",                # Fireworks
    18: "Joulu",                    # Xmas
    20: "Halloween",                # Halloween (HA; EFFECTS.md:n "Sydän" oli arvaus)
    39: "Itsenäisyyspäivä",         # July 4th
    40: "Punakulta",                # Red Gold
    41: "Sinivalkoinen haalistus",  # Blue White Dissolve
    46: "Ystävänpäivä",             # Valentine
    47: "Irlannin päivä",           # St. Patrick
    48: "Vappu",                    # May Day
    50: "Karkkikeppi",              # Candy Cane
    54: "Lumipäivä",                # Snow Day
    56: "Sininen kimmely",          # Blue Sparkle
    57: "Valkoinen kimmely",        # White Sparkle
}

text = XAML_CS.read_text(encoding="utf-8")
count = 0
for pid, name in FIXES.items():
    pattern = rf'(new PresetDef\({pid},\s*)"[^"]*"'
    new_text, n = re.subn(pattern, rf'\1"{name}"', text)
    if n != 1:
        print(f"VIRHE: ID {pid} (matcheja {n}) — ei korjattu")
        raise SystemExit(1)
    text = new_text
    count += n

# ID 8 ei ole enää Kurpitsa → oletuspreset vaihtuu todennettuun ID 1 (Valkoinen)
text = text.replace(
    'private byte _selectedPresetId = 8; // Default to Kurpitsa',
    'private byte _selectedPresetId = 1; // Default: Valkoinen (todennettu ID 1; entinen "Kurpitsa" ID 8 oli arvaus)'
)

XAML_CS.write_text(text, encoding="utf-8")
print(f"Korjattu {count} preset-nimeä + oletuspreset 8→1")
