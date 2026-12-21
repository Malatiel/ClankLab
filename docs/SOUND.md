# How ClankLab brings out the string attack

[Русская версия](SOUND.ru.md)

ClankLab works with the sound the pickups deliver to the interface. It preserves the fundamental and brings out the upper mids. Version 1.4 used synthesized pulses and resonators. Both have since been removed. When the input contains very little fret noise, boosting frequencies alone cannot recreate the string striking a fret.

## Drop A on Windows 2.6

These are ClankLab voicings inspired by the EQ settings of Punchy Clean and Broken Mids. No audio from the reference plug-in was available for matching. All three use the existing pickup pair, clean booster, 4:1 compressor at −18 dBFS, three bands and adaptive attack. The low band stays out of the drive circuit. Only Drive changes between Punch DI and Punch Clean. The unprocessed take is always available through **Save DI**.

| Preset | Drive | Grunt | 250 Hz | 1 kHz | 5 kHz |
| --- | --- | --- | --- | --- | --- |
| Punch DI | 0% | Flat | −8 dB | +7 dB | −4 dB |
| Punch Clean | 28% | Flat | −8 dB | +7 dB | −4 dB |
| Broken Mid | 46% | Boost | −12 dB | +6 dB | −5 dB |

The table gives graphic EQ settings. Clank at 3.35 kHz and Click at 4 kHz respond to the start of the note before the 5 kHz low-pass. The cabinet is off. The fixed 21 Hz input filter stays active. We left the extra low cut off because a 63 Hz second-order high-pass in ClankLab would attenuate 27.5 Hz by about 14.6 dB.

**A0** models the lowest string tuned to 27.5 Hz at the 37-inch reference scale. The standard **A** still models 55 Hz on a 35.5-inch scale. At 37 mm pickup spacing the A0 delay is 0.716 ms. The choice applies to the whole input, even when playing a different string.

[DropTests](../tests/DropTests.cs) measures the fundamental of separate steady tones at 44.1 kHz and 48 kHz. At a peak input of 0.025, excluding the common output trim, Punch DI and Punch Clean give −0.91 dB at 27.5 Hz and +2.41 dB at 55 Hz. Broken Mid gives −0.40 and +0.37 dB respectively. Loud notes can trigger more compression.

### BlackBox V20 port notes

At 44.1 kHz the A0 delay needs samples 31 and 32 positions back. The current firmware writes before reading in a 32-sample ring. The host test uses 64 floats (256 bytes) and checks the fractional delay against the desktop version at 25, 37 and 65 mm. Keep the existing 16/17 taps for standard A in the legacy preset.

[MonitorTests](../tests/MonitorTests.cs) checks mono processing in 64-sample blocks and tests the output EQ separately with fixed single-precision coefficients. For Punch DI and Punch Clean, use the state-variable form at 65 and 125 Hz to reduce rounding error. The other active bands and the 5 kHz low-pass use biquads. These Windows tests leave the firmware unchanged. The full V20 port, resource usage and hardware performance are unverified.

## Steel Pedal and Steel Phones on Windows 2.5

These are ClankLab settings for a clean attack. Both presets use the pickup pair, clean booster, 20% parallel compression at −21 dB, adaptive three-band processing, Clank at 2.8 kHz and Click at 4.9 kHz. Drive is zero. On the Monitor page **Attack** and **Grunt** shape the treble and bass going into saturation only. The Attack knob on the main page still controls how much the string ring follows each note.

After blending, **Pedal** skips both legacy cabinets. **Headphones** uses one two-way model in their place. Three bell filters shape the response at 90 Hz, 375 Hz and 1.9 kHz. A 7.4 kHz low-pass feeds complementary bands split at 3 kHz. Tweeter starts at 70%. Moving it from 0% to 100% changes 5 kHz by about 8 dB and 80 Hz by less than 0.04 dB. **Original** keeps the previous cabinet routing.

Both presets then apply −3 dB at 250 Hz and +2 dB at 1.5 kHz, followed by the nine-band EQ. The two EQ layouts store separate settings. The nine bell filters have Q 1.4 and a ±12 dB range.

| Hz | 32 | 65 | 125 | 250 | 500 | 1000 | 2000 | 3500 | 5000 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| dB | 0 | +1 | 0 | 0 | −2 | +1 | +2 | +5 | +3 |

At 44.1 kHz, the test adds one rising partial at a time to a sustained 100 Hz tone. These are changes relative to **Pair + Booster** during the first 10 ms of that partial. The result depends on the input.

| Preset | 2.8 kHz | 3.5 kHz | 5 kHz | 10 kHz |
| --- | --- | --- | --- | --- |
| Steel Pedal | +1.91 dB | +5.48 dB | +3.55 dB | −1.10 dB |
| Steel Phones | +2.29 dB | +5.40 dB | +2.65 dB | −9.22 dB |

### BlackBox V20 preparation

[MonitorTests](../tests/MonitorTests.cs) compares mono processing in 64-sample blocks with a continuous render at 44.1 kHz. A separate test checks a fixed output stage using single-precision filters. The eight active EQ filters need 224 bytes for coefficients and state. The headphone model adds 120 bytes. These counts exclude the rest of the signal path, buffers, program code and platform overhead. Both checks run on Windows. The V20 firmware still needs a separate port, build and hardware test.

## Shape on Windows 2.4

The **S** panel adds parallel input compression and output filters to the existing signal path. **Clean Punch** and **Mid Edge** are ClankLab voicings. Both use the pickup pair, clean booster, three bands and adaptive attack. Drive, cabinet and gate are off. No external model or impulse response is required.

| Control | Clean Punch | Mid Edge |
| --- | --- | --- |
| Input compressor threshold and blend | −22 dB, 36% | −21 dB, 20% |
| Low mids | 250 Hz, −3 dB | 325 Hz, −5 dB |
| High mids | 750 Hz, +2 dB | 1,500 Hz, +4 dB |
| Clank and Click | 2,525 and 4,900 Hz | 2,825 and 5,000 Hz |
| High cut | 8,400 Hz | 6,000 Hz |

The recorder and gate detector read the original input. After the pickup pair and booster, a 4:1 compressor follows a copy of the signal with 14 ms attack and 105 ms release. **Comp blend** mixes the two signals before the attack and drive stages. There is no automatic makeup gain. The low-band and Machine compressors retain their own controls.

The two swept bell filters (Q = 1) follow the six fixed EQ bands after mixing. The high-pass and low-pass filters come last before output trim and limiting. Each is a second-order Butterworth filter. Both presets leave the extra low cut off because the existing input path already rolls off below 21 Hz. **Q** bypasses all output EQ and cut filters together. Setting **Comp blend** to zero bypasses the parallel compressor separately.

In the [synthetic test](../tests/ShapeTests.cs) at 48 kHz, Mid Edge measured +3.01 dB at 1.5 kHz and −5.46 dB at 10 kHz relative to Clean Punch on sustained tones. On a weak 2.8 kHz partial over a 100 Hz note, the first 10 ms measured +0.91 dB relative to the original Pair + Booster. Use a recorded DI to compare the same stroke on your own bass.

## Pair + Booster II on Windows 2.3

Press **F6** to hear the two factory presets without editing either slot. **1** selects the original Pair + Booster. **2** selects II. Both have Drive, compression, cabinet and gate off. The output trim is −24 dB on both. For independent renders with matched RMS levels, use **Export → Pair + Booster vs II**.

II shifts the booster mid bell from 1,500 to 1,100 Hz at +3 dB, shifts Clank from 2,800 to 2,400 Hz, and reduces Click from 95% to 85% at 5 kHz. These are ClankLab settings. For background on the role of the midrange in a full mix, see [Adam Getgood on mixing In Solitude, pp. 163–167](https://www.researchgate.net/publication/394366502_04_Adam_%27Nolly%27_Getgood).

**Adaptive attack** on the pickup panel links three changes in the three-band path. Older presets open with it off. Steel Machine retains its own attack path.

1. A separate detector listens to the input before pickup modeling. Its envelope eases the second pickup tap from 60% depth toward 30% during a strong transient. Depth returns toward the knob setting as the note rings out. The 0.4 ms smoothing and the Clank decay control this transition.
2. The upper band feeds the repeat detector described below. A confirmed repeat can reopen Clank and Click while a previous note is still ringing. Legato playing or very short dips can still escape detection.
3. If the fast Click envelope exceeds 5% of the input peak plus 0.0004, the ratio of that threshold to the envelope reduces the extra Click target. The original sound stays in the blend. The detector adds no lookahead, impulse or sample.

On the [first 10 ms test](../tests/VoiceTests.cs) at 48 kHz, II relative to the original measured +2.15 dB at 900 Hz, +0.77 dB at 2 kHz and −1.96 dB at 5 kHz. A sustained 100 Hz tone changed by +0.012 dB. In the [ringing repeat test](../tests/MachineAttackTests.cs), the second 5 kHz burst arrives 75 ms later at a quarter of the first amplitude. Relative to each preset with its accents disabled, the second burst gained 1.59 dB in the original and 6.09 dB in II at zero offset. These are synthetic inputs. The result on an instrument depends on the strings, pickups and playing technique.

## Steel Machine

In ClankLab 2.1.1 for Windows, **Clank** and **Click** take their sound directly from the clean upper band. Increasing **Drive blend** changes the body of the note while both accents stay out of the saturator and cabinet.

Try the same note twice in bypass. On the second stroke, angle the pick slightly toward the body so the string briefly touches the frets. [Nolly explains the technique in URM EP151 at 1:43:03](https://urm.academy/ep151-nolly-getgood-ermin-hamidovic/). He also [describes keeping low frequencies out of the drive and blending the clean bass back in](https://www.notreble.com/buzz/2012/12/20/getting-heavier-an-interview-with-peripherys-adam-nolly-getgood/). Those are useful starting points for the K5. The exact settings for Nolly’s *The Bad Thing* playthrough are unknown.

1. **Input and split.** The optional pickup pair and booster feed a rumble filter and an input compressor. The compressor uses 12 ms attack and 95 ms release. The factory ratio of 4:1 and the low crossover at 300 Hz draw on [Nolly’s studio example](https://www.nailthemix.com/periphery-nolly-getgood-bass-tones-di). Phase-matched fourth-order Linkwitz–Riley filters split the signal at 300 Hz and 1.5 kHz. Each clean band has its own fixed compressor. The low band stays clean throughout.
2. **Attack.** The factory preset runs **Clank** (150% at 3.4 kHz, 20 ms decay) and **Click** (100% at 4.7 kHz) in parallel. To catch a quieter repeat while the previous note rings, a second detector looks for a short dip followed by renewed energy in at least two of three bands. It compares roughly 12 ms of the clean signal with two successive 1.5 ms windows for the dip and rise. This changes the gain of the actual string sound without adding a pulse or sample. [Klapuri’s paper](https://doi.org/10.1109/ICASSP.1999.757494) describes how relative changes in level can reveal note onsets.
3. **Parallel drive.** Brightness shapes the mids and highs before soft saturation. [Players using active pickups](https://www.talkbass.com/threads/darkglass-adam.1492650/page-23) inspired **Pre-drive trim**, which adjusts the level entering the saturator. The drive stage uses four interpolated samples and a triangular decimation filter. A high-pass filter reduces low difference tones in the nonlinear contribution.
4. **8×10 cabinet.** A short symmetric FIR filter approximates the upper roll-off of an [SVT-810E, page 4](https://ampeg.com/data/6/0a020a40928b60e325cf91092/application/pdf/Quick%20Start%20Guide%20-%20English%20.pdf#page=4). Only the drive path passes through this filter. The clean bands and accents are delayed to match it. No external model or cabinet recording is needed.
5. **Blend and output.** The factory preset uses **35% Drive**, **−12 dB Pre-drive trim** and **85% 8×10 cabinet**. **Drive blend** mixes 35% of this path with 65% of the clean mids and highs. The clean low band and attack accents are added separately. The six-band EQ applies +1, −2, −4, +2, +4 and +3 dB from low to high, followed by master trim and limiting. Earlier profiles keep the 4×10 cabinet option. The **F4** comparison is independent of Machine.

The [ADAM manual](https://www.darkglass.com/pages/aggressively-distorting-advanced-machine-manual) and [block diagram on page 4](https://manuals.plus/m/41551597da9f668a567c6f0bfc6cbf742e457b5c10df0b877946f218bf045dc6_optim.pdf#page=4) illustrate the parallel routing. The EQ curve draws on [one player’s Engine 2 settings](https://www.tone3000.com/tones/darkglass-adam-bass-25457). ClankLab uses its own filters, compressor timing and saturation curve.

[MachineTests](../tests/MachineTests.cs) compares the preset with both accents on and off using a short, decaying 5 kHz tone over a sustained 40 Hz note. It measures the first 20 ms separately from the tail. [MachineAttackTests](../tests/MachineAttackTests.cs) checks a quieter second stroke 75 ms later, sustained partials, and isolation from the drive path. The extra detector ignores recurring dips less than 40 ms apart to reduce false accents on a ringing string. The primary detectors continue to respond throughout.

For a listening test, [compare repeated notes with and without the drive path](QUICKSTART.md#try-steel-machine). A custom Machine preset saved in 2.0 keeps its knob positions but uses the new attack processing.

## Why the click spans several frequencies

Brief contact with a fret excites several modes of string vibration at once. In one of the conditions studied by Issanchou and colleagues, a region near 4.5 kHz stood out as energy transferred to higher modes. Energy continued to redistribute for about 90 ms. Both observations are specific to the string and excitation used in that experiment. The frequency and the duration to emphasize in a bass processor can differ. [Issanchou et al.](https://perso.ensta.fr/~doare/files/issanchou_apac2018.pdf#page=5)

String stiffness affects overtone frequencies. A pickup near a vibration node captures less of the corresponding harmonic. The plucking position also matters, so two strings on the same instrument can have different attack spectra. On a K5 with the onboard EQ flat, compare the pickup blend at center with a setting slightly toward the bridge. Use the same fret and plucking force for both. [Study of plucking position](https://www.dafx17.eca.ed.ac.uk/papers/DAFx17_paper_43.pdf#page=2)

## Version 1.9 presets

A is the version 1.8 K5 Contour preset («K5 · Контур»). B places two independently switchable stages before the same processing chain. After input level validation, the dry signal feeds the meter, the overall level detector and bypass. The processed signal passes through the pickup pair (D), the booster (H), a 21 Hz filter, the attack detector and the three-way crossover. Click emphasis, output EQ and the optional cabinet follow. B defaults to drive, compression, gate and cabinet off. The two new stages use filters and a delay tap, with no clipping, tone generation, samples or neural network. At zero mix, the original input passes through the shared output level control and limiter.

### Two pickup positions

The NG3 has slanted FD3n pickups. In a front view of the NG3-5, the centerlines of adjacent pickup housings are approximately 67 pixels apart along the middle string. Frets 12 and 24 are about 410 pixels apart, corresponding to one quarter of that string’s 35.5-inch scale. This gives 67 × 901.7 / (4 × 410) ≈ 36.8 mm. The model uses 37 mm. The photo gives an estimate of housing spacing. The magnetic field width and exact coil positions remain unknown. [Dingwall NG3](https://dingwallguitars.com/bass/ng-adam-nolly-getgood-signature/) · [Front view of the NG3-5](https://dingwallguitars.com/wp-content/uploads/2022/06/R2P-NG3-5-String-Celestial-Blue-Shot-1-4-2200x1467.jpg) · [String scale lengths](https://www.guitarsanctuary.com/dingwall-ng3-adam-nolly-getgood-signature-5-string-in-celestial-blue-with-maple-fretboard/)

In the traveling-wave approximation, wave speed is v = 2Lf₀. The model assigns scales from 37 to 34 inches in equal 0.75-inch steps to B, E, A, D and G and uses the open-string frequencies in standard tuning. For spacing s, the delay at the second pickup position is s/v. On the A string this is 0.373 ms, about 17.9 samples at 48 kHz. Linear interpolation handles fractional samples. The input is a single K5 signal. Selecting a reference string by hand sets one delay for the entire signal.

The pair output is (1 − w)·x(t) + w·x(t − s/v). At 60% depth the second tap has weight w = 0.18. Even at full depth its weight is limited to 0.30 so the comb-filter notches retain some signal. With E as the reference string, calculated notches occur near 3.08 and 5.13 kHz. With A they occur near 1.34, 4.02 and 6.70 kHz, which is why the comparison uses A.

One short delay tap controls the coloration. The model does not separate waves traveling in opposite directions, use a measured FD3n transfer function or apply an inverse filter for the K5. One channel cannot uniquely recover harmonics already canceled at the instrument. For the first comparison, use the bridge pickup alone. [Ibanez K5](https://www.ibanez.com/usa/products/detail/k5_1p_11.html) · [Mohamad, Dixon and Harte on pickup position modeling](https://webspace.eecs.qmul.ac.uk/s.e.dixon/pub/2015/MohamadDixonHarte-DAFx2015-PickupPositionModelling.pdf)

### Clean booster

The Darkglass manual describes the Character blend, a sweepable midrange from 250 to 2500 Hz, and EQ at 80 Hz and 5 kHz. The exact circuit and measured complex frequency response of the pedal remain unverified. A forum discussion of an EQ2 setup suggests 320, 426 and 685 Hz as starting frequencies. ClankLab uses its own gain, Q and choice of boost or cut at each frequency. [Darkglass Harmonic Booster manual](https://www.darkglass.com/en-eu/pages/harmonic-booster-manual) · [EQ2 settings discussion](https://www.talkbass.com/threads/official-darkglass-club-welcome-to-the-darkside.1327076/page-267)

The contour uses cascaded RBJ filters at 320 Hz (−6 dB, Q 1.4), 426 Hz (+2.5 dB, Q 2) and 685 Hz (−4 dB, Q 1.1), followed by a high shelf at 5 kHz (+6 dB). Character blends the contour with the booster input and is set to 70% in B. An adjustable mid band follows (±12 dB, Q 1, set to +3 dB at 1500 Hz in B). H bypasses the entire booster. The main EQ’s 80 Hz and 5 kHz controls remain at the end of the chain. [RBJ filter equations](https://www.w3.org/TR/audio-eq-cookbook/)

### Measurements

At 48 kHz the two new stages together change steady-state levels at 60, 320 and 6000 Hz by −0.11, −3.87 and +1.60 dB respectively. A separate full-chain test added one component of amplitude 0.00632 and rise time 2 ms to a 100 Hz sine wave of amplitude 0.2. Over the first 10 ms, measured with a Hann window, B relative to A yielded +1.32 dB at 2.8 kHz, −2.54 dB at 4 kHz, +1.74 dB at 5 kHz and +2.56 dB at 5.5 kHz. These figures characterize the algorithm on a test signal. Similarity to an individual NG3 would require measurements of that instrument.

## Version 1.8 presets

A selects the version 1.7 K5 Click preset («K5 · Щелчок»). B, K5 Contour, uses the same fourteen knob settings, including drive off and master output at −24 dB. The three-band path and output EQ are enabled. The cabinet defaults to off. To hear the crossover on its own, turn off B’s EQ. Turn it back on before testing the cabinet separately. Older user presets load with all three new blocks off.

### Signal path in B

1. After the subsonic high-pass filter, the signal splits at 180 Hz and 1.5 kHz. At each fourth-order Linkwitz–Riley crossover the two outputs sum in phase. An extra all-pass filter on the low band reproduces the phase shift of the second crossover. In three-band mode the dry portion receives the same phase compensation. At zero mix or in full bypass, the original input goes through the output level control and limiter. [Rane’s LR4 description](https://www.ranecommercial.com/legacy/note160.html) · [Crypta phase compensation](https://github.com/basilica-audio/Crypta/blob/eae56603082a4236165bf9de83711089819b4d88/src/dsp/PhaseAlignFilter.h)
2. Low and Compression act on the lowest band. Growl emphasizes the mid band around 980 Hz. In the high band Brightness controls a broad emphasis at 2.2 kHz. The adjustable Clank filter (Q 1.1) adds its output to this band, with gain driven by the input attack detector. A retains the previous Brightness branch with its two Sallen–Key filters. Enabling Drive in B sends the mid and high bands into the drive stage.
3. After the blend comes the dynamic Click EQ from 1.7, then the main six-band EQ and the cabinet. FX Solo isolates the dynamic Clank contribution, the high part of Drive and the Click contribution before the main EQ and cabinet.
4. The Microtubes X Ultra manual gives the EQ frequencies. Obsidian-B7000 also applies a separate EQ after blending. ClankLab uses the Audio EQ Cookbook formulas. The 80 Hz and 5 kHz bands are shelves and the four mid bands have Q 1. At 80, 250, 500, 1500, 3000 and 5000 Hz the ClankLab preset uses 0, 0, −2, +2, +2 and +1 dB respectively. Reducing Mix scales down both the EQ and cabinet depth in proportion. [Microtubes X Ultra manual](https://www.darkglass.com/en-int/pages/microtubes-x-ultra-manual) · [Obsidian-B7000 signal path](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/src/dsp/PedalChain.h#L588-L618) · [Audio EQ Cookbook](https://www.w3.org/TR/audio-eq-cookbook/)
5. The 4×10 cabinet approximates the combined coloration of speakers and horn with nine filters, using published resonances of a Crypta model as a reference. Shelves limit the low and high ends, and the approximation omits reflections. The control varies the depth of the correction in dB. This headphone voicing uses no recordings, external plugins or IR files. Its response is an approximation of a cabinet and cannot guarantee an exact match to a particular cabinet, instrument or pedal. [Crypta cabinet resonances](https://github.com/basilica-audio/Crypta/blob/eae56603082a4236165bf9de83711089819b4d88/resources/irs/manifest.json#L130-L172)

### Version 1.8 measurements

In StudioTests, eight high-frequency components rise and decay over a sustained 100 Hz tone. In the first 20 ms, the summed energy at 4, 4.5, 5 and 5.6 kHz in B exceeds A by 4.69 dB at a sample rate of 44.1 kHz and by 4.67 dB at 48 kHz. A separate steady-state test uses a 6 kHz tone sampled at 48 kHz. Relative to bypass, A gives −3.89 dB and B gives +2.53 dB. These are separate synthetic tests. The level and timbre of a real bass depend on its spectrum. [StudioTests](../tests/StudioTests.cs)

OutputStageTests checks each band’s response, EQ bypass, cabinet coloration and smooth transitions. At five sample rates the neutral crossover sum must deviate from 0 dB by less than 0.001 dB at the test frequencies. The graph in the app shows the target frequencies of the two attack filters, and the click meter displays the applied gain. Neither is an instrument spectrum analyzer. [OutputStageTests](../tests/OutputStageTests.cs)

## Version 1.7 signal path with the three-way crossover off

- **Core tone.** A clean component of the bass remains in the output. Low and Compression control the low band. Growl emphasizes the mids.
- **Clank.** A detector tracks changes in level in the selected band. Clank sets the amount of emphasis, Clank Frequency sets its center, Attack sets the amount of dynamic gain and Decay sets the release time. The previous maximum corresponds to 100%. Version 1.6 raised the upper limit to 150%.
- **Brightness.** A parallel branch cuts lows and boosts the upper mids before saturation. Two Sallen–Key low-pass filters then smooth the highs. Brightness controls the level of this broad contribution. At 0% Drive, nonlinear processing is off.
- **Blend.** The core tone, clank and brightness with optional drive are summed. Threshold controls the gate on that sum, and Mix blends it with the original input.
- **Click.** A dynamic EQ boosts the blended signal. Its detector reads the clean input separately, after subsonic filtering. A high-pass filter at 3.3 kHz and a band-pass filter with Q 2.3 feed fast and slow envelopes with time constants of 0.75 and 10 ms. These detect rising high-frequency energy. The contribution of the overall input peak to the threshold was reduced by a factor of five. Gain rises with a time constant of 0.25 ms and falls with a time constant of 11 ms. About 5% of the added gain remains 33 ms after triggering stops. Each new fret contact can renew the emphasis. These settings were tuned on test signals.
- **Output.** FX Solo lets you hear the Click EQ contribution, the dynamic part of Clank and the high end of Drive. The Click EQ itself continues to receive the full mix. Output gain and peak limiting remain active in bypass. Zero Mix, zero Click and full bypass all disable click emphasis.

## Why processing order matters

At 5 kHz one period lasts 0.2 ms. Offsetting two equal copies of that sine wave by 0.1 ms makes them cancel when summed. Filter phase shift varies with frequency. In version 1.6 at 4 kHz, phase in the main blend differed from that of the separate return by about 125° on the test signal. Reordering two cascaded linear filters within one branch cannot correct that difference.

In version 1.7 the main signal and the input to the band-pass return come from the same point after blending. For a band-pass filter H with unity gain at its center frequency, Re(H) = |H|². With a fixed gain g ≥ 0 this gives |1 + gH|² = 1 + (2g + g²)|H|² ≥ 1. Engaging the correction at fixed gain therefore cannot introduce a dip. Short attacks with time-varying gain need separate measurements. The EQ requires neither lookahead nor an extra delay block. Any pre-existing notch in the input can still be heard. [Unity-gain band-pass response](https://www.w3.org/TR/audio-eq-cookbook/)

The cyan indicator shows peak gain at the center frequency before the output limiter, calculated from the EQ coefficient. The actual level at that frequency depends on the string spectrum.

## Historical A/B comparison for version 1.7

| Control | A · K5 Metal («K5 · Металл») | B · K5 Click («K5 · Щелчок») |
|---|---:|---:|
| Growl | 25% | 85% |
| Clank at 2800 Hz | 100% | 140% |
| Clank decay | 42 ms | 32 ms |
| Click at 5000 Hz | 0% | 95% |

The other settings are identical. Attack is at 100%, Brightness at 85%, Low at 0 dB, Drive and Compression at zero, Mix at 100%, Gate off and output at −24 dB. The K5 Flat preset («K5 · Ровно») remains on the menu. Use bypass for comparison with the clean input.

In SplitAttack at 48 kHz on a steady tone, B relative to A gave +3.03 dB at 800 Hz, +2.37 dB at 1 kHz, −0.09 dB at 80 Hz and −0.45 dB at 160 Hz.

To isolate Click in B, the test compares 95% with 0% while holding all other controls fixed. A high-frequency component 30 dB below a 100 Hz tone of amplitude 0.2 rises over 2 ms and decays exponentially with a 10 ms time constant. At a sample rate of 48 kHz, a Hann window measures the amplitude at the test frequency over the first 10 ms. The window is used only for the measurement.

| Input frequency | Click in 1.6 | Click in 1.7 |
|---|---:|---:|
| 4 kHz | −1.3 dB | +7.4 dB |
| 4.5 kHz | −0.5 dB | +9.5 dB |
| 5 kHz | +2.9 dB | +10.5 dB |
| 5.5 kHz | +5.1 dB | +9.6 dB |
| 6 kHz | +5.5 dB | +8.0 dB |

ClickResponse also tests a weaker component, a rise time of 5 ms and other sample rates. With several simultaneous components, ClickMix measures a gain of 8.14 dB in the 4–6 kHz range over the first 20 ms. These are synthetic inputs. Measurements on an actual K5 may differ.

## Circuit references and design choices

The B7K manual lists EQ frequencies of 1, 3 and 5 kHz. The Softube Transient Shaper manual describes how to emphasize a short attack in the high band alone. ClankLab’s separate Click detector, its settings and its interaction with Clank were developed for this project. They describe the software’s behavior rather than circuitry established for the analog pedal. [B7K manual](https://www.darkglass.com/pages/microtubes-b7k-manual) · [Softube Transient Shaper manual](https://www.softube.com/user-manuals/transient-shaper)

On the B7K Ultra, Attack and Grunt change the amount of treble and bass entering the drive stage. Blend mixes the processed signal with the clean signal. In ClankLab the Attack control sets the dynamic response of the selected band. [Darkglass B7K Ultra manual](https://www.darkglass.com/en-int/pages/microtubes-b7k-ultra-manual)

The Aion FX Maelstrom schematic shows the order of EQ, gain and clipping in its B3K adaptation with an additional Era control. Using its component values for a B7K would require separate evidence. [Aion FX Maelstrom schematic](https://aionfx.com/app/files/docs/maelstrom_documentation.pdf)

Revision `d829cf45` of the open-source Obsidian-B7000 project documents the stage order, component values for the two output filters and the assumptions made in reconstructing the Attack switch. The values near 10.7 and 3.3 kHz refer to individual model stages. They describe only a part of the complete pedal response. ClankLab implements its own simplified processing without using source code from that project. [Stage order](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/src/dsp/PedalChain.h) · [Output filter values](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/src/dsp/SallenKeyLPF.h) · [Attack switch assumptions](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/src/dsp/TrebleAttack.h)

The Darkglass Tone Capsule and Dingwall NG specifications give 2.8 kHz as an upper-mid reference. The Ibanez K5 has different pickups, scale length and EQ. Start with the bass EQ flat and tune the frequency by ear. An exact match to a particular instrument or pedal would require measurements of that unit. [Darkglass Tone Capsule](https://www.darkglass.com/en-gb/products/tone-capsule) · [Dingwall NG](https://dingwallguitars.com/bass/ng-adam-nolly-getgood-signature/) · [Ibanez K5](https://www.ibanez.com/eu/products/detail/k5_1p_11.html)

## Checking the calculations

The difference between Boost and Flat in the independent model’s test table was fitted with a first-order filter with a zero at 1564 Hz and a pole at 3836 Hz. The 36 Hz low cutoff comes from an estimate for the wide-band Grunt setting in that model. These values characterize the model. The response of a production B7K has not been measured here. [Boost and Flat response table](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/tests/TrebleAttackTest.cpp#L34-L46) · [Grunt stage](https://github.com/tehguitarist/Obsidian-B7000/blob/d829cf45efa8d00c547b1ac4ba40c34296e01f88/src/dsp/Clipper.h)

The coefficients of each Sallen–Key low-pass stage are calculated from the resistor and capacitor values, using a bilinear transform at four times the sample rate. The first stage uses 10 and 22 kΩ resistors and two 1 nF capacitors. The second uses 22 and 47 kΩ resistors and 2.2 and 1 nF capacitors in the feedback and grounded positions, respectively. A frequency response test checks the combined response of this return branch at five points from 500 Hz to 10 kHz. [AttackTests](../tests/AttackTests.cs)

The 440 Hz filter before attack extraction, the low cut at 1 kHz on the return, the dynamics, the blend levels and the optional soft saturation are ClankLab design choices. At zero Drive the saturation stage is bypassed.

On a synthetic input at 48 kHz consisting of an 80 Hz fundamental and a decaying 2.8 kHz component, A gave +13.43 dB relative to bypass on that component during the first 12.5 ms. A weaker repeat attack gave +13.60 dB. The steady-state level of the fundamental changed by −0.12 dB. The test normalizes the output to unity gain. The result on an instrument depends on the string spectrum and playing technique.
