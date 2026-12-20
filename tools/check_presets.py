#!/usr/bin/env python3
"""Tarkistaa MainWindow.xaml.cs:n Presets-arrayn todennetun lähteen (HA-integraatio)
nimiä vastaan. Todennettu lähde: ~/hello_fairy_ble custom_components/hello_fairy_ble/
const.py EFFECT_PRESETS — integraatio joka toimii oikealla lampulla (katso
docs/patterns/HELLO_FAIRY_PROTOCOL.md). Ajo: python3 tools/check_presets.py
Exit-koodi 0 = ei ristiriitoja todennettuihin, 1 = ristiriitoja.
"""
import re
import sys
from pathlib import Path

# Windows-CI (cp1252-konsoli) ei osaa tulostaa ✓/—-merkkejä ilman tätä
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ROOT = Path(__file__).resolve().parent.parent
XAML_CS = ROOT / "FairyRgbController" / "MainWindow.xaml.cs"

# Todennetut ID -> (EN, FI) — LÄHDE: HA-integraatio EFFECT_PRESETS + F15C_REFERENCE.md
# ("Known Effect IDs (from APK/Home Assistant)"). Nämä eivät ole arvailua.
VERIFIED = {
    1:  ("White", "Valkoinen"),                       # EFFECTS.md: verified solid white
    8:  ("Blue with Pink Sparkle", "Sininen pinkki kimmely"),
    17: ("Fireworks", "Ilotulite"),
    18: ("Xmas", "Joulu"),
    20: ("Halloween", "Halloween"),
    39: ("July 4th", "Itsenäisyyspäivä"),
    40: ("Red Gold", "Punakulta"),
    41: ("Blue White Dissolve", "Sinivalkoinen haalistus"),
    46: ("Valentine", "Ystävänpäivä"),
    47: ("St. Patrick", "Irlannin päivä"),
    48: ("May Day", "Vappu"),
    50: ("Candy Cane", "Karkkikeppi"),
    54: ("Snow Day", "Lumipäivä"),
    56: ("Blue Sparkle", "Sininen kimmely"),
    57: ("White Sparkle", "Valkoinen kimmely"),
}

def parse_presets(text: str) -> dict:
    """Poimi new PresetDef(id, "Nimi", ...) -parit."""
    out = {}
    for m in re.finditer(r'new PresetDef\((\d+),\s*"([^"]*)"', text):
        out[int(m.group(1))] = m.group(2)
    return out

def main() -> int:
    presets = parse_presets(XAML_CS.read_text(encoding="utf-8"))
    if not presets:
        print("VIRHE: yhtään PresetDef-riviä ei löytynyt")
        return 2
    missing = [i for i in VERIFIED if i not in presets]
    if missing:
        print(f"VIRHE: todennetut ID:t puuttuvat arraystä: {missing}")
        return 2

    mismatches = []
    for pid in sorted(VERIFIED):
        en, fi = VERIFIED[pid]
        actual = presets[pid]
        if actual != fi:
            mismatches.append(f"  ID {pid:2d}: koodissa \"{actual}\"  ← pitäisi olla \"{fi}\" ({en})")

    unverified = [i for i in sorted(presets) if i not in VERIFIED]

    print(f"Presetit koodissa: {len(presets)} kpl (ID:t {min(presets)}–{max(presets)})")
    print(f"Todennettuja (HA-integraatio + F15C_REFERENCE.md): {len(VERIFIED)} kpl")
    if mismatches:
        print(f"RISTIRIITOJA: {len(mismatchesa) if False else len(mismatches)}")
        print("\n".join(mismatches))
    else:
        print("Ristiriitoja todennettuihin: 0 ✓")
    print(f"Varmistamattomia (ei lähdettä — älä muuta ilman todistusta): {len(unverified)} kpl")
    return 1 if mismatches else 0

if __name__ == "__main__":
    sys.exit(main())
