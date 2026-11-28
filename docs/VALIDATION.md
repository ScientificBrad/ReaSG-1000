# Sega SG-1000 release validation

Windows x64, .NET SDK 8.0.427. Final executable is `D:\Emulation\Production\SG-1000\Sega SG-1000.exe`. It is a self-contained single-file publish. The publish directory contains only Sega SG-1000.exe.

SHA-256 `F928DCB3700A0153F280C512D44C3F3C379C856BEAA58E932A2FE1E51A5E1CF0`.

## Automated tests

`dotnet test Sega SG-1000.sln -c Release` passed 27 tests, with 0 failures and 0 skipped. This includes 16 reused Z80 regression tests and 11 SG-1000 hardware tests. The release test log is under `D:\Emulation\Archives\ReaSG-validation\pre-rename\release.trx`.

The first PSG test run exposed a sampling error when advancing many cycles at once. The fix commits PCM samples as the internal clock advances. The corrected build passed both volume and noise waveform assertions.

## Cartridge inventory and play

The initial validation used `mojon-twins--super-uwol.sg` (49,152 bytes, local homebrew by The Mojon Twins). The cartridge SHA-256 is `6585FE9B66BB24875C7A971782CE3C602E15E44B68C229993F1082192F7121C7`. A temporary .bin copy exercised a quoted command-line path with spaces. Flicky and Star Jacker were absent from the local inventory.

Super Uwol progressed from title to player selection, then room selection and the first playable room. Windows keyboard presses exercised left, right, Z and X. Captures show player movement, jumping onto a platform, enemy and coin sprites, and score and coin counts advancing. The gameplay capture is `D:\Emulation\Archives\ReaSG-validation\pre-rename\ReaSG-Super-Uwol.png`. A scrolling title and commercial cartridge play remain untested.

A 1,800-frame core replay produced 1,324,627 samples, including 935,214 nonzero samples. Separately, the published executable opened an unmuted Windows render session on Speakers (Sound Blaster Z SE). The peak meter for that process reached 0.40043. Physical speaker playback was not listened to remotely.

## Desktop verification

- Idle startup opened a black viewport with the expected cartridge prompt. There was no startup picker or Explorer window.
- Quoted .sg and .bin paths loaded on the command line. The original release executable loaded an .sg through File > Open, including replacing a running .bin copy.
- A Windows OLE file drag into the viewport returned Copy, loaded the cartridge and changed the window title. A separate automated drag reload did not deliver a drop. File > Open subsequently verified replacement. All loading paths instantiate fresh machine state through the same method.
- The original release build exited with code 0 from both idle startup and the successful viewport drop smoke test.

Build from this directory with `powershell -ExecutionPolicy Bypass -File .\build-release.ps1`. Hardware scope, limitations, and references are in HARDWARE.md.

The renamed release passed 27 Release tests. Windows reported Sega SG-1000 as the product name, and the running cartridge window displayed the new name. Prior release evidence is archived under D:\Emulation\Archives\ReaSG-validation\pre-rename.
