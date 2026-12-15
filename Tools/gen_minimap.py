"""Generate minimap_base.png (1024x512), minimap_arrow.png (64x64), and minimap_constants.json matching ParkMinimapMath."""
import json
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
UI_OUT = os.path.join(ROOT, "PartyIslandTE", "UnityProject", "Assets", "AssetRaw", "UI")
CONST_OUT = os.path.join(ROOT, "PartyIslandTE", "Staging", "ParkView", "minimap_constants.json")
DECOR_JSON = os.path.join(ROOT, "PartyIslandTE", "Staging", "ParkView", "decor_plan.json")

WORLD_MIN_X = -124.0
WORLD_MAX_X = 84.0
WORLD_MIN_Z = -80.0
WORLD_MAX_Z = 104.0
IMAGE_WIDTH = 1248
IMAGE_HEIGHT = 1104
PIXELS_PER_METER = 6.0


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
    for gx in range(-120, 84, 10):
        x, _ = w2p(gx, 0)
        d.line([(x, 0), (x, IMAGE_HEIGHT)], fill=(58, 138, 214, 255), width=1)
    for gz in range(-70, 104, 10):
        _, y = w2p(0, gz)
        d.line([(0, y), (IMAGE_WIDTH, y)], fill=(58, 138, 214, 255), width=1)

    # Island #7: Southwest Sprint Track Island (x -80..-28, z -72..-28) + bridges
    rect(d, -28.0, -42.0, -22.0, -38.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # East bridge to South Mall
    rect(d, -44.0, -28.0, -40.0, -20.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # North bridge to West Beach
    rect(d, -80.0, -72.0, -28.0, -28.0, (110, 198, 104, 255), (76, 150, 70, 255), 3)  # Sprint island turf
    # 6-lane stadium oval (outer radius 13.2, inner radius 6.0 around straights x=-64..-44, z=-50)
    ox0, oy1 = w2p(-77.2, -63.2)
    ox1, oy0 = w2p(-30.8, -36.8)
    d.rounded_rectangle([ox0, oy0, ox1, oy1], radius=int(13.2 * PIXELS_PER_METER), fill=(214, 82, 68, 255), outline=(246, 248, 252, 255), width=2)
    ix0, iy1 = w2p(-70.0, -56.0)
    ix1, iy0 = w2p(-38.0, -44.0)
    d.rounded_rectangle([ix0, iy0, ix1, iy1], radius=int(6.0 * PIXELS_PER_METER), fill=(116, 206, 110, 255), outline=(246, 248, 252, 255), width=2)
    rect(d, -54.6, -44.0, -53.4, -36.8, (248, 248, 252, 255))                         # Finish line
    rect(d, -64.0, -70.6, -44.0, -65.8, (176, 186, 200, 255), (120, 130, 145, 255), 2) # South bleachers

    # Island #8: Northwest EVP5 Driving Circuit Island (x -116..-24, z 28..96) + SE bridge
    rect(d, -36.0, 20.0, -30.0, 28.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)      # SE bridge to West Beach
    rect(d, -116.0, 28.0, -24.0, 96.0, (110, 198, 104, 255), (76, 150, 70, 255), 3)   # Driving island turf
    rect(d, -62.0, 30.0, -34.0, 38.0, (226, 218, 194, 255), (176, 168, 148, 255), 2)  # Pit lane apron
    rect(d, -60.0, 30.2, -36.0, 34.8, (238, 106, 118, 255), (245, 245, 248, 255), 2)  # Pit roof
    gp_ctrl = [
        (-68, 43), (-96, 43), (-106, 58), (-103, 80), (-82, 86),
        (-60, 75), (-39, 82), (-34, 61), (-43, 43)
    ]
    gp_px = [w2p(x, z) for x, z in gp_ctrl] + [w2p(gp_ctrl[0][0], gp_ctrl[0][1])]
    d.line(gp_px, fill=(228, 72, 76, 255), width=int(11.6 * PIXELS_PER_METER), joint="curve")
    d.line(gp_px, fill=(58, 64, 76, 255), width=int(10.0 * PIXELS_PER_METER), joint="curve")
    d.line(gp_px, fill=(238, 240, 246, 255), width=2, joint="curve")
    rect(d, -69.2, 37.8, -66.8, 48.2, (250, 250, 252, 255))                          # Start/Finish gantry line
    rect(d, -76.5, 55.2, -59.5, 59.8, (176, 186, 200, 255), (120, 130, 145, 255), 2)  # Circuit grandstand

    # South Shopping Mall Island & Bridge (x -22..22, z -52..-20)
    rect(d, -3.0, -20.0, 0.5, -12.0, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # South bridge
    rect(d, -22, -52, 22, -20, (112, 200, 106, 255), (78, 154, 72, 255), 3)        # South island ground
    rect(d, -15.5, -45.5, 15.5, -24.5, (238, 228, 202, 255), (192, 178, 148, 255), 2) # Mall courtyard
    rect(d, -2.5, -36.5, 2.5, -31.5, (92, 214, 240, 255), (218, 226, 236, 255), 2) # Wishing fountain
    rect(d, -15.5, -28.0, -9.5, -24.0, (255, 134, 168, 255), (212, 84, 120, 255), 2) # Sweets shop
    rect(d, 9.5, -28.0, 15.5, -24.0, (255, 186, 74, 255), (212, 138, 42, 255), 2)   # Toy shop
    rect(d, -15.5, -45.0, -9.5, -40.5, (186, 128, 248, 255), (140, 84, 204, 255), 2) # Boutique gifts
    rect(d, 9.5, -45.0, 15.5, -40.5, (92, 204, 186, 255), (54, 158, 142, 255), 2)  # Pet treats & sell
    rect(d, -7.5, -51.2, 7.5, -46.2, (116, 182, 246, 255), (72, 132, 198, 255), 2)  # Grand mall landmark

    # Southeast Home Island & Garden Bridge (x 29..57, z -50..-24)
    rect(d, 22.0, -36.5, 29.0, -31.5, (194, 146, 98, 255), (138, 98, 60, 255), 2)   # Garden bridge
    rect(d, 29.0, -50.0, 57.0, -24.0, (124, 212, 114, 255), (84, 162, 78, 255), 3)  # Home island lawn
    rect(d, 29.1, -36.5, 34.5, -31.5, (238, 228, 202, 255), (192, 178, 148, 255), 1) # Courtyard landing pad
    rect(d, 34.5, -38.6, 41.0, -35.4, (238, 228, 202, 255))                        # Cottage walkway
    rect(d, 41.0, -43.0, 53.0, -31.0, (255, 134, 168, 255), (212, 84, 120, 255), 2) # Cozy fairy cottage roof

    # West Beach Carnival Island & Bridge
    rect(d, -24, -2, -16, 2, (194, 146, 98, 255), (138, 98, 60, 255), 2)     # West bridge
    rect(d, -24, 2.2, -16, 4.2, (74, 130, 145, 255))                          # Fast conveyor
    rect(d, -44, -20, -24, -4, (240, 214, 152, 255), (206, 174, 108, 255), 3) # South beach court sand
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
    rect(d, -14, 28, 18, 46, (124, 208, 112, 255), (82, 158, 76, 255), 3)     # Lower sky terrace
    rect(d, -8, 46, 12, 60, (142, 218, 126, 255), (90, 168, 84, 255), 3)      # Upper sky overlook
    rect(d, 1.2, 46.5, 3.8, 49, (86, 208, 238, 255))                          # Sky cascade pool
    rect(d, 0, 54, 4, 58, (246, 126, 118, 255), (200, 88, 82, 255), 2)        # Watchtower / lighthouse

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
