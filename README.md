<div align="center">

# ReaSG-1000

### Sega SG-1000 Emulator for Windows

Play original Japanese NTSC Sega SG-1000 cartridges on Windows. Built in C# with .NET 8.

**Windows x64 | Version 1.0.0 | BJ Studios**

[**Download EXE**](https://github.com/ScientificBrad/ReaSG-1000/releases/latest/download/Sega.SG-1000.exe) · [**Portable ZIP**](https://github.com/ScientificBrad/ReaSG-1000/releases/latest/download/ReaSG-v1.0.0-win-x64.zip) · [**All releases**](https://github.com/ScientificBrad/ReaSG-1000/releases)

![Super Uwol running in the emulator](docs/assets/super-uwol.png)

</div>

## Play

1. Download and run the standalone EXE, or extract the portable ZIP and run **Sega SG-1000.exe**.
2. Drag in an `.sg` cartridge or choose **File > Open**. Raw `.bin` images can also be opened.
3. Use the controls below. The standalone build includes the .NET runtime. No BIOS or cartridge images are included.

| Input | Player 1 | Player 2 |
| --- | --- | --- |
| Move | Arrow keys | W, A, S, D |
| Buttons 1 and 2 | Z and X | F and G |
| Console Pause | P | |

## Emulated hardware

| Component | Support |
| --- | --- |
| CPU | Z80 at approximately 3.58 MHz with maskable VDP interrupts and a Pause NMI |
| Video | TMS9918A-family VDP with 16 KiB VRAM, 256 x 192 output, four display modes and sprite flags |
| Audio | SN76489A tone and noise channels, with 44.1 kHz PCM output |
| Cartridges | Standard unbanked ROMs up to 48 KiB |

**Validation:** 27 automated tests pass. Super Uwol reached its first playable room with keyboard controls, jumping and coin collection. See [hardware notes](docs/HARDWARE.md) and [validation results](docs/VALIDATION.md) for details and compatibility limits. PAL systems and special cartridge hardware fall outside this release.

## Build from source

With the .NET 8 SDK on Windows, run:

```powershell
dotnet test 'Sega SG-1000.sln' -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-release.ps1
```

The build script publishes a self-contained Windows x64 executable named **Sega SG-1000.exe**.
