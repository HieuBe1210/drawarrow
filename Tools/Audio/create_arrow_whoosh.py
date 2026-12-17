"""Synthesize a soft tonal tick for arrow release; no source audio is sampled.

Keep the existing asset path so Unity preserves its GUID and cue routing.
The release layers with arrow_click: avoid noise, a bass pop or a long air tail.
"""
from pathlib import Path
import math, struct, wave, json
root = Path(__file__).resolve().parents[2]
rate, duration = 44100, .075
frames = round(rate * duration)
samples = []
phase = 0.0
for i in range(frames):
    t = i / rate
    u = i / (frames - 1)
    attack = math.sin(math.pi * .5 * min(1, t / .003)) ** 2
    envelope = attack * math.exp(-t * 65) * (1 - u) ** 2
    phase += 2 * math.pi * (960 - 80 * u) / rate
    samples.append(envelope * (math.sin(phase) + .10 * math.sin(2 * phase)))
peak = max(abs(v) for v in samples)
samples = [v * .18 / peak for v in samples]
samples[0] = samples[-1] = 0
out = root / 'Assets/Resources/Audio/arrow_release.wav'
with wave.open(str(out), 'wb') as wav:
    wav.setparams((1, 2, rate, frames, 'NONE', 'not compressed'))
    wav.writeframes(b''.join(struct.pack('<h', round(v * 32767)) for v in samples))
report = {'file': str(out.relative_to(root)), 'originalSynthesis': True, 'duration': frames/rate,
          'sampleRate':rate, 'channels':1, 'peak':max(abs(v) for v in samples),
          'rms':math.sqrt(sum(v*v for v in samples)/frames), 'clippedSamples':sum(abs(v)>=1 for v in samples),
          'character':'Short soft tonal tick, no noise or air tail; layered with arrow_click',
          'cue':'arrow_out_soft'}
(root/'Verification/Audio/arrow-release.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
