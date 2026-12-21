# ClankLab

English · [Русский](README.ru.md)

ClankLab is a real-time bass guitar effects processor for modern metal. It brings out the metallic clank at the start of each note while keeping the low end clean. The attack comes from your strings, with no added clicks or samples.

**[Download 2.6.0 for Windows x64](https://github.com/Malatiel/ClankLab/releases/download/windows-v2.6.0/ClankLab-2.6.0-Windows-x64.zip)** · [Release notes and checksums](https://github.com/Malatiel/ClankLab/releases/tag/windows-v2.6.0) · [Experimental BlackBox V20 firmware](#blackbox-v20)

The standalone app runs on Windows x64 with .NET Framework 4.8. Connect your bass through **ASIO** or **Windows MME**. The three presets below work without a DAW, plug-ins or downloaded models. They were tuned on an Ibanez K5 and can be used with other basses.

| Start with | What to listen for |
| --- | --- |
| **A · K5 · Contour** | A sharper attack and more pronounced mids. Drive is off. |
| **B · K5 · Pair + Booster** | A modeled pickup pair and clean booster EQ add definition to the mids. Start here if you use your own overdrive. |
| **K5 · Steel Machine** | Parallel distortion on the mids and highs. The low band and attack stay clean. Windows only. |

## Drop A in Windows 2.6

ClankLab 2.6 includes 18 factory presets. Three are voiced for the low A on a five-string bass. **Punch DI** shapes your signal for an external overdrive with internal Drive at 0%. **Punch Clean** adds light drive to the same signal. **Broken Mid** uses stronger saturation and a deeper cut at 250 Hz. The older **Clean Punch** is still available.

Record a clean take with **R** or open a mono WAV. Loop the selected riff with **F5** and switch between A and B. **Export → Pair + Booster → Punch DI → Punch Clean → Broken Mid** renders four factory tones in a single WAV at matched RMS levels. **Save DI** keeps the original unprocessed recording.

All three start in **Pedal** mode with the cabinet off. Press **P** to see the **A0** pickup reference at 27.5 Hz. It sets the modeled pickup delay and leaves the pitch unchanged. [Drop A measurements and BlackBox notes](docs/SOUND.md)

![ClankLab 2.6.0 with Punch Clean and the A0 reference on the EQ page](docs/drop.png)

## Compare the Steel outputs

Loop a clean bass take with **F5**. Load **K5 · Pair + Booster** in A and **K5 · Steel Phones** in B. For a second comparison, load **K5 · Steel Pedal** in A. The two Steel presets share the same attack, compression and EQ at zero Drive. Only the cabinet changes.

Press **C** for output settings. **Headphones** uses a two-way cabinet with adjustable Tweeter. **Pedal** bypasses the virtual cabinets for a real amp and cab. **Original** restores the preset's previous cabinet controls. The audio device stays the same. Press **E** to open the EQ and select **6** or **9** bands.

**Export → Mid Edge → Steel Pedal → Steel Phones** renders one WAV at matched RMS levels using factory settings. The clean recording and both live slots stay intact. The [BlackBox 2.6.0 build](#blackbox-v20) includes Steel Pedal in slot 28. Mid Edge and Steel Phones remain Windows-only. [Signal path and measurements](docs/SOUND.md)

![ClankLab 2.6.0 with Steel Phones selected and the Monitor panel open](docs/monitor.png)

## Compare Clean Punch and Mid Edge

Loop a clean recording with **F5**. Select **A** and load **K5 · Clean Punch** for a rounder attack. Select **B** and load **K5 · Mid Edge** for a more pronounced metallic attack. Both leave Drive and the cabinet off. Press **S** to adjust parallel compression, midrange and cut filters. [Signal path and settings](docs/SOUND.md)

**Export → Pair + Booster → Clean Punch → Mid Edge** renders the selected passage three times in one WAV with matched RMS levels. It uses factory settings and leaves your A/B slots intact.

## Compare Pair + Booster and Pair + Booster II

On a fresh install, slot B starts with the original **K5 · Pair + Booster**. You can compare both versions on the same recorded performance.

1. Start audio and select **B · K5 · Pair + Booster**. Press **R** to record the clean input while hearing B. Press **R** again to finish, then **Save DI** to keep the full take. If you already have a clean riff, use **Open WAV**.
2. Drag across the waveform to select a passage and press **F5** to loop it. Press **F6** to compare the two factory presets.
3. Press **1** for the original or **2** for **Pair + Booster II**. The loop keeps playing. Listen for the softer stroke after a hard note and the ring as it fades. **Space** toggles the dry reference. **F6** returns to your A/B slots with your edits intact.

Both presets keep Drive at 0%. II shifts the booster mids to 1.1 kHz and Clank to 2.4 kHz. Its adaptive mode reduces the pickup pair’s effect during the attack, helps bring out repeated notes and tames sharp highs.

**Export → Pair + Booster vs II** creates one RMS-matched WAV with the original first, a half-second pause, then II. You can also export the current preset or the existing four-track **Demo set**. [Recording and export guide](docs/QUICKSTART.md#record-a-clean-riff-and-try-different-presets)

![ClankLab 2.6.0 looping a test signal through Pair + Booster](docs/windows.png)

## First session on Windows

1. Run `ClankLab.exe` from your build or the versioned EXE from the unpacked download. Press **F3** to switch between English and Russian. Monitoring stays off until you press **Start**.
2. Turn down the headphone volume. Connect your bass to an instrument input and plug in your headphones. Turn off direct monitoring so you hear only the app.
3. Press **F2** and choose your device and the mono input connected to the bass (**1** or **2**). For ASIO, start with a **128-sample** buffer. For Windows MME, select your headphone output as well. Click **Apply**, then **Start**.
4. Play a few hard notes. Aim for peaks around **−12 to −6 dBFS** on the input meter. If you see **INPUT CLIPPING**, reduce the input gain on your device. Then raise the headphone volume gradually.

ClankLab processes only the selected input. Browser and system audio stay outside the effect. If ASIO prevents other apps from playing, try **Windows MME** in **F2**. It usually adds latency. [Setup and troubleshooting](docs/QUICKSTART.md)

### Compare the clean presets

Set the EQ flat and use the bridge pickup if available. Play a short riff in **B**, click **A** and play it again with the same picking position. Press **Space** to hear the clean input with the output trim and limiter still active. Press **Space** again to leave bypass.

Both factory presets use **0% Drive**, no compression and **−24 dB** output trim. Switch back to **B**. Press **D** to switch off the pickup pair, then **H** to switch off the booster. You should now hear the same sound as A. Press both keys again to restore B.

**Click A or B to switch.** **A → B** and **B → A** overwrite the other slot. Use **Ctrl+S** to save edits before loading another preset or closing the app.

| Key | Action |
| --- | --- |
| **P** | Open the pickup and booster controls |
| **E** | Switch between Attack and Equalizer |
| **6 / 9** | Choose the EQ layout on the Equalizer page |
| **Q** | Toggle the selected EQ, swept mids and cut filters |
| **S / C** | Open Shape or Monitor |
| **R / F5** | Record the clean input or loop a take |
| **T** | Toggle the three-band split outside Steel Machine |
| **L** | Solo the attack accents and the high end of the drive |
| **Esc** | Stop monitoring |

## Steel Machine on Windows

Bypass any external overdrive and noise gate. Select **K5 · Contour** in A and **K5 · Steel Machine** in B. Play four notes on one string, muting briefly between strokes. Let the last note ring. Listen for a new metallic attack on each stroke and a smooth sustain.

![Steel Machine with 35% parallel drive blend and the 8×10 cabinet on the drive path](docs/machine.png)

The Machine panel opens automatically. Press **M** to return to it from another panel. Turn **Drive blend** from **35%** to **0%** to hear the clean bands and attack alone. Double-click the knob to restore **35%**. The drive and 8×10 cabinet affect only the parallel path above 300 Hz.

**Shift+M** toggles the Machine signal path. **Mix** on the Attack page blends the dry and processed signals before the output EQ. For bypass, use **Space**. [Signal path, measurements and references](docs/SOUND.md#steel-machine)

## Optional Dingwall Bridge comparison

The Windows **F4** comparison accepts one specific NAM file, **Dingwall Bridge v7.1.1** from Allomorph. [Get the exact file from the author](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/tone3000/packs/34in_preamp_soapbar/nam/Dingwall%20Bridge%20v7.1.1.nam) · [Model pack on TONE3000](https://www.tone3000.com/tones/allomorph-preamp-soapbar-bass-91725)

Allomorph trained this profile on simulated signals from a 34-inch active bass with two soapbar pickups and a solo Dingwall FD3 bridge pickup. ClankLab runs the A2-Lite model at its native 48 kHz. [How Allomorph trains the model](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/README.md)

1. For a bass with two pickups, start with an even blend. Set the EQ flat, turn the bass volume up fully and check input gain again.
2. Press **F4** and select the file if prompted. With monitoring on, play a short phrase and press **M** to match B’s level to A.
3. Press **1** for factory **K5 · Contour**, **2** for **Dingwall Bridge** or **Space** for bypass. **F4** returns to your editable presets. [Listening guide](docs/QUICKSTART.md#compare-contour-with-the-allomorph-model)

## BlackBox V20

**Experimental firmware for the original M-VAVE BlackBox with factory V20 only.** Version 2.6.0 adds Steel Pedal, Punch DI, Punch Clean and Broken Mid in slots 28–31. Start with **29 · PUNCH DI** before an external overdrive. First boot, levels, latency and playback still need testing on hardware. Do not install on V22, V23 or a unit of unknown version.

[Read the compatibility and backup guide](firmware/blackbox/README.md) before installing. Use the local OpenPocket v42 installer with the version check from PR #35. The [BlackBox 2.6.0 pre-release](https://github.com/Malatiel/ClankLab/releases/tag/blackbox-v2.6.0) includes separate firmware and source archives with SHA-256 checksums.

Testing on a BlackBox V20? Share first-boot results, audio observations, or
problems in the [BlackBox V20 testing and feedback discussion](https://github.com/Malatiel/ClankLab/discussions/1).

Use the footswitches to compare **25 · CLANK DRY** (clean reference), **26 · CLANK A** (Contour) and **27 · CLANK B** (Pair + Booster).

<details>
<summary>Optional Dingwall Bridge setup in OpenPocket</summary>

1. In the OpenPocket v42 editor, use **Models → Add .nam files** to load your own Dingwall Bridge file into an unused model slot.
2. Choose a separate preset you can overwrite. Saving to **27** would replace Pair + Booster in that slot. Enable only **AMP**, select **NAM** and set **MODEL** to the imported slot.
3. Start with gain and tone at noon. Match the level to preset 26 and save the new preset. OpenPocket runs the 48 kHz model at 44.1 kHz, shifting its frequency response about 8% lower than on Windows. [OpenPocket model guide](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/docs/NAM.md)

</details>

## Build and test on Windows

From the repository root, run the following in PowerShell on 64-bit Windows with .NET Framework 4.8 installed.

```powershell
.\build.ps1 -Test
```

To include your personal model in the tests, run `.\build.ps1 -Test -NamModelPath "path\to\Dingwall Bridge.nam"` with the path to your copy. To open the comparison at startup, place that copy at `%LOCALAPPDATA%\ClankLab\Models\Dingwall Bridge.nam` and launch `ClankLab.exe --compare`.

The build produces `bin\ClankLab.exe` using the Framework64 C# compiler, with warnings treated as errors. Use `-OutDir` for the application directory, `-Scratch` for a test directory, and `-Preview` to render the interface. The tests use synthetic signals to check the DSP, A/B presets, peak limiting, ASIO and MME routing, and the interface. Listening tests and end-to-end latency measurements require a connected interface.

[Licensing for Windows, BlackBox firmware and the optional model](LICENSE.md)
