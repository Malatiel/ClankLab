# ClankLab 2.6.0 for M-VAVE BlackBox

English · [Русский](README.ru.md)

**Experimental firmware for the original M-VAVE BlackBox with factory V20 only.** It replaces the factory firmware with OpenPocket v42 and seven ClankLab presets. First boot, levels, latency and reliable playback on the pedal still need hardware testing.

The [BlackBox 2.6.0 pre-release](https://github.com/Malatiel/ClankLab/releases/tag/blackbox-v2.6.0) includes firmware, matching source and SHA-256 checksums. Slots 25–27 keep the sounds from 1.9. Slots 28–31 add four new presets.

## Choosing a sound

For an **Ibanez K5 in Drop A with a BOSS Bass OverDrive**, start on **29 · PUNCH DI**. To hear the internal drive instead, bypass the BOSS and step to 30 or 31.

| Display | Preset | ClankLab Drive | What to listen for |
| --- | --- | --- | --- |
| 25 | CLANK DRY | Off | Dry reference through the pedal's digital path. |
| 26 | CLANK A | Off | Contour with a focused midrange and string attack. |
| 27 | CLANK B | Off | Pair + Booster adds the pickup-pair model and clean booster to the contour. |
| 28 | STEEL PEDAL | Off | Adaptive attack, parallel compression and a brighter upper midrange. |
| 29 | PUNCH DI | 0% | Drop A pickup model, compression and EQ before an external overdrive. |
| 30 | PUNCH CLEAN | 28% | The Punch DI voicing with light parallel saturation. |
| 31 | BROKEN MID | 46% | Stronger drive, Grunt Boost and a deeper cut at 250 Hz. |

Slots 29–31 use **A0 at 27.5 Hz** to set the modeled pickup delay. Tune the bass to Drop A yourself. The model leaves pitch unchanged. The low band stays out of the drive circuit. Only the mids and highs feed the saturation in 30 and 31.

Use the footswitches to step through adjacent slots, or press HOME on the PLAY screen for the list. **Empty storage starts on 27.** OpenPocket recalls the last saved slot when a valid save exists. A saved preset takes precedence over the factory sound in that slot, including 28–31. Back it up before restoring a slot to its factory setting. Slots 1–24 and 32–52 retain their OpenPocket defaults.

The original OpenPocket EQ types and the three ClankLab 1.9 types keep their numeric IDs. The new types bring the total from six to ten. If your MIDI controller sends **EQ type CC** messages, check those mappings again. OpenPocket scales CC values across the available types. Preset numbers remain the same.

## What changes from Windows

ClankLab runs one mono stream at 44.1 kHz. Each factory sound uses only the OpenPocket EQ block. The ClankLab settings are fixed, including the drive in 30 and 31. The separate OpenPocket drive, amp, cabinet, gate, reverb and NAM blocks start off. Selecting a stock EQ type in that block replaces the ClankLab sound.

The pedal has no ClankLab DI recorder, WAV export or Windows preset editor. Steel Phones and its tweeter control stay on Windows. The port uses fixed coefficients and single-precision processing, so compare the sound at matched levels. It compensates for the Windows −24 dB output trim to bring CLANK DRY to the EQ bypass level. Actual output depends on the analogue stage and Master.

## V20 checklist before installation

1. Confirm the original BlackBox model and factory V20 on the pedal or in its factory editor. **Do not install on V22 or V23.** Their flash layout differs. If the version or update history is uncertain, stop here. Case colour and a retailer's listing are insufficient.
2. Export the presets you want to keep. Save the official factory `.fwsc` package identified as `BlackBox_020`. On a working pedal, step 3 of the OpenPocket installer checks the package identity, size and SHA-256 before restoring V20 over USB. Recovery depends on the pedal still communicating over USB. [Stock package check](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/docs/pxpkg.js#L60-L75)
3. Check both 2.6.0 archives against `ClankLab-2.6.0-BlackBox-V20-SHA256SUMS.txt`. Use `ClankLab-2.6.0-BlackBox-V20.zip` for the firmware and `ClankLab-2.6.0-BlackBox-V20-source.zip` for the integrated source tree.
4. Use the **local OpenPocket v42 installer with the compatibility check from [PR #35](https://github.com/isod89/openpocket/pull/35)**. Keep the supplied `firmware/BlackBox_942.fwsc` and `firmware/manifest.json` together in the installer's `firmware/` directory. Stock OpenPocket v42 also uses identifier 942. The public installation page uses its own manifest. Stop if the version check fails or the files do not match.

## First check before rehearsal

**Ibanez K5 → BlackBox INPUT → BlackBox main OUT → BOSS Bass OverDrive → noise gate → bass head instrument INPUT → cabinet**

1. Start with low BlackBox Master and amp volume, a clean amp channel, and the BOSS and gate bypassed. Confirm the expected preset names. Play the same phrase on 25 and 29. Listen for clipping on the low A and check quiet notes.
2. Compare 29, 30 and 31 at the same Master setting. Check for dropouts, sudden level changes and switching noise on hard attacks. If the sound breaks up on 25, check input level before judging the drive.
3. Return to 29 and enable the BOSS. Match its engaged level to bypass. Raise the gate threshold only enough to quiet the gaps. Lower it if quiet notes or tails disappear.

Use instrument cables up to the head's input. Connect the head's speaker output to a compatible passive cabinet with a speaker cable. Follow the head's impedance requirements.

## Offline results for 2.6.0

The application occupies 370,128 of 581,564 bytes. The linker reports 11,384 bytes free in main RAM and 9,560 in the RAM code window. OpenPocket's separate engine pool has just 40 bytes free, as in 1.9. ClankLab uses one shared 8,656-byte state in main RAM. The build moves 5,244 bytes of frequently executed DSP code into the RAM code window. A fresh build from the source ZIP reproduced the firmware byte for byte.

The host tests cover the seven slots, all 49 ordered switching combinations, invalid samples and recovery after overload. The same synthetic riff through Windows and the isolated C processor gave at least 103.9 dB of signal to numerical error. This measures software agreement only. With OpenPocket's DC filters and limiter included, the 27.5 Hz component in slots 29–31 was about 0.22 dB quieter on that fixture. Hard peaks in 26–28 reached the engine's soft limiter, most noticeably in 28. Reduce the signal feeding the pedal if the attack sounds flattened. Master comes after that limiter.

Watch the DSP indicator on the pedal while playing hard and switching presets. Check especially 30 and 31, where the drive runs at four times the sample rate. A red exclamation mark indicates a late block. Check for dropouts and unexpected bypass before using the build live.

## Reproducing the build

1. The 2.6.0 source archive already includes the ClankLab changes. With that archive, skip to step 3. To start from upstream, use [OpenPocket v42](https://github.com/isod89/openpocket/tree/995c84b5df53aace5d83478e66e85b37d0fa4372) at `995c84b5df53aace5d83478e66e85b37d0fa4372` with the PR #35 compatibility check at `e240c143ae5da1f029664e4e3d89cb66a01a1c82`. Use the matching installer page.
2. From the root of that upstream checkout run `git apply --whitespace=error` followed by the path to `openpocket-clanklab.patch`. Copy `clanklab_bb.c` and `clanklab_bb.h` into `engine/`.
3. On Linux x86-64 use JieLi PI32v2 Clang 4.0.1 from `jieli-linux-toolchains-20260730.1.tar.xz`. OpenPocket pins the archive SHA-256 to `a1545cddbc451a06bac43eb5cd96d831470c42a97c5c0b1f98879a20fc7647bd`. [Vendor download](https://pkgman.jieliapp.com/s/linux-toolchain) · [Checksum in OpenPocket](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/firmware/setup.sh)
4. In a fresh build tree run `JIELI_TOOLCHAIN=/path/to/toolchain sh firmware/build.sh`, leaving the BLE and OP_CHANNEL test options unset. The script recreates its build directory, compiles the DSP for `-target pi32v2 -mcpu=r3 -mfprev1 -O2` and writes the package to `docs/firmware/`.

The engine processes 64-frame blocks within each 128-frame I²S interrupt. At 44.1 kHz the processing budget per interrupt is 2.90 ms. End-to-end latency and the remaining DSP time on hard attacks require measurements on a physical pedal.

## Source and licences

`openpocket-clanklab.patch` includes excerpts of OpenPocket v42 source code licensed under **GPL-3.0-only**. The upstream `NOTICE.md` lists components with their own licences. The firmware archive includes the relevant notices and licence texts. These cover the OpenPocket material used by the BlackBox port. The OpenPocket patch is covered by the [included GPL text](licenses/GPL-3.0.txt) and [upstream notices](licenses/OpenPocket-NOTICE.md). [OpenPocket v42 licence](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/LICENSE) · [OpenPocket v42 notices](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/NOTICE.md)
