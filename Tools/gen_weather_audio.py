"""用代码合成天气系统的声音（纯 Python 标准库，不依赖任何素材和第三方库；随机数用固定种子，重复运行结果相同）。
产物是 16 位 44.1kHz 单声道 wav，放在 UnityProject/Assets/AssetRaw/Audios/ 下：
  weather_rain_light.wav   小雨循环 8 秒
  weather_rain_heavy.wav   大雨循环 8 秒
  weather_thunder_1/2/3.wav 雷声 3 种（近、中、远，3.2 / 4.0 / 4.8 秒）
  weather_birds.wav        晴天鸟叫循环 10 秒
  weather_wind.wav         风声循环 8 秒
用法：python PartyIslandTE/Tools/gen_weather_audio.py          生成并检查（约半分钟）
      python PartyIslandTE/Tools/gen_weather_audio.py --check  只检查已有文件
循环的做法：连续的噪声底多生成一小段，把多出来的尾巴交叉淡化进开头；一颗一颗的声音（雨点、鸟叫）跨过结尾时绕回开头；
所有慢速起伏的周期都整除循环长度。所以首尾相接时波形和响度都连续。
检查结果同时写到 docs/evidence/weather_audio_check.txt。
"""
import math, os, random, struct, sys, wave

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "UnityProject", "Assets", "AssetRaw", "Audios")
SR = 44100
TAU = math.pi * 2
XFADE = int(0.5 * SR)          # 循环交叉淡化的长度


def white(n, rnd):
    r = rnd.random
    return [r() * 2 - 1 for _ in range(n)]


def lowpass(x, cutoff, passes=1):
    """一阶低通，可串联多次（每次 6dB/倍频程）。"""
    a = 1 - math.exp(-TAU * cutoff / SR)
    for _ in range(passes):
        out, y = [], 0.0
        for v in x:
            y += a * (v - y)
            out.append(y)
        x = out
    return x


def highpass(x, cutoff):
    low = lowpass(x, cutoff)
    return [x[i] - low[i] for i in range(len(x))]


def bandpass_sweep(x, freq_at, q):
    """状态变量带通滤波器，中心频率随时间变（freq_at(i) 给出第 i 个采样的频率，要低于 SR/6）。"""
    out, low, band = [], 0.0, 0.0
    damp = 1.0 / q
    for i, v in enumerate(x):
        f = 2 * math.sin(math.pi * freq_at(i) / SR)
        low += f * band
        high = v - low - damp * band
        band += f * high
        out.append(band)
    return out


def loop_fold(y, n):
    """y 长度为 n + XFADE：把多出来的尾巴交叉淡化进开头，得到长度 n 的无缝循环（等功率，适合噪声）。"""
    out = y[:n]
    for i in range(XFADE):
        t = i / XFADE
        out[i] = y[i] * math.sqrt(t) + y[n + i] * math.sqrt(1 - t)
    return out


def add_wrapped(track, start, samples):
    n = len(track)
    i = int(start) % n
    for v in samples:
        track[i] += v
        i += 1
        if i == n:
            i = 0


def mix(n, *parts):
    out = [0.0] * n
    for gain, data in parts:
        for i in range(n):
            out[i] += gain * data[i]
    return out


def save(name, data, peak):
    """归一化到指定峰值（都小于 0.9）后写 16 位 wav。"""
    top = max(1e-9, max(abs(v) for v in data))
    scale = peak / top * 32767
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(struct.pack("<%dh" % len(data), *[int(round(v * scale)) for v in data]))
    print("生成", name, "%.1f 秒" % (len(data) / SR))


# ---------------------------------------------------------------- 雨

def droplet(rnd, bright):
    """一颗雨点：几毫秒的噪声“嗒”声，带一点音高。"""
    n = int(SR * rnd.uniform(0.003, 0.009 if bright else 0.016))
    freq = rnd.uniform(2500, 7000) if bright else rnd.uniform(900, 3200)
    phase = rnd.uniform(0, TAU)
    w = TAU * freq / SR
    out, prev = [], 0.0
    for k in range(n):
        t = k / n
        x = rnd.random() * 2 - 1
        hp = x - prev
        prev = x
        out.append(math.exp(-6 * t) * min(1.0, k / 8) * (0.55 * hp + 0.45 * math.sin(w * k + phase)))
    return out


def rain(name, seconds, seed, heavy, peak):
    rnd = random.Random(seed)
    n = int(seconds * SR)
    m = n + XFADE
    # 沙沙的底：带通噪声。大雨更宽、更低，另外垫一层低频的轰轰声。
    hiss = lowpass(highpass(white(m, rnd), 500 if heavy else 1800), 9000 if heavy else 6500)
    bed = hiss
    if heavy:
        body = lowpass(highpass(white(m, rnd), 150), 900, 2)
        rumble = lowpass(white(m, rnd), 160, 2)
        bed = mix(m, (1.0, hiss), (2.2, body), (5.0, rumble))
    # 轻微的疏密起伏（周期整除循环长度）
    p1, p2 = rnd.uniform(0, TAU), rnd.uniform(0, TAU)
    depth = 0.14 if heavy else 0.2
    for i in range(m):
        t = i / n
        bed[i] *= 1 + depth * math.sin(TAU * 2 * t + p1) + depth * 0.5 * math.sin(TAU * 5 * t + p2)
    track = loop_fold(bed, n)
    top = max(abs(v) for v in track)
    track = [v / top * (0.55 if heavy else 0.35) for v in track]
    # 一颗颗雨点
    count = int(seconds * (420 if heavy else 110))
    for _ in range(count):
        vol = rnd.uniform(0.05, 0.3) ** 1.0 * (1.0 if heavy else 0.9)
        add_wrapped(track, rnd.uniform(0, n), [v * vol for v in droplet(rnd, not heavy or rnd.random() < 0.5)])
    save(name, track, peak)


# ---------------------------------------------------------------- 雷

def thunder(name, seconds, seed, crack, cutoff, bumps, peak):
    """crack：开头“咔嚓”声的强度（0 = 远雷，只有滚动声）。cutoff：滚动声的低通频率。bumps：滚动的起伏次数。"""
    rnd = random.Random(seed)
    n = int(seconds * SR)
    rumble = lowpass(white(n, rnd), cutoff, 3)
    deep = lowpass(white(n, rnd), 70, 2)
    top_r = max(abs(v) for v in rumble)
    top_d = max(abs(v) for v in deep)
    # 滚动的包络：若干个此起彼伏的鼓包，整体逐渐衰减
    humps = [(rnd.uniform(0.05, 0.75) * seconds, rnd.uniform(0.12, 0.4), rnd.uniform(0.5, 1.0)) for _ in range(bumps)]
    humps.append((0.12 if crack > 0 else 0.6, 0.25 if crack > 0 else 0.5, 1.0))
    decay = 2.4 / seconds
    out = []
    sub_phase = 0.0
    for i in range(n):
        t = i / SR
        env = 0.0
        for at, width, amp in humps:
            d = (t - at) / width
            env += amp * math.exp(-d * d)
        env = min(1.5, env) * math.exp(-decay * t) + 0.25 * math.exp(-decay * 0.8 * t)
        # 低沉的“隆隆”正弦：频率缓慢下滑并带一点颤动
        sub_phase += TAU * (52 - 14 * t / seconds + 5 * math.sin(TAU * 0.9 * t)) / SR
        sub = math.sin(sub_phase) * (0.5 + 0.5 * math.sin(TAU * 3.1 * t + 1.0))
        out.append(env * (rumble[i] / top_r + 0.8 * deep[i] / top_d + 0.22 * sub))
    if crack > 0:
        snap = lowpass(highpass(white(int(0.5 * SR), rnd), 300), 2600)
        top_s = max(abs(v) for v in snap)
        pops = [(0.0, 1.0), (rnd.uniform(0.04, 0.07), 0.7), (rnd.uniform(0.11, 0.16), 0.5)]
        for i in range(len(snap)):
            t = i / SR
            e = 0.0
            for at, amp in pops:
                if t >= at:
                    e += amp * math.exp(-(t - at) * 22)
            out[i] += crack * e * snap[i] / top_s
    fade_in, fade_out = int(0.004 * SR), int(0.6 * SR)
    for i in range(fade_in):
        out[i] *= i / fade_in
    for i in range(fade_out):
        out[n - 1 - i] *= (i / fade_out) ** 1.5
    save(name, out, peak)


# ---------------------------------------------------------------- 鸟叫

def chirp(f0, f1, dur, vol, vibrato=0.0, vib_rate=0.0, curve=1.0):
    """一声鸟叫：频率从 f0 滑到 f1，可带颤音；包络两头圆。"""
    n = int(dur * SR)
    out, phase = [], 0.0
    for k in range(n):
        t = k / n
        f = f0 + (f1 - f0) * t ** curve + vibrato * math.sin(TAU * vib_rate * k / SR)
        phase += TAU * f / SR
        env = math.sin(math.pi * t) ** 1.5
        out.append(vol * env * (math.sin(phase) + 0.18 * math.sin(2 * phase)))
    return out


def birds(name, seconds, seed, peak):
    rnd = random.Random(seed)
    n = int(seconds * SR)
    # 很轻的空气声做底，免得两声鸟叫之间是死寂
    air = loop_fold(lowpass(highpass(white(n + XFADE, rnd), 300), 2500), n)
    top = max(abs(v) for v in air)
    track = [v / top * 0.035 for v in air]

    def phrase_whistle(t, vol):                # 两三声下滑的哨音
        base = rnd.uniform(3000, 3800)
        for k in range(rnd.randint(2, 4)):
            add_wrapped(track, (t + k * 0.17) * SR, chirp(base * 1.18, base * 0.82, 0.11, vol, curve=0.7))

    def phrase_trill(t, vol):                  # 一串颤音
        base = rnd.uniform(4200, 5200)
        add_wrapped(track, t * SR, chirp(base, base * 1.05, rnd.uniform(0.35, 0.55), vol * 0.8, vibrato=520, vib_rate=rnd.uniform(22, 30)))

    def phrase_tweet(t, vol):                  # “啾—啾啾”：一长两短，音高上扬
        base = rnd.uniform(2400, 2900)
        add_wrapped(track, t * SR, chirp(base, base * 1.35, 0.16, vol, curve=1.6))
        add_wrapped(track, (t + 0.24) * SR, chirp(base * 1.2, base * 1.5, 0.08, vol * 0.9))
        add_wrapped(track, (t + 0.36) * SR, chirp(base * 1.2, base * 1.5, 0.08, vol * 0.8))

    def phrase_peep(t, vol):                   # 远处单声的短促“唧”
        base = rnd.uniform(5200, 6200)
        add_wrapped(track, t * SR, chirp(base, base * 0.9, 0.06, vol * 0.6))

    phrases = [phrase_whistle, phrase_trill, phrase_tweet, phrase_peep, phrase_tweet, phrase_whistle]
    slots = 14                                  # 把 10 秒切成 14 格，每格里随机位置放一句，疏密自然又不会挤成一团
    for i in range(slots):
        if rnd.random() < 0.15:
            continue                            # 偶尔空一格
        t = (i + rnd.uniform(0.1, 0.8)) * seconds / slots
        vol = rnd.choice([0.3, 0.45, 0.7, 1.0])   # 远近不同
        phrases[rnd.randrange(len(phrases))](t, vol)
    save(name, track, peak)


# ---------------------------------------------------------------- 风

def wind(name, seconds, seed, peak):
    rnd = random.Random(seed)
    n = int(seconds * SR)
    m = n + XFADE
    p = [rnd.uniform(0, TAU) for _ in range(6)]

    def center(i):                              # 呼啸声的音高缓慢起伏（周期整除循环长度）
        t = i / n
        return 520 + 230 * math.sin(TAU * t + p[0]) + 110 * math.sin(TAU * 3 * t + p[1])

    def center_hi(i):
        t = i / n
        return 1250 + 380 * math.sin(TAU * 2 * t + p[2]) + 160 * math.sin(TAU * 5 * t + p[3])

    whistle = bandpass_sweep(white(m, rnd), center, 3.5)
    whistle_hi = bandpass_sweep(white(m, rnd), center_hi, 5.0)
    low = lowpass(white(m, rnd), 220, 2)
    tops = [max(abs(v) for v in d) for d in (whistle, whistle_hi, low)]
    out = []
    for i in range(m):
        t = i / n
        gust = 0.6 + 0.28 * math.sin(TAU * t + p[4]) + 0.12 * math.sin(TAU * 3 * t + p[5])     # 一阵一阵
        gust_hi = max(0.0, 0.5 + 0.5 * math.sin(TAU * 2 * t + p[2] + 0.6)) ** 2
        out.append(gust * (whistle[i] / tops[0] + 0.9 * low[i] / tops[2]) + 0.35 * gust * gust_hi * whistle_hi[i] / tops[1])
    save(name, loop_fold(out, n), peak)


# ---------------------------------------------------------------- 检查

LOOPS = {"weather_rain_light": 8.0, "weather_rain_heavy": 8.0, "weather_birds": 10.0, "weather_wind": 8.0}
ONE_SHOTS = {"weather_thunder_1": (3.0, 5.0), "weather_thunder_2": (3.0, 5.0), "weather_thunder_3": (3.0, 5.0)}


def rms(values):
    return math.sqrt(sum(v * v for v in values) / max(1, len(values)))


def check():
    """读回 wav 检查：格式、时长、峰值 < 0.9、循环首尾衔接（接缝处的跳变不大于文件内部常见的相邻采样差，接缝两侧响度相当）、
    雷声首尾归零。返回 (是否全部合格, 报告文本行)。"""
    lines, ok_all = [], True
    for name in list(LOOPS) + list(ONE_SHOTS):
        path = os.path.join(OUT, name + ".wav")
        with wave.open(path, "rb") as f:
            ch, width, rate, frames = f.getnchannels(), f.getsampwidth(), f.getframerate(), f.getnframes()
            raw = f.readframes(frames)
        data = [v / 32768.0 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]
        seconds = frames / rate
        peak = max(abs(v) for v in data)
        problems = []
        if (ch, width, rate) != (1, 2, 44100):
            problems.append("格式不是 单声道/16 位/44.1kHz")
        if peak >= 0.9:
            problems.append("峰值过高")
        clipped = sum(1 for v in data if abs(v) >= 0.999)
        if clipped:
            problems.append("有 %d 个采样削波" % clipped)
        text = "%-22s %.2f 秒  峰值 %.3f  均方根 %.3f" % (name, seconds, peak, rms(data))
        if name in LOOPS:
            if abs(seconds - LOOPS[name]) > 0.001:
                problems.append("时长不对")
            diffs = sorted(abs(data[i + 1] - data[i]) for i in range(len(data) - 1))
            typical = diffs[int(len(diffs) * 0.99)]
            jump = abs(data[0] - data[-1])
            window = int(0.05 * rate)
            head, tail = rms(data[:window]), rms(data[-window:])
            ratio = head / max(1e-9, tail)
            text += "  接缝跳变 %.4f（内部相邻差 99%% 分位 %.4f）  首/尾 50ms 响度比 %.2f" % (jump, typical, ratio)
            if jump > typical:
                problems.append("接缝有跳变")
            if not 0.5 <= ratio <= 2.0:
                problems.append("接缝两侧响度不连续")
        else:
            lo, hi = ONE_SHOTS[name]
            if not lo <= seconds <= hi:
                problems.append("时长不在 %.0f~%.0f 秒" % (lo, hi))
            ends = max(abs(data[0]), abs(data[-1]))
            # 低频占比：1 阶低通到 200Hz 后的能量 / 总能量
            a, y, low_energy = 1 - math.exp(-TAU * 200 / rate), 0.0, 0.0
            for v in data:
                y += a * (v - y)
                low_energy += y * y
            share = low_energy / max(1e-9, sum(v * v for v in data))
            text += "  首尾采样 %.4f  200Hz 以下能量占比 %.0f%%" % (ends, share * 100)
            if ends > 0.01:
                problems.append("首尾没有归零")
            if share < 0.5:
                problems.append("低频不足")
        text += "  → " + ("合格" if not problems else "不合格：" + "、".join(problems))
        ok_all = ok_all and not problems
        lines.append(text)
    lines.append("全部合格" if ok_all else "有不合格项")
    return ok_all, lines


def main():
    if "--check" not in sys.argv:
        rain("weather_rain_light", 8.0, 101, False, 0.6)
        rain("weather_rain_heavy", 8.0, 102, True, 0.8)
        thunder("weather_thunder_1", 3.2, 201, 0.9, 260, 3, 0.85)     # 近雷：先咔嚓再滚
        thunder("weather_thunder_2", 4.0, 202, 0.35, 180, 5, 0.8)     # 中距离：滚动为主
        thunder("weather_thunder_3", 4.8, 203, 0.0, 110, 6, 0.7)      # 远雷：只有低沉的滚动
        birds("weather_birds", 10.0, 301, 0.6)
        wind("weather_wind", 8.0, 401, 0.6)
    ok, lines = check()
    for line in lines:
        print(line)
    with open(os.path.join(HERE, "..", "docs", "evidence", "weather_audio_check.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
