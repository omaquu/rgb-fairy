# Hello Fairy F15C — todennettu toimiva protokolla (lähteestä: HA-integraatio, joka toimii)

Tämä on kirjattu **toimivasta** toteutuksesta (`~/hello_fairy_ble/custom_components/
hello_fairy_ble/` — Home Assistant custom integration, bleak-pohjainen). WPF-koodi
korjataan näiden faktojen mukaan. EI arvailua.

## Oikeat UUID:t (Nordic UART — EI Hello Fairy ff12!)

```
SERVICE  49535343-fe7d-4ae5-8fa9-9fafd205e455
WRITE    49535343-8841-43f4-a8d4-ecbe34729bb3   (command)
NOTIFY   49535343-1E4D-4BD9-BA61-23C647249616   (ACK + status)
```

Huom: WPF-koodin ensisijainen ff12/ff14/ff15 on väärä ensisijainen. HA-versio käyttää
SUORAAN Nordic UART -UUIDita. ff12-sarja voi olla väärin kokonaan tässä laitteessa.

## Paketin rakenne (kaikki komennot)

```
AA <CMD> <LEN> <payload...> <CHECKSUM>
- CMD: 0x02=power, 0x03=color/preset
- LEN: payloadin pituus
- CHECKSUM: sum(packet) % 256  (ilman checksumia)
```

## Preset (1-58)

```
AA 03 04 02 <preset 1-58> <bright_hi> <bright_lo> <checksum>
- MODE_PRESET = 0x02
- brightness 0-100 → *10 → big-endian 2 tavua (hi = (b*10)>>8, lo = (b*10)&0xFF)
- JOS LAITTEEN POWER OFF → ensin AA 02 01 01 <ck> (ON), sleep 0.1 s, sitten preset
```

## HSV-väri

```
AA 03 07 01 <h_lo> <h_hi> <s> <s_hi?> <v> <v_hi?> <checksum>
(HA: h 0-359, s 0-100, v 0-100 — skaalataan ennen lähetystä; katso api.py set_color_hsv)
```

## ACK

```
Komento 0x02 → ACK: AA 02 00 AC
Komento 0x03 → ACK: AA 03 00 AD
```

## Kirjoitusasento (bleak)

`write_gatt_char(uuid, bytes, response=False)` → WriteWithoutResponse + odota ACK
notifikaatiosta (timeout 5 s). WPF:ssä WriteWithoutResponse + notify-kuuntelu.

## WPF-korjauslista (konkreettinen, tehty 19.12.2026)

1. HelloFairyProtocol: ServiceUuid → Nordic UART (49535343-fe7d...), Command → ...8841,
   Notify → ...1E4D (ff12/ff14/ff15 fallbackeiksi — ei ensisijaisiksi)
2. HelloFairyService.ConnectAsync: etsi NUS-service suoraan, ota notify-karakteristiikka
   ja ALKUUN KUUNTELE (ACK-waitia varten)
3. Write: WriteWithoutResponse + odota ACK (AA 02 00 AC / AA 03 00 AD) 5 s
4. SetPresetAsync: power ON ensin jos ei ole päällä, sleep 0.1 s
5. Brightness slider 0-1000 → HA käyttää 0-100*10 — sama lopputulos; varmista ettei
   desibelinuudelma ole väärä käännöksessä ((b*10)>>8, (b*10)&0xFF)

## Testausketju (Linux → WPF)

- [x] Paketit todennettu yksikkötestillä: `tools/bleak_protocol_test.py --selftest`
  (9/9 OK 23.12.2026 — power/preset/hsv/checksum täsmää HA-integraation logiikkaan)
- [ ] bleak-laitetest: `tools/bleak_protocol_test.py --scan` sitten `--addr XX --preset 17 --power both`
  (ESTE 23.12.2026: tämä Linux-host on VM — ei BT-adapteria lainkaan; aja koneella jossa BT)
- [x] WPF-CI vihreä (windows-latest, dotnet 8, release build-8)
- [ ] Jukan käden testi: napit tekevät mitä lukee
