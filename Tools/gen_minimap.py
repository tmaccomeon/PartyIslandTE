"""Generate 7-island minimap_base.png (1248x972) and Tools/minimap_constants.json matching ParkMinimapMath."""
import json
import math
import os
from PIL import Image, ImageDraw

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UI_OUT = os.path.join(REPO_ROOT, "UnityProject", "Assets", "AssetRaw", "UI")
CONST_OUT = os.path.join(REPO_ROOT, "Tools", "minimap_constants.json")

WORLD_MIN_X = -124.0
WORLD_MAX_X = 84.0
WORLD_MIN_Z = -58.0
WORLD_MAX_Z = 104.0
IMAGE_WIDTH = 1248
IMAGE_HEIGHT = 972
PIXELS_PER_METER = 6.0


def w2p(wx, wz):
    return (wx - WORLD_MIN_X) * PIXELS_PER_METER, (WORLD_MAX_Z - wz) * PIXELS_PER_METER


def rect(draw, x0, z0, x1, z1, fill, outline=None, width=1):
    px0, py1 = w2p(x0, z0)
    px1, py0 = w2p(x1, z1)
    draw.rectangle([px0, py0, px1, py1], fill=fill, outline=outline, width=width)


def island_base(draw, x0, z0, x1, z1, fill, outline, border_width=3, radius=10):
    px0, py1 = w2p(x0, z0)
    px1, py0 = w2p(x1, z1)
    # Soft coastal shallow halo & drop shadow
    draw.rounded_rectangle([px0 - 9, py0 - 9, px1 + 9, py1 + 9], radius=radius + 8, fill=(74, 174, 224, 96))
    draw.rounded_rectangle([px0 - 4, py0 - 4, px1 + 4, py1 + 4], radius=radius + 4, fill=(116, 212, 236, 130))
    draw.rounded_rectangle([px0 + 4, py0 + 6, px1 + 6, py1 + 8], radius=radius, fill=(24, 72, 136, 115))
    draw.rounded_rectangle([px0, py0, px1, py1], radius=radius, fill=fill, outline=outline, width=border_width)


def draw_ocean_gradient(img):
    d = ImageDraw.Draw(img)
    cx, cy = IMAGE_WIDTH * 0.52, IMAGE_HEIGHT * 0.56
    max_r = math.hypot(IMAGE_WIDTH * 0.65, IMAGE_HEIGHT * 0.65)
    for y in range(IMAGE_HEIGHT):
        # Smooth tropical depth gradient from deep outer sea to sunlit mid-archipelago turquoise
        ty = y / float(max(1, IMAGE_HEIGHT - 1))
        r0 = int(34 + 14 * (1.0 - abs(ty - 0.52) * 1.4))
        g0 = int(112 + 24 * (1.0 - abs(ty - 0.52) * 1.4))
        b0 = int(192 + 20 * (1.0 - abs(ty - 0.52) * 1.4))
        d.line([(0, y), (IMAGE_WIDTH, y)], fill=(max(28, r0), max(98, g0), max(178, b0), 255))
    # Subtle soft radial sunlit glow over the central archipelago
    glow = Image.new("RGBA", (IMAGE_WIDTH, IMAGE_HEIGHT), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    for step in range(8, 0, -1):
        frac = step / 8.0
        rx = max_r * frac * 0.72
        ry = max_r * frac * 0.58
        alpha = int((1.0 - frac) * 14) + 3
        gd.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(92, 194, 238, alpha))
    img.alpha_composite(glow)


def main():
    os.makedirs(UI_OUT, exist_ok=True)
    img = Image.new("RGBA", (IMAGE_WIDTH, IMAGE_HEIGHT), (44, 126, 204, 255))
    draw_ocean_gradient(img)
    overlay = Image.new("RGBA", (IMAGE_WIDTH, IMAGE_HEIGHT), (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)

    # Subtle sea grid ripples
    for gx in range(-120, 84, 10):
        x, _ = w2p(gx, 0)
        d.line([(x, 0), (x, IMAGE_HEIGHT)], fill=(120, 198, 240, 34), width=1)
    for gz in range(-50, 104, 10):
        _, y = w2p(0, gz)
        d.line([(0, y), (IMAGE_WIDTH, y)], fill=(120, 198, 240, 34), width=1)

    # Island #7: Northwest EVP5 Driving Circuit Island (x -116..-24, z 28..96) + SE bridge
    rect(d, -36.0, 20.0, -30.0, 28.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)      # SE bridge to West Beach
    island_base(d, -116.0, 28.0, -24.0, 96.0, (112, 200, 106, 255), (72, 146, 68, 255), 3, 14)  # Driving island turf
    rect(d, -62.0, 30.0, -34.0, 38.0, (226, 218, 194, 255), (176, 168, 148, 255), 2)  # Pit lane apron
    rect(d, -60.0, 30.2, -36.0, 34.8, (238, 106, 118, 255), (245, 245, 248, 255), 2)  # Pit roof
    gp_ctrl = [
        (-68, 43), (-96, 43), (-107, 58), (-103, 81), (-80, 87),
        (-62, 80), (-42, 83), (-34, 62), (-43, 43)
    ]
    gp_px = [w2p(x, z) for x, z in gp_ctrl] + [w2p(gp_ctrl[0][0], gp_ctrl[0][1])]
    d.line(gp_px, fill=(228, 72, 76, 255), width=int(11.6 * PIXELS_PER_METER), joint="curve")
    d.line(gp_px, fill=(58, 64, 76, 255), width=int(10.0 * PIXELS_PER_METER), joint="curve")
    d.line(gp_px, fill=(238, 240, 246, 255), width=2, joint="curve")
    rect(d, -69.2, 37.8, -66.8, 48.2, (250, 250, 252, 255))                          # Start/Finish gantry line
    rect(d, -76.5, 55.2, -59.5, 59.8, (176, 186, 200, 255), (120, 130, 145, 255), 2)  # Circuit grandstand

    # South Shopping Mall Island & Bridge (x -22..22, z -52..-20)
    rect(d, -3.0, -20.0, 0.5, -12.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # South bridge
    island_base(d, -22, -52, 22, -20, (112, 200, 106, 255), (74, 150, 70, 255), 3, 12)  # South island ground
    rect(d, -15.5, -45.5, 15.5, -24.5, (238, 228, 202, 255), (192, 178, 148, 255), 2) # Mall courtyard
    rect(d, -2.5, -36.5, 2.5, -31.5, (92, 214, 240, 255), (218, 226, 236, 255), 2) # Wishing fountain
    rect(d, -15.5, -28.0, -9.5, -24.0, (255, 134, 168, 255), (212, 84, 120, 255), 2) # Sweets shop
    rect(d, 9.5, -28.0, 15.5, -24.0, (255, 186, 74, 255), (212, 138, 42, 255), 2)   # Toy shop
    rect(d, -15.5, -45.0, -9.5, -40.5, (186, 128, 248, 255), (140, 84, 204, 255), 2) # Boutique gifts
    rect(d, 9.5, -45.0, 15.5, -40.5, (92, 204, 186, 255), (54, 158, 142, 255), 2)  # Pet treats & sell
    rect(d, -7.5, -51.2, 7.5, -46.2, (116, 182, 246, 255), (72, 132, 198, 255), 2)  # Grand mall landmark

    # Southeast Home Island & Garden Bridge (x 29..57, z -50..-24)
    rect(d, 22.0, -36.5, 29.0, -31.5, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # Garden bridge
    island_base(d, 29.0, -50.0, 57.0, -24.0, (124, 212, 114, 255), (80, 158, 74, 255), 3, 12)  # Home island lawn
    rect(d, 29.1, -36.5, 34.5, -31.5, (238, 228, 202, 255), (192, 178, 148, 255), 1) # Courtyard landing pad
    rect(d, 34.5, -38.6, 41.0, -35.4, (238, 228, 202, 255))                        # Cottage walkway
    rect(d, 41.0, -43.0, 53.0, -31.0, (255, 134, 168, 255), (212, 84, 120, 255), 2) # Cozy fairy cottage roof

    # West Beach Carnival Island & Bridge
    rect(d, -24, -2, -16, 2, (194, 146, 98, 255), (138, 98, 60, 255), 2)     # West bridge
    rect(d, -24, 2.2, -16, 4.2, (74, 130, 145, 255))                          # Fast conveyor
    island_base(d, -66, -20, -24, 20, (240, 214, 152, 255), (196, 166, 104, 255), 3, 12)  # West island base halo
    rect(d, -44, -20, -24, -4, (240, 214, 152, 255), (206, 174, 108, 255), 2) # South beach court sand
    rect(d, -39.5, -15.8, -28.5, -7.2, (228, 198, 134, 255), (255, 250, 240, 255), 2) # Volleyball court lines
    px_mid, py_top = w2p(-34, -7.2)
    _, py_bot = w2p(-34, -15.8)
    d.line([(px_mid, py_top), (px_mid, py_bot)], fill=(242, 104, 118, 255), width=2) # Net line
    rect(d, -44, -4, -24, 20, (232, 224, 198, 255), (176, 166, 142, 255), 3)  # Carnival plaza
    rect(d, -38, 12, -28, 18, (250, 198, 74, 255), (220, 96, 112, 255), 3)     # Carnival golden stage
    rect(d, -66, 12, -44, 20, (240, 214, 152, 255), (206, 174, 108, 255), 2)  # North sandy shore
    rect(d, -66, -20, -44, -12, (240, 214, 152, 255), (206, 174, 108, 255), 2)# South sandy shore
    rect(d, -66, -12, -63, 12, (132, 140, 150, 255), (96, 104, 114, 255), 2) # Reef breakwater
    rect(d, -51, -12, -44, 12, (98, 232, 226, 255))                           # Shallow lagoon
    rect(d, -63, -12, -51, 12, (46, 172, 220, 255))                           # Deep swim lagoon
    rect(d, -57, -2, -53, 2, (194, 146, 98, 255), (138, 98, 60, 255), 2)      # Center raft

    # North Sky Island & Bridge (with mid-way stepping stone island)
    rect(d, -2, 12, 2, 20.5, (194, 146, 98, 255), (138, 98, 60, 255), 2)      # North bridge lower
    rect(d, -3, 20.5, 3, 25.5, (112, 200, 106, 255), (78, 154, 72, 255), 2)   # Mid-way spring stepping island
    rect(d, -2, 25.5, 2, 28, (194, 146, 98, 255), (138, 98, 60, 255), 2)      # North bridge upper
    island_base(d, -14, 28, 18, 46, (124, 208, 112, 255), (82, 158, 76, 255), 3, 12)     # Lower sky terrace
    island_base(d, -8, 46, 12, 60, (142, 218, 126, 255), (90, 168, 84, 255), 3, 10)      # Upper sky overlook
    rect(d, 1.2, 46.5, 3.8, 49, (86, 208, 238, 255))                          # Sky cascade pool
    rect(d, 0, 54, 4, 58, (246, 126, 118, 255), (200, 88, 82, 255), 2)        # Watchtower / lighthouse

    # Main island & east islet
    island_base(d, -16.5, -12.5, 16.5, 12.5, (108, 196, 102, 255), (74, 150, 70, 255), 3, 12)
    island_base(d, 23.8, -4.2, 30.2, 4.2, (108, 196, 102, 255), (74, 150, 70, 255), 3, 8)
    # Main island landmarks
    rect(d, 4, -12, 14, -2, (242, 214, 140, 255), (210, 175, 100, 255), 2)  # Arena
    rect(d, -15, -11, -10, -5, (162, 172, 184, 255), (120, 130, 142, 255), 2)  # Tower
    rect(d, -6, 5, 4, 7, (80, 92, 110, 255))  # Conveyor
    rect(d, -3.5, -3.5, 3.5, 3.5, (232, 224, 196, 255))  # Plaza
    rect(d, 16, -1.2, 24, 1.2, (186, 136, 90, 255))  # Ferry lane

    # Park island ground
    island_base(d, 34, -20, 74, 20, (116, 204, 108, 255), (78, 154, 72, 255), 3, 14)
    # Bridge
    rect(d, 16, 6, 34, 10, (194, 146, 98, 255), (138, 98, 60, 255), 2)
    # Gate pillars
    rect(d, 34, 5, 36, 6, (235, 108, 120, 255))
    rect(d, 34, 10, 36, 11, (235, 108, 120, 255))

    # Park roads
    roads = [
        (36, 5.5, 44, 10.5),
        (37.7, 10.5, 39.3, 12),
        (39.6, -13, 41.2, 5.5),
        (41.2, -12.6, 53.4, -11.2),
        (49.2, -13, 50.8, -12.6),
        (41.2, 0.6, 62, 2.4),
        (60.2, 2.4, 62, 12.8),
        (62, -4, 63.6, 0.6),
        (44.0, 17.2, 60.2, 18.8),
        (51.4, 17.2, 54.6, 20.0),
    ]
    for r in roads:
        rect(d, r[0], r[1], r[2], r[3], (238, 228, 202, 255))

    # Buildings
    rect(d, 35, 12, 42, 19, (95, 168, 245, 255), (60, 122, 196, 255), 2)  # Market
    rect(d, 36, -20, 44, -13, (255, 156, 122, 255), (200, 108, 78, 255), 2)  # House
    rect(d, 46, -20, 54, -13, (123, 200, 164, 255), (78, 152, 118, 255), 2)  # Cafe

    # Rockery stepped tiers
    for k in range(1, 12, 2):
        inset = (k - 1) * 0.4
        c = 132 + k * 7
        rect(d, 62 + inset, 6 + inset, 72 - inset, 18 - inset, (c, c - 4, c - 10, 255))
    rect(d, 62, 11.2, 72, 12.8, (88, 84, 80, 255))  # Cave tunnel hint

    # Slide, Trampolines, Swings, Coaster station
    rect(d, 36.8, -6, 39.2, -2, (255, 192, 92, 255))
    rect(d, 37.3, -10, 38.7, -5.5, (255, 148, 82, 255))
    rect(d, 42.2, -9, 43.8, -7, (84, 108, 152, 255), (255, 210, 80, 255), 2)
    rect(d, 44.2, -9, 45.8, -7, (84, 108, 152, 255), (255, 210, 80, 255), 2)
    rect(d, 48.4, -7.2, 53.6, -6.8, (182, 192, 210, 255))
    rect(d, 48, 3.7, 54, 4.9, (218, 162, 98, 255))

    # Coaster track loop approximation from control points
    ctrl = [
        (51, 5.5), (54, 5.5), (56.5, 5.7), (58.3, 7.0), (59, 9.5), (59, 12.5),
        (58, 15.2), (56, 16.7), (53.5, 17.0), (51, 17.0), (48.8, 16.9),
        (46.6, 16.0), (45.3, 13.5), (45.0, 10.5), (45.4, 7.6), (46.5, 5.9), (48.5, 5.5),
    ]
    pts = [w2p(x, z) for x, z in ctrl] + [w2p(ctrl[0][0], ctrl[0][1])]
    d.line(pts, fill=(242, 92, 92, 255), width=4)

    # Water park (shallow & deep) & glass walk
    rect(d, 56, -20, 74, -4, (238, 244, 250, 255))  # Pool wall rim
    rect(d, 57, -19, 64, -5, (118, 218, 245, 255))  # Shallow
    rect(d, 64, -19, 73, -5, (72, 172, 232, 255))   # Deep
    rect(d, 54, -12, 73, -10, (198, 242, 255, 225), (130, 190, 225, 255), 2)  # Full Glass walk across pool

    # Ferris Wheel Waterfront Pier (x 45..61, z 20..30)
    rect(d, 45, 20, 61, 30, (218, 178, 126, 255), (146, 108, 66, 255), 2)
    fx, fz = w2p(53.0, 25.5)
    r_px = 5.5 * PIXELS_PER_METER
    d.ellipse([fx - r_px, fz - r_px * 0.42, fx + r_px, fz + r_px * 0.42], fill=(255, 244, 214, 210), outline=(235, 108, 120, 255), width=3)
    d.line([(fx - r_px, fz), (fx + r_px, fz)], fill=(214, 152, 64, 255), width=2)

    img.alpha_composite(overlay)
    base_path = os.path.join(UI_OUT, "minimap_base.png")
    img.save(base_path)

    # Constants JSON matching ParkMinimapMath
    constants = {
        "worldMinX": WORLD_MIN_X,
        "worldMaxX": WORLD_MAX_X,
        "worldMinZ": WORLD_MIN_Z,
        "worldMaxZ": WORLD_MAX_Z,
        "imageWidth": IMAGE_WIDTH,
        "imageHeight": IMAGE_HEIGHT,
        "pixelsPerMeter": PIXELS_PER_METER,
    }
    os.makedirs(os.path.dirname(CONST_OUT), exist_ok=True)
    with open(CONST_OUT, "w", encoding="utf-8") as f:
        json.dump(constants, f, indent=2)
    print(f"Generated {base_path} ({IMAGE_WIDTH}x{IMAGE_HEIGHT}) and {CONST_OUT}")


if __name__ == "__main__":
    main()
