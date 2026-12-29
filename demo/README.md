# demo/: the locumtenens.cc walkthrough video

A scripted video of the live site, built the way the npidata.cc demo is: one capture script per scene, one
voice-over line per scene, a Gemini voice, and a final mix. Two cuts share the folder:

| Cut | What it is | Scenes | Length |
|---|---|---|---|
| `Site` | The whole site, clinician and facility, find work to hired. Never mentions any outside system. | `s1`-`s20` | about 4:55 |
| `HireHub` | Optional add-on: connecting Hire Hub, a sync, and an automatic run. | `h1`-`h10` | about 2:40 |

`scenes.json` is the single source of truth (scene order, lengths, the demo accounts, the fixed search and
job title). `voiceover.json` holds every spoken line. `voiceover.md` is the same script for reading.
The earlier planning notes are in `../documentation/video/`.

## Order of work

```
cd demo
npm install

# 1. Voice-over: no token needed for the first command
npm run tts:ssml            # writes voiceover/ssml/, checks every line fits its scene (words per second)
set GOOGLE_TTS_API_KEY=...  # or sign in with gcloud; same credentials as the npidata demo
npm run tts                 # calls Gemini; writes audio/<Cut>/<scene>.wav. Clips that exist are kept.
npm run tts -- --cut=Site --only=s5,s7 --force     # redo particular lines

# 2. Capture the live site (needs Chrome on this machine)
set DEMO_PASSWORD=...       # the demo accounts' password: MockPassword in MockDataSeeder.cs
npm run capture -- --headed s2          # rehearse one scene and watch it
npm run capture                         # every Site scene, in order

# 3. Put it together
npm run assemble            # out/locumtenens-site.mp4 (silent) + .srt captions
npm run mix                 # out/locumtenens-site-voiced.mp4
```

For the add-on: `npm run capture -- --headed HireHub`, record `h5`, `h6`, `h7` and `h9` by hand in the
Hire Hub app (save them as `capture/out/h5.mp4` and so on), then `npm run assemble` and `npm run mix` as above.

## Read this before capturing the live site

- **The Site scenes change the live demo data.** `s8` posts a job titled as `scenes.json` says, `s9` applies
  to it as clinician1, `s13` proposes interview times, `s15` extends an offer, `s16` accepts it and `s17`
  sends a message. Running the capture twice leaves two of each. Take the posting down afterwards
  (Facility > Jobs).
- **Scenes depend on each other.** `s9` needs the job from `s8`; `s12` finds the application; `s13`-`s16` reuse
  it (its address is kept in `capture/out/state.json`). To rehearse a later scene on its own, run the earlier
  ones once first.
- **The HireHub cut sends data to Hire Hub.** On the live site that is whatever `Hirehub:BaseUrl` points at,
  `https://integration.hirehub.cc` unless it was changed, which is Hire Hub's production host, and Hire Hub
  emails every new user it receives (the seed's `@test.com` addresses). Use a throwaway company and a mail
  sink. Automatic syncing needs the build that has it deployed, and `HIREHUB_AUTO_SYNC_MINUTES=1` in the
  server's `.env` keeps `h8` short. `h8` waits up to 10 minutes for the automatic run (the wait is cut out).
- **The token is never typed by a script.** `h2` stops and asks you to paste it into the masked field, off camera.
- The captured scenes need the live site's accounts `clinician1@test.com` and `facility1@test.com`
  (`facility1` is the seeded site admin), a template for the facility (`s8`) and CV data for the clinician (`s5`).
  Set `DEMO_CV` to a sample CV file to show a real upload in `s5`.

## First pass

The capture scenes were written from the site's source and have not been run. The public-page locators were checked against the live site on 2026-10-21 (the job search keyword and location boxes, the 25/50/100/250 mile radius that appears once a location is typed, job links ending `/job-<id>`, the "Apply now" link on a posting); nothing behind a sign-in has been checked yet. Locators marked `TUNE` in
`capture/scenes/index.mjs` are guesses (the offer form's opening button, the interview "pick a time" options,
the confirm dialog, the seat list heading). Rehearse each scene with `--headed`; a failure writes
`capture/out/<scene>-failure.png`. The voice-over and the assembly and mix scripts were checked with stand-in clips
and audio.

## How it works

- **Capture** (`capture/`): the page is recorded with the Chrome DevTools screencast (viewport only, 1920x1080,
  light theme, forced through the site's `locumtenens.theme` setting and checked on every page `show` opens), one signed-in browser context per role. A cursor is drawn in the page so it shows in the
  clip. Loads and anything done off camera are cut out with `rec.pause()`.
- **Voice** (`scripts/tts.mjs`): Google Cloud Text-to-Speech with the Gemini model named in `voiceover.json`
  (voice Kore, the same project as the npidata demo). Gemini takes plain text, so `<sub alias>` becomes its alias.
- **Assemble** (`scripts/assemble.mjs`): holds each clip to its scene length (a longer clip is sped up to 1.5x,
  then trimmed; a shorter one holds its last frame), joins them, and writes the `.srt`.
- **Mix** (`scripts/mix.mjs`): places each line 0.2 s into its scene, speeds a long one up by at most 10%, and
  normalizes the loudness.

Needs Node 22, `ffmpeg` and `ffprobe` on the path, and Chrome. `out/` and `capture/out/` are git-ignored.
