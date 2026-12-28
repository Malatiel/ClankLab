# ClankLab on Daisy Seed3

[Русский](PEDAL.ru.md)

This specification covers one assembled prototype for an active five-string bass. The pedal should emphasize the attack of a note, let the rest of the note ring cleanly, and make it possible to compare the result with ClankLab for Windows. Once programmed, it should run from its own power supply without a computer or Scarlett interface.

Before ordering a board, audition the effect on the bass, complete the schematic and PCB layout, check the component footprints and obtain an assembly quote. The levels and acceptance criteria below are design targets. Measurements on a physical prototype are still pending.

## Bench firmware

Version 1.9 targets a Daisy Seed3 with an STM32H750 and external analog stages. This binary is specific to the Seed3 hardware. Flashing it to a Focusrite, BOSS or Valeton device is unsupported. The `BOOT_NONE` build starts at address `0x08000000` in internal flash. Writing it can replace the existing bootloader or application. Verify the module revision, power connections and recovery procedure before flashing.

The 1.9 bench build runs the fixed B profile **K5 · Pair + Booster** («K5 · Пара + бустер»). The pickup pair model uses 37 mm spacing, 60% depth and the A string as its reference. Character is 70%, with a +3 dB mid boost at 1.5 kHz. The signal path includes a three-band contour, a 2.8 kHz attack accent with a 32 ms decay, a 5 kHz click accent and output EQ. Drive and cabinet processing are off. The −24 dB output setting also applies in bypass. Audio runs at 48 kHz in blocks of 48 samples. The module LED lights when the effect is active. The D0 button switches software bypass with a smooth transition. External controls, menus and preset switching are outside the scope of this build.

The builds used Arm GNU Toolchain 14.2.Rel1 and libDaisy 9.0.0 for Cortex-M7 with the FPv5-D16 hardware FPU. The application was compiled at `-O2` and the library at `-O3`, using `nano.specs`, `nosys.specs` and the `STM32H750IB_flash.lds` linker script. The comparison build used the same project with `CLANKLAB_CONTOUR=1`, which leaves out the pickup pair and booster. [libDaisy 9.0.0](https://github.com/daisyaudio/libDaisy/releases/tag/v9.0.0)

| Measured size | Contour only | Pair + booster |
| --- | ---: | ---: |
| Internal flash, bytes | 78,264 | 79,448 |
| `.data`, bytes | 904 | 904 |
| `.bss`, bytes | 13,192 | 14,544 |
| Processor object, bytes (included in `.bss`) | 1,504 | 2,856 |

The pair and booster leave 51,624 of 131,072 bytes of internal flash free. Both builds also use 16,384 bytes of `.sram1_bss` and 12 bytes of `.backup_sram`. Peak runtime stack usage is unknown. The pair and booster add 1,184 bytes of flash and 1,352 bytes of static RAM.

The ARM ELF format, vector table and BIN size were checked. The linker marked the flash segment containing ELF initialization arrays as RWX. The file functions named in the `nosys` warnings were absent from the final symbol table. The compiler also warned about possible floating-point instructions in the SDK startup code's `Default_Handler`. Inspection of the compiled handler found none.

The firmware has yet to run on a board. In a debugger, `averageLoad` and `peakLoad` show the average and maximum fraction of the 1 ms block interval spent inside the audio callback since startup. A value of 1 occupies the entire interval. Measure codec service time, interrupt overhead and converter latency separately. Before distributing the binary, check the accompanying license notices for dependencies and runtime libraries.

## Assembly without soldering at home

Request a fully assembled carrier board, including through-hole components, jacks, footswitch, sockets and a Seed3 with headers already soldered. Ask the assembler to verify module orientation, supply rails and test-signal continuity. Keep USB-C, BOOT and RESET accessible. A board on insulating standoffs is sufficient for the first test. Size the enclosure after checking the board dimensions, footswitch travel and clearance for the plugs.

The target is US$80 including shipping, excluding the enclosure. The Seed3 price depends on memory configuration. At US$34.99 for the module, US$45.01 remains for parts, minimum PCB order, assembly setup, through-hole assembly, testing and shipping. Use these figures as the budget for a quote. If the quote exceeds it, check the actual firmware memory map before pricing a module with less memory. [Seed3 pricing](https://daisy.audio/products/seed3)

## Jacks and signal path

| Stage | Proposed circuit | Bench check |
| --- | --- | --- |
| IN, ¼-inch (6.35 mm) TS | Input protection, DC-blocking capacitor, bias at half the analog supply voltage and a buffer with about 1 MΩ input impedance. One candidate is the OPA2192 running from the protected 9 V rail. [OPA2192](https://www.ti.com/product/OPA2192) | Check headroom on both sides of the buffer. With 100 nF and 1 MΩ, the input RC network alone has a calculated cutoff of about 1.6 Hz. |
| PAD | Selectable 0 or −12 dB attenuation after the buffer, followed by level matching to the codec input. | Include the codec input load. A 4 V peak-to-peak input with the −12 dB pad delivers about 1 V peak-to-peak to the codec. A pad after the buffer cannot prevent the buffer itself from clipping. |
| DSP | Read AUDIO IN L, process one mono stream and copy it to AUDIO OUT L and R. Initial sample rate is 48 kHz. | Check the module revision's schematic for the correct termination of the unused right input. |
| OUT, ¼-inch (6.35 mm) TS | Route output L through a separate buffer, a DC-blocking stage and a series resistor of about 100 Ω to the amplifier or interface line input. | Match the bypass level into loads of 10 kΩ or higher. Check cable insertion and operation with PHONES connected. |
| PHONES, stereo TRS | Feed L and R through separate sections of a dual-gang volume control to a TPA6132A2 headphone amplifier. Start with a 5 V supply and −6 dB gain. Mute the output during startup. [TPA6132A2](https://www.ti.com/product/TPA6132A2) | Keep the codec outputs separate and test each channel with its own resistive load. Start listening at minimum volume. The PHONES knob should control headphones independently of OUT. |

The Seed3 uses a TAC5242 stereo codec. The datasheet gives a 3.6 V peak-to-peak audio input range and a 1 V RMS output at 0 dBFS. Set the input gain using the ADC meter. Aim for about 6 dB of digital headroom on the hardest notes. Clipping at the input carries through to the output limiter. [Seed3 datasheet, pp. 4–7](https://daisy.nyc3.cdn.digitaloceanspaces.com/products/seed3/Daisy_Seed3_datasheet.pdf#page=4)

## Module connections

The table uses **physical Seed3 pin numbers**. Check them against the module revision before laying out the board. [Seed3 hardware documentation](https://docs.daisy.audio/hardware/Seed3/) · [Connector diagram](https://daisy.nyc3.cdn.digitaloceanspaces.com/products/seed3/Seed3-Pinout.pdf) · [Pinout table](https://daisy.nyc3.cdn.digitaloceanspaces.com/products/seed3/Seed3_pinout.csv)

| Pin | Signal | Connection |
| --- | --- | --- |
| 1 | D0 / PB12 | Momentary footswitch between D0 and ground. Use the internal pull-up. A press reads logic low. |
| 16, 17 | AUDIO IN L, R | Buffered bass input on pin 16. Pin 17 is reserved. |
| 18, 19 | AUDIO OUT L, R | L feeds OUT and the left headphone channel. R feeds the right headphone channel. |
| 20, 40 | AGND, DGND | Connect both grounds to the supply return on the carrier board as specified on p. 12 of the datasheet. Route supply and headphone return currents away from the input buffer. |
| 21, 38 | +3V3A, +3V3D | Onboard regulator outputs. Use +3V3A as the potentiometer reference. Keep external power supplies off both pins. |
| 22–29 | A0–A7 | Reserved for eight controls on a future revision. |
| 39 | VIN | Supply the module from a protected, filtered rail. The datasheet specifies 4–17 V. |

Use regulated 9 V DC and a 5.5 × 2.1 mm center-negative barrel jack. Provide reverse-polarity and overload protection, filtering and a separate 5 V regulator for the headphone amplifier. Check board current and temperature before selecting the external power supply. USB-C programs the Seed3. The carrier board's analog stages require their own supply. Check for backfeeding with only USB connected.

## Controls

The fixed clean-attack settings and the D0 button are sufficient for the first test. Software bypass keeps the codec in the signal path. Passing audio when the unit has no power would require separate bypass switching.

Eight analog controls are proposed for a future firmware revision. In A0–A7 order they are clank amount, clank frequency, decay, growl, low end, drive, blend and output. For each, connect a linear 10 kΩ potentiometer between +3V3A and ground, and take its wiper to the ADC input through a smoothing network. The specified ADC input range is 0–3.3 V. Provide a separate analog PHONES level control. [Daisy ADC guide](https://docs.daisy.audio/tutorials/_a4_Getting-Started-ADCs/)

## First-prototype acceptance tests

1. **Power up before connecting the bass.** Check for short circuits, verify polarity and measure the supply rails. Use a current-limited supply. Measure output DC offset and transients during power-on, power-off and USB insertion. Leave the headphones disconnected for these tests.
2. **Measure the dry path.** In bypass, inject a test signal at a known level. Measure gain at 31, 80, 250, 1,000, 2,800 and 8,000 Hz. Target a through-path response within 1 dB of the 1 kHz level under the same load. Check both pad positions and measure the onset of clipping separately.
3. **Measure the attack.** Superimpose a short 2.8 kHz burst on a steady 80 Hz sine wave. Under the same conditions, compare the gain with the Windows application over the first 12.5 ms and at 200–300 ms. Repeat with a weaker second burst after 100 ms. Measure the spectrum of an 80 Hz tone with drive at zero and check for sustained buzzing.
4. **Measure latency and processing load.** Capture input and output simultaneously on an oscilloscope or two-channel interface. Measure the delay of a short pulse in bypass and with the effect engaged. The analog input-to-output target is 5 ms or less. Measure the maximum block processing time separately and check for dropouts over 30 minutes. At 48 kHz, 48 samples take 1 ms. End-to-end latency also includes conversion and buffering.
5. **Test headphones and noise.** Test both channels into 32 Ω and 80 Ω dummy loads. Measure noise with the input shorted by a test plug, both with and without USB. Check for clicks when toggling D0. Set PHONES to minimum before listening.
6. **Play the bass.** Compare soft and hard attacks on every string, with fingers and a pick. Compare isolated and repeated attacks at the same fundamental level. Listen for weight on the low B string and check that the attack accent fades as the note rings out.
