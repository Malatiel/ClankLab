# ClankLab

English · [Русский](README.ru.md)

ClankLab brings out the metallic attack of a bass string. The default A/B pair keeps drive off so you can use your own overdrive. **Contour** shapes the attack and midrange. **Pair + Booster** adds a pickup-pair model and clean booster EQ. On Windows, **Steel Machine** lets you blend in drive while keeping the low end and pick attack clean.

Download the Windows app or the BlackBox V20 firmware package from [Releases](https://github.com/Malatiel/ClankLab/releases). For the optional pickup comparison, get **Dingwall Bridge v7.1.1** separately from the author. [Allomorph Preamp Soapbar Bass on TONE3000](https://www.tone3000.com/tones/allomorph-preamp-soapbar-bass-91725) · [Exact model file](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/tone3000/packs/34in_preamp_soapbar/nam/Dingwall%20Bridge%20v7.1.1.nam)

| Platform | What you can try |
| --- | --- |
| Windows x64 · .NET Framework 4.8 | The standalone app (2.1.1) monitors one audio interface input through headphones. Browser and system playback follow their usual routes. |
| M-VAVE BlackBox · factory V20 | The 1.9 firmware port uses OpenPocket v42. The image builds reproducibly, and its audio path has been tested on a PC. Playback, latency and headroom still need a test on a physical pedal. [BlackBox guide](firmware/blackbox/README.md) |

## Play through the Windows app

1. Turn the headphone level down. On a third-generation Scarlett Solo, plug the bass into input 2 and the headphones into the interface. Enable **INST** and turn **Direct Monitor** off so you hear the processed signal.
2. Launch `ClankLab-2.1.1.exe` or build `ClankLab.exe` from source. Press **F2**, select **Focusrite USB ASIO**, input **2** and a **128-sample** buffer. Apply the settings and press **Start**. Audio monitoring starts on demand.
3. On an Ibanez K5, start with the bridge pickup and neutral onboard EQ. Compare **A · K5 · Contour** and **B · K5 · Pair + Booster**. Pluck the same note again after switching slots. Both factory presets have compression and drive off and use a −24 dB desktop output trim.

English is the default interface language. Use the language button in the main window or press **F3** to switch between English and Russian. ClankLab remembers the choice.

![ClankLab pickup and booster controls with preset B selected](docs/windows.png)

| Control | Action |
| --- | --- |
| Space · L · Esc | Toggle bypass, solo the effect contribution, or stop monitoring |
| P · D · H | Open the pickup and booster page, toggle the pickup pair, or toggle the booster |
| E · T · Q | Switch between the attack and EQ pages, toggle the three-band split, or toggle the six-band output EQ |

The EQ page also includes a 4×10 cabinet control. Turning off both the pickup pair and the booster in the factory B preset gives you the A processing path. [Quick start and troubleshooting](docs/QUICKSTART.md) · [Signal path, measurements and references](docs/SOUND.md)

## Steel Machine on Windows

Select **K5 · Contour** in A and **K5 · Steel Machine** in B. Bypass any external overdrive and noise gate. Play several notes on the same string, briefly muting it between strokes. Machine looks for a fresh attack after a short dip in the clean input. The **Clank** and **Click** accents come from the clean signal and bypass the drive and 8×10 cabinet. No NAM file or cabinet recording is required. BlackBox firmware 1.9 retains its original profiles.

![Steel Machine controls](docs/machine.png)

The Machine page opens automatically. If another page is visible, press **M**. Turn **Drive blend** from **35%** to **0%** to hear the clean bands and attack accents on their own. Double-click the knob to restore the preset. **Mix** on the Attack page controls the entire effect. **Shift+M** toggles the Machine signal path within the current preset. [Signal flow and listening tests](docs/SOUND.md#steel-machine)

## Compare Contour with Dingwall Bridge on Windows

ClankLab 2.1.1 plays the A2-Lite part of your own **Dingwall Bridge v7.1.1** file at the model’s native 48 kHz. Allomorph trained this profile on simulated signals from a 34-inch active dual-soapbar bass and a solo Dingwall FD3 bridge pickup. [How Allomorph trains the model](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/README.md)

Center the pickup blend on the K5, set the onboard EQ flat and turn the bass volume fully up. Press **F4** and select the model if prompted. Play a short phrase, then press **M** to match B’s level to A. Press **1** for factory **K5 · Contour** and **2** for **Dingwall Bridge**. **Space** lets you hear the clean input. **F4** returns to the preset editor. [Listening instructions](docs/QUICKSTART.md#compare-contour-with-the-allomorph-model)

## Switch between Contour and Dingwall Bridge on BlackBox V20

The BlackBox 1.9 release includes the firmware ZIP and a separate matching source ZIP. The factory presets are **25 · CLANK DRY** (clean reference), **26 · CLANK A** (Contour) and **27 · CLANK B** (Pair + Booster). Follow the V20 installation and backup instructions before using the package. [BlackBox guide](firmware/blackbox/README.md)

1. In the OpenPocket v42 editor, open **Models → Add .nam files** and load your own Dingwall Bridge file into a free user model slot.
2. Select preset **27**. Turn off its ClankLab EQ block and enable **AMP**. Set the amp type to **NAM**, choose the imported slot under **MODEL**, and leave the other blocks off. Start with the NAM gain and tone controls at noon. Match the preset’s output level to preset 26 and save preset 27.
3. Use the footswitches to step between **26 · Contour** and **27 · Dingwall Bridge**. OpenPocket runs the 48 kHz profile at 44.1 kHz, shifting its frequency response about 8% lower than in the Windows app. Firmware and model compatibility have been checked offline. Listening and footswitch timing still need a test on a physical V20. [OpenPocket model guide](https://github.com/isod89/openpocket/blob/995c84b5df53aace5d83478e66e85b37d0fa4372/docs/NAM.md)

## Build and test on Windows

From the repository root, run the following in PowerShell on 64-bit Windows with .NET Framework 4.8 installed.

```powershell
.\build.ps1 -Test
```

To include your personal model in the tests, run `.\build.ps1 -Test -NamModelPath "path\to\Dingwall Bridge.nam"` with the path to your copy. To open the comparison at startup, place that copy at `%LOCALAPPDATA%\ClankLab\Models\Dingwall Bridge.nam` and launch `ClankLab-2.1.1.exe --compare`.

The build produces `bin\ClankLab.exe` using the Framework64 C# compiler, with warnings treated as errors. Use `-OutDir` for the application directory, `-Scratch` for a test directory, and `-Preview` to render the interface. The tests use synthetic signals to check the DSP, A/B presets, peak limiting, ASIO and MME routing, and the interface. Listening tests and end-to-end latency measurements require a connected interface.
