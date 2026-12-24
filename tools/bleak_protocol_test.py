#!/usr/bin/env python3
"""RGB Fairy — bleak-protokollatesti (Linux, ei rautavaatimusta ajaa yksikköosuus).

Käyttö:
    # 1. Yksikköosuus (pakettien koostaminen, toimii missä tahansa, ei BLE:tä):
    python3 bleak_protocol_test.py --selftest

    # 2. Laiteosuus (vaatii koneen, jossa Bluetooth + Hello Fairy lamppu):
    python3 bleak_protocol_test.py --scan                # etsi "Hello Fairy-" laitteet
    python3 bleak_protocol_test.py --addr XX:XX:... --preset 17 --power off

Pakettimuoto (todennettu HA-integraatiosta ~/hello_fairy_ble):
    AA <CMD> <LEN> <payload...> <CHECKSUM>, checksum = sum(ilman checksumia) % 256
    CMD 0x02 power, CMD 0x03 preset/väri; preset: AA 03 04 02 <n> <hi> <lo> <ck>
"""
from __future__ import annotations

import argparse
import asyncio
import sys

# --- UUID:t (Nordic UART, todennettu toimivaksi HA-integraatiossa) ---
SERVICE_UUID = "49535343-fe7d-4ae5-8fa9-9fafd205e455"
WRITE_UUID = "49535343-8841-43f4-a8d4-ecbe34729bb3"
NOTIFY_UUID = "49535343-1e4d-4bd9-ba61-23c647249616"

CMD_PREFIX = 0xAA
CMD_POWER = 0x02
CMD_COLOR_PRESET = 0x03
MODE_PRESET = 0x02
ACK2 = bytes([0xAA, 0x02, 0x00, 0xAC])
ACK3 = bytes([0xAA, 0x03, 0x00, 0xAD])


def checksum(payload: list[int]) -> int:
    return sum(payload) % 256


def pack_power(on: bool) -> bytes:
    p = [CMD_PREFIX, CMD_POWER, 0x01, 0x01 if on else 0x00]
    return bytes(p + [checksum(p)])


def pack_preset(preset: int, brightness: int = 50) -> bytes:
    preset = max(1, min(58, preset))
    brightness = max(0, min(100, brightness))
    b = brightness * 10
    p = [CMD_PREFIX, CMD_COLOR_PRESET, 0x04, MODE_PRESET, preset, b >> 8, b & 0xFF]
    return bytes(p + [checksum(p)])


def pack_hsv(h: int, s: int, v: int) -> bytes:
    h = max(0, min(359, h)); s = max(0, min(100, s)); v = max(0, min(100, v))
    p = [CMD_PREFIX, CMD_COLOR_PRESET, 0x07, 0x01,
         h >> 8, h & 0xFF, (s * 10) >> 8, (s * 10) & 0xFF, (v * 10) >> 8, (v * 10) & 0xFF]
    return bytes(p + [checksum(p)])


def selftest() -> int:
    """Yksikköosuus: verifioi paketit HA-integraation logiikkaa vasten."""
    ok = True

    def check(name: str, cond: bool, detail: str = ""):
        nonlocal ok
        if not cond:
            ok = False
        mark = "OK " if cond else "FAIL"
        print(f"  [{mark}] {name} {detail}")

    # Power ON: AA 02 01 01 → checksum 0xAA+0x02+0x01+0x01 = 0xAE
    check("power ON", pack_power(True) == bytes([0xAA, 0x02, 0x01, 0x01, 0xAE]),
          pack_power(True).hex(" "))
    # Power OFF: AA 02 01 00 → checksum 0xAD
    check("power OFF", pack_power(False) == bytes([0xAA, 0x02, 0x01, 0x00, 0xAD]),
          pack_power(False).hex(" "))
    # Preset 17 (Fireworks), brightness 50 → 500 = 0x01F4; sum = 0x1B9 → ck 0xB9
    check("preset 17 @50%", pack_preset(17, 50) == bytes([0xAA, 0x03, 0x04, 0x02, 0x11, 0x01, 0xF4, 0xB9]),
          pack_preset(17, 50).hex(" "))
    # Preset rajat: 0 → 1, 59 → 58
    check("preset clamp ala", pack_preset(0)[4] == 1, f"got {pack_preset(0)[4]}")
    check("preset clamp ylä", pack_preset(99)[4] == 58, f"got {pack_preset(99)[4]}")
    # Brightness clamp: 0 ja 100
    check("brightness 0", pack_preset(1, 0)[5:7] == bytes([0x00, 0x00]), pack_preset(1, 0).hex(" "))
    check("brightness 100", pack_preset(1, 100)[5:7] == bytes([0x03, 0xE8]), pack_preset(1, 100).hex(" "))
    # HSV sininen: h=240, s=100, v=100; sum = 0x37B → ck 0x7B
    check("hsv 240,100,100", pack_hsv(240, 100, 100) ==
          bytes([0xAA, 0x03, 0x07, 0x01, 0x00, 0xF0, 0x03, 0xE8, 0x03, 0xE8, 0x7B]),
          pack_hsv(240, 100, 100).hex(" "))
    # Checksum-kaava: sum ilman ck % 256
    raw = [0xAA, 0x03, 0x04, 0x02, 0x11, 0x01, 0xF4]
    check("checksum-kaava", checksum(raw) == 0xB9, f"got {checksum(raw):#x}")

    print("SELFTEST", "PASS" if ok else "FAIL")
    return 0 if ok else 1


async def scan() -> int:
    try:
        from bleak import BleakScanner
    except ImportError:
        print("bleak ei ole asennettu. python3 -m pip install bleak", file=sys.stderr)
        return 1
    print("Etsitään BLE-laitteita (5 s)...")
    devs = await BleakScanner.discover(timeout=5.0)
    fairy = [d for d in devs if d.name and "Hello Fairy" in d.name]
    if not fairy:
        print(f"Ei Hello Fairy -laitteita ({len(devs)} muuta laitetta näkyvissä).")
        for d in devs[:10]:
            print(f"  {d.address}  {d.name}")
        return 1
    for d in fairy:
        print(f"  LÖYTYI: {d.address}  {d.name}")
    return 0


async def device_test(addr: str, preset: int, power: str) -> int:
    try:
        from bleak import BleakClient
    except ImportError:
        print("bleak ei ole asennettu.", file=sys.stderr)
        return 1

    ack = asyncio.Event()

    def on_notify(_char, data: bytearray):
        if bytes(data) in (ACK2, ACK3):
            ack.set()

    async with BleakClient(addr) as client:
        print(f"Yhdistetty {addr}")
        await client.start_notify(NOTIFY_UUID, on_notify)

        if power in ("off", "both"):
            await client.write_gatt_char(WRITE_UUID, pack_power(False), response=False)
            await asyncio.wait_for(ack.wait(), timeout=5)
            ack.clear()
            print("  power OFF → ACK ok")

        if power in ("on", "both"):
            await client.write_gatt_char(WRITE_UUID, pack_power(True), response=False)
            await asyncio.wait_for(ack.wait(), timeout=5)
            ack.clear()
            print("  power ON → ACK ok")
            await asyncio.sleep(0.1)

        if preset:
            await client.write_gatt_char(WRITE_UUID, pack_preset(preset), response=False)
            await asyncio.wait_for(ack.wait(), timeout=5)
            print(f"  preset {preset} → ACK ok")
    print("LAITETESTI PASS")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--selftest", action="store_true", help="yksikköosuus ilman BLE:tä")
    ap.add_argument("--scan", action="store_true", help="etsi Hello Fairy -laitteet")
    ap.add_argument("--addr", help="laitteen MAC")
    ap.add_argument("--preset", type=int, default=0, help="preset 1-58")
    ap.add_argument("--power", choices=["on", "off", "both", "none"], default="none")
    a = ap.parse_args()

    if a.selftest or not any([a.scan, a.addr]):
        return selftest()
    if a.scan:
        return asyncio.run(scan())
    if a.addr:
        return asyncio.run(device_test(a.addr, a.preset, a.power))
    return 0


if __name__ == "__main__":
    sys.exit(main())
