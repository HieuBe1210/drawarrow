"""Synthesize an original short arrow-release cue; no source audio is sampled."""
from pathlib import Path
import math, random, struct, wave, json
root = Path(__file__).resolve().parents[2]
rate, duration = 44100, .165
rng = random.Random(4721)
frames = round(rate * duration)
samples = []
low = slow = phase = 0.0
for i in range(frames):
    t = i / rate
    u = i / (frames - 1)
    noise = rng.uniform(-1, 1)
    low += .20 * (noise - low)
    slow += .025 * (noise - slow)
    envelope = (math.sin(math.pi * u) ** 1.7) * math.exp(-2.8 * u)
    phase += 2 * math.pi * (850 + 1250 * u) / rate
    air = (low - slow) * envelope
    tone = math.sin(phase) * envelope * .075
    tap = math.sin(2 * math.pi * 1150 * t) * math.exp(-t * 420) * min(1, t / .0015) * .06
    samples.append(air + tone + tap)
peak = max(abs(v) for v in samples)
samples = [v * .30 / peak for v in samples]
samples[0] = samples[-1] = 0
out = root / 'Assets/Resources/Audio/arrow_release.wav'
with wave.open(str(out), 'wb') as wav:
    wav.setparams((1, 2, rate, frames, 'NONE', 'not compressed'))
    wav.writeframes(b''.join(struct.pack('<h', round(v * 32767)) for v in samples))
report = {'file': str(out.relative_to(root)), 'originalSynthesis': True, 'duration': frames/rate,
          'sampleRate':rate, 'channels':1, 'peak':max(abs(v) for v in samples),
          'rms':math.sqrt(sum(v*v for v in samples)/frames), 'clippedSamples':sum(abs(v)>=1 for v in samples),
          'referenceFamily':'arrow_sfx_gp_arrowwhoosh (timing and function)', 'cue':'arrow_out_soft'}
(root/'Verification/Audio/arrow-release.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
