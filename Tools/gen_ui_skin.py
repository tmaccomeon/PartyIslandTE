#!/usr/bin/env python3
"""
Deterministic 4x supersampled Genshin Impact (原神) fantasy-luxury UI skin & icon generator
for PartyIslandTE.

Generates 47 crisp UI PNGs (33 upgraded core sprites + 14 Genshin HUD/modal sprites) into
UnityProject/Assets/AssetRaw/UI/.
Strictly excludes minimap_base.png, minimap_arrow.png, park_mapicon_*.png, and weather_night.png.
"""

import math
import os
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "UnityProject", "Assets", "AssetRaw", "UI")
S = 4  # 4x supersampling factor
RESAMPLE = getattr(Image, "Resampling", Image).LANCZOS
BILINEAR = getattr(Image, "Resampling", Image).BILINEAR
BICUBIC = getattr(Image, "Resampling", Image).BICUBIC

# ==============================================================================
# Core Genshin Impact (原神) Celestial Nocturne + Warm Alabaster + Champagne Gold
# ==============================================================================
NOCTURNE_TOP = (28, 34, 51)       # #1C2233
NOCTURNE_MID = (23, 29, 44)       # #171D2C
NOCTURNE_BOT = (20, 25, 38)       # #141926
NOCTURNE_GLOW = (42, 54, 84)      # #2A3654

PARCHMENT_TOP = (247, 243, 234)   # #F7F3EA
PARCHMENT_MID = (242, 236, 224)   # #F2ECE0
PARCHMENT_BOT = (236, 228, 212)   # #ECE4D4
PARCHMENT_EDGE = (224, 213, 192)  # #E0D5C0

GOLD_BRIGHT = (242, 223, 182)     # #F2DFB6
GOLD_PRIMARY = (215, 190, 142)    # #D7BE8E
GOLD_DEEP = (166, 137, 86)        # #A68956
GOLD_DARK = (126, 98, 54)         # #7E6236

IVORY_ICON = (250, 243, 228, 255)    # #FAF3E4
IVORY_SOFT = (236, 224, 198, 230)    # #ECE0C6
GOLD_ACCENT = (234, 206, 148, 255)   # #EACE94
GOLD_SPARK = (248, 230, 184, 255)    # #F8E6B8
GOLD_BRONZE = (190, 156, 98, 255)    # #BE9C62


def rgba(rgb, a=255):
    return (rgb[0], rgb[1], rgb[2], a)


def lerp(a, b, t):
    return a + (b - a) * t


def lerp_rgba(c0, c1, t):
    return tuple(int(round(lerp(c0[i], c1[i], t))) for i in range(4))


def save_supersampled(img_hi, name, w, h):
    assert name not in ("minimap_base.png", "minimap_arrow.png", "weather_night.png")
    assert not name.startswith("park_mapicon_")
    out = img_hi.resize((w, h), RESAMPLE)
    path = os.path.join(OUT_DIR, name)
    out.save(path, "PNG", optimize=True)
    return path, out.size


# ==============================================================================
# Fast Gradient, Mask, Glow & Shadow Primitives
# ==============================================================================
def _eval_stops(stops, t):
    if t <= stops[0][0]:
        return stops[0][1]
    for i in range(len(stops) - 1):
        t0, c0 = stops[i]
        t1, c1 = stops[i + 1]
        if t0 <= t <= t1:
            lt = (t - t0) / max(1e-6, t1 - t0)
            return lerp_rgba(c0, c1, lt)
    return stops[-1][1]


def make_vertical_gradient(w, h, stops):
    """Fast RGBA vertical gradient via 1xH strip expansion."""
    strip = Image.new("RGBA", (1, h), (0, 0, 0, 0))
    px = strip.load()
    denom = max(1, h - 1)
    for y in range(h):
        px[0, y] = _eval_stops(stops, y / denom)
    return strip.resize((w, h), BILINEAR)


def make_horizontal_gradient(w, h, stops):
    """Fast RGBA horizontal gradient via Wx1 strip expansion."""
    strip = Image.new("RGBA", (w, 1), (0, 0, 0, 0))
    px = strip.load()
    denom = max(1, w - 1)
    for x in range(w):
        px[x, 0] = _eval_stops(stops, x / denom)
    return strip.resize((w, h), BILINEAR)


def make_radial_gradient(w, h, cx_frac, cy_frac, rx_frac, ry_frac, stops, grid=128):
    """Smooth radial gradient sampled on a compact grid and upscaled cleanly."""
    gw = min(grid, max(32, w // 4))
    gh = min(grid, max(32, h // 4))
    small = Image.new("RGBA", (gw, gh), (0, 0, 0, 0))
    px = small.load()
    cx = cx_frac * (gw - 1)
    cy = cy_frac * (gh - 1)
    rx = max(1e-4, rx_frac * gw)
    ry = max(1e-4, ry_frac * gh)
    for y in range(gh):
        dy = (y - cy) / ry
        dy2 = dy * dy
        for x in range(gw):
            dx = (x - cx) / rx
            t = min(1.0, math.sqrt(dx * dx + dy2))
            px[x, y] = _eval_stops(stops, t)
    return small.resize((w, h), BICUBIC)


def rounded_mask(w, h, box, radius):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle(box, radius=radius, fill=255)
    return m


def rounded_top_mask(w, h, box, radius):
    """Mask with rounded top-left & top-right corners and crisp 90-deg bottom corners."""
    m = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(m)
    x0, y0, x1, y1 = box
    d.rounded_rectangle((x0, y0, x1, y1 + radius), radius=radius, fill=255)
    # Clip cleanly at y1
    if y1 < h:
        d.rectangle((0, y1 + 1, w, h), fill=0)
    return m


def rounded_ring_mask(w, h, box, radius, stroke_w):
    outer = rounded_mask(w, h, box, radius)
    inner_box = (box[0] + stroke_w, box[1] + stroke_w, box[2] - stroke_w, box[3] - stroke_w)
    inner = rounded_mask(w, h, inner_box, max(1, radius - stroke_w))
    return ImageChops.subtract(outer, inner)


def circle_mask(w, h, box):
    m = Image.new("L", (w, h), 0)
    ImageDraw.Draw(m).ellipse(box, fill=255)
    return m


def circle_ring_mask(w, h, box, stroke_w):
    outer = circle_mask(w, h, box)
    inner = circle_mask(w, h, (box[0] + stroke_w, box[1] + stroke_w, box[2] - stroke_w, box[3] - stroke_w))
    return ImageChops.subtract(outer, inner)


def apply_mask(img, mask):
    out = img.copy()
    _, _, _, a = out.split()
    out.putalpha(ImageChops.multiply(a, mask))
    return out


def add_shadow(canvas, box, radius, color, offset_y=2.0, blur=3.0, circle=False):
    w, h = canvas.size
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(sh)
    sb = (box[0], box[1] + offset_y * S, box[2], box[3] + offset_y * S)
    if circle:
        d.ellipse(sb, fill=color)
    else:
        d.rounded_rectangle(sb, radius=radius, fill=color)
    sh = sh.filter(ImageFilter.GaussianBlur(radius=blur * S))
    return Image.alpha_composite(canvas, sh)


# ==============================================================================
# Genshin Vector Filigree Helpers (4-Point Concave Star, Diamonds, Astro Rings)
# ==============================================================================
def _quad_bezier(p0, p1, p2, steps=12):
    pts = []
    for i in range(steps):
        t = i / float(steps)
        mt = 1.0 - t
        x = mt * mt * p0[0] + 2 * mt * t * p1[0] + t * t * p2[0]
        y = mt * mt * p0[1] + 2 * mt * t * p1[1] + t * t * p2[1]
        pts.append((x, y))
    return pts


def four_point_star_pts(cx, cy, rx, ry=None, pinch=0.22, angle_deg=0.0, steps=12):
    """Smooth Genshin concave 4-point star polygon vertices."""
    if ry is None:
        ry = rx
    tips = [(0.0, -ry), (rx, 0.0), (0.0, ry), (-rx, 0.0)]
    waists = [
        (rx * pinch, -ry * pinch),
        (rx * pinch, ry * pinch),
        (-rx * pinch, ry * pinch),
        (-rx * pinch, -ry * pinch),
    ]
    raw = []
    for i in range(4):
        raw.extend(_quad_bezier(tips[i], waists[i], tips[(i + 1) % 4], steps=steps))

    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    return [(cx + x * ca - y * sa, cy + x * sa + y * ca) for (x, y) in raw]


def draw_four_point_star(d, cx, cy, rx, ry=None, fill=rgba(GOLD_BRIGHT), pinch=0.22, angle_deg=0.0):
    pts = four_point_star_pts(cx, cy, rx, ry, pinch=pinch, angle_deg=angle_deg)
    d.polygon(pts, fill=fill)


def draw_diamond(d, cx, cy, rx, ry=None, fill=rgba(GOLD_BRIGHT)):
    if ry is None:
        ry = rx
    d.polygon([(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)], fill=fill)


def draw_thick_line(d, p0, p1, width, fill):
    d.line([p0, p1], fill=fill, width=width)
    r = width / 2.0
    for x, y in (p0, p1):
        d.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def draw_tapered_blade(d, p0, p1, w0, w1, fill):
    """Draw a sleek tapered calligraphic stroke between p0 and p1."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    length = max(1e-5, math.hypot(dx, dy))
    nx, ny = -dy / length, dx / length
    pts = [
        (p0[0] + nx * w0 * 0.5, p0[1] + ny * w0 * 0.5),
        (p1[0] + nx * w1 * 0.5, p1[1] + ny * w1 * 0.5),
        (p1[0] - nx * w1 * 0.5, p1[1] - ny * w1 * 0.5),
        (p0[0] - nx * w0 * 0.5, p0[1] - ny * w0 * 0.5),
    ]
    d.polygon(pts, fill=fill)


def draw_corner_filigree(canvas, box, inset_px, star_r, star_col, dot_col, line_col, top_only=False):
    """
    Draw Genshin 4-point corner diamond filigree knots strictly inside 9-slice corners.
    box is in high-res coordinates; inset_px & star_r are in logical 1x pixels.
    """
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    x0, y0, x1, y1 = box
    off = inset_px * S
    sr = star_r * S
    arm = (star_r + 4.5) * S
    lw = max(1, int(round(1.0 * S)))

    corners = [
        (x0 + off, y0 + off, +1, +1),
        (x1 - off, y0 + off, -1, +1),
    ]
    if not top_only:
        corners.extend([
            (x0 + off, y1 - off, +1, -1),
            (x1 - off, y1 - off, -1, -1),
        ])

    for cx, cy, sx, sy in corners:
        # Subtle fine filigree L-tick accents pointing inward along the inset edge
        d.line([(cx + sx * (sr * 0.9), cy), (cx + sx * arm, cy)], fill=line_col, width=lw)
        d.line([(cx, cy + sy * (sr * 0.9)), (cx, cy + sy * arm)], fill=line_col, width=lw)
        # 4-point concave star knot
        draw_four_point_star(d, cx, cy, sr, sr, fill=star_col, pinch=0.25)
        # Tiny inner specular diamond dot
        draw_diamond(d, cx, cy, sr * 0.30, sr * 0.30, fill=dot_col)

    return Image.alpha_composite(canvas, layer)


def draw_dashed_circle(d, cx, cy, radius, num_dashes, dash_frac, width, fill, offset_deg=0.0):
    box = (cx - radius, cy - radius, cx + radius, cy + radius)
    step = 360.0 / num_dashes
    span = step * dash_frac
    for i in range(num_dashes):
        a0 = offset_deg + i * step
        d.arc(box, start=a0, end=a0 + span, fill=fill, width=width)


# ==============================================================================
# 1. Core Panels (9-slice border 40px)
# ==============================================================================
def make_panel_dark():
    """panel_dark.png (160x160, border 40): Starry Nocturne translucent slate + champagne-gold filigree."""
    w = h = 160
    W, H = w * S, h * S
    R = 19 * S
    box = (5 * S, 4 * S, W - 5 * S, H - 6 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (5, 8, 16, 115), offset_y=2.6, blur=3.2)

    body_mask = rounded_mask(W, H, box, R)
    # Deep starry nocturne vertical slate
    body = make_vertical_gradient(
        W, H,
        [
            (0.0, (24, 31, 48, 208)),
            (0.45, (20, 26, 41, 214)),
            (1.0, (15, 19, 30, 224)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(body, body_mask))

    # Subtle midnight-blue radial starlight glow in upper-center
    glow = make_radial_gradient(
        W, H, 0.5, 0.32, 0.55, 0.52,
        [(0.0, rgba(NOCTURNE_GLOW, 78)), (0.65, rgba(NOCTURNE_GLOW, 20)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(glow, body_mask))

    # Faint upper sheen
    sheen = make_vertical_gradient(
        W, H,
        [(0.0, (240, 226, 196, 22)), (0.28, (220, 204, 172, 0)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(sheen, body_mask))

    # 1.8px champagne-gold outer rim (#D8BF8E with top highlight -> deep bronze bottom)
    sw_out = int(round(1.8 * S))
    outer_ring = rounded_ring_mask(W, H, box, R, sw_out)
    rim_grad = make_vertical_gradient(
        W, H,
        [(0.0, (240, 221, 180, 245)), (0.45, (216, 191, 142, 238)), (1.0, (168, 140, 88, 232))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, outer_ring))

    # 5px inset delicate gold hairline (rgba(232, 209, 165, 0.28))
    ins = int(round(5.2 * S))
    in_box = (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins)
    in_ring = rounded_ring_mask(W, H, in_box, max(4, R - ins), int(round(1.0 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (232, 209, 165, 72)), in_ring))

    # 4-point golden diamond ornaments nestled inside 40px 9-slice corners
    canvas = draw_corner_filigree(
        canvas, box, inset_px=13.5, star_r=5.2,
        star_col=(236, 214, 168, 228),
        dot_col=(255, 248, 228, 245),
        line_col=(232, 209, 165, 95),
    )
    return canvas


def make_panel_light():
    """panel_light.png (160x160, border 40): Genshin Warm Alabaster Parchment dialog card."""
    w = h = 160
    W, H = w * S, h * S
    R = 19 * S
    box = (5 * S, 4 * S, W - 5 * S, H - 6 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (16, 18, 28, 88), offset_y=2.8, blur=3.4)

    body_mask = rounded_mask(W, H, box, R)
    # Warm alabaster parchment gradient (#F7F3EA -> #EDE5D5)
    body = make_vertical_gradient(
        W, H,
        [
            (0.0, (247, 243, 234, 254)),
            (0.50, (243, 237, 225, 254)),
            (1.0, (237, 229, 213, 254)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(body, body_mask))

    # Subtle warm parchment edge vignette (gentle so 9-slice stays seamless)
    vig = make_radial_gradient(
        W, H, 0.5, 0.48, 0.54, 0.54,
        [(0.0, (255, 253, 248, 24)), (0.68, (230, 219, 198, 0)), (1.0, (198, 180, 148, 42))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(vig, body_mask))

    # Crisp inner #FFFDF8 top-left specular highlight just inside outer border
    sw_in = int(round(1.6 * S))
    hi_box = (box[0] + 2 * S, box[1] + 2 * S, box[2] - 2 * S, box[3] - 2 * S)
    hi_ring = rounded_ring_mask(W, H, hi_box, max(4, R - 2 * S), sw_in)
    hi_grad = make_vertical_gradient(
        W, H, [(0.0, (255, 253, 248, 240)), (0.55, (255, 253, 248, 120)), (1.0, (255, 252, 244, 65))]
    )
    canvas = Image.alpha_composite(canvas, apply_mask(hi_grad, hi_ring))

    # 2px antique bronze-gold outer border (#B99D6B)
    sw_out = int(round(2.0 * S))
    outer_ring = rounded_ring_mask(W, H, box, R, sw_out)
    border_grad = make_vertical_gradient(
        W, H,
        [(0.0, (206, 180, 130, 255)), (0.5, (185, 157, 107, 255)), (1.0, (158, 129, 80, 255))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(border_grad, outer_ring))

    # 6px inset #D8CCB4 filigree frame line
    ins = int(round(6.2 * S))
    in_box = (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins)
    in_ring = rounded_ring_mask(W, H, in_box, max(4, R - ins), int(round(1.1 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (206, 191, 160, 175)), in_ring))

    # 4 delicate antique-gold corner diamond knots inside 40px corners
    canvas = draw_corner_filigree(
        canvas, box, inset_px=14.2, star_r=5.2,
        star_col=(188, 158, 104, 225),
        dot_col=(246, 235, 206, 245),
        line_col=(196, 174, 132, 145),
    )
    return canvas


def make_panel_banner():
    """panel_banner.png (192x120, border 40): Genshin Domain / Challenge Royal Header Banner."""
    w, h = 192, 120
    W, H = w * S, h * S
    R = 20 * S
    box = (5 * S, 4 * S, W - 5 * S, H - 6 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (5, 9, 20, 125), offset_y=2.8, blur=3.2)

    body_mask = rounded_mask(W, H, box, R)
    # Deep starry indigo base
    body = make_vertical_gradient(
        W, H,
        [
            (0.0, (25, 33, 54, 232)),
            (0.48, (30, 41, 67, 234)),
            (1.0, (19, 25, 42, 238)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(body, body_mask))

    # Luminous starry center glow (#222E4A -> #364B7A)
    glow = make_radial_gradient(
        W, H, 0.5, 0.45, 0.46, 0.52,
        [(0.0, (58, 78, 124, 130)), (0.55, (38, 52, 84, 52)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(glow, body_mask))

    # Luminous champagne-gold outer border (2.1px)
    sw_out = int(round(2.1 * S))
    outer_ring = rounded_ring_mask(W, H, box, R, sw_out)
    rim_grad = make_vertical_gradient(
        W, H,
        [(0.0, (246, 229, 190, 255)), (0.5, (233, 210, 164, 245)), (1.0, (186, 155, 100, 248))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, outer_ring))

    # Double gold inner frame (5.5px inset)
    ins = int(round(5.5 * S))
    in_box = (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins)
    in_ring = rounded_ring_mask(W, H, in_box, max(4, R - ins), int(round(1.1 * S)))
    in_grad = make_vertical_gradient(
        W, H,
        [(0.0, (242, 223, 182, 165)), (0.5, (215, 190, 142, 90)), (1.0, (242, 223, 182, 155))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(in_grad, in_ring))

    # Side golden diamond filigree tips strictly inside the 40px left/right margins
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    lw = int(round(1.3 * S))
    for side in (-1, 1):
        cx = (box[0] + 19 * S) if side < 0 else (box[2] - 19 * S)
        # Vertical golden filigree spine connecting top & bottom diamond finials
        d.line([(cx, box[1] + 24 * S), (cx, box[3] - 24 * S)], fill=(233, 210, 164, 115), width=lw)
        # Top & bottom diamond finials inside 40px vertical borders
        for fy in (box[1] + 17 * S, box[3] - 17 * S):
            draw_four_point_star(d, cx, fy, 6.2 * S, 6.2 * S, fill=(244, 225, 184, 240), pinch=0.24)
            draw_diamond(d, cx, fy, 2.0 * S, 2.0 * S, fill=(255, 250, 236, 255))
        # Subtle outward micro-dot
        dx_out = cx - side * 7.5 * S
        draw_diamond(d, dx_out, (box[1] + box[3]) * 0.5, 2.4 * S, 3.8 * S, fill=(238, 216, 170, 195))
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


# ==============================================================================
# 2. Genshin Capsules / Buttons (160x88, border 30)
# ==============================================================================
def make_genshin_button(
    top_col,
    bot_col,
    outer_rim_top,
    outer_rim_bot,
    inner_line_col,
    diamond_col,
    sheen_col,
    glow_col=None,
    pressed=False,
):
    """
    160x88 9-slice capsule button (border 30).
    All curved endcaps (R=24 + pad=4 = 28 < 30) and side micro-diamonds (x=17 < 30) stay inside border 30.
    """
    w, h = 160, 88
    W, H = w * S, h * S
    R = 24 * S
    if pressed:
        box = (4 * S, 5 * S, W - 4 * S, H - 3 * S)
        shadow_a = 42
        shadow_oy = 1.0
    else:
        box = (4 * S, 3 * S, W - 4 * S, H - 5 * S)
        shadow_a = 88
        shadow_oy = 2.4

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (8, 10, 18, shadow_a), offset_y=shadow_oy, blur=2.6)

    body_mask = rounded_mask(W, H, box, R)
    grad = make_vertical_gradient(
        W, H,
        [(0.0, top_col), (0.52, lerp_rgba(top_col, bot_col, 0.45)), (1.0, bot_col)],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(grad, body_mask))

    # Optional warm center illumination (especially on pressed or primary confirm)
    if glow_col is not None:
        glow = make_radial_gradient(
            W, H, 0.5, 0.5, 0.50, 0.58,
            [(0.0, glow_col), (1.0, (glow_col[0], glow_col[1], glow_col[2], 0))],
        )
        canvas = Image.alpha_composite(canvas, apply_mask(glow, body_mask))

    # Delicate upper starlight/silk specular sheen
    sheen = make_vertical_gradient(
        W, H,
        [(0.0, sheen_col), (0.44, (sheen_col[0], sheen_col[1], sheen_col[2], 0)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(sheen, body_mask))

    # Outer champagne-gold / antique-bronze border (1.9px)
    sw_out = int(round(1.9 * S))
    outer_ring = rounded_ring_mask(W, H, box, R, sw_out)
    rim_grad = make_vertical_gradient(
        W, H,
        [(0.0, outer_rim_top), (0.5, lerp_rgba(outer_rim_top, outer_rim_bot, 0.45)), (1.0, outer_rim_bot)],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, outer_ring))

    # Inner double hairline inset (4.6px inside box)
    ins = int(round(4.6 * S))
    in_box = (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins)
    in_ring = rounded_ring_mask(W, H, in_box, max(4, R - ins), int(round(1.0 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), inner_line_col), in_ring))

    # Subtle golden diamond side accents strictly inside the 30px endcaps (small 4-point star so wide buttons show crisp glints)
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    cy = (box[1] + box[3]) * 0.5
    for cx in (box[0] + 11.5 * S, box[2] - 11.5 * S):
        draw_four_point_star(d, cx, cy, 3.2 * S, 3.2 * S, fill=(diamond_col[0], diamond_col[1], diamond_col[2], min(255, int(diamond_col[3] * 0.85))), pinch=0.32)
        draw_diamond(d, cx, cy, 1.3 * S, 1.3 * S, fill=(255, 250, 236, min(255, diamond_col[3] + 15)))
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


def build_all_buttons():
    """Return list of (filename, hi_res_img) for all 10 Genshin button states."""
    specs = [
        # btn_green: Genshin Iconic Primary Confirm Capsule (deep nocturne charcoal-indigo + double champagne-gold)
        (
            "btn_green",
            dict(
                top_col=(50, 59, 80, 255), bot_col=(36, 43, 59, 255),
                outer_rim_top=(245, 226, 185, 255), outer_rim_bot=(196, 165, 108, 255),
                inner_line_col=(185, 153, 96, 175),
                diamond_col=(242, 220, 172, 235),
                sheen_col=(246, 232, 198, 34),
                glow_col=(72, 86, 118, 54),
            ),
            dict(
                top_col=(34, 41, 58, 255), bot_col=(26, 31, 45, 255),
                outer_rim_top=(252, 237, 200, 255), outer_rim_bot=(218, 186, 126, 255),
                inner_line_col=(236, 208, 148, 210),
                diamond_col=(252, 236, 194, 250),
                sheen_col=(250, 232, 186, 26),
                glow_col=(214, 178, 108, 66),
            ),
        ),
        # btn_blue: Genshin Celestial Hydro-Indigo Active Capsule
        (
            "btn_blue",
            dict(
                top_col=(59, 87, 130, 255), bot_col=(41, 62, 96, 255),
                outer_rim_top=(240, 219, 176, 255), outer_rim_bot=(188, 158, 104, 255),
                inner_line_col=(224, 198, 148, 135),
                diamond_col=(238, 216, 168, 225),
                sheen_col=(214, 236, 255, 42),
                glow_col=(82, 122, 178, 52),
            ),
            dict(
                top_col=(44, 67, 104, 255), bot_col=(31, 48, 76, 255),
                outer_rim_top=(250, 234, 196, 255), outer_rim_bot=(212, 180, 122, 255),
                inner_line_col=(240, 216, 164, 180),
                diamond_col=(250, 232, 188, 245),
                sheen_col=(214, 236, 255, 24),
                glow_col=(104, 154, 214, 62),
            ),
        ),
        # btn_yellow: Genshin Mora Champagne-Gold Capsule (bright warm satin gold pairing with dark bronze WarmInk)
        (
            "btn_yellow",
            dict(
                top_col=(244, 212, 132, 255), bot_col=(222, 178, 86, 255),
                outer_rim_top=(186, 140, 62, 255), outer_rim_bot=(148, 106, 36, 255),
                inner_line_col=(255, 248, 224, 205),
                diamond_col=(186, 136, 52, 225),
                sheen_col=(255, 251, 234, 88),
                glow_col=(255, 232, 166, 72),
            ),
            dict(
                top_col=(224, 188, 106, 255), bot_col=(198, 152, 64, 255),
                outer_rim_top=(168, 124, 48, 255), outer_rim_bot=(132, 92, 28, 255),
                inner_line_col=(255, 242, 204, 180),
                diamond_col=(168, 118, 40, 235),
                sheen_col=(255, 248, 224, 46),
                glow_col=(248, 214, 132, 62),
            ),
        ),
        # btn_grey: Genshin Warm Parchment-Champagne Unselected Tab/Option Capsule
        (
            "btn_grey",
            dict(
                top_col=(239, 232, 217, 255), bot_col=(226, 216, 196, 255),
                outer_rim_top=(202, 182, 144, 255), outer_rim_bot=(176, 154, 114, 255),
                inner_line_col=(251, 248, 241, 215),
                diamond_col=(184, 158, 112, 210),
                sheen_col=(255, 253, 247, 115),
                glow_col=(255, 252, 244, 48),
            ),
            dict(
                top_col=(226, 217, 198, 255), bot_col=(212, 200, 178, 255),
                outer_rim_top=(186, 164, 124, 255), outer_rim_bot=(160, 138, 98, 255),
                inner_line_col=(246, 240, 226, 175),
                diamond_col=(166, 138, 90, 225),
                sheen_col=(255, 252, 244, 58),
                glow_col=(222, 206, 176, 40),
            ),
        ),
        # btn_red: Genshin Aristocratic Cinnabar-Garnet Capsule
        (
            "btn_red",
            dict(
                top_col=(150, 62, 66, 255), bot_col=(116, 43, 46, 255),
                outer_rim_top=(236, 212, 168, 255), outer_rim_bot=(188, 156, 106, 255),
                inner_line_col=(229, 204, 158, 135),
                diamond_col=(242, 220, 176, 228),
                sheen_col=(255, 226, 216, 36),
                glow_col=(182, 82, 82, 48),
            ),
            dict(
                top_col=(124, 48, 52, 255), bot_col=(94, 32, 36, 255),
                outer_rim_top=(248, 228, 188, 255), outer_rim_bot=(206, 174, 120, 255),
                inner_line_col=(240, 216, 168, 175),
                diamond_col=(250, 232, 192, 245),
                sheen_col=(255, 226, 216, 20),
                glow_col=(196, 94, 86, 56),
            ),
        ),
    ]
    out = []
    for base, norm_kw, press_kw in specs:
        out.append((f"{base}.png", make_genshin_button(pressed=False, **norm_kw)))
        out.append((f"{base}_pressed.png", make_genshin_button(pressed=True, **press_kw)))
    return out


# ==============================================================================
# 3. Utility 9-Slices & Medallions (Existing + New Genshin HUD/Modal Sprites)
# ==============================================================================
def make_input_light():
    """input.png (140x80, border 26): Warm sunken parchment-sand capsule for light modals."""
    w, h = 140, 80
    W, H = w * S, h * S
    R = 20 * S
    box = (3 * S, 3 * S, W - 3 * S, H - 3 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = rounded_mask(W, H, box, R)

    # Recessed warm parchment-sand fill (#E7DFCE) with subtle top inner shadow
    grad = make_vertical_gradient(
        W, H,
        [
            (0.0, (216, 206, 186, 255)),
            (0.18, (229, 221, 204, 255)),
            (0.55, (233, 225, 208, 255)),
            (1.0, (238, 231, 216, 255)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(grad, m))

    # Subtle bottom-inner warm rim lift
    sw_hi = int(round(1.2 * S))
    in_ring = rounded_ring_mask(W, H, (box[0] + sw_hi, box[1] + sw_hi, box[2] - sw_hi, box[3] - sw_hi), max(2, R - sw_hi), sw_hi)
    in_grad = make_vertical_gradient(
        W, H,
        [(0.0, (162, 144, 112, 75)), (0.35, (162, 144, 112, 0)), (0.75, (255, 252, 244, 0)), (1.0, (255, 252, 244, 145))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(in_grad, in_ring))

    # Antique gold-taupe outer border (#BBA67E)
    outer_ring = rounded_ring_mask(W, H, box, R, int(round(1.6 * S)))
    b_grad = make_vertical_gradient(W, H, [(0.0, (176, 154, 114, 255)), (1.0, (198, 178, 138, 255))])
    canvas = Image.alpha_composite(canvas, apply_mask(b_grad, outer_ring))
    return canvas


def make_bubble():
    """bubble.png (128x96, border 24): Warm alabaster-parchment speech bubble with gold trim."""
    w, h = 128, 96
    W, H = w * S, h * S
    R = 18 * S
    box = (4 * S, 3 * S, W - 4 * S, H - 5 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (14, 18, 28, 68), offset_y=2.0, blur=2.4)

    m = rounded_mask(W, H, box, R)
    grad = make_vertical_gradient(W, H, [(0.0, (250, 246, 236, 246)), (1.0, (238, 230, 214, 246))])
    canvas = Image.alpha_composite(canvas, apply_mask(grad, m))

    ring = rounded_ring_mask(W, H, box, R, int(round(1.5 * S)))
    b_grad = make_vertical_gradient(W, H, [(0.0, (216, 194, 148, 245)), (1.0, (186, 160, 112, 245))])
    canvas = Image.alpha_composite(canvas, apply_mask(b_grad, ring))
    return canvas


def make_bar_back():
    """bar_back.png (96x32, border 12): Dark nocturne-gold capsule track."""
    w, h = 96, 32
    W, H = w * S, h * S
    R = 11 * S
    box = (1 * S, 1 * S, W - 1 * S, H - 1 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = rounded_mask(W, H, box, R)
    grad = make_vertical_gradient(
        W, H,
        [(0.0, (12, 16, 26, 215)), (0.35, (18, 24, 38, 200)), (1.0, (24, 31, 48, 195))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(grad, m))
    ring = rounded_ring_mask(W, H, box, R, int(round(1.2 * S)))
    b_grad = make_vertical_gradient(W, H, [(0.0, (226, 204, 158, 165)), (1.0, (168, 142, 94, 130))])
    canvas = Image.alpha_composite(canvas, apply_mask(b_grad, ring))
    return canvas


def make_bar_fill():
    """bar_fill.png (96x32, border 12): Luminous celestial Anemo-teal to champagne-gold gradient fill."""
    w, h = 96, 32
    W, H = w * S, h * S
    R = 10 * S
    box = (2 * S, 2 * S, W - 2 * S, H - 2 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = rounded_mask(W, H, box, R)

    # Horizontal celestial Anemo-teal (#56D2BE) -> luminous champagne-gold (#F0D898)
    h_grad = make_horizontal_gradient(
        W, H,
        [
            (0.0, (78, 208, 192, 255)),
            (0.45, (126, 220, 198, 255)),
            (0.80, (224, 214, 158, 255)),
            (1.0, (244, 218, 148, 255)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(h_grad, m))

    # Vertical specular highlight + subtle bottom depth
    v_sheen = make_vertical_gradient(
        W, H,
        [(0.0, (255, 253, 244, 120)), (0.42, (255, 253, 244, 18)), (0.75, (20, 42, 46, 0)), (1.0, (18, 36, 42, 65))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(v_sheen, m))
    return canvas


def make_dot():
    """dot.png (96x96, border 0): Crisp anti-aliased white circle."""
    w = h = 96
    W, H = w * S, h * S
    pad = 3 * S
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(img).ellipse((pad, pad, W - pad, H - pad), fill=(255, 255, 255, 255))
    return img


def make_circular_medallion(size, body_top, body_bot, glow_col, rim_top, rim_bot, inner_alpha=80, diamond_col=None, shadow_a=96):
    """Shared Genshin circular dark-nocturne medallion with double champagne-gold ring & 4 cardinal diamonds."""
    W = H = size * S
    pad = 6 * S
    box = (pad, pad - 1 * S, W - pad, H - pad - 1 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, 0, (4, 8, 16, shadow_a), offset_y=2.4, blur=3.0, circle=True)

    m = circle_mask(W, H, box)
    body = make_vertical_gradient(W, H, [(0.0, body_top), (1.0, body_bot)])
    canvas = Image.alpha_composite(canvas, apply_mask(body, m))

    # Subtle radial core illumination
    glow = make_radial_gradient(
        W, H, 0.5, 0.42, 0.46, 0.46,
        [(0.0, glow_col), (0.70, (glow_col[0], glow_col[1], glow_col[2], int(glow_col[3] * 0.25))), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(glow, m))

    # Soft upper dome sheen
    sheen = make_vertical_gradient(
        W, H, [(0.0, (248, 236, 208, 28)), (0.40, (248, 236, 208, 0)), (1.0, (0, 0, 0, 0))]
    )
    canvas = Image.alpha_composite(canvas, apply_mask(sheen, m))

    # Outer 2.2px champagne-gold ring
    sw_out = int(round(2.2 * S))
    ring_out = circle_ring_mask(W, H, box, sw_out)
    rim_grad = make_vertical_gradient(W, H, [(0.0, rim_top), (0.5, lerp_rgba(rim_top, rim_bot, 0.45)), (1.0, rim_bot)])
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, ring_out))

    # 5px inset subtle astrological ring
    ins = int(round(5.4 * S))
    in_box = (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins)
    ring_in = circle_ring_mask(W, H, in_box, int(round(1.0 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (232, 210, 166, inner_alpha)), ring_in))

    # 4 cardinal micro-diamonds sitting gracefully on the ring boundary
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    cx = (box[0] + box[2]) * 0.5
    cy = (box[1] + box[3]) * 0.5
    r_mid = (box[2] - box[0]) * 0.5 - 3.6 * S
    d_col = diamond_col or (246, 230, 190, 238)
    for ang_deg in (0, 90, 180, 270):
        ang = math.radians(ang_deg)
        dx = cx + math.cos(ang) * r_mid
        dy = cy + math.sin(ang) * r_mid
        draw_diamond(d, dx, dy, 2.7 * S, 2.7 * S, fill=d_col)
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


def make_badge():
    """badge.png (128x128, border 0): Genshin circular dark-nocturne skill medallion."""
    return make_circular_medallion(
        128,
        body_top=(24, 31, 48, 224),
        body_bot=(14, 18, 30, 236),
        glow_col=(48, 64, 102, 86),
        rim_top=(244, 226, 184, 250),
        rim_bot=(174, 144, 90, 238),
        inner_alpha=92,
        diamond_col=(248, 232, 192, 245),
        shadow_a=105,
    )


# ==============================================================================
# 4. 14 NEW Genshin HUD & Modal Sprites (Exact Contract with Worker G2)
# ==============================================================================
def make_hud_medallion(pressed=False):
    """hud_medallion[_pressed].png (128x128, border 0)."""
    if pressed:
        return make_circular_medallion(
            128,
            body_top=(46, 58, 88, 228),
            body_bot=(34, 44, 68, 236),
            glow_col=(218, 184, 114, 78),
            rim_top=(252, 238, 200, 255),
            rim_bot=(214, 184, 126, 250),
            inner_alpha=130,
            diamond_col=(255, 246, 214, 255),
            shadow_a=65,
        )
    return make_circular_medallion(
        128,
        body_top=(20, 26, 40, 222),
        body_bot=(13, 17, 29, 236),
        glow_col=(48, 64, 104, 78),
        rim_top=(246, 225, 178, 250),
        rim_bot=(194, 162, 104, 242),
        inner_alpha=96,
        diamond_col=(248, 232, 192, 245),
        shadow_a=96,
    )


def make_hud_pill(pressed=False):
    """hud_pill[_pressed].png (160x64, border 22): 9-slice translucent nocturne HUD capsule."""
    w, h = 160, 64
    W, H = w * S, h * S
    R = 18 * S
    box = (3 * S, 3 * S, W - 3 * S, H - 4 * S) if pressed else (3 * S, 2 * S, W - 3 * S, H - 5 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, R, (5, 9, 18, 52 if pressed else 82), offset_y=1.4 if pressed else 2.2, blur=2.4)

    m = rounded_mask(W, H, box, R)
    if pressed:
        body = make_vertical_gradient(W, H, [(0.0, (44, 56, 84, 224)), (1.0, (32, 42, 64, 232))])
        rim_top, rim_bot = (248, 232, 192, 252), (208, 178, 122, 242)
        dot_col = (254, 242, 206, 250)
        glow_c = (212, 178, 112, 54)
    else:
        body = make_vertical_gradient(W, H, [(0.0, (22, 28, 43, 190)), (1.0, (15, 19, 30, 208))])
        rim_top, rim_bot = (228, 205, 158, 235), (176, 148, 98, 216)
        dot_col = (234, 212, 164, 215)
        glow_c = (44, 58, 92, 46)

    canvas = Image.alpha_composite(canvas, apply_mask(body, m))
    glow = make_radial_gradient(W, H, 0.5, 0.45, 0.48, 0.56, [(0.0, glow_c), (1.0, (0, 0, 0, 0))])
    canvas = Image.alpha_composite(canvas, apply_mask(glow, m))

    # 1.5px champagne-gold rim
    outer_ring = rounded_ring_mask(W, H, box, R, int(round(1.6 * S)))
    rim_grad = make_vertical_gradient(W, H, [(0.0, rim_top), (1.0, rim_bot)])
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, outer_ring))

    # Subtle inner hairline (4px inset)
    ins = int(round(4.0 * S))
    in_ring = rounded_ring_mask(W, H, (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins), max(4, R - ins), int(round(0.9 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (235, 214, 170, 52)), in_ring))

    # Tiny left/right inner gold diamond dots strictly inside 22px endcaps (x=11.5 < 22)
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    cy = (box[1] + box[3]) * 0.5
    for cx in (box[0] + 9.0 * S, box[2] - 9.0 * S):
        draw_diamond(d, cx, cy, 2.3 * S, 2.3 * S, fill=dot_col)
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


def make_input_dark():
    """input_dark.png (160x56, border 22): 9-slice dark translucent chat input capsule."""
    w, h = 160, 56
    W, H = w * S, h * S
    R = 18 * S
    box = (2 * S, 2 * S, W - 2 * S, H - 2 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = rounded_mask(W, H, box, R)

    # Dark recessed nocturne fill (rgba(13, 17, 27, 0.78))
    body = make_vertical_gradient(
        W, H,
        [(0.0, (10, 14, 23, 212)), (0.28, (14, 18, 29, 200)), (1.0, (18, 23, 36, 198))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(body, m))

    # 1.3px muted champagne border (#C4AC7D)
    ring = rounded_ring_mask(W, H, box, R, int(round(1.3 * S)))
    b_grad = make_vertical_gradient(W, H, [(0.0, (206, 182, 134, 210)), (1.0, (176, 152, 108, 175))])
    canvas = Image.alpha_composite(canvas, apply_mask(b_grad, ring))
    return canvas


def make_modal_header():
    """modal_header.png (256x96, border 32): Genshin deep starry-nocturne modal top header banner."""
    w, h = 256, 96
    W, H = w * S, h * S
    R = 22 * S
    box = (0, 0, W - 1, H - 1)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = rounded_top_mask(W, H, box, R)

    # Deep starry-nocturne header gradient (#1F2638 -> #29334B)
    body = make_vertical_gradient(
        W, H,
        [(0.0, (29, 36, 54, 255)), (0.55, (36, 45, 68, 255)), (1.0, (42, 53, 78, 255))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(body, m))

    # Subtle celestial twilight glow in upper center
    glow = make_radial_gradient(
        W, H, 0.5, 0.35, 0.45, 0.65,
        [(0.0, (66, 86, 132, 92)), (0.65, (42, 56, 90, 26)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(glow, m))

    # Subtle top champagne-gold rim along rounded top & side edges
    sw_top = int(round(1.6 * S))
    inner_m = rounded_top_mask(W, H, (sw_top, sw_top, W - 1 - sw_top, H), max(4, R - sw_top))
    top_ring = ImageChops.subtract(m, inner_m)
    top_rim = make_vertical_gradient(W, H, [(0.0, (232, 208, 160, 210)), (1.0, (186, 158, 108, 120))])
    canvas = Image.alpha_composite(canvas, apply_mask(top_rim, top_ring))

    # Subtle inset hairline along top/sides (5.5px inside)
    ins = int(round(5.5 * S))
    ins_o = rounded_top_mask(W, H, (ins, ins, W - 1 - ins, H), max(4, R - ins))
    ins_i = rounded_top_mask(W, H, (ins + S, ins + S, W - 1 - ins - S, H), max(4, R - ins - S))
    canvas = Image.alpha_composite(
        canvas,
        apply_mask(Image.new("RGBA", (W, H), (232, 210, 166, 62)), ImageChops.subtract(ins_o, ins_i)),
    )

    # 2.2px luminous champagne-gold bottom divider bar (#DFC696 with bright center highlight)
    bar_h = int(round(2.4 * S))
    bar_y0 = H - bar_h
    bar_grad = make_horizontal_gradient(
        W, bar_h,
        [
            (0.0, (176, 146, 92, 255)),
            (0.18, (223, 198, 150, 255)),
            (0.50, (248, 232, 192, 255)),
            (0.82, (223, 198, 150, 255)),
            (1.0, (176, 146, 92, 255)),
        ],
    )
    bar_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bar_layer.paste(bar_grad, (0, bar_y0))
    canvas = Image.alpha_composite(canvas, bar_layer)

    # Delicate corner 4-point star filigree inside the 32px left/right top borders
    canvas = draw_corner_filigree(
        canvas, (0, 0, W, H), inset_px=15.0, star_r=5.2,
        star_col=(238, 216, 170, 225),
        dot_col=(255, 248, 228, 245),
        line_col=(232, 209, 165, 92),
        top_only=True,
    )

    # Tiny gold diamond finials aligned beneath top stars inside 32px margins
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    for cx in (15 * S, W - 15 * S):
        draw_diamond(d, cx, H - 11 * S, 3.0 * S, 3.0 * S, fill=(238, 216, 170, 215))
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


def make_joy_ring():
    """joy_ring.png (256x256, border 0): Genshin mobile virtual joystick celestial compass ring."""
    w = h = 256
    W, H = w * S, h * S
    cx = cy = W * 0.5
    pad = 12 * S
    box = (pad, pad, W - pad, H - pad)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Soft translucent nocturne disc with radial edge accent
    m = circle_mask(W, H, box)
    disc = make_radial_gradient(
        W, H, 0.5, 0.5, 0.46, 0.46,
        [
            (0.0, (18, 23, 36, 76)),
            (0.68, (18, 23, 36, 102)),
            (0.94, (24, 31, 48, 134)),
            (1.0, (24, 31, 48, 144)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(disc, m))

    # Outer champagne-gold compass ring (3.2px for crisp mobile legibility)
    ring_out = circle_ring_mask(W, H, box, int(round(3.2 * S)))
    rim_grad = make_vertical_gradient(W, H, [(0.0, (246, 228, 188, 245)), (0.5, (228, 205, 158, 232)), (1.0, (188, 160, 108, 224))])
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, ring_out))

    # Inner fine astrological ring + dashed secondary orbit
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)

    ins1 = 11 * S
    r_in1 = (W - 2 * pad) * 0.5 - ins1
    d.ellipse((cx - r_in1, cy - r_in1, cx + r_in1, cy + r_in1), outline=(228, 205, 158, 86), width=int(round(1.3 * S)))

    # Dashed inner compass circle
    r_dash = 70 * S
    draw_dashed_circle(d, cx, cy, r_dash, num_dashes=24, dash_frac=0.52, width=int(round(1.6 * S)), fill=(228, 205, 158, 108), offset_deg=3.5)

    # Subtle center crosshair diamond
    r_core = 15 * S
    d.ellipse((cx - r_core, cy - r_core, cx + r_core, cy + r_core), outline=(228, 205, 158, 72), width=int(round(1.2 * S)))
    draw_four_point_star(d, cx, cy, 6.2 * S, 6.2 * S, fill=(238, 218, 174, 125), pinch=0.25)

    # 4 diagonal micro-diamond ticks (45/135/225/315 deg)
    r_diag = (W - 2 * pad) * 0.5 - 5.6 * S
    for ang_deg in (45, 135, 225, 315):
        ang = math.radians(ang_deg)
        dx = cx + math.cos(ang) * r_diag
        dy = cy + math.sin(ang) * r_diag
        draw_diamond(d, dx, dy, 3.8 * S, 3.8 * S, fill=(234, 212, 166, 195))

    # 4 cardinal 4-point star directional pointers (N/S/E/W)
    r_card = (W - 2 * pad) * 0.5 - 20.0 * S
    for ang_deg in (0, 90, 180, 270):
        ang = math.radians(ang_deg)
        px = cx + math.cos(ang) * r_card
        py = cy + math.sin(ang) * r_card
        # Soft golden glow behind cardinal star
        glow_r = 14 * S
        d.ellipse((px - glow_r, py - glow_r, px + glow_r, py + glow_r), fill=(242, 223, 182, 42))
        # Elongated pointer star oriented toward the cardinal edge
        if ang_deg in (90, 270):
            draw_four_point_star(d, px, py, 8.6 * S, 13.0 * S, fill=(250, 238, 210, 248), pinch=0.23)
        else:
            draw_four_point_star(d, px, py, 13.0 * S, 8.6 * S, fill=(250, 238, 210, 248), pinch=0.23)
        draw_diamond(d, px, py, 2.8 * S, 2.8 * S, fill=(255, 252, 242, 255))

    canvas = Image.alpha_composite(canvas, orn)
    return canvas


def make_joy_knob():
    """joy_knob.png (128x128, border 0): Luminous pearl-ivory & champagne-gold circular thumb gem."""
    w = h = 128
    W, H = w * S, h * S
    cx = cy = W * 0.5
    pad = 10 * S
    box = (pad, pad - 1 * S, W - pad, H - pad - 1 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    canvas = add_shadow(canvas, box, 0, (8, 12, 22, 118), offset_y=3.0, blur=3.6, circle=True)

    m = circle_mask(W, H, box)
    # Pearl-ivory radial gem face
    gem = make_radial_gradient(
        W, H, 0.45, 0.38, 0.48, 0.48,
        [
            (0.0, (255, 253, 247, 255)),
            (0.45, (248, 241, 226, 255)),
            (0.78, (234, 220, 192, 255)),
            (1.0, (212, 190, 148, 255)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(gem, m))

    # Crisp champagne-gold outer bezel (3.0px)
    ring_out = circle_ring_mask(W, H, box, int(round(3.0 * S)))
    bezel_grad = make_vertical_gradient(W, H, [(0.0, (248, 233, 196, 255)), (0.5, (224, 196, 140, 255)), (1.0, (168, 134, 78, 255))])
    canvas = Image.alpha_composite(canvas, apply_mask(bezel_grad, ring_out))

    # Recessed inner gold astrological ring
    ins = int(round(8.5 * S))
    ring_in = circle_ring_mask(W, H, (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins), int(round(1.3 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (196, 166, 110, 165)), ring_in))

    # 4-point golden star core + micro cardinal accents
    orn = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(orn)
    # Soft warm gold halo
    hr = 24 * S
    d.ellipse((cx - hr, cy - 1 * S - hr, cx + hr, cy - 1 * S + hr), fill=(232, 202, 138, 42))
    draw_four_point_star(d, cx, cy - 1 * S, 20 * S, 20 * S, fill=(202, 166, 98, 240), pinch=0.22)
    draw_four_point_star(d, cx, cy - 1 * S, 13 * S, 13 * S, fill=(242, 220, 168, 245), pinch=0.22)
    draw_diamond(d, cx, cy - 1 * S, 4.2 * S, 4.2 * S, fill=(255, 252, 240, 255))
    canvas = Image.alpha_composite(canvas, orn)
    return canvas


# ==============================================================================
# 5. Crisp Champagne-Ivory (#FAF3E4) + Gold-Accented Genshin Vector Icons (96x96)
# ==============================================================================
def finish_icon(shape_img):
    """Add soft nocturne drop shadow behind a crisp supersampled Genshin fantasy icon."""
    W, H = shape_img.size
    _, _, _, a = shape_img.split()
    sh = Image.new("RGBA", (W, H), (10, 14, 24, 0))
    sh.putalpha(a.point(lambda v: int(v * 0.36)))
    sh_shifted = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sh_shifted.paste(sh, (0, int(round(2.0 * S))))
    sh_shifted = sh_shifted.filter(ImageFilter.GaussianBlur(radius=2.0 * S))
    return Image.alpha_composite(sh_shifted, shape_img)


def new_icon_canvas():
    """Create 96x96 @ 4x (384x384) icon canvas."""
    W = H = 96 * S
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img), W


def icon_gear():
    """Genshin Paimon-Star / 8-Point Celestial Compass Rose."""
    img, d, W = new_icon_canvas()
    cx = cy = 48 * S
    # 4 diagonal secondary star rays in antique gold
    draw_four_point_star(d, cx, cy, 29 * S, 29 * S, fill=GOLD_ACCENT, pinch=0.22, angle_deg=45)
    # Thin celestial golden compass orbit
    r_orb = 20.5 * S
    d.ellipse((cx - r_orb, cy - r_orb, cx + r_orb, cy + r_orb), outline=GOLD_ACCENT, width=int(round(3.0 * S)))
    # Large primary 4-point concave Paimon star in crisp champagne-ivory
    draw_four_point_star(d, cx, cy, 38 * S, 38 * S, fill=IVORY_ICON, pinch=0.20, angle_deg=0)
    # Cut delicate center ring & place golden diamond core
    r_hole = 9.0 * S
    d.ellipse((cx - r_hole, cy - r_hole, cx + r_hole, cy + r_hole), fill=(0, 0, 0, 0))
    draw_four_point_star(d, cx, cy, 6.2 * S, 6.2 * S, fill=GOLD_SPARK, pinch=0.26)
    return finish_icon(img)


def icon_dash():
    """Genshin Anemo Wind-Wing Swiftness Crest (smooth bezier-curved twin falcon plumes + star spark)."""
    img, d, W = new_icon_canvas()
    # Sleek tapered wind streaks trailing on left
    draw_tapered_blade(d, (10 * S, 34 * S), (32 * S, 30 * S), 1.4 * S, 4.4 * S, GOLD_ACCENT)
    draw_tapered_blade(d, (7 * S, 49 * S), (36 * S, 46 * S), 1.6 * S, 5.2 * S, IVORY_SOFT)
    draw_tapered_blade(d, (13 * S, 64 * S), (33 * S, 61 * S), 1.4 * S, 4.2 * S, GOLD_ACCENT)

    # Smooth bezier-curved upper falcon wing plume
    upper_pts = (
        _quad_bezier((20 * S, 40 * S), (46 * S, 16 * S), (82 * S, 15 * S), 16)
        + _quad_bezier((82 * S, 15 * S), (68 * S, 34 * S), (44 * S, 46 * S), 14)
        + _quad_bezier((44 * S, 46 * S), (32 * S, 47 * S), (20 * S, 40 * S), 8)
    )
    d.polygon(upper_pts, fill=IVORY_ICON)

    # Smooth bezier-curved secondary lower wind plume
    lower_pts = (
        _quad_bezier((24 * S, 60 * S), (52 * S, 45 * S), (84 * S, 45 * S), 16)
        + _quad_bezier((84 * S, 45 * S), (68 * S, 68 * S), (40 * S, 78 * S), 14)
        + _quad_bezier((40 * S, 78 * S), (32 * S, 71 * S), (24 * S, 60 * S), 8)
    )
    d.polygon(lower_pts, fill=IVORY_ICON)

    # Delicate golden feather spine accent inside each plume
    draw_tapered_blade(d, (31 * S, 38 * S), (68 * S, 23 * S), 2.8 * S, 0.8 * S, GOLD_ACCENT)
    draw_tapered_blade(d, (36 * S, 62 * S), (72 * S, 52 * S), 2.8 * S, 0.8 * S, GOLD_ACCENT)

    # Bright 4-point Anemo star spark at leading front
    draw_four_point_star(d, 78 * S, 32 * S, 10.0 * S, 10.0 * S, fill=GOLD_SPARK, pinch=0.20)
    return finish_icon(img)


def icon_grab():
    """Clean fantasy gauntlet / telekinesis star-hand crest."""
    img, d, W = new_icon_canvas()
    # Sculpted gauntlet wrist cuff in gold
    d.rounded_rectangle((31 * S, 73 * S, 65 * S, 83 * S), radius=4 * S, fill=GOLD_ACCENT)
    # Palm base
    d.rounded_rectangle((28 * S, 41 * S, 68 * S, 74 * S), radius=14 * S, fill=IVORY_ICON)
    # 4 gracefully proportioned fingers
    fingers = [
        (29.5, 22, 37.5, 48),
        (39.5, 16, 47.5, 47),
        (49.5, 18, 57.5, 47),
        (59.5, 25, 67.0, 50),
    ]
    for x0, y0, x1, y1 in fingers:
        d.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), radius=4.0 * S, fill=IVORY_ICON)
    # Angled thumb on left
    draw_thick_line(d, (30 * S, 61 * S), (18 * S, 47 * S), int(round(9.2 * S)), IVORY_ICON)
    # Recessed telekinesis star emblem in palm center
    d.ellipse((38 * S, 48 * S, 58 * S, 68 * S), fill=(0, 0, 0, 0))
    draw_four_point_star(d, 48 * S, 58 * S, 9.5 * S, 9.5 * S, fill=GOLD_SPARK, pinch=0.22)
    return finish_icon(img)


def icon_close():
    """Elegant flared Genshin X with tiny golden center diamond cut."""
    img, d, W = new_icon_canvas()
    cx = cy = 48 * S
    # 4 flared sword-like arms meeting at center
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        p0 = (cx + sx * 6 * S, cy + sy * 6 * S)
        p1 = (cx + sx * 28 * S, cy + sy * 28 * S)
        draw_tapered_blade(d, p0, p1, 6.2 * S, 9.5 * S, IVORY_ICON)
        # Sharp pointed finial tip
        tip = (cx + sx * 32 * S, cy + sy * 32 * S)
        draw_tapered_blade(d, p1, tip, 9.5 * S, 1.4 * S, IVORY_ICON)
    # Crisp center golden diamond knot
    draw_diamond(d, cx, cy, 7.2 * S, 7.2 * S, fill=GOLD_ACCENT)
    draw_diamond(d, cx, cy, 3.2 * S, 3.2 * S, fill=(0, 0, 0, 0))
    return finish_icon(img)


def icon_people():
    """Fantasy adventurer duo crest in ivory & soft gold."""
    img, d, W = new_icon_canvas()
    # Companion silhouette (right-back)
    d.ellipse((52 * S, 22 * S, 72 * S, 42 * S), fill=GOLD_ACCENT)
    d.pieslice((41 * S, 46 * S, 85 * S, 88 * S), start=180, end=360, fill=GOLD_ACCENT)
    # Cut crisp separation gap
    d.ellipse((20 * S, 16 * S, 50 * S, 46 * S), fill=(0, 0, 0, 0))
    d.pieslice((9 * S, 45 * S, 63 * S, 95 * S), start=180, end=360, fill=(0, 0, 0, 0))
    # Primary adventurer (left-front)
    d.ellipse((23 * S, 19 * S, 47 * S, 43 * S), fill=IVORY_ICON)
    d.pieslice((12 * S, 48 * S, 58 * S, 92 * S), start=180, end=360, fill=IVORY_ICON)
    # Clean bottom trim + subtle golden cloak clasp diamond
    d.rectangle((0, 74 * S, W, W), fill=(0, 0, 0, 0))
    draw_four_point_star(d, 35 * S, 61 * S, 5.5 * S, 5.5 * S, fill=GOLD_BRONZE, pinch=0.26)
    return finish_icon(img)


def icon_ping():
    """Refined tapered celestial signal pillars."""
    img, d, W = new_icon_canvas()
    heights = [20, 33, 47, 62]
    for i, bh in enumerate(heights):
        x0 = (15 + i * 17) * S
        x1 = x0 + 11.5 * S
        y1 = 78 * S
        y0 = y1 - bh * S
        col = GOLD_ACCENT if i == 3 else IVORY_ICON
        d.rounded_rectangle((x0, y0, x1, y1), radius=4.5 * S, fill=col)
    # Fine golden baseline bar
    d.rounded_rectangle((13 * S, 81 * S, 83 * S, 84.5 * S), radius=1.8 * S, fill=GOLD_ACCENT)
    return finish_icon(img)


def icon_sound():
    """Fantasy speaker silhouette with dual golden sound-wave arcs."""
    img, d, W = new_icon_canvas()
    d.rounded_rectangle((14 * S, 36 * S, 31 * S, 60 * S), radius=4.5 * S, fill=IVORY_ICON)
    d.polygon([(27 * S, 36 * S), (50 * S, 19 * S), (50 * S, 77 * S), (27 * S, 60 * S)], fill=IVORY_ICON)
    # Golden wave arcs
    d.arc((43 * S, 29 * S, 69 * S, 67 * S), start=-54, end=54, fill=GOLD_ACCENT, width=int(round(5.6 * S)))
    d.arc((50 * S, 18 * S, 83 * S, 78 * S), start=-54, end=54, fill=IVORY_ICON, width=int(round(5.6 * S)))
    return finish_icon(img)


def icon_music():
    """Graceful fantasy beamed eighth-note with golden star sparkle."""
    img, d, W = new_icon_canvas()
    draw_thick_line(d, (35 * S, 66 * S), (35 * S, 24 * S), int(round(6.6 * S)), IVORY_ICON)
    draw_thick_line(d, (70 * S, 60 * S), (70 * S, 18 * S), int(round(6.6 * S)), IVORY_ICON)
    d.polygon([(32 * S, 22 * S), (73 * S, 15 * S), (73 * S, 27 * S), (32 * S, 34 * S)], fill=IVORY_ICON)
    # Golden secondary beam line
    d.polygon([(32 * S, 36 * S), (73 * S, 29 * S), (73 * S, 34 * S), (32 * S, 41 * S)], fill=GOLD_ACCENT)
    d.ellipse((17 * S, 58 * S, 39 * S, 77 * S), fill=IVORY_ICON)
    d.ellipse((52 * S, 52 * S, 74 * S, 71 * S), fill=IVORY_ICON)
    draw_four_point_star(d, 22 * S, 26 * S, 7.5 * S, 7.5 * S, fill=GOLD_SPARK, pinch=0.22)
    return finish_icon(img)


def icon_chat():
    """Sleek fantasy speech scroll bubble with 3 golden diamond dots."""
    img, d, W = new_icon_canvas()
    d.rounded_rectangle((12 * S, 17 * S, 84 * S, 67 * S), radius=16 * S, fill=IVORY_ICON)
    d.polygon([(26 * S, 63 * S), (20 * S, 81 * S), (44 * S, 65 * S)], fill=IVORY_ICON)
    # 3 crisp diamond dots punched & accented in gold
    for cx in (32, 48, 64):
        draw_diamond(d, cx * S, 42 * S, 5.2 * S, 5.2 * S, fill=GOLD_BRONZE)
        draw_diamond(d, cx * S, 42 * S, 2.2 * S, 2.2 * S, fill=GOLD_SPARK)
    return finish_icon(img)


def icon_smile():
    """Charming expressive fantasy smile medallion with golden sparkle."""
    img, d, W = new_icon_canvas()
    d.ellipse((14 * S, 14 * S, 82 * S, 82 * S), outline=IVORY_ICON, width=int(round(6.6 * S)))
    # Joyful curved eyes
    d.arc((27 * S, 32 * S, 43 * S, 48 * S), start=200, end=340, fill=IVORY_ICON, width=int(round(5.4 * S)))
    d.arc((53 * S, 32 * S, 69 * S, 48 * S), start=200, end=340, fill=IVORY_ICON, width=int(round(5.4 * S)))
    # Warm smile arc
    d.arc((28 * S, 38 * S, 68 * S, 68 * S), start=22, end=158, fill=GOLD_ACCENT, width=int(round(6.0 * S)))
    # Tiny star glint at top-right rim
    draw_four_point_star(d, 76 * S, 20 * S, 8.5 * S, 8.5 * S, fill=GOLD_SPARK, pinch=0.20)
    return finish_icon(img)


def icon_coin():
    """Genshin Mora Trefoil Coin (antique brushed gold medallion + triquetra-star emblem)."""
    img, d, W = new_icon_canvas()
    cx = cy = 48 * S
    # Outer antique bronze rim
    d.ellipse((10 * S, 10 * S, 86 * S, 86 * S), fill=(176, 134, 58, 255))
    # Main brushed champagne-gold face
    d.ellipse((14 * S, 14 * S, 82 * S, 82 * S), fill=(234, 194, 104, 255))
    # Upper warm highlight crescent
    d.arc((15 * S, 15 * S, 81 * S, 81 * S), start=200, end=340, fill=(255, 244, 202, 240), width=int(round(3.6 * S)))
    # Recessed inner ring
    d.ellipse((21 * S, 21 * S, 75 * S, 75 * S), outline=(182, 136, 56, 235), width=int(round(3.2 * S)))
    d.ellipse((23 * S, 23 * S, 73 * S, 73 * S), outline=(252, 236, 184, 180), width=int(round(1.6 * S)))
    # Iconic Mora Trefoil (3 interlocking golden petals + central 4-point star)
    for k in range(3):
        ang = math.radians(-90 + k * 120)
        px = cx + math.cos(ang) * 11.5 * S
        py = cy + math.sin(ang) * 11.5 * S
        r_lobe = 11.5 * S
        d.ellipse((px - r_lobe, py - r_lobe, px + r_lobe, py + r_lobe), outline=(255, 248, 222, 250), width=int(round(3.8 * S)))
    draw_four_point_star(d, cx, cy, 10.5 * S, 10.5 * S, fill=(255, 250, 228, 255), pinch=0.22)
    return finish_icon(img)


def icon_trophy():
    """Royal fantasy chalice with ornate curved handles & golden star."""
    img, d, W = new_icon_canvas()
    # Ornate curved side handles
    d.arc((12 * S, 20 * S, 36 * S, 48 * S), start=85, end=275, fill=GOLD_ACCENT, width=int(round(5.6 * S)))
    d.arc((60 * S, 20 * S, 84 * S, 48 * S), start=-95, end=95, fill=GOLD_ACCENT, width=int(round(5.6 * S)))
    # Chalice bowl
    d.rounded_rectangle((24 * S, 15 * S, 72 * S, 56 * S), radius=18 * S, fill=IVORY_ICON)
    d.rectangle((24 * S, 15 * S, 72 * S, 34 * S), fill=IVORY_ICON)
    # Rim molding bar
    d.rounded_rectangle((21 * S, 13 * S, 75 * S, 20 * S), radius=3.5 * S, fill=GOLD_ACCENT)
    # Sculpted stem & flared pedestal base
    d.rectangle((43 * S, 54 * S, 53 * S, 70 * S), fill=IVORY_ICON)
    d.polygon([(33 * S, 70 * S), (63 * S, 70 * S), (69 * S, 81 * S), (27 * S, 81 * S)], fill=IVORY_ICON)
    d.rounded_rectangle((25 * S, 78 * S, 71 * S, 84 * S), radius=3 * S, fill=GOLD_ACCENT)
    # Golden 4-point star emblem in chalice center
    draw_four_point_star(d, 48 * S, 35 * S, 10.0 * S, 10.0 * S, fill=GOLD_BRONZE, pinch=0.22)
    draw_four_point_star(d, 48 * S, 35 * S, 6.0 * S, 6.0 * S, fill=GOLD_SPARK, pinch=0.24)
    return finish_icon(img)


def icon_clock():
    """Celestial pocket-astrolabe clock with cardinal gold ticks."""
    img, d, W = new_icon_canvas()
    cx = cy = 48 * S
    d.ellipse((14 * S, 14 * S, 82 * S, 82 * S), outline=IVORY_ICON, width=int(round(6.2 * S)))
    # Top crown ring
    d.arc((39 * S, 5 * S, 57 * S, 20 * S), start=180, end=360, fill=GOLD_ACCENT, width=int(round(4.0 * S)))
    # 4 cardinal golden diamond ticks
    for ang_deg in (0, 90, 180, 270):
        ang = math.radians(ang_deg)
        tx = cx + math.cos(ang) * 26.5 * S
        ty = cy + math.sin(ang) * 26.5 * S
        draw_diamond(d, tx, ty, 3.0 * S, 3.0 * S, fill=GOLD_ACCENT)
    # Sculpted hands
    draw_tapered_blade(d, (cx, cy), (cx, 27 * S), 5.6 * S, 2.2 * S, IVORY_ICON)
    draw_tapered_blade(d, (cx, cy), (65 * S, 56 * S), 5.4 * S, 2.2 * S, GOLD_ACCENT)
    draw_diamond(d, cx, cy, 5.2 * S, 5.2 * S, fill=GOLD_SPARK)
    return finish_icon(img)


# --- 6 NEW Genshin HUD Icons (96x96) ---
def icon_wardrobe():
    """icon_wardrobe.png (96x96): Genshin royal tunic/dress & 4-point star sparkle silhouette."""
    img, d, W = new_icon_canvas()
    cx = 48 * S
    # Hanger / collar crown loop
    d.arc((41 * S, 9 * S, 55 * S, 22 * S), start=175, end=375, fill=GOLD_ACCENT, width=int(round(3.8 * S)))
    # Flowing royal flared tunic / dress silhouette
    dress = [
        (36 * S, 21 * S),
        (20 * S, 32 * S),
        (16 * S, 46 * S),
        (29 * S, 49 * S),
        (32 * S, 41 * S),
        (33 * S, 50 * S),
        (21 * S, 81 * S),
        (48 * S, 85 * S),
        (75 * S, 81 * S),
        (63 * S, 50 * S),
        (64 * S, 41 * S),
        (67 * S, 49 * S),
        (80 * S, 46 * S),
        (76 * S, 32 * S),
        (60 * S, 21 * S),
        (48 * S, 27 * S),
    ]
    d.polygon(dress, fill=IVORY_ICON)
    # Golden royal waist sash & collar diamond
    d.polygon([(33 * S, 47 * S), (63 * S, 47 * S), (64 * S, 52.5 * S), (32 * S, 52.5 * S)], fill=GOLD_ACCENT)
    draw_four_point_star(d, cx, 50 * S, 6.2 * S, 6.2 * S, fill=GOLD_SPARK, pinch=0.24)
    # Floating star sparkle at top-right
    draw_four_point_star(d, 77 * S, 21 * S, 9.2 * S, 9.2 * S, fill=GOLD_SPARK, pinch=0.20)
    return finish_icon(img)


def icon_pet():
    """icon_pet.png (96x96): Adorable companion paw crest with tiny crown/star."""
    img, d, W = new_icon_canvas()
    # Tiny golden royal crown above paw
    crown = [
        (34 * S, 23 * S),
        (31 * S, 11 * S),
        (41 * S, 17 * S),
        (48 * S, 9 * S),
        (55 * S, 17 * S),
        (65 * S, 11 * S),
        (62 * S, 23 * S),
    ]
    d.polygon(crown, fill=GOLD_ACCENT)

    # 4 plump toe beans
    toes = [
        (16, 40, 31, 57),
        (32, 29, 46, 47),
        (50, 29, 64, 47),
        (65, 40, 80, 57),
    ]
    for x0, y0, x1, y1 in toes:
        d.ellipse((x0 * S, y0 * S, x1 * S, y1 * S), fill=IVORY_ICON)

    # Plump heart-like main paw pad
    d.ellipse((24 * S, 51 * S, 72 * S, 85 * S), fill=IVORY_ICON)
    d.ellipse((32 * S, 46 * S, 64 * S, 74 * S), fill=IVORY_ICON)
    # Warm golden star mark nestled inside paw pad
    draw_four_point_star(d, 48 * S, 67 * S, 8.2 * S, 8.2 * S, fill=GOLD_BRONZE, pinch=0.24)
    draw_diamond(d, 48 * S, 67 * S, 3.0 * S, 3.0 * S, fill=GOLD_SPARK)
    return finish_icon(img)


def icon_shop():
    """icon_shop.png (96x96): Mora treasure pouch / boutique gift emblem with star."""
    img, d, W = new_icon_canvas()
    # Flared cinched pouch neck top
    neck = [
        (32 * S, 15 * S),
        (41 * S, 19 * S),
        (48 * S, 14 * S),
        (55 * S, 19 * S),
        (64 * S, 15 * S),
        (58 * S, 32 * S),
        (38 * S, 32 * S),
    ]
    d.polygon(neck, fill=IVORY_ICON)
    # Rounded treasure pouch belly
    d.ellipse((17 * S, 31 * S, 79 * S, 85 * S), fill=IVORY_ICON)
    # Golden drawstring cinch ribbon & hanging tassels
    d.rounded_rectangle((33 * S, 29 * S, 63 * S, 36.5 * S), radius=3.5 * S, fill=GOLD_ACCENT)
    draw_tapered_blade(d, (57 * S, 34 * S), (72 * S, 45 * S), 4.0 * S, 2.2 * S, GOLD_ACCENT)
    draw_diamond(d, 73 * S, 46 * S, 3.4 * S, 3.4 * S, fill=GOLD_SPARK)
    # Recessed golden Mora star crest on pouch front
    d.ellipse((34 * S, 45 * S, 62 * S, 73 * S), outline=GOLD_BRONZE, width=int(round(3.0 * S)))
    draw_four_point_star(d, 48 * S, 59 * S, 11.5 * S, 11.5 * S, fill=GOLD_BRONZE, pinch=0.22)
    draw_four_point_star(d, 48 * S, 59 * S, 6.2 * S, 6.2 * S, fill=GOLD_SPARK, pinch=0.24)
    return finish_icon(img)


def icon_home():
    """icon_home.png (96x96): Serenitea fantasy cottage silhouette with curved eaves & star."""
    img, d, W = new_icon_canvas()
    # Gracefully upturned Serenitea-style curved roof
    roof = [
        (48 * S, 15 * S),
        (68 * S, 31 * S),
        (86 * S, 42 * S),
        (81 * S, 49 * S),
        (48 * S, 27 * S),
        (15 * S, 49 * S),
        (10 * S, 42 * S),
        (28 * S, 31 * S),
    ]
    d.polygon(roof, fill=IVORY_ICON)
    # Roof golden spire finial
    draw_four_point_star(d, 48 * S, 13 * S, 6.8 * S, 8.2 * S, fill=GOLD_SPARK, pinch=0.22)
    # Cottage walls
    d.polygon([(23 * S, 44 * S), (48 * S, 28 * S), (73 * S, 44 * S), (73 * S, 81 * S), (23 * S, 81 * S)], fill=IVORY_ICON)
    # Golden foundation plinth
    d.rounded_rectangle((18 * S, 78 * S, 78 * S, 84 * S), radius=2.6 * S, fill=GOLD_ACCENT)
    # Cut arched doorway
    d.rounded_rectangle((39 * S, 54 * S, 57 * S, 81 * S), radius=9 * S, fill=(0, 0, 0, 0))
    d.rectangle((39 * S, 64 * S, 57 * S, 81 * S), fill=(0, 0, 0, 0))
    # Glowing golden round attic window
    d.ellipse((42 * S, 37 * S, 54 * S, 49 * S), fill=GOLD_BRONZE)
    draw_diamond(d, 48 * S, 43 * S, 3.2 * S, 3.2 * S, fill=GOLD_SPARK)
    return finish_icon(img)


def icon_camera():
    """icon_camera.png (96x96): Genshin Kamera lens aperture silhouette with corner sparkle."""
    img, d, W = new_icon_canvas()
    # Top viewfinder prism hump
    d.polygon([(33 * S, 21 * S), (63 * S, 21 * S), (69 * S, 32 * S), (27 * S, 32 * S)], fill=IVORY_ICON)
    # Shutter button on top-left
    d.rounded_rectangle((18 * S, 25 * S, 27 * S, 31 * S), radius=2.5 * S, fill=GOLD_ACCENT)
    # Main Kamera body
    d.rounded_rectangle((12 * S, 30 * S, 84 * S, 78 * S), radius=12 * S, fill=IVORY_ICON)
    # Cut circular lens cavity
    cx, cy = 48 * S, 54 * S
    d.ellipse((cx - 19 * S, cy - 19 * S, cx + 19 * S, cy + 19 * S), fill=(0, 0, 0, 0))
    # Concentric golden aperture lens ring & star iris
    d.ellipse((cx - 15 * S, cy - 15 * S, cx + 15 * S, cy + 15 * S), outline=GOLD_ACCENT, width=int(round(4.4 * S)))
    draw_four_point_star(d, cx, cy, 8.0 * S, 8.0 * S, fill=GOLD_SPARK, pinch=0.22)
    # Corner viewfinder sparkle at top-right
    draw_four_point_star(d, 78 * S, 18 * S, 9.5 * S, 9.5 * S, fill=GOLD_SPARK, pinch=0.20)
    return finish_icon(img)


def icon_aerial():
    """icon_aerial.png (96x96): Genshin Wind-Glider outspread twin layered wings silhouette."""
    img, d, W = new_icon_canvas()
    cx = 48 * S
    for side in (-1, 1):
        # Upper primary soaring wing
        primary = [
            (cx + side * 4 * S, 40 * S),
            (cx + side * 20 * S, 24 * S),
            (cx + side * 42 * S, 21 * S),
            (cx + side * 35 * S, 37 * S),
            (cx + side * 40 * S, 42 * S),
            (cx + side * 25 * S, 52 * S),
            (cx + side * 7 * S, 51 * S),
        ]
        d.polygon(primary, fill=IVORY_ICON)
        # Secondary lower gliding feather fan
        secondary = [
            (cx + side * 8 * S, 53 * S),
            (cx + side * 32 * S, 54 * S),
            (cx + side * 26 * S, 66 * S),
            (cx + side * 14 * S, 64 * S),
            (cx + side * 19 * S, 76 * S),
            (cx + side * 6 * S, 66 * S),
        ]
        d.polygon(secondary, fill=IVORY_SOFT)
        # Golden wing spar highlight
        draw_tapered_blade(d, (cx + side * 8 * S, 42 * S), (cx + side * 34 * S, 29 * S), 2.8 * S, 1.0 * S, GOLD_ACCENT)

    # Central golden Wind-Glider clasp & top Anemo 4-point star
    draw_diamond(d, cx, 49 * S, 7.5 * S, 11.0 * S, fill=GOLD_ACCENT)
    draw_diamond(d, cx, 49 * S, 3.4 * S, 5.5 * S, fill=GOLD_SPARK)
    draw_four_point_star(d, cx, 23 * S, 9.5 * S, 9.5 * S, fill=GOLD_SPARK, pinch=0.20)
    return finish_icon(img)


# ==============================================================================
# 6. App Icon (256x256): Tropical Fantasy Island Crest with Golden Starry Frame
# ==============================================================================
def make_app_icon():
    """Polished 256x256 Genshin-inspired fantasy tropical island crest with golden starry frame."""
    w = h = 256
    W, H = w * S, h * S
    R = 54 * S
    box = (8 * S, 8 * S, W - 8 * S, H - 8 * S)
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    mask = rounded_mask(W, H, box, R)

    # Celestial twilight-azure sky to deep cerulean sea
    bg = make_vertical_gradient(
        W, H,
        [
            (0.0, (24, 40, 76, 255)),
            (0.38, (46, 108, 178, 255)),
            (0.62, (74, 178, 214, 255)),
            (0.74, (36, 134, 184, 255)),
            (1.0, (22, 62, 118, 255)),
        ],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(bg, mask))

    # Golden sunset/sunrise halo glow behind island
    halo = make_radial_gradient(
        W, H, 0.50, 0.42, 0.44, 0.42,
        [(0.0, (255, 236, 174, 165)), (0.55, (244, 206, 128, 52)), (1.0, (0, 0, 0, 0))],
    )
    canvas = Image.alpha_composite(canvas, apply_mask(halo, mask))

    art = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(art)

    # Twinkling celestial 4-point stars in upper sky
    for sx, sy, sr in ((56, 52, 8.0), (196, 48, 10.5), (164, 72, 5.5), (84, 82, 5.0)):
        draw_four_point_star(d, sx * S, sy * S, sr * S, sr * S, fill=(252, 240, 200, 235), pinch=0.20)

    # Golden sun/celestial orb
    d.ellipse((150 * S, 44 * S, 204 * S, 98 * S), fill=(252, 224, 138, 245))
    d.ellipse((158 * S, 52 * S, 196 * S, 90 * S), fill=(255, 245, 204, 255))

    # Soft stylized clouds
    for cx, cy, rad in ((58, 94, 17), (78, 88, 21), (98, 95, 15)):
        d.ellipse(((cx - rad) * S, (cy - rad) * S, (cx + rad) * S, (cy + rad) * S), fill=(250, 244, 230, 195))

    # Shimmering ocean swell
    d.pieslice((-24 * S, 158 * S, 280 * S, 294 * S), start=180, end=360, fill=(28, 114, 172, 255))
    d.pieslice((16 * S, 166 * S, 240 * S, 266 * S), start=180, end=360, fill=(44, 150, 196, 220))

    # Golden sandy beach + lush fantasy emerald terraced island
    d.ellipse((34 * S, 134 * S, 222 * S, 222 * S), fill=(240, 212, 148, 255))
    d.ellipse((46 * S, 114 * S, 210 * S, 202 * S), fill=(52, 168, 128, 255))
    d.ellipse((64 * S, 116 * S, 190 * S, 176 * S), fill=(84, 200, 148, 255))

    # Fantasy golden temple pavilion / island spire silhouette at summit
    d.polygon([(112 * S, 126 * S), (128 * S, 86 * S), (144 * S, 126 * S)], fill=(250, 243, 228, 255))
    d.polygon([(98 * S, 126 * S), (128 * S, 108 * S), (158 * S, 126 * S), (152 * S, 132 * S), (104 * S, 132 * S)], fill=(232, 200, 132, 255))
    d.rounded_rectangle((112 * S, 130 * S, 144 * S, 152 * S), radius=4 * S, fill=(247, 240, 224, 255))
    d.rounded_rectangle((122 * S, 137 * S, 134 * S, 152 * S), radius=6 * S, fill=(42, 58, 92, 255))
    draw_four_point_star(d, 128 * S, 76 * S, 12.0 * S, 14.0 * S, fill=(255, 244, 196, 255), pinch=0.20)

    # Golden sea shimmer ripples
    d.arc((44 * S, 194 * S, 120 * S, 216 * S), start=12, end=168, fill=(246, 230, 184, 175), width=int(round(3.6 * S)))
    d.arc((134 * S, 206 * S, 214 * S, 228 * S), start=12, end=168, fill=(246, 230, 184, 175), width=int(round(3.6 * S)))

    canvas = Image.alpha_composite(canvas, apply_mask(art, mask))

    # Luxurious double champagne-gold starry frame
    ring_out = rounded_ring_mask(W, H, box, R, int(round(5.0 * S)))
    rim_grad = make_vertical_gradient(W, H, [(0.0, (248, 232, 192, 255)), (0.5, (218, 190, 134, 255)), (1.0, (162, 128, 72, 255))])
    canvas = Image.alpha_composite(canvas, apply_mask(rim_grad, ring_out))

    ins = int(round(10.5 * S))
    ring_in = rounded_ring_mask(W, H, (box[0] + ins, box[1] + ins, box[2] - ins, box[3] - ins), max(8, R - ins), int(round(1.6 * S)))
    canvas = Image.alpha_composite(canvas, apply_mask(Image.new("RGBA", (W, H), (246, 228, 184, 150)), ring_in))
    return canvas


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    outputs = []

    # 1. Core Panels (3)
    outputs.append(save_supersampled(make_panel_dark(), "panel_dark.png", 160, 160))
    outputs.append(save_supersampled(make_panel_light(), "panel_light.png", 160, 160))
    outputs.append(save_supersampled(make_panel_banner(), "panel_banner.png", 192, 120))

    # 2. Utility 9-slices & Medallion (6)
    outputs.append(save_supersampled(make_bubble(), "bubble.png", 128, 96))
    outputs.append(save_supersampled(make_input_light(), "input.png", 140, 80))
    outputs.append(save_supersampled(make_dot(), "dot.png", 96, 96))
    outputs.append(save_supersampled(make_badge(), "badge.png", 128, 128))
    outputs.append(save_supersampled(make_bar_back(), "bar_back.png", 96, 32))
    outputs.append(save_supersampled(make_bar_fill(), "bar_fill.png", 96, 32))

    # 3. Genshin Capsules / Buttons (10: 5 colors x normal/pressed)
    for fname, hi_img in build_all_buttons():
        outputs.append(save_supersampled(hi_img, fname, 160, 88))

    # 4. Existing Fantasy Vector Icons (13) + App Icon (1)
    core_icons = [
        ("icon_dash.png", icon_dash),
        ("icon_grab.png", icon_grab),
        ("icon_gear.png", icon_gear),
        ("icon_close.png", icon_close),
        ("icon_people.png", icon_people),
        ("icon_ping.png", icon_ping),
        ("icon_sound.png", icon_sound),
        ("icon_music.png", icon_music),
        ("icon_chat.png", icon_chat),
        ("icon_smile.png", icon_smile),
        ("icon_coin.png", icon_coin),
        ("icon_trophy.png", icon_trophy),
        ("icon_clock.png", icon_clock),
    ]
    for fname, fn in core_icons:
        outputs.append(save_supersampled(fn(), fname, 96, 96))

    outputs.append(save_supersampled(make_app_icon(), "app_icon.png", 256, 256))

    # 5. 14 NEW Genshin HUD & Modal Sprites
    outputs.append(save_supersampled(make_hud_medallion(pressed=False), "hud_medallion.png", 128, 128))
    outputs.append(save_supersampled(make_hud_medallion(pressed=True), "hud_medallion_pressed.png", 128, 128))
    outputs.append(save_supersampled(make_hud_pill(pressed=False), "hud_pill.png", 160, 64))
    outputs.append(save_supersampled(make_hud_pill(pressed=True), "hud_pill_pressed.png", 160, 64))
    outputs.append(save_supersampled(make_input_dark(), "input_dark.png", 160, 56))
    outputs.append(save_supersampled(make_modal_header(), "modal_header.png", 256, 96))
    outputs.append(save_supersampled(make_joy_ring(), "joy_ring.png", 256, 256))
    outputs.append(save_supersampled(make_joy_knob(), "joy_knob.png", 128, 128))

    new_icons = [
        ("icon_wardrobe.png", icon_wardrobe),
        ("icon_pet.png", icon_pet),
        ("icon_shop.png", icon_shop),
        ("icon_home.png", icon_home),
        ("icon_camera.png", icon_camera),
        ("icon_aerial.png", icon_aerial),
    ]
    for fname, fn in new_icons:
        outputs.append(save_supersampled(fn(), fname, 96, 96))

    print(f"[gen_ui_skin] Generated {len(outputs)} Genshin fantasy-luxury UI PNGs into {OUT_DIR}:")
    for path, size in outputs:
        print(f"  - {os.path.basename(path)} ({size[0]}x{size[1]})")


if __name__ == "__main__":
    main()
