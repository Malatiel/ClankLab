# ClankLab 1.9 for M-VAVE BlackBox

English · [Русский](README.ru.md)

This build is ready for bench testing on the **original M-VAVE BlackBox running factory firmware V20**. It replaces the factory firmware with OpenPocket and adds two ClankLab bass profiles. ClankLab processes the instrument input at 44.1 kHz. OpenPocket provides the display, preset selection, master volume and audio drivers.

## Comparing the three presets

| Display number | Preset | What you hear |
| --- | --- | --- |
| 25 | CLANK DRY | The input through the same digital path. Use this as the reference level. |
| 26 | CLANK A | The midrange contour and attack processing from version 1.8. Start here if you preferred A on the desktop. |
| 27 | CLANK B | The same contour with the pickup-pair model and booster frequency response from version 1.9. |

The footswitches step through adjacent presets. On the PLAY screen, press HOME to open the preset list. With empty preset storage, the pedal starts on 27. If you have saved OpenPocket presets, they take precedence over the factory defaults and the pedal recalls the last saved slot.

Each of the three factory presets uses only the EQ block. The internal amp, cab, drive, noise gate, reverb and NAM processing are off. ClankLab brings out the high frequencies already present in the string attack, without mixing in samples or synthesizing a click.

## Rehearsal setup

**Ibanez K5 → BlackBox INPUT → BlackBox main OUT → BOSS Bass OverDrive INPUT → noise gate → bass head instrument INPUT → cabinet.**

Use standard ¼-inch instrument cables from the bass through the pedals to the amp input. Connect the head’s speaker output to a passive cabinet with a speaker cable and check that the head supports the cabinet’s impedance.

Start with a clean amp channel, set the head and the BlackBox master volume low, and bypass the BOSS and the noise gate. Play the same phrase on 25 and 26, then on 26 and 27. Keep the same master volume throughout the comparison. Turn on the BOSS, then raise the gate threshold just enough to silence the noise between notes. If quiet notes lose their attack or tail, lower the threshold.

## Checking your pedal

Confirm the model and installed factory firmware on the unit or in the factory editor. Case colour and a retailer’s listing do not establish which firmware is installed. This build targets BlackBox V20. V22 and V23 use an incompatible flash layout. If the version or update history is unknown, identify the unit before installing.

Before installation, export any presets you want to keep with the factory editor and save the official `.fwsc` package identified as `BlackBox_020`. With a working pedal, step 3 of the OpenPocket installer can restore V20 over USB after checking the package identity, size (700,436 bytes) and SHA-256. [Stock package check](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/docs/pxpkg.js#L60-L75)

The release archive contains `firmware/BlackBox_942.fwsc` and the matching `firmware/manifest.json` for the local OpenPocket installer. The identifier 942 is shared by stock OpenPocket v42 and this build. Use the SHA-256 in the verification report to distinguish the images. The public installation page uses its own firmware manifest. To install ClankLab, use a local copy of the installer **with the version check from PR #35** and the supplied `firmware/` directory.

The build has been tested offline. First boot, actual output level, input-to-output latency, DSP timing margin on hard attacks and dropout-free playback still need to be checked on the pedal before rehearsal.

## Reproducing the build

1. Start with OpenPocket v42 at commit `995c84b5df53aace5d83478e66e85b37d0fa4372`. PR #35 adds the layout check in commit `e240c143ae5da1f029664e4e3d89cb66a01a1c82`, based on that exact v42 commit. Use the revision with the guard for the build and its matching page for the local installer. [OpenPocket v42](https://github.com/isod89/openpocket/tree/995c84b5df53aace5d83478e66e85b37d0fa4372) · [Compatibility check](https://github.com/isod89/openpocket/pull/35)
2. At the root of that checkout, run `git apply --whitespace=error` followed by the path to `openpocket-clanklab.patch`. Copy `clanklab_bb.c` and `clanklab_bb.h` into its `engine/` directory. The patch updates the EQ catalogue, audio block processing, factory preset slots and the build’s source list.
3. On Linux x86-64, use JieLi PI32v2 Clang 4.0.1 from `jieli-linux-toolchains-20260730.1.tar.xz`. The archive SHA-256 is `a1545cddbc451a06bac43eb5cd96d831470c42a97c5c0b1f98879a20fc7647bd`, as pinned by OpenPocket. [Vendor download](https://pkgman.jieliapp.com/s/linux-toolchain) · [Checksum in OpenPocket](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/firmware/setup.sh)
4. In a fresh build tree, run `JIELI_TOOLCHAIN=/path/to/toolchain sh firmware/build.sh`, leaving the BLE and OP_CHANNEL test options unset. The script recreates its own build directory. It compiles the DSP for `-target pi32v2 -mcpu=r3 -mfprev1 -O2`. For this release, compilation, linking and packaging were also run in separate stages in empty directories. The control build used the same configuration without the ClankLab patch. The resulting BlackBox package is in `docs/firmware/`.

The application processes 64-frame blocks within each 128-frame I²S interrupt. At 44.1 kHz the available processing time per interrupt is 2.90 ms. Measuring total analogue input-to-output latency requires a physical unit. ClankLab keeps state for one mono stream. The port compensates for the desktop output trim of −24 dB so CLANK DRY matches the pedal with EQ bypassed. The actual output voltage depends on the analogue output stage and the master volume.

## Source and licences

`openpocket-clanklab.patch` includes excerpts of OpenPocket v42 source code licensed under **GPL-3.0-only**. The upstream `NOTICE.md` lists components with their own licences. The firmware archive includes the relevant notices and licence texts. These cover the OpenPocket material used by the BlackBox port. The OpenPocket patch is covered by the [included GPL text](licenses/GPL-3.0.txt) and [upstream notices](licenses/OpenPocket-NOTICE.md). [OpenPocket v42 licence](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/LICENSE) · [OpenPocket v42 notices](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/NOTICE.md)
