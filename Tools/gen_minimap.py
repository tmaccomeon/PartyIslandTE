"""Generate minimap_base.png (1024x512), minimap_arrow.png (64x64), and minimap_constants.json matching ParkMinimapMath."""
import json
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
UI_OUT = os.path.join(ROOT, "PartyIslandTE", "UnityProject", "Assets", "AssetRaw", "UI")
CONST_OUT = os.path.join(ROOT, "PartyIslandTE", "Staging", "ParkView", "minimap_constants.json")
DECOR_JSON = os.path.join(ROOT, "PartyIslandTE", "Staging", "ParkView", "decor_plan.json")

WORLD_MIN_X = -22.0
WORLD_MAX_X = 78.0
WORLD_MIN_Z = -25.0
WORLD_MAX_Z = 25.0
IMAGE_WIDTH = 1024
IMAGE_HEIGHT = 512
PIXELS_PER_METER = 10.24


def w2p(wx, wz):
    return (wx - WORLD_MIN_X) * PIXELS_PER_METER, (WORLD_MAX_Z - wz) * PIXELS_PER_METER


def rect(draw, x0, z0, x1, z1, fill, outline=None, width=1):
    px0, py1 = w2p(x0, z0)
    px1, py0 = w2p(x1, z1)
    draw.rectangle([px0, py0, px1, py1], fill=fill, outline=outline, width=width)


def main():
    os.makedirs(UI_OUT, exist_ok=True)
    img = Image.new("RGBA", (IMAGE_WIDTH, IMAGE_HEIGHT), (48, 128, 206, 255))
    d = ImageDraw.Draw(img)

    # Subtle sea grid ripples
    for gx in range(-20, 80, 10):
        x, _ = w2p(gx, 0)
        d.line([(x, 0), (x, IMAGE_HEIGHT)], fill=(58, 138, 214, 255), width=1)
    for gz in range(-20, 26, 10):
        _, y = w2p(0, gz)
        d.line([(0, y), (IMAGE_WIDTH, y)], fill=(58, 138, 214, 255), width=1)

    # Main island & east islet
    rect(d, -16.5, -12.5, 16.5, 12.5, (108, 196, 102, 255), (78, 154, 72, 255), 3)
    rect(d, 23.8, -4.2, 30.2, 4.2, (108, 196, 102, 255), (78, 154, 72, 255), 3)
    # Main island landmarks
    rect(d, 4, -12, 14, -2, (242, 214, 140, 255), (210, 175, 100, 255), 2)  # Arena
    rect(d, -15, -11, -10, -5, (162, 172, 184, 255), (120, 130, 142, 255), 2)  # Tower
    rect(d, -6, 5, 4, 7, (80, 92, 110, 255))  # Conveyor
    rect(d, -3.5, -3.5, 3.5, 3.5, (232, 224, 196, 255))  # Plaza
    rect(d, 16, -1.2, 24, 1.2, (186, 136, 90, 255))  # Ferry lane

    # Park island ground
    rect(d, 34, -20, 74, 20, (116, 204, 108, 255), (82, 158, 76, 255), 3)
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
    rect(d, 54, -12, 71, -10, (190, 238, 255, 210), (140, 195, 225, 255), 2)  # Glass walk

    base_path = os.path.join(UI_OUT, "minimap_base.png")
    img.save(base_path)

    # Player arrow 64x64 pointing UP (+Z)
    arrow = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    ad = ImageDraw.Draw(arrow)
    ad.ellipse([6, 6, 58, 58], fill=(255, 255, 255, 235), outline=(34, 52, 74, 255), width=3)
    ad.polygon([(32, 10), (48, 48), (32, 39), (16, 48)], fill=(255, 198, 52, 255), outline=(34, 52, 74, 255))
    arrow_path = os.path.join(UI_OUT, "minimap_arrow.png")
    arrow.save(arrow_path)

    # Constants JSON for ParkView Checks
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
    # Also copy minimap_base.png into Staging/ParkView if Checks reads it there
    img.save(os.path.join(os.path.dirname(CONST_OUT), "minimap_base.png"))
    print(f"Generated {base_path} and {arrow_path}")


if __name__ == "__main__":
    main()
