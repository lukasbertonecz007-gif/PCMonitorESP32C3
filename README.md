# PC Monitor (ESP32-C3 + ILI9341 + LibreHardwareMonitor)

Projekt ma 2 casti:

- `PcMonitorHost/`: Windows aplikace (WinForms), cte telemetrii a posila ji pres COM do ESP32.
- `Pc monitor.ino`: firmware pro ESP32-C3, prijima packet `DATA;...` a kresli dashboard na ILI9341.

## 1) Co to umi

- CPU load + CPU teplota
- GPU load + GPU teplota
- VRAM: usage (%) + used/total (GB)
- RAM usage
- sit `download/upload`
- vyuziti disku
- odhad spotreby PC
- sleep displeje pri vypnutem monitoru
- tray rezim, nastaveni jazyka, startup s Windows
- debug tlacitka `Test probuzeni` a `Test alert`
- overload alert pri vysokem CPU + GPU load

## 1.1) Aktualni zmeny (cerven 2026, v1.3.0)

- ESP32 dashboard:
  - VRAM je ve 4. radku metrik (CPU/GPU/RAM/VRAM)
  - format VRAM na displeji: `X.X/X.XG`
  - panel `TOTAL POWER` zobrazuje jen velkou centralni hodnotu ve W (bez `PC DRAW` a bez listy)
- Host aplikace:
  - nove prehledne HTML UI bez zmeny serialoveho protokolu
  - rychlejsi start diky odlozenemu spusteni LibreHardwareMonitor
  - oddelene cteni senzoru od odesilani paketu a nizsi zatez WMI
  - omezeny log a debug prenosy, aby pamet pri dlouhem behu nerostla
  - bezpecne ukonceni pri probihajicim cteni senzoru a ochrana proti starym datum po reconnectu
  - WMI dotazy na disky maji timeout
  - opraveno cteni NVIDIA VRAM senzoru z LibreHardwareMonitor (`SmallData` v MB -> GB)
  - pridan fallback scan podle presnych nazvu senzoru `GPU Memory Total/Used/Free`
  - opraven debug panel, aby pri refreshi neskakal scroll nahoru
  - EXE ma nastavenu ikonu z `PcMonitorHost/fan.ico`

## 2) Host aplikace (Windows)

### Pozadavky

- Windows
- .NET 8 SDK nebo hotovy EXE build
- aplikace se spousti jako Administrator, aby LibreHardwareMonitor videl teplotni senzory

### Spusteni ze zdrojaku

```powershell
dotnet run --project PcMonitorHost/PcMonitorHost.csproj
```

### Build EXE

```powershell
dotnet publish "PcMonitorHost\\PcMonitorHost.csproj" -c Release -r win-x64 -p:PublishSingleFile=true -p:SelfContained=true -o ".\\PcMonitorHost_EXE"
```

Vysledny soubor:

- `PcMonitorHost_EXE\\PcMonitorHost.exe`

### Co spousti aplikaci

Entry point je:

- `PcMonitorHost/Program.cs`

Hlavni okno:

- `PcMonitorHost/MainForm.cs`

### Pouziti

1. Vyber COM port ESP32.
2. Nech baud `115200`, pokud jsi ho nemenil i ve firmware.
3. Klikni `Pripojit`.
4. V nastaveni muzes zapnout:
   - start s Windows (pres naplanovanou ulohu s nejvyssimi opravnenimi)
   - vychozi COM
   - jazyk
   - sleep ESP displeje pri vypnutem monitoru
   - auto reconnect
   - low power pri neaktivite

### Debug tlacitka

- `Test probuzeni`: nasimuluje sleep/wake cyklus displeje
- `Test alert`: posle jednorazovy trigger overload alertu do ESP

## 3) ESP32-C3 firmware

### Pozadavky (Arduino IDE / arduino-cli)

- board package: `ESP32 by Espressif`
- board: `ESP32C3 Dev Module` / `esp32:esp32:esp32c3`
- dulezite: `USB CDC On Boot = Enabled`
- knihovna:
  - `LovyanGFX`

Poznamka:

- stare instrukce s `Adafruit_GFX` a `Adafruit_ILI9341` uz pro tenhle firmware neplati

### Zapojeni ILI9341 -> ESP32-C3 Super Mini

Aktualni mapovani odpovida `Pc monitor.ino`.

| ILI9341 pin | ESP32-C3 Super Mini pin |
| --- | --- |
| VCC | 3V3 |
| GND | GND |
| CS | GPIO7 |
| RESET / RST | GPIO1 |
| DC / RS / A0 | GPIO3 |
| SDI / MOSI | GPIO6 |
| SCK / CLK | GPIO4 |
| SDO / MISO | GPIO5 |
| LED / BL | GPIO10 |

Poznamky:

- `LED / BL` je rizeny z `GPIO10`, takze pri sleep se umi fyzicky zhasnout podsvit.
- Pokud si nejsi jisty modulem, dej mezi `GPIO10` a `LED/BL` odpor `100-220 ohm`.
- Pokud modul nema `SDO/MISO`, muze zustat odpojeny.
- Touch piny (`T_CS`, `T_CLK`, `T_DIN`, `T_DO`, `T_IRQ`) se nepouzivaji.

### Nahrani firmware

Arduino IDE:

1. Otevri `Pc monitor.ino`
2. Vyber board `ESP32C3 Dev Module`
3. Nastav `USB CDC On Boot` na `Enabled`
4. Vyber spravny COM port
5. Nahraj sketch

arduino-cli:

```powershell
arduino-cli compile --fqbn esp32:esp32:esp32c3:CDCOnBoot=cdc "c:\\Users\\Lukasbertone\\Documents\\Pc monitor\\Pc monitor.ino"
arduino-cli upload --fqbn esp32:esp32:esp32c3:CDCOnBoot=cdc --port COM6 "c:\\Users\\Lukasbertone\\Documents\\Pc monitor\\Pc monitor.ino"
```

## 4) Serial packet format

Host posila radky ve formatu:

```text
DATA;cpu=24.7;ct=57.3;co=8;th=16;tl=10,7,12,9,35,42,28,19;rp=46.2;ru=7.4;rt=31.9;gu=31.8;gt=62.1;vp=18.2;vu=2.1;vt=11.0;nd=12.8;nu=2.4;ds=C:61,D:24;pw=262.3;id=0;oa=0;ta=0;crc=ABCD
```

Klice:

- `cpu` CPU load v procentech
- `ct` CPU teplota v C
- `co` pocet fyzickych jader CPU
- `th` pocet logickych vlaken CPU
- `tl` vytizeni vlaken jako CSV
- `rp` RAM usage v procentech
- `ru` pouzita RAM v GB
- `rt` celkova RAM v GB
- `gu` GPU load v procentech
- `gt` GPU teplota v C
- `vp` VRAM usage v procentech
- `vu` VRAM used v GB
- `vt` VRAM total v GB
- `nd` sit download v MB/s
- `nu` sit upload v MB/s
- `ds` usage disku, napr. `C:61,D:24`
- `pw` odhad celkove spotreby ve W
- `id` sleep request pro displej (`1` = sleep, `0` = bezet)
- `oa` debug overload alert trigger (`1` = jednorazove spustit alert)
- `ta` high temperature alert trigger (`1` = jednorazove spustit alert)
- `crc` CRC16 packetu

ESP po prijeti validniho packetu odpovi:

```text
ACK
```

## 5) Chovani displeje

- pri beznem provozu se prekresluji hlavne zmenene casti
- kdyz dlouho neprijdou data, dashboard prejde do stale stavu
- pri vypnutem monitoru muze host poslat `id=1` a displej se uspi
- pri probuzeni se podsvit plynule vraci zpet
- overload alert se muze spustit automaticky pri vysokem CPU + GPU load nebo rucne pres `Test alert`
- `TOTAL POWER` panel ukazuje pouze centralni hodnotu ve W

## 6) Poznamky

- pokud CPU teplota zustava `N/A`, zkontroluj, ze aplikace skutecne bezi jako Administrator
- `pw` je jen odhad z dostupnych senzoru, neni to presne mereni ze zasuvky
- pokud se COM port odpoji, aplikace umi auto reconnect
- aplikace se pri minimalizaci umi schovat do tray

## 7) Dulezite soubory

- `Pc monitor.ino` - firmware pro ESP32
- `PcMonitorHost/Program.cs` - start aplikace
- `PcMonitorHost/MainForm.cs` - hlavni okno, COM, nastaveni, debug tlacitka
- `PcMonitorHost/HardwareMonitorService.cs` - cteni telemetrie z PC
- `PcMonitorHost/SerialPacketFormatter.cs` - skladani packetu `DATA;...`
- `PcMonitorHost/TelemetrySmoother.cs` - vyhlazovani telemetrie
- `Run-PcMonitorHost-Admin.ps1` - spusteni host aplikace jako Administrator
