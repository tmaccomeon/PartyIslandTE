"""生成主城彩虹钢琴 8 个大调音阶按键音（C5~C6，16 位 44.1kHz 单声道 WAV）。
输出到 UnityProject/Assets/AssetRaw/Audios/piano_note_0.wav .. piano_note_7.wav。
纯 Python 标准库实现，零外部依赖，可重复生成一致结果。
用法：python Tools/gen_piano_audio.py
"""
import math
import os
import struct
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "UnityProject", "Assets", "AssetRaw", "Audios")
SR = 44100
TAU = math.pi * 2.0
DURATION = 0.95
C_MAJOR_FREQS = [
    523.251,  # Do  (C5)
    587.330,  # Re  (D5)
    659.255,  # Mi  (E5)
    698.456,  # Fa  (F5)
    783.991,  # Sol (G5)
    880.000,  # La  (A5)
    987.767,  # Si  (B5)
    1046.502  # Do+ (C6)
]


def synthesize_note(f0: float):
    n = int(SR * DURATION)
    data = [0.0] * n
    fade_start = DURATION - 0.015
    for i in range(n):
        t = i / SR
        attack = 1.0 if t >= 0.004 else t / 0.004
        tail = 1.0 if t < fade_start else max(0.0, (DURATION - t) / 0.015)

        hammer = 0.18 * math.exp(-t * 220.0) * math.sin(TAU * (f0 * 4.5 + 900.0) * t)
        body = 0.16 * math.sin(TAU * (f0 * 0.5) * t) * math.exp(-t * 3.4)
        h1 = 0.78 * math.sin(TAU * f0 * t) * math.exp(-t * 2.8)
        h2 = 0.34 * math.sin(TAU * (f0 * 2.0) * t) * math.exp(-t * 4.6)
        h3 = 0.18 * math.sin(TAU * (f0 * 3.0) * t) * math.exp(-t * 6.8)
        h4 = 0.09 * math.sin(TAU * (f0 * 4.0) * t) * math.exp(-t * 9.5)
        h5 = 0.04 * math.sin(TAU * (f0 * 5.0) * t) * math.exp(-t * 13.0)
        data[i] = (hammer + body + h1 + h2 + h3 + h4 + h5) * attack * tail

    peak = max(1e-9, max(abs(v) for v in data))
    scale = 0.92 / peak * 32767.0
    return [max(-32767, min(32767, int(round(v * scale)))) for v in data]


def main():
    os.makedirs(OUT, exist_ok=True)
    for idx, freq in enumerate(C_MAJOR_FREQS):
        pcm = synthesize_note(freq)
        path = os.path.join(OUT, f"piano_note_{idx}.wav")
        with wave.open(path, "wb") as wf:
            wf.setnchannels(1)
            wf.setsampwidth(2)
            wf.setframerate(SR)
            wf.writeframes(struct.pack("<%dh" % len(pcm), *pcm))
        print(f"Generated piano_note_{idx}.wav ({freq:.3f} Hz, {len(pcm)} samples)")


if __name__ == "__main__":
    main()
