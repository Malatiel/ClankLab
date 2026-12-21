# First session with ClankLab 2.6.0

[Русский](<Первый запуск.txt>)

Use the instrument input on your audio interface. ClankLab supports ASIO and Windows MME on 64-bit Windows. The application opens in English by default. Press **F3** or use the language control on the main panel to switch between English and Russian.

## Connect the bass

1. Turn the headphone volume down. Plug the headphones into your interface’s headphone output and the bass directly into an instrument input. Set the bass EQ flat and start on the bridge pickup for ClankLab's built-in presets. For the separate Allomorph comparison, center the pickup blend on the K5 and turn the bass volume fully up.
2. Select **INST** or **Hi-Z** if available and turn off direct monitoring. If you hear two copies of the bass, turn off input monitoring in other applications. Stop any previous version of ClankLab.
3. Open `ClankLab-2.6.0.exe` (or `ClankLab.exe` if you built it from source). Press **F2** for Audio («Аудио»). Choose your ASIO driver and the mono input connected to your bass. Start with **128 samples**. For Windows MME, also select the headphone output. Click **Apply** («Применить»), then **Start** («Старт»). ASIO uses the interface's current sample rate.
4. Play a few hard notes. Set the input gain so that the loudest peaks reach roughly **−12 to −6 dBFS** on the input meter. If the indicator turns red, reduce gain on the interface. Raise the headphone volume gradually. Input clipping is already present when the signal reaches the output limiter. Set listening volume at the headphone output.

## Record a clean riff and try different presets

1. Connect the bass directly to the instrument input. Bypass external pedals, including the noise gate. Anything before that input becomes part of the recording.
2. With audio running, select **B · K5 · Pair + Booster**. Leave **Bypass** and **Solo FX** off. Press **R** to record. Play 10–15 seconds, leave a little silence on both ends and press **R** again. The limit is 60 seconds. You hear the current preset while the recorder captures only the selected input before processing.
3. Click **Save DI** to save the complete take as a mono 32-bit float WAV. The take stays in memory until you save or discard it. If you see **CLIP**, turn down the input gain and record again.
4. Drag across the waveform to select the section to loop and export. Double-click to reset. Press **F5** to loop it. Switch between **A** and **B**, adjust a knob or choose another preset. **F6** opens and closes the **Pair + Booster I/II** comparison. **Space** toggles the dry reference. Press **F5** again to return to live input. **Esc** stops all monitoring and keeps the recording in memory.

**Open WAV** accepts mono 16/24-bit PCM or 32-bit float WAV up to 60 seconds at 32–192 kHz. Loop playback needs a running audio device at the same sample rate and at least 50 ms of audio. You can export with monitoring off. The app never uploads takes.

## Compare Punch DI, Punch Clean and Broken Mid

1. In the editor, press **F5** to loop the riff. Load **K5 · Pair + Booster** in **A** as a reference. In **B**, try each new preset in turn. Press **A** and **B** to switch.
2. **K5 · Punch DI** shapes the tone for an external overdrive pedal with **Drive** at **0%**. **K5 · Punch Clean** adds light saturation. **K5 · Broken Mid** has more drive. The earlier **K5 · Clean Punch** is still available separately.
3. All three open the nine-band EQ and use the standard three-band split in **Pedal** mode. Cabinet simulation is off. Press **S** to check the 5 kHz high cut. The extra low cut is off.
4. Press **P** to check **String**. The three presets use **A0** for the fifth string in Drop A (27.5 Hz). **A** is the regular 55 Hz string. This manual setting controls the delay between the two modeled pickups. ClankLab leaves pitch unchanged and does not detect the string automatically.

## Compare Steel Pedal and Steel Phones

1. In the editor, loop the selected riff with **F5**. Load **K5 · Steel Pedal** in **A** and **K5 · Steel Phones** in **B**. Switch with **A** and **B**. Both use the same processing with **Drive** at **0%**. Only the cabinet changes.
2. The **Monitor** panel opens automatically. Press **C** to reopen it. **Pedal** bypasses cabinet simulation for a real bass cabinet. **Headphones** uses a two-way cabinet model. Lower **Tweeter** from 70% to 0% to hear the woofer alone. **Original** keeps the preset’s usual cabinet settings. These modes leave audio routing unchanged.
3. **Attack** and **Grunt** on Monitor shape the highs and lows going into distortion. You hear them only with **Drive** above 0% and the drive signal mixed in. For clean attack, leave Drive at zero.
4. Press **E** for **Equalizer**, then **6** or **9** to choose the band count. Each layout keeps its own settings.

## Compare Clean Punch and Mid Edge

1. Start a loop with **F5**. Leave **F6** comparison mode if it is active. Select **A** and choose **K5 · Clean Punch** from the preset menu. Select **B** and choose **K5 · Mid Edge**. Switch with **A** and **B**. The arrow button copies the current slot over the other one.
2. Press **S** to open Shape. **Comp blend** adjusts the parallel input compressor. Start at 0% and raise it to hear the sustained part of the note settle behind the attack. **Q** toggles the selected EQ, both swept mids and the cut filters together. Compression stays active.
3. Use **Export → Pair + Booster → Clean Punch → Mid Edge** to compare all three factory sounds at matched RMS levels in one WAV. The gap between versions is half a second. Choose **Current preset WAV** to capture your edits instead.

## Compare Pair + Booster and Pair + Booster II

1. Loop a passage with a loud note followed by a softer one. Press **F6**. Both factory presets have **Drive** at **0%**.
2. Press **1** for the original **Pair + Booster** and **2** for **Pair + Booster II**. Switching keeps the loop position. Listen for a distinct attack on the second note and check whether the end of the first note sounds too sharp. Use **Space** to check the clean recording.
3. Press **F6** again to return to the editor. Your A/B slots and edits are intact. To edit II, save any changes in the current slot with **Ctrl+S** before choosing **K5 · Pair + Booster II** from the preset menu.

II sets the booster mids to **1,100 Hz at +3 dB**, Clank to **2,400 Hz** and Click to **85% at 5,000 Hz**. On the **Pickups & booster** panel, toggle **Adaptive attack** with **Shift+P** while the same passage loops. In three-band mode it reduces the contribution of the second pickup position at the start of a note, helps quieter repeated notes stand out and tames sharp clicks.

## Export the selected passage

- **Export → Pair + Booster → Punch DI → Punch Clean → Broken Mid** saves the same riff through all four factory presets in one WAV, with matched RMS levels and half-second gaps. Use **Save DI** for the unprocessed recording.
- **Export → Mid Edge → Steel Pedal → Steel Phones** renders the same riff through the three factory presets in order, in one WAV with matched RMS levels and half-second gaps.
- **Export → Pair + Booster vs II** creates one WAV. You hear the original factory preset, half a second of silence, then II on the same passage. The export matches their RMS levels. Turn down the player before listening as the file can be louder than the monitor. Perceived loudness can still differ.
- **Export → Current preset WAV** renders your edits and output trim. Bypass and Solo FX only affect monitoring. Return to the editor with **F6** from the pair comparison or **F4** from the NAM comparison to export an edited preset.
- **Export → Demo set** keeps the original four versions. Choose a parent folder. A new subfolder holds four RMS-matched copies (Dry, Contour, Pair + Booster, Steel Machine) and **05-Comparison.wav** with the four in sequence, separated by half a second. This uses factory settings. **Save DI** always preserves the original level and full length.

## Try Steel Machine

1. Keep the physical overdrive and gate off. In the regular editor, select slot A and choose **K5 · Contour** from the preset menu. Select B and choose **K5 · Steel Machine**. Loading a preset replaces unsaved edits in the selected slot. Use **Ctrl+S** first if you need to keep them.
2. Press **Space** to bypass the effect and play the same note four times. Briefly mute the string between strokes and let the last note ring. Try angling the pick slightly toward the body so the string briefly touches the frets. Listen for the short metallic sound at the start of each note.
3. Leave bypass and repeat the phrase in A and B at similar loudness. In B, listen for a fresh attack after each short dip in level. Check that the last note sustains without a string of extra clicks.
4. The Machine page opens automatically. If another page is visible, press **M**. Turn **Drive blend** to **0%**. The clean bands and both attack accents remain audible. Double-click the knob to restore the preset value. Now turn **Drive** to zero to hear the brightness and cabinet without saturation. Double-click **Drive** to restore it.
5. **Shift+M** toggles the Machine signal path while keeping the other settings. **T** changes the crossover only outside Machine. In the separate NAM comparison, **M** still matches levels.

## Compare Contour with the Allomorph model

1. Press **F4**. If the file picker opens, select your separately obtained copy of **Dingwall Bridge v7.1.1.nam** from Allomorph’s `34in_preamp_soapbar` pack. This comparison accepts that specific export and runs its A2-Lite tier. The author simulated a 34-inch active bass with both pickups blended for the training input and a solo Dingwall FD3 bridge pickup for the target. [Author’s model file](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/tone3000/packs/34in_preamp_soapbar/nam/Dingwall%20Bridge%20v7.1.1.nam) · [Instrument setup](https://www.tone3000.com/tones/allomorph-preamp-soapbar-bass-91725)
2. With audio running, play a short phrase that includes a few hard notes, then press **M**. ClankLab measures both paths from the same input and adjusts the level of B. If it asks for more signal, play several more notes and press **M** again.
3. Press **1** for factory **K5 · Contour** and **2** for **Dingwall Bridge**. Repeat the same riff with the same picking position, first with fingers and then with a pick. Listen for the metallic click at the start of the note and the weight of the low B as it rings. Keep the pickup blend and interface gain fixed for both paths.
4. **Space** toggles the clean input. **F4** returns to the preset editor, where A and B are your regular editable slots. This listening test runs entirely on Windows.

## Compare Contour with Pair + Booster

1. Select **K5 · Contour** («K5 · Контур») in A and **K5 · Pair + Booster** («K5 · Пара + бустер») in B. These are the defaults on a fresh install. If you just tried Steel Machine, reload Pair + Booster in B first. Both presets have drive and compression off and output at −24 dB. **Space** toggles bypass, keeping the output level and limiter active. The earlier **K5 · Click** («K5 · Щелчок») remains in the preset list.
2. Play one note in B. Click **A** and play the same note with the same force. Try both fingers and a pick, then check the low B string. Listen for the click to fade while the note sustains. To switch slots, press the **A** and **B** buttons. **A → B** or **B → A** copies the current settings over the other slot.
3. To hear the click control's contribution, select **B** and open the Attack («Атака») tab. Right-click the blue Click («Щелчок») knob, enter **0** and play the same note. Double-click the knob to return to the preset's 95%. If the attack sounds harsh, try 60%. Its frequency can be set independently of clank, from 4,000 to 6,000 Hz.
4. Watch the blue Click meter on the right as each note starts. It shows the peak EQ boost in dB at the center of the click band. If the meter stays still, check that B is selected, bypass is off and Mix («Смесь») is at 100%. Compare 5,000 and 4,500 Hz at the same clank setting. If the meter moves but the click is weak, listen in bypass to hear where string-to-fret contact comes through best. Try edging the pickup balance towards the bridge.
5. The orange marker on the graph sets the clank frequency. Start at 2,800 Hz. Decay («Спад») controls how quickly the clank fades. With Adaptive attack enabled, it also sets how quickly pickup depth returns. Growl («Рык») brings out the midrange near 1 kHz. In B, press **L** and temporarily set Clank («Лязг») to **0%**. With drive off, the solo signal contains only the contribution of the click EQ. Keep the listening volume steady in solo. Double-click Clank to restore its preset value, then press **L** again.

## Hear the pickup pair and booster separately

1. In B, select the **Pickups & booster** tab. The model starts with 60% depth, 37 mm spacing and the A string as its reference. Try it on the A string first. The selected reference string shapes the whole input, regardless of which string you play.
2. Press **D** to leave only the booster ahead of Contour. Press **H** to switch off the booster as well. Once the previous attack decays, the result should match A. Press **D** again to hear the pickup pair alone, then **H** to restore the full B profile.
3. For fuller mids, turn down Character («Характер»). If the pair softens the click too much, reduce Depth («Глубина»). String («Струна») sets the frequencies of the peaks and dips in the pickup model. Compare E and A with your picking hand in the same position. Double-click a knob to restore its preset value.
4. **E** opens Equalizer, **C** opens Monitor, **Q** toggles EQ and **T** toggles the band split. Leave the cabinet off for the first comparison. For a softer top end, lower the 5 kHz EQ band or the Click knob. These sounds are built into ClankLab and require no external sound banks.

## Controls and saving

Drag a knob up or down. Hold **Shift** for fine adjustment or use the wheel to change its value by one step. Right-click to enter a number. Double-click to restore the value from the preset.

Use **Tab** and **Shift+Tab** to select a knob and the arrow keys to change its value. **F1** opens help, **F2** opens audio settings, **F3** switches language and **Esc** stops audio.

**A → B** and **B → A** overwrite the other slot with the current settings. The two slots are temporary. Before closing, use **Ctrl+S** and save the sound under a name of your choice.

ClankLab 2.6.0 saves settings to `%LOCALAPPDATA%\ClankLab\settings-2.6.xml`. On first use it imports settings from 2.5 if available, then looks for 2.4, 2.3, 2.0 and older versions if needed. Previous presets remain available and the old files stay intact.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| The bass stays audible after **Stop** («Стоп»). | Turn off Direct Monitor on the interface and input monitoring in other applications. |
| No input signal. | Check the selected input, the cable, the bass volume, the battery in the active bass and Windows microphone access for desktop apps. |
| Pair + Booster sounds distorted. | Check **Drive** on the Attack page. It also works when Machine is off. Double-click it to restore **0%** in the factory preset. If **INPUT CLIPPING** appears, turn down the input gain on the interface. Lowering Output cannot repair an overloaded input. |
| The ASIO driver is missing. | Connect the interface and reopen Audio. Check the manufacturer’s ASIO driver for your model. |
| The sound crackles even in bypass. | Check the input for clipping, close other applications using the interface and try 256 samples. After starting audio, read the actual buffer size at the top of the window. |
| Browser audio seems to pass through the effect. | Turn the bass volume down to zero, play a spoken video in the browser and switch bypass on and off. The voice should sound the same, and the input meter should stay still during speech. If you hear or see the speech in ClankLab, press **Esc** and select the physical bass input instead of a loopback or system-mix input. |
| The browser goes silent when ASIO starts. | Try **Windows MME** with the same device for both input and output. MME usually has higher latency. Simultaneous playback depends on the driver. |
