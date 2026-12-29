#!/usr/bin/env python3
"""Builds the LocumTenens demo video from the stills in ../shots, following beats.json.

    python build.py                 silent video, timed to the narration at 130 words a minute
    python build.py --captions      also writes demo-site-captioned.mp4 (subtitles burned in)
    python build.py --budget 150    stop after ~150 s of work; run again to continue (cached)

Voice-over: put one audio file per beat in ../audio, named beat-01.wav (or .mp3 / .m4a / .aac),
beat-02..., in the order of beats.json. If a beat has a file, its length decides how long that
beat's pictures stay up, and the audio is mixed into the result. Beats without a file stay
silent and use the estimated length. Re-running only re-renders beats whose length changed.

Needs: Python 3 and ffmpeg/ffprobe on the PATH. Output: ../demo-site.mp4, ../demo-site.srt,
../narration.md.
"""
import json, os, re, subprocess, sys, time, hashlib

HERE = os.path.dirname(os.path.abspath(__file__))
VIDEO = os.path.dirname(HERE)
SHOTS = os.path.join(VIDEO, 'shots')
AUDIO = os.path.join(VIDEO, 'audio')
CACHE = os.path.join(HERE, '_cache')
FPS, W, H = 30, 1920, 1080
WORDS_PER_SEC = 130 / 60      # the pace the script was written for
MIN_FRAME = 3.5               # a picture never stays up for less than this
LEAD = 0.4                    # speech starts this long after the picture appears
TAIL = 0.7                    # and the picture holds this long after speech ends
FADE = 0.25

os.makedirs(CACHE, exist_ok=True)
args = sys.argv[1:]
want_captions = '--captions' in args
budget = float(args[args.index('--budget') + 1]) if '--budget' in args else None
t0 = time.time()

def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit('ffmpeg failed:\n' + ' '.join(cmd) + '\n' + r.stderr[-1500:])
    return r.stdout

def audio_length(path):
    return float(run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', path]).strip())

def find_audio(i):
    for ext in ('wav', 'mp3', 'm4a', 'aac', 'ogg', 'flac'):
        p = os.path.join(AUDIO, f'beat-{i:02d}.{ext}')
        if os.path.exists(p):
            return p
    return None

beats = json.load(open(os.path.join(HERE, 'beats.json'), encoding='utf-8'))['beats']

# ---- timing -------------------------------------------------------------------------
plan, clock = [], 0.0
for i, b in enumerate(beats, 1):
    words = len(b['narration'].split())
    a = find_audio(i)
    speech = audio_length(a) if a else words / WORDS_PER_SEC
    dur = max(speech + LEAD + TAIL, len(b['frames']) * MIN_FRAME)
    plan.append(dict(i=i, beat=b, audio=a, speech=speech, dur=dur, start=clock))
    clock += dur
total = clock

# ---- one clip per picture --------------------------------------------------------------
def motion_expr(m, n):
    if m == 'in':   m = [0.5, 0.5, 1.0, 0.5, 0.5, 1.06]
    if m == 'down': m = [0.5, 0.40, 1.25, 0.5, 0.60, 1.25]
    cx0, cy0, z0, cx1, cy1, z1 = m
    t = f'(on/{max(n - 1, 1)})'
    z = f'{z0}+({z1}-{z0})*{t}'
    cx = f'({cx0}+({cx1}-{cx0})*{t})'
    cy = f'({cy0}+({cy1}-{cy0})*{t})'
    zz = f'({z})'
    x = f"max(0,min({cx}*iw-iw/{zz}/2,iw-iw/{zz}))"
    y = f"max(0,min({cy}*ih-ih/{zz}/2,ih-ih/{zz}))"
    return z, x, y

clips = []
rendered = 0
for p in plan:
    frames = p['beat']['frames']
    each = p['dur'] / len(frames)
    for k, fr in enumerate(frames):
        n = round(each * FPS)
        st = os.stat(os.path.join(SHOTS, fr['file']))
        key = hashlib.md5(json.dumps([fr, n, FADE, st.st_size, st.st_mtime_ns], sort_keys=True).encode()).hexdigest()[:10]
        out = os.path.join(CACHE, f"seg-{p['i']:02d}-{k}-{key}.mp4")
        clips.append(out)
        if os.path.exists(out):
            continue
        if budget is not None and time.time() - t0 > budget:
            continue
        src = os.path.join(SHOTS, fr['file'])
        if not os.path.exists(src):
            sys.exit('missing picture: ' + src)
        z, x, y = motion_expr(fr['motion'], n)
        vf = (f"scale=3840:2160,zoompan=z='{z}':x='{x}':y='{y}':d={n}:s={W}x{H}:fps={FPS},"
              f"fade=t=in:st=0:d={FADE},fade=t=out:st={each - FADE:.3f}:d={FADE},format=yuv420p")
        tmp = out + '.part.mp4'
        run(['ffmpeg', '-y', '-loglevel', 'error', '-i', src, '-vf', vf, '-frames:v', str(n),
             '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '17', '-r', str(FPS), tmp])
        os.replace(tmp, out)
        rendered += 1
        print(f"  rendered beat {p['i']:02d} picture {k + 1}/{len(frames)}  ({fr['file']}, {each:.1f}s)", flush=True)

missing = [c for c in clips if not os.path.exists(c)]
if missing:
    print(f'{len(missing)} of {len(clips)} clips still to render - run again to continue.')
    sys.exit(2)

# ---- join ----------------------------------------------------------------------------------
lst = os.path.join(CACHE, 'clips.txt')
open(lst, 'w').write(''.join(f"file '{c.replace(os.sep, '/')}'\n" for c in clips))
silent = os.path.join(CACHE, 'video-silent.mp4')
run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', lst, '-c', 'copy', silent])

final = os.path.join(VIDEO, 'demo-site.mp4')
if any(p['audio'] for p in plan):
    pieces = []
    for p in plan:
        piece = os.path.join(CACHE, f"aud-{p['i']:02d}.wav")
        if p['audio']:
            af = f"adelay={int(LEAD * 1000)}|{int(LEAD * 1000)},apad=whole_dur={p['dur']:.3f},atrim=0:{p['dur']:.3f}"
            run(['ffmpeg', '-y', '-loglevel', 'error', '-i', p['audio'], '-af', af, '-ar', '48000', '-ac', '1', piece])
        else:
            run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'lavfi', '-i', 'anullsrc=r=48000:cl=mono',
                 '-t', f"{p['dur']:.3f}", piece])
        pieces.append(piece)
    alst = os.path.join(CACHE, 'audio.txt')
    open(alst, 'w').write(''.join(f"file '{c.replace(os.sep, '/')}'\n" for c in pieces))
    full = os.path.join(CACHE, 'audio-full.wav')
    run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', alst, '-c', 'copy', full])
    run(['ffmpeg', '-y', '-loglevel', 'error', '-i', silent, '-i', full, '-c:v', 'copy', '-c:a', 'aac',
         '-b:a', '192k', '-shortest', '-movflags', '+faststart', final])
else:
    run(['ffmpeg', '-y', '-loglevel', 'error', '-i', silent, '-c', 'copy', '-movflags', '+faststart', final])

# ---- captions and the narration sheet ---------------------------------------------------------
def stamp(s):
    h, r = divmod(s, 3600); m, r = divmod(r, 60)
    return f'{int(h):02d}:{int(m):02d}:{int(r):02d},{int(round((r - int(r)) * 1000)):03d}'

cues, n = [], 1
for p in plan:
    sentences = re.split(r'(?<=[.!?:])\s+', p['beat']['narration'].strip())
    total_words = sum(len(s.split()) for s in sentences)
    t = p['start'] + LEAD
    for s in sentences:
        share = p['speech'] * len(s.split()) / total_words
        cues.append(f'{n}\n{stamp(t)} --> {stamp(t + share)}\n{s}\n')
        t += share; n += 1
open(os.path.join(VIDEO, 'demo-site.srt'), 'w', encoding='utf-8').write('\n'.join(cues))

rows = ['# Narration, one line per beat', '',
        'Record or generate one audio file per beat, saved in `video/audio/` as `beat-01.wav`, `beat-02.wav` ...',
        '(`.mp3` and `.m4a` work too), then run `python build\\build.py`. The picture timing follows the audio.', '',
        '| # | File | Starts | Words | Narration |', '|---|---|---|---|---|']
for p in plan:
    m, s = divmod(p['start'], 60)
    rows.append(f"| {p['i']} | beat-{p['i']:02d} | {int(m)}:{int(s):02d} | {len(p['beat']['narration'].split())} | {p['beat']['narration']} |")
rows += ['', f'Total length at the estimated pace: {int(total // 60)}:{int(total % 60):02d}.']
open(os.path.join(VIDEO, 'narration.md'), 'w', encoding='utf-8').write('\n'.join(rows) + '\n')

if want_captions:
    run_cwd = subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', 'demo-site.mp4', '-vf',
        "subtitles=demo-site.srt:force_style='FontName=Arial,FontSize=9,Bold=0,Outline=1,Shadow=0,MarginV=12'",  # FontSize is in libass's 288-line units for SRT text
        '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '20', '-c:a', 'copy', 'demo-site-captioned.mp4'],
        cwd=VIDEO, capture_output=True, text=True)
    if run_cwd.returncode != 0:
        sys.exit('caption pass failed:\n' + run_cwd.stderr[-1500:])

print(f'Done: {final}  ({int(total // 60)}:{int(total % 60):02d}, {len(clips)} pictures)')
