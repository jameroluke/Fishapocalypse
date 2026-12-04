"""Run `python Tools/Audio/render_sfx.py` to rebuild these cues. Standard library only."""
import math
import random
import struct
import wave
from pathlib import Path

RATE = 32000
OUT = Path(__file__).resolve().parents[2] / "Assets" / "Audio" / "SFX"
# Length in seconds, peak in dBFS. The rapid-fire cue sits back in the mix.
CUES = {"Cast": (.325, -6), "FishCatch": (.470, -6), "Hazard": (.365, -5),
        "Reel": (.248, -10), "SurfaceSplash": (.445, -5.5), "Pistol": (.122, -7),
        "Shotgun": (.246, -5.5), "Laser": (.082, -13), "Reload": (.285, -8),
        "Results": (.865, -6), "Coins": (.420, -8), "ButtonClick": (.070, -9)}


def smooth(x):
    x = max(0., min(1., x))
    return x * x * (3 - 2 * x)


def synth(name, duration):
    rng = random.Random('fish-arcade/' + name)
    mix = [0.] * round(duration * RATE)

    def layer(at, d, amp, decay, attack, release, source):
        start, count = round(at * RATE), round(d * RATE)
        assert start + count <= len(mix), f'{name}: voice exceeds cue length'
        for i in range(count):
            t = i / RATE
            env = smooth(t / attack) * smooth((count - 1 - i) / (RATE * release))
            mix[start + i] += amp * env * math.exp(-t / decay) * source(t)

    def tone(at, d, f0, f1, amp, decay, attack=.003, release=.018):
        # Integrate an exponential pitch slide: continuous phase even for fast scoops.
        k = d / 4
        def osc(t):
            cycles = f1 * t + (f0 - f1) * k * -math.expm1(-t / k)
            return math.sin(math.tau * cycles)
        layer(at, d, amp, decay, attack, release, osc)

    def air(at, d, f0, f1, amp, decay, attack=.004, release=.022, q=.85):
        # Swept band-pass noise. Each new gesture starts with a silent filter.
        x1 = x2 = y1 = y2 = 0.
        def band(t):
            nonlocal x1, x2, y1, y2
            w = math.tau / RATE * (f0 + (f1 - f0) * smooth(t / d))
            a = math.sin(w) / (2 * q)
            x = rng.uniform(-1, 1)
            y = (a * (x - x2) + 2 * math.cos(w) * y1 - (1 - a) * y2) / (1 + a)
            x2, x1, y2, y1 = x1, x, y1, y
            return y
        layer(at, d, amp, decay, attack, release, band)

    if name == 'Cast':
        air(0, .196, 1050, 4800, .85, .21, .025, .044, 1.7)
        tone(.009, .176, 840, 2700, .14, .12, .026, .045)
        # Leave a little daylight between the flying line and the water plip.
        tone(.211, .114, 410, 1040, .76, .028)
        tone(.213, .068, 950, 1950, .14, .018)
    elif name == 'FishCatch':
        for at, hz, d in [(0, 480, .108), (.085, 680, .115), (.178, 880, .133), (.285, 1240, .185)]:
            tone(at, d, hz * .59, hz, .70, d * .34, .006)
            tone(at + .002, d * .64, hz * 1.19, hz * 2.02, .17, d * .20, .005)
    elif name == 'Hazard':
        air(0, .094, 2600, 490, .86, .033)
        # A dented can pitches down, then a loose washer settles against it.
        for f, g, vol, decay in [(355, 196, .65, .091), (670, 423, .40, .071),
                                 (1080, 801, .22, .047), (1970, 1460, .17, .032)]:
            tone(.003, .263, f, g, vol, decay)
        for at, vol in [(.124, .40), (.214, .21)]:
            tone(at, .151, 612, 462, vol, .033)
            tone(at, .090, 1620, 1340, vol * .45, .024)
    elif name == 'Reel':
        tone(0, .248, 185, 268, .12, .29, .025, .044)
        air(0, .245, 580, 950, .26, .23, .025, .037)
        for i, at in enumerate([.005, .043, .079, .113, .144, .174, .203]):
            tone(at, .032, 1370 + 33*i, 880 + 22*i, .29, .0075, .0025, .008)
            air(at, .030, 1850, 1060, .63, .009, .0025, .008)
    elif name == 'SurfaceSplash':
        tone(0, .088, 275, 124, .31, .028)
        air(0, .172, 580, 1250, 1.37, .072, .006, .035, .65)
        air(.015, .295, 1150, 4100, 1.05, .18, .047, .070)
        air(.058, .259, 2600, 5600, .62, .16, .055, .060)
        for at, hz, vol in [(.158, 810, .17), (.207, 1370, .14), (.239, 980, .13),
                            (.309, 1740, .11), (.365, 1210, .09)]:
            tone(at, .080, hz * .8, hz * 1.28, vol, .020)
    elif name == 'Pistol':
        tone(0, .122, 700, 235, .84, .027, .0022)
        tone(0, .068, 1400, 475, .22, .012)
        air(.002, .058, 2020, 880, .42, .015)
    elif name == 'Shotgun':
        # A cluster of low balloon puffs, spread in time rather than stereo.
        for at, hz, vol in [(0, 292, .69), (.012, 239, .49), (.028, 198, .35)]:
            tone(at, .171, hz, hz * .42, vol, .049, .004)
        air(0, .155, 1670, 530, 1.25, .060, .006, .030, .60)
        air(.031, .215, 820, 240, 1.45, .073, .013, .046, .65)
    elif name == 'Laser':
        tone(0, .082, 2120, 620, .64, .020, .004, .019)
        tone(.003, .049, 2470, 930, .13, .013, .004)
    elif name == 'Reload':
        for at, hz, vol, d in [(0, 1680, .64, .078), (.158, 1130, .83, .127)]:
            tone(at, d, hz, hz * .75, vol, d * .16, .0018)
            tone(at, d, hz * 1.73, hz * 1.68, vol * .38, d * .09, .002)
            air(at, d * .78, 2950, 1420, vol * 1.1, d * .13, .002)
        tone(.161, .105, 392, 255, .40, .023)
    elif name == 'Results':
        # F–A–G–C resolves to the loop's home key, F major.
        for at, hz, d, vol in [(0, 349.23, .15, .58), (.103, 440, .13, .49),
                               (.202, 392, .13, .48), (.311, 523.25, .19, .60),
                               (.499, 174.61, .366, .44), (.502, 349.23, .363, .55),
                               (.508, 440, .357, .32), (.514, 523.25, .351, .29)]:
            tone(at, d, hz, hz, vol, d * .57, .009, .045)
            tone(at, d * .70, hz * 2, hz * 2, vol * .25, d * .24, .006)
            tone(at, d * .48, hz * 3, hz * 3, vol * .14, d * .13)
    elif name == 'ButtonClick':
        # A dry shell tap over a rounded water plip. Keep the tail short for menu navigation.
        air(0, .014, 2800, 1800, .38, .004, .0012, .005)
        tone(0, .070, 990, 710, .68, .014, .002, .014)
        tone(.002, .035, 1750, 1430, .23, .008, .0015, .008)
    elif name == 'Coins':
        for at, hz, d in [(0, 1046.5, .193), (.079, 1318.5, .207), (.173, 1760, .247)]:
            for ratio, vol, decay in [(1, .53, .061), (2.64, .25, .043), (3.91, .10, .021)]:
                tone(at, d, hz * ratio, hz * ratio, vol, decay, .0035, .026)
    return mix


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for name, (duration, db) in CUES.items():
        mix = synth(name, duration)
        gain = 32767 * 10 ** (db / 20) / max(map(abs, mix))
        pcm = struct.pack(f'<{len(mix)}h', *(round(x * gain) for x in mix))
        with wave.open(str(OUT / (name + '.wav')), 'wb') as out:
            out.setparams((1, 2, RATE, len(mix), 'NONE', 'not compressed'))
            out.writeframes(pcm)


if __name__ == '__main__':
    main()
