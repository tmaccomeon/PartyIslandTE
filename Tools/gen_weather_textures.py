"""用代码绘制天气系统的贴图（云噪声、雨丝条纹、水花圈图集、彩虹渐变条）。
全部是程序生成，不依赖任何外部素材；随机数用固定种子，重复运行结果相同。只依赖 Pillow。
产物在 UnityProject/Assets/AssetRaw/Textures/ 下。
用法（在工作区根目录）：.venv/Scripts/python PartyIslandTE/Tools/gen_weather_textures.py
"""
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "UnityProject", "Assets", "AssetRaw", "Textures")


def rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def smooth(t):
    return t * t * (3 - 2 * t)


def save(image, name):
    os.makedirs(OUT, exist_ok=True)
    image.save(os.path.join(OUT, name + ".png"))
    print("生成", name, image.size, image.mode)


def tile_noise(size, octaves, seed):
    """可无缝平铺的分形噪声：每一层是周期性格点上的值噪声（格点数整除贴图边长，所以左右、上下首尾相接）。
    返回 size×size 的浮点列表（按行），已拉伸到 0~1。"""
    rnd = random.Random(seed)
    total = [0.0] * (size * size)
    amp_sum = 0.0
    for cells, amp in octaves:
        grid = [[rnd.random() for _ in range(cells)] for _ in range(cells)]
        step = size / cells
        # 每列的格点下标和插值权重只算一次
        xs = []
        for x in range(size):
            fx = x / step
            x0 = int(fx)
            xs.append((x0 % cells, (x0 + 1) % cells, smooth(fx - x0)))
        for y in range(size):
            fy = y / step
            y0 = int(fy)
            row0, row1, ty = grid[y0 % cells], grid[(y0 + 1) % cells], smooth(fy - y0)
            base = y * size
            for x in range(size):
                a, b, tx = xs[x]
                top = row0[a] + (row0[b] - row0[a]) * tx
                bottom = row1[a] + (row1[b] - row1[a]) * tx
                total[base + x] += (top + (bottom - top) * ty) * amp
        amp_sum += amp
    # 按 1% 和 99% 分位拉伸到 0~1，着色器里的云量阈值才好对应
    ordered = sorted(total)
    lo, hi = ordered[int(len(ordered) * 0.01)], ordered[int(len(ordered) * 0.99)]
    scale = 1.0 / max(1e-6, hi - lo)
    return [min(1.0, max(0.0, (v - lo) * scale)) for v in total]


def cloud_noise():
    """512×512，可平铺。R：大块云团（第一层用）；G：较碎的云（第二层用）；B：两者的平均（预览、备用）。"""
    size = 512
    big = tile_noise(size, [(4, 1.0), (8, 0.5), (16, 0.25), (32, 0.12), (64, 0.06)], 31)
    small = tile_noise(size, [(8, 1.0), (16, 0.55), (32, 0.3), (64, 0.15), (128, 0.07)], 47)
    r = Image.new("L", (size, size))
    g = Image.new("L", (size, size))
    b = Image.new("L", (size, size))
    r.putdata([int(v * 255 + 0.5) for v in big])
    g.putdata([int(v * 255 + 0.5) for v in small])
    b.putdata([int((big[i] + small[i]) * 127.5 + 0.5) for i in range(size * size)])
    save(Image.merge("RGB", (r, g, b)), "weather_cloud_noise")


def rain_streak():
    """64×256，白色 + 透明度：一条竖着的柔边条纹，下端（雨滴头）亮、上端（尾巴）渐隐，四边透明度都归零。"""
    w, h = 64, 256
    image = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    px = image.load()
    cx = (w - 1) / 2
    for y in range(h):
        v = 1 - y / (h - 1)                       # 0 底（头），1 顶（尾）
        along = (1 - (v - 1 / 12) / (11 / 12)) ** 1.6 if v >= 1 / 12 else 0.0   # 尾巴渐隐
        if v < 1 / 12:
            along = math.sin(math.pi / 2 * v * 12)        # 头部很快亮起来
        width = 2.2 + 5.5 * (1 - v) ** 0.7                # 头粗尾细
        for x in range(w):
            d = abs(x - cx) / width
            across = math.exp(-d * d * 1.8)
            edge = min(1.0, (w / 2 - abs(x - cx)) / 6)     # 左右边缘强制归零
            a = max(0.0, along) * across * max(0.0, edge)
            px[x, y] = (255, 255, 255, int(255 * min(1.0, a) + 0.5))
    save(image, "weather_rain_streak")


def splash_atlas():
    """256×64，横排 4 帧（每帧 64×64）：水花圈由小到大、由实到虚，前两帧带几颗溅起的小水珠。白色 + 透明度。"""
    frame, count, ss = 64, 4, 4                    # ss：先画大 4 倍再缩小，边缘更顺
    big = Image.new("L", (frame * count * ss, frame * ss), 0)
    draw = ImageDraw.Draw(big)
    rnd = random.Random(5)
    radius = [7, 14, 21, 27]
    thick = [5.0, 4.0, 3.0, 2.2]
    alpha = [255, 215, 150, 80]
    for i in range(count):
        cx, cy = (i * frame + frame / 2) * ss, frame / 2 * ss
        r1, r0 = radius[i] * ss, (radius[i] - thick[i]) * ss
        draw.ellipse([cx - r1, cy - r1, cx + r1, cy + r1], fill=alpha[i])
        draw.ellipse([cx - r0, cy - r0, cx + r0, cy + r0], fill=0)
        if i == 0:
            draw.ellipse([cx - 3 * ss, cy - 3 * ss, cx + 3 * ss, cy + 3 * ss], fill=255)   # 落点
        if i < 3:
            for k in range(6):                     # 溅起的小水珠，越往后越远越小
                ang = k / 6 * math.tau + rnd.uniform(-0.3, 0.3)
                dist = (radius[i] + 3 + i * 1.5) * ss
                dot = (2.4 - i * 0.6) * ss
                x, y = cx + math.cos(ang) * dist, cy + math.sin(ang) * dist
                if abs(x - cx) + dot < frame / 2 * ss - ss and abs(y - cy) + dot < frame / 2 * ss - ss:
                    draw.ellipse([x - dot, y - dot, x + dot, y + dot], fill=alpha[i])
    mask = big.resize((frame * count, frame), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.6))
    # 每帧四边留 1 像素透明，免得相邻帧渗色
    edge = ImageDraw.Draw(mask)
    for i in range(count):
        edge.rectangle([i * frame, 0, (i + 1) * frame - 1, frame - 1], outline=0)
    image = Image.new("RGBA", (frame * count, frame), (255, 255, 255, 0))
    image.putalpha(mask)
    save(image, "weather_splash_atlas")


RAINBOW = ["#A77BFF", "#5B6CFF", "#4E9BFF", "#5FD96B", "#FFD23C", "#FFA63C", "#FF6B81"]   # 紫靛蓝绿黄橙红（取自玩家主色的糖果色）


def rainbow_color(u):
    """u：0（内圈，紫）~1（外圈，红）。七条色带，带与带之间留一段柔和过渡。"""
    colors = [rgb(c) for c in RAINBOW]
    f = min(0.999999, max(0.0, u)) * 7
    i = int(f)
    t = f - i
    if t < 0.3 and i > 0:                          # 带的前 30%：从上一条过渡过来的后半程
        return lerp(lerp(colors[i - 1], colors[i], 0.5), colors[i], smooth(t / 0.3))
    if t > 0.7 and i < 6:                          # 带的后 30%：向下一条过渡的前半程
        return lerp(colors[i], lerp(colors[i], colors[i + 1], 0.5), smooth((t - 0.7) / 0.3))
    return colors[i]


def rainbow_ramp():
    """256×16，沿 U 方向紫→红七色带；两端透明度渐隐（着色器里还会再柔化一次边缘）。"""
    w, h = 256, 16
    image = Image.new("RGBA", (w, h))
    px = image.load()
    for x in range(w):
        u = x / (w - 1)
        c = rainbow_color(u)
        a = smooth(min(1.0, u / 0.1)) * smooth(min(1.0, (1 - u) / 0.1))
        for y in range(h):
            px[x, y] = (c[0], c[1], c[2], int(255 * a + 0.5))
    save(image, "weather_rainbow_ramp")


def main():
    cloud_noise()
    rain_streak()
    splash_atlas()
    rainbow_ramp()


if __name__ == "__main__":
    main()
