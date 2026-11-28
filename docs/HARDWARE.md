# Sega SG-1000 hardware notes

## Scope and provenance

The baseline is the original Japanese NTSC SG-1000. The target initially contained a 49,152-byte Super Uwol image and no source tree or Git repository. No parent AGENTS.md was present on the Windows drive. The sibling MasterSystem directory was absent. ReaColeco was on commit 700b33f53e3601a2981f82069c6631a410aab722 and had local edits, including graphics and sound files. Z80, TMS9928A-family video, and WinMM output were adapted from the local working tree. The copied CPU regression tests run independently of ColecoVision. The desktop follows the REA WinForms and nearest-neighbour rendering conventions. The Coleco BIOS, memory map, keypad handling, and NMI wiring are specific to that console. No sibling source paths or firmware are needed to build or run Sega SG-1000.

## Hardware and independent comparisons

| Area | Evidence and implementation |
| --- | --- |
| CPU memory | Sega board schematics and MAME place cartridge memory at 0000–BFFF and 1 KiB RAM at C000–C3FF with mirroring through FFFF. Execution starts at 0000 from the cartridge. Sega SG-1000 maps flat 48 KiB images linearly. Short power-of-two images repeat. Other short images map linearly with FF beyond the file. The short-image convention assumes ordinary ROM wiring and has not been checked across every physical cartridge board. |
| Ports | Sega's I/O schematic and the 74LS257 controller multiplexers support PSG writes at 40–7F, VDP data and control/status at even and odd addresses in 80–BF, and controller reads at even and odd addresses in C0–FF. MAME's SG-1000 driver agrees on VDP and PSG alias ranges but exposes controllers through DC–DF in its shared peripheral mapping. Sega SG-1000 follows the base-console schematic for controller mirrors. |
| Controller bits | The even port returns active-low player 1 up, down, left, right, button 1 and button 2 at bits 0–5. Player 2 up and down use bits 6–7. The odd port returns player 2 left, right and both buttons at bits 0–3. Undriven upper bits read high in Sega SG-1000. |
| Interrupts | MAME connects VDP to IRQ0 and Pause to NMI. The VDP interrupt follows the conjunction of the VBlank flag and register 1 interrupt enable, including enabling interrupts after VBlank is pending. Reading status clears VBlank and deasserts the line. Pause triggers an NMI on the press transition. A held key does not repeat it. |
| VDP | TI sections 2.1 and 2.2 describe CPU transfers, data prefetch, auto-increment, display tables and sprite flags. Sega SG-1000 has eight registers and 16 KiB of VRAM with 14-bit address wrap. The control latch resets on a VRAM or status access. It renders the standard Graphics I, Graphics II, Text and Multicolour modes. MAME's TMS9918A code was compared for sprite priority, transparent-pattern coincidence, the fifth-sprite latch and overflow suppression while the VBlank flag is pending. Sega SG-1000 renders only the first four sprites on a scanline and tracks collision separately from drawing priority. |
| Timing and PSG | The NTSC clock derives from 10.738635 MHz divided by three. Video advances 228 CPU clocks per line across 262 lines. The PSG uses a divide-by-16 clock, three tone channels, four attenuation controls and the SN76489A noise implementation. MAME's SN76489A model uses feedback insertion at bit 16, white-noise taps at bits 2 and 3, and a fixed or tone-2-derived noise period. Sega SG-1000 generates 44.1 kHz PCM from CPU cycles. CPU bus access and scanline events use instruction-level timing. Analog filtering, sub-instruction timing, and undocumented mixed VDP modes were not verified. |

The WIN32 desktop uses elapsed time to schedule completed emulated frames. The PSG pitch and CPU-to-VDP ratio follow the emulated clock. During a long desktop stall, the frame scheduler limits catch-up so the machine does not process an unbounded backlog.

## Cartridge boundaries

The baseline supports raw unbanked images up to 48 KiB. No BIOS is required. The MAME software list identifies Othello and Hei Bai Qi cart RAM, The Castle cart RAM, Dahjee Type A and B expansion boards, BASIC and Link World expansion configurations, and Terebi Oekaki tablet hardware. Sega SG-1000 identifies exact corresponding raw SHA-1 entries from that list and reports the unsupported configuration before loading. It also rejects empty and oversized inputs. Unlisted raw images carry no board metadata. Unsupported hardware cannot be reliably inferred from the size or filename of an unknown image. PAL, SC-3000 peripherals, expansion keyboards, specialized cartridge hardware, and external video are outside the baseline.

## References

- [Enri's Sega SG-1000 board and cartridge schematics](http://cmpslv3.stars.ne.jp/Sg1000/EnrSG.htm)
- [SG-1000 controller schematic walkthrough](https://nicole.express/2023/neo-geo-eat-your-heart-out.html)
- [Texas Instruments TMS9918A, TMS9928A and TMS9929A data manual, November 1982](https://www.bitsavers.org/components/ti/TMS9900/TMS9918A_TMS9928A_TMS9929A_Video_Display_Processors_Data_Manual_Nov82.pdf)
- [MAME SG-1000 driver](https://github.com/mamedev/mame/blob/dc524e15acfddf13d94455a0c59e7a8ae36ee228/src/mame/sega/sg1000.cpp)
- [MAME TMS9918A implementation](https://github.com/mamedev/mame/blob/dc524e15acfddf13d94455a0c59e7a8ae36ee228/src/devices/video/tms9928a.cpp)
- [MAME SN76489A implementation](https://github.com/mamedev/mame/blob/dc524e15acfddf13d94455a0c59e7a8ae36ee228/src/devices/sound/sn76496.cpp)
- [MAME SG-1000 cartridge software list](https://github.com/mamedev/mame/blob/dc524e15acfddf13d94455a0c59e7a8ae36ee228/hash/sg1000.xml)

The MAME cross-check was source inspection. Sega SG-1000 was exercised separately using automated tests and the local cartridge. No live MAME execution comparison was performed.