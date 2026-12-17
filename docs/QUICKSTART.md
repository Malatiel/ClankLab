# First session with ClankLab 2.1.1

[Русский](<Первый запуск.txt>)

This walkthrough uses an Ibanez K5 and a third-generation Scarlett Solo on 64-bit Windows. The application opens in English by default. Press **F3** or use the language control on the main panel to switch between English and Russian.

## Connect the bass

1. Turn the headphone volume down. Plug the headphones into the Scarlett's headphone output and the bass directly into input 2. Set the bass EQ flat and start on the bridge pickup for ClankLab's built-in presets. For the separate Allomorph comparison, center the pickup blend on the K5 and turn the bass volume fully up.
2. Enable **INST** and turn **Direct Monitor** off on the Scarlett. If you hear two copies of the bass, turn off input monitoring in other applications. Stop any previous version of ClankLab.
3. Open `ClankLab-2.1.1.exe` (or `ClankLab.exe` if you built it from source). Press **F2** for Audio («Аудио»). Select **Focusrite USB ASIO**, input **2**, and a buffer of **128 samples**. Click **Apply** («Применить»), then **Start** («Старт»). ASIO uses the interface's current sample rate.
4. Play a few hard notes. Set Scarlett **Gain 2** so that the loudest peaks reach roughly **−12 to −6 dBFS** on the input meter. If the indicator turns red, reduce gain on the interface. Raise the headphone volume gradually. Input clipping is already present when the signal reaches the output limiter. Set listening volume at the headphone output.

## Try Steel Machine

1. Keep the physical overdrive and gate off. In the regular editor, select slot A and choose **K5 · Contour** from the preset menu. Select B and choose **K5 · Steel Machine**. Loading a preset replaces unsaved edits in the selected slot. Use **Ctrl+S** first if you need to keep them.
2. Press **Space** to bypass the effect and play the same note four times. Briefly mute the string between strokes and let the last note ring. Try angling the pick slightly toward the body so the string briefly touches the frets. Listen for the short metallic sound at the start of each note.
3. Leave bypass and repeat the phrase in A and B at similar loudness. In B, listen for a fresh attack after each short dip in level. Check that the last note sustains without a string of extra clicks.
4. The Machine page opens automatically. If another page is visible, press **M**. The factory preset uses **35% Drive blend**, **35% Drive**, **−12 dB Pre-drive trim** and **85% 8×10 cabinet**. Turn **Drive blend** to **0%**. The clean bands and both attack accents remain audible. Double-click the knob to restore **35%**. Now turn **Drive** to zero to hear the brightness and cabinet without saturation. Double-click **Drive** to restore it.
5. **Shift+M** toggles the Machine signal path while keeping the other settings. **T** changes the crossover only outside Machine. In the separate NAM comparison, **M** still matches levels.

## Compare Contour with the Allomorph model

1. Press **F4**. If the file picker opens, select your separately obtained copy of **Dingwall Bridge v7.1.1.nam** from Allomorph’s `34in_preamp_soapbar` pack. This comparison accepts that specific export and runs its A2-Lite tier. The author simulated a 34-inch active bass with both pickups blended for the training input and a solo Dingwall FD3 bridge pickup for the target. [Author’s model file](https://github.com/pethin/allomorph/blob/36fcb4f05d056c85ff447e67d0edaafa911ca9e0/tone3000/packs/34in_preamp_soapbar/nam/Dingwall%20Bridge%20v7.1.1.nam) · [Instrument setup](https://www.tone3000.com/tones/allomorph-preamp-soapbar-bass-91725)
2. With audio running, play a short phrase that includes a few hard notes, then press **M**. ClankLab measures both paths from the same input and adjusts the level of B. If it asks for more signal, play several more notes and press **M** again.
3. Press **1** for factory **K5 · Contour** and **2** for **Dingwall Bridge**. Repeat the same riff with the same picking position, first with fingers and then with a pick. Listen for the metallic click at the start of the note and the weight of the low B as it rings. Keep the pickup blend and interface gain fixed for both paths.
4. **Space** toggles the clean input. **F4** returns to the preset editor, where A and B are your regular editable slots. This listening test runs entirely on Windows.

## Compare Contour with Pair + Booster

1. Select **K5 · Contour** («K5 · Контур») in A and **K5 · Pair + Booster** («K5 · Пара + бустер») in B. These are the defaults on a fresh install. If you just tried Steel Machine, reload Pair + Booster in B first. Both presets have drive and compression off and output at −24 dB. **Space** toggles bypass, keeping the output level and limiter active. The earlier **K5 · Click** («K5 · Щелчок») remains in the preset list.
2. Play one note in B. Click **A** and play the same note with the same force. Try both fingers and a pick, then check the low B string. Listen for the click to fade while the note sustains. To switch slots, press the **A** and **B** buttons. The arrow between them copies the current settings over the other slot.
3. To hear the click control's contribution, select **B** and open the Attack («Атака») tab. Right-click the blue Click («Щелчок») knob, enter **0** and play the same note. Double-click the knob to return to the preset's 95%. If the attack sounds harsh, try 60%. Its frequency can be set independently of clank, from 4,000 to 6,000 Hz.
4. Watch the blue Click meter on the right as each note starts. It shows the peak EQ boost in dB at the center of the click band. If the meter stays still, check that B is selected, bypass is off and Mix («Смесь») is at 100%. Compare 5,000 and 4,500 Hz at the same clank setting. If the meter moves but the click is weak, listen in bypass to hear where string-to-fret contact comes through best. Try edging the pickup balance towards the bridge.
5. The orange marker on the graph sets the clank frequency. Start at 2,800 Hz. Decay («Спад») controls the clank alone. Growl («Рык») brings out the midrange near 1 kHz. In B, press **L** and temporarily set Clank («Лязг») to **0%**. With drive off, the solo signal contains only the contribution of the click EQ. Keep the listening volume steady in solo. Double-click Clank to restore its preset value, then press **L** again.

## Hear the pickup pair and booster separately

1. In B, select the **Pickups & booster** tab. The model starts with 60% depth, 37 mm spacing and the A string as its reference. Try it on the A string first. The selected reference string shapes the whole input, regardless of which string you play.
2. Press **D** to leave only the booster ahead of Contour. Press **H** to switch off the booster as well. Once the previous attack decays, the result should match A. Press **D** again to hear the pickup pair alone, then **H** to restore the full B profile.
3. For fuller mids, turn down Character («Характер»). If the pair softens the click too much, reduce Depth («Глубина»). String («Струна») sets the frequencies of the peaks and dips in the pickup model. Compare E and A with your picking hand in the same position. Double-click a knob to restore its preset value.
4. **E** opens the EQ and cabinet page, **Q** toggles EQ and **T** toggles the band split. Leave the cabinet off for the first comparison. For a softer top end, lower the 5 kHz EQ band or the Click knob. These sounds are built into ClankLab and require no external sound banks.

## Controls and saving

Drag a knob up or down. Hold **Shift** for fine adjustment or use the wheel to change its value by one step. Right-click to enter a number. Double-click to restore the value from the preset.

Use **Tab** and **Shift+Tab** to select a knob and the arrow keys to change its value. **F1** opens help, **F2** opens audio settings, **F3** switches language and **Esc** stops audio.

The arrow between A and B overwrites the other slot with the current settings. The two slots are temporary. Before closing, use **Ctrl+S** and save the sound under a name of your choice.

ClankLab 2.1.1 uses the same `%LOCALAPPDATA%\ClankLab\settings-2.0.xml` file as 2.0. Your saved presets retain their control values. Select the factory **K5 · Steel Machine** to try the new defaults. If the file is missing, ClankLab looks for settings from 1.9 and then earlier versions, keeping those files intact. Presets created before 2.0 load with Machine off.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| The bass stays audible after **Stop** («Стоп»). | Turn off Direct Monitor on the Scarlett and input monitoring in other applications. |
| No input signal. | Check input 2, the cable, the bass volume, the battery in the active bass and Windows microphone access for desktop apps. |
| Pair + Booster sounds distorted. | Check **Drive** on the Attack page. It also works when Machine is off. Double-click it to restore **0%** in the factory preset. If **INPUT CLIPPING** appears, turn down **Gain 2** on the interface. Lowering Output cannot repair an overloaded input. |
| **Focusrite USB ASIO** is missing. | Connect the interface and reopen Audio. [Focusrite driver downloads](https://downloads.focusrite.com/focusrite) |
| The sound crackles even in bypass. | Check the input for clipping, close other applications using the interface and try 256 samples. After starting audio, read the actual buffer size at the top of the window. |
| Browser audio seems to pass through the effect. | Turn the bass volume down to zero, play a spoken video in the browser and switch bypass on and off. The voice should sound the same, and the input meter should stay still during speech. If you hear or see the speech in ClankLab, press **Esc** and select the physical bass input instead of a loopback or system-mix input. |
| The browser goes silent when ASIO starts. | Try **Windows MME** with Scarlett for both input and output. MME usually has higher latency. Simultaneous playback depends on the driver. [Focusrite guide to audio in multiple Windows applications](https://support.focusrite.com/hc/en-gb/articles/115005113405-I-m-losing-audio-in-Windows-when-I-switch-applications) |
