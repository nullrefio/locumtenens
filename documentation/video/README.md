# Demo video

| File | What it is |
|---|---|
| `demo-site.mp4` | The site video, 1920x1080, built from the stills in `shots/`. Silent until you add audio. |
| `demo-site-captioned.mp4` | Same video with the narration burned in as subtitles, for review. |
| `demo-site.srt` | The narration as a subtitle file, timed to the video. |
| `narration.md` | One line of narration per beat, with the file name each audio clip needs. |
| `script-site.md`, `script-hirehub.md` | The original scripts (site and HireHub add-on). |
| `shot-list.md` | Which frame covers which part of the script, and what still has to be a screen recording. |
| `shots/` | The captured stills (from `_capture/capture-demo.mjs`): `d01`-`d44` for the story, `e01`-`e08` for the pay and license planner beats. |
| `build/` | `beats.json` (the storyboard: lines and pictures), `build.py`, `make-audio-windows.ps1`. |

The video is a slideshow of stills with a slow zoom, timed to the narration. It shows what each screen
looks like; it does not show typing, clicking or the window switches. Record those separately if you
want a true walkthrough (see `shot-list.md`).

## Make the audio

One audio file per line of narration, named `beat-01.wav` ... `beat-23.wav` (`.mp3` and `.m4a` work too),
saved in `video/audio/`. The order is the order of `narration.md`. 23 short clips, about 590 words.

**Quickest: the same Gemini voice as the screen-recorded demo.** `build\tts-beats.mjs` reads `beats.json`, uses the
voice, model and Google project from `demo\voiceover.json`, and writes `audio\beat-01.wav` ... for you:

```
set GOOGLE_TTS_API_KEY=your-key        (or sign in with gcloud)
node build\tts-beats.mjs
```

It only makes clips that are missing or whose line changed (`--only=5,9` for particular beats, `--force` to redo, `--dry` to
list without calling anything). Then run `python build\build.py --captions`.

Or pick another way:

1. **Your own voice (best result).** Read each line from `narration.md` into any recorder (Audacity,
   Windows Voice Recorder, your phone) at an easy pace, one clip per line, and save with the names above.
   Leave about half a second of silence at each end; the build adds the gaps between lines.
2. **A text-to-speech service.** Paste each line into a neural voice tool (ElevenLabs, OpenAI, Azure or
   Google text-to-speech all do this) and download each clip under the right name. Use one voice and one
   speed for all 23 so the video sounds like one person.
3. **Windows' built-in voice, for a draft.** From this folder in PowerShell:
   `powershell -ExecutionPolicy Bypass -File build\make-audio-windows.ps1`
   (add `-List` to see voices, `-Voice "Microsoft Zira Desktop"` to choose one). Fine for checking timing;
   it sounds flat.

## Rebuild the video with the audio

Either ask Claude to rebuild (it can see `video/audio/` in the shared folder), or on your own machine:

```
winget install Gyan.FFmpeg          (once; reopen the terminal afterwards)
python build\build.py --captions
```

Each beat's pictures stay up as long as its audio plays, so the video re-times itself. A beat with no audio
file keeps the estimated length and stays silent. Only beats whose length changed are re-rendered, so
re-runs are quick. If a run stops with "run again to continue", just run it again.

## Change a picture or a line

Edit `build/beats.json` (the `narration` text, the order of `frames`, or a frame's `motion`: `"in"`,
`"down"`, or `[cx0, cy0, zoom0, cx1, cy1, zoom1]` for a custom zoom), then rebuild. Retaking a frame with
`_capture/run-capture-demo.bat` and rebuilding picks up the new picture automatically.
