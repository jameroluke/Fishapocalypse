"""Undertow Shuffle. Run with python -B Tools/Audio/render_music.py (stdlib only)."""
from array import array
from math import cos, exp, pi, sin, sqrt, tau
from pathlib import Path
from random import Random
import sys
import wave

RATE, BPM, BARS = 32_000, 100, 16
BEAT = 60 / BPM
FRAMES = round(BARS * 4 * BEAT * RATE)
OUTPUT = Path(__file__).resolve().parents[2] / 'Assets/Audio/Music/UndertowShuffle.wav'

# Each column is a swung eighth. '-' holds the previous note; '.' is a rest.
#                mallet melody             upright bass                chord on beats 1 / 3
SCORE = [
    (' . A4 C5 - D5 A4 . G4',    'F2 - . C3 D3 - C3 A2',  'F69',   'F69'),
    ('Bb4 - . A4 G4 - E4 .',     'G2 - D3 . C3 - G2 Bb2', 'Gm7',   'C9'),
    (' . A4 C5 - F5 - E5 C5',    'A2 - C3 . F2 - G2 A2',  'F69',   'F69'),
    ('D5 - Bb4 . G4 - . .',      'Bb2 - F2 A2 C3 - G2 E2','Bb69',  'C9'),
    (' . A4 C5 - D5 F5 . D5',    'F2 - . C3 D3 - A2 .',   'F69',   'F69'),
    ('C5 - A4 . F#4 - A4 .',     'F#2 - A2 . D3 - A2 F#2','D9',    'D9'),
    ('Bb4 - D5 F5 . D5 C5 Bb4',  'G2 - . D3 F3 D3 Bb2 .', 'Gm7',   'Gm7'),
    ('G4 - - . . . E4 G4',       'C3 - G2 . C3 . . A2',   'C9sus', 'C9'),
    ('F5 - - - D5 . C5 Bb4',     'Bb2 - - F2 A2 - . D3',  'Bb69',  'Bb69'),
    ('Db5 - - . Bb4 - G4 .',     'Bb2 - F2 . G2 - . Bb2', 'Bbm6',  'Bbm6'),
    ('C5 - - A4 . G4 A4 C5',     'A2 - - C3 F2 - C3 .',   'F69',   'F69'),
    ('E5 - D5 . A4 - F#4 .',     'D2 - A2 . C3 - A2 F#2', 'D9',    'D9'),
    (' . Bb4 D5 - F5 D5 . C5',   'G2 - . D3 Bb2 - A2 G2', 'Gm7',   'Gm7'),
    ('E5 - D5 G4 . Bb4 A4 G4',   'C3 - G2 . E2 - G2 Bb2', 'C9',    'C9'),
    ('A4 - C5 - D5 . C5 A4',     'F2 - C3 . D2 - A2 F#2', 'F69',   'D9'),
    ('Bb4 - . G4 E4 - . G4',     'G2 - Bb2 D3 C3 - G2 E2','Gm7',   'C9'),
]
VOICINGS = {'F69': 'A3 D4 G4', 'Gm7': 'Bb3 D4 F4', 'C9': 'Bb3 D4 E4',
            'Bb69': 'G3 C4 D4', 'D9': 'F#3 C4 E4', 'C9sus': 'Bb3 D4 F4',
            'Bbm6': 'G3 Db4 F4'}
# A soft reed answers in the spaces; bars 9-12 give it a longer countermelody.
ANSWERS = {3: '. . . . . D4 E4 G4', 7: '. . D4 - C4 - . .',
           8: '. . F4 - . . A4 -', 9: 'G4 - . F4 - - . .',
           10: '. . E4 - F4 - . .', 11: '. . A3 - D4 - E4 .'}


def pitch(name):
    semitone = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}[name[0]]
    midi = 12 * (int(name[-1]) + 1) + semitone + name.count('#') - name.count('b')
    return 440 * 2 ** ((midi - 69) / 12)


def clock(slot):
    return (slot // 2 + (0.605 if slot % 2 else 0)) * BEAT


def notes(row):
    cells = row.split()
    assert len(cells) == 8
    for i, note in enumerate(cells):
        if note not in ('.', '-'):
            end = i + 1
            while end < 8 and cells[end] == '-':
                end += 1
            yield i, note, clock(end) - clock(i)


def pitched(voice, name, gate):
    # The mallet's higher modes die first. The reed has a slower tongue and vibrato.
    w = tau * pitch(name)
    attack, release = {'bell': (.005, .22), 'bass': (.009, .095),
                       'chop': (.007, .085), 'reed': (.052, .14)}[voice]
    buf = array('f')
    for i in range(round((gate + release) * RATE)):
        t = i / RATE
        p = w * t
        if voice == 'bell':
            v = exp(-2.3*t) * (sin(p) + .26*exp(-6*t)*sin(3.01*p) + .14*exp(-20*t)*sin(4.13*p))
        elif voice == 'bass':
            v = exp(-1.85*t) * (sin(p) + .52*exp(-2*t)*sin(2*p) + .17*exp(-8*t)*sin(3*p))
        elif voice == 'chop':
            v = exp(-8*t) * (sin(p) + .36*exp(-9*t)*sin(2*p) + .15*sin(3.006*p))
        else:
            p += .18 * (1-exp(-4*t)) * sin(tau*4.5*t)
            v = (.82 + .18*exp(-4*t)) * (sin(p) + .23*sin(3*p) + .07*sin(5*p))
        env = (1-exp(-t/attack)) * min(1, max(0, (gate+release-t)/release))**2
        buf.append(v * env)
    return buf


def drum(kind, rng):
    seconds = {'skin': .23, 'rim': .10, 'sand': .095}[kind]
    buf, fast, slow = array('f'), 0., 0.
    for i in range(round(seconds * RATE)):
        t = i / RATE
        if kind == 'skin':
            p = tau * (62*t + 1.9*(1-exp(-37*t)))
            v = exp(-23*t)*(sin(p) + .20*exp(-35*t)*sin(2*p))
        else:
            noise = rng.uniform(-1, 1)
            fast += .60 * (noise-fast)
            slow += .16 * (noise-slow)
            band = fast - slow
            if kind == 'rim':
                v = exp(-85*t)*(.55*sin(tau*680*t) + .28*sin(tau*1137*t) + .9*band)
            else:
                v = (1-exp(-210*t))*exp(-49*t)*band
        buf.append(v * min(1, t/.002, (seconds-t)/.009))
    return buf


def render():
    left, right = (array('d', [0]) * FRAMES for _ in range(2))
    feel, noise = Random(431), Random(149)
    cache = {}

    def mix(buf, time, level, pan):
        # Circular placement includes early reflections and releases from bar 16
        # under bar 1. No endpoint fade, repeated buffer or reverb warm-up needed.
        start = round(time * RATE) % FRAMES
        angle = (pan+1)*pi/4
        gl, gr = level*cos(angle), level*sin(angle)
        for i, sample in enumerate(buf):
            j = start + i
            if j >= FRAMES:
                j -= FRAMES
            left[j] += gl * sample
            right[j] += gr * sample

    def play(voice, name, time, duration, level, pan):
        key = voice, name, round(duration, 4)
        if key not in cache:
            cache[key] = pitched(*key)
        buf = cache[key]
        mix(buf, time, level, pan)
        if voice in ('bell', 'reed'):
            mix(buf, time+.063, level*.105, -.52)
            mix(buf, time+.358, level*.115, .44)
            mix(buf, time+.552, level*.045, -.30)
        elif voice == 'chop':
            mix(buf, time+.037, level*.14, .63)

    for b, (melody, bass, first, second) in enumerate(SCORE):
        bar = b*4*BEAT
        for voice, row, gain, pan, articulation in (
            ('bell', melody, .35, .11, .87), ('bass', bass, .40, -.02, .84),
            ('reed', ANSWERS.get(b, '. '*8), .105, .40, .89)):
            for slot, name, length in notes(row):
                level = gain * (1 if slot % 2 == 0 else .88) * feel.uniform(.94, 1.05)
                play(voice, name, bar+clock(slot)+feel.uniform(.002, .012),
                     length*articulation, level, pan)

        # Little upstrokes: lighter, wider-spaced comping under the B phrase.
        chops = ((1, 5), (1, 3, 6), (1, 5, 7), (2, 5))[b % 4]
        if 8 <= b < 12:
            chops = (2, 5) if b % 2 == 0 else (1, 6)
        for slot in chops:
            chord = VOICINGS[first if slot < 4 else second].split()
            for k, name in enumerate(chord):
                play('chop', name, bar+clock(slot)+.009+k*.009,
                     .16 if slot == 5 else .105, (.13-.017*k)*feel.uniform(.94, 1.04), -.40+k*.08)

        for slot in range(8):
            time = bar + clock(slot)
            if slot != 3 or b % 4 == 3:
                mix(drum('sand', noise), time+.009, (.125 if slot % 2 else .080)
                    * feel.uniform(.82, 1.09), -.24 if slot % 2 else .25)
            if slot == 0 or slot == (5 if b % 4 == 2 else 4):
                mix(drum('skin', noise), time, .255 if slot == 0 else .188, .02)
            if slot in (2, 6) or (b in (7, 15) and slot == 7):
                mix(drum('rim', noise), time+.018, .15 if slot == 6 else (.105 if slot == 2 else .065), .28)

    peak = max(max(map(abs, left)), max(map(abs, right)))
    rms = sqrt(sum(l*l+r*r for l, r in zip(left, right)) / (2*FRAMES))
    gain = min(10**(-20/20)/rms, 10**(-7/20)/peak)
    pcm = array('h', (round(32768*gain*x) for pair in zip(left, right) for x in pair))
    if sys.byteorder != 'little':
        pcm.byteswap()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUTPUT), 'wb') as wav:
        wav.setparams((2, 2, RATE, FRAMES, 'NONE', 'not compressed'))
        wav.writeframes(pcm.tobytes())


if __name__ == '__main__':
    render()
