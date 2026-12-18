"""Builds the Rune Duel mage rig for Spine: placeholder part images, the skeleton JSON and a preview.

Run:  python art/spine/tools/build_mage.py
Out:  art/spine/mage/mage.json           (Spine: File > Import Data)
      art/spine/mage/images/...           (placeholder parts; replace with real art, same names and sizes)
      art/spine/mage/preview/*.png|gif    (what the rig and its animations look like)

One skeleton serves all four classes. Skins stack at runtime, like a paper doll:
  default              the body (limbs, torso, neck)
  class/<name>         face and hair, staff, spell effect
  helmet/<item key>    head slot      (item keys match the game's ItemDefinition keys)
  armor/<item key>     torso and skirt
  mantle/<item key>    cloak back (two pieces, so it sways) and the shoulder cape
Coordinates: x to the right, y up, feet on y = 0, the mage about 1800 units tall and facing right.
"""
import json
import math
import os

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "mage"))
IMAGES = os.path.join(OUT, "images")
PREVIEW = os.path.join(OUT, "preview")
SPINE_VERSION = "4.1.00"   # The JSON layout used here is the same from Spine 4.0 to 4.2; newer editors import it.

# ---------------------------------------------------------------- bones
# name, parent, world x, world y, world rotation (degrees, 90 = pointing up), length
BONES = [
    ("root", None, 0, 0, 0, 0),
    ("hips", "root", 0, 880, 90, 90),
    ("torso", "hips", 0, 960, 90, 330),
    ("neck", "torso", 0, 1300, 90, 60),
    ("head", "neck", 0, 1370, 90, 260),
    ("cloak", "torso", 0, 1280, -90, 420),
    ("cloak-tip", "cloak", 0, 860, -90, 600),
    ("upperarm-back", "torso", -125, 1265, -98, 260),
    ("forearm-back", "upperarm-back", -161, 1008, -94, 240),
    ("hand-back", "forearm-back", -178, 769, -92, 90),
    ("thigh-back", "hips", -70, 880, -92, 420),
    ("shin-back", "thigh-back", -85, 460, -90, 400),
    ("foot-back", "shin-back", -85, 60, 0, 130),
    ("thigh-front", "hips", 70, 880, -88, 420),
    ("shin-front", "thigh-front", 85, 460, -90, 400),
    ("foot-front", "shin-front", 85, 60, 0, 130),
    ("upperarm-front", "torso", 125, 1265, -82, 260),
    ("forearm-front", "upperarm-front", 161, 1008, -86, 240),
    ("hand-front", "forearm-front", 178, 769, -88, 90),
    ("staff", "hand-front", 190, 790, 90, 860),
    ("fx", "staff", 190, 1650, 0, 60),
]
WORLD = {b[0]: b for b in BONES}

# ---------------------------------------------------------------- slots (back to front) and the bone each sits on
SLOTS = [
    ("mantle-back-lower", "cloak-tip"),
    ("mantle-back-upper", "cloak"),
    ("upperarm-back", "upperarm-back"),
    ("forearm-back", "forearm-back"),
    ("hand-back", "hand-back"),
    ("thigh-back", "thigh-back"),
    ("shin-back", "shin-back"),
    ("foot-back", "foot-back"),
    ("thigh-front", "thigh-front"),
    ("shin-front", "shin-front"),
    ("foot-front", "foot-front"),
    ("pelvis", "hips"),
    ("torso", "torso"),
    ("armor-skirt", "hips"),
    ("armor-torso", "torso"),
    ("neck", "neck"),
    ("head", "head"),
    ("hair", "head"),
    ("helmet", "head"),
    ("mantle-front", "torso"),
    ("staff", "staff"),
    ("upperarm-front", "upperarm-front"),
    ("forearm-front", "forearm-front"),
    ("hand-front", "hand-front"),
    ("fx-flame", "fx"),
]
SLOT_BONE = dict(SLOTS)
HIDDEN_AT_START = {"fx-flame"}   # the spell flash appears only while casting

SKIN, SKIN_DARK, UNDERSUIT, UNDERSUIT_DARK = "#e8c4a4", "#c9a183", "#3a2f33", "#2a2125"

# ---------------------------------------------------------------- parts: slot -> (world centre x, y, width, height, colour, shape)
BODY = {
    "upperarm-back": (-143, 1136, 95, 290, UNDERSUIT_DARK, "capsule"),
    "forearm-back": (-170, 889, 85, 270, UNDERSUIT_DARK, "capsule"),
    "hand-back": (-182, 725, 80, 110, SKIN_DARK, "ellipse"),
    "thigh-back": (-77, 670, 120, 460, UNDERSUIT_DARK, "capsule"),
    "shin-back": (-85, 260, 105, 430, UNDERSUIT_DARK, "capsule"),
    "foot-back": (-45, 40, 190, 80, "#1c1416", "capsule-h"),
    "thigh-front": (77, 670, 120, 460, UNDERSUIT, "capsule"),
    "shin-front": (85, 260, 105, 430, UNDERSUIT, "capsule"),
    "foot-front": (125, 40, 190, 80, "#241a1c", "capsule-h"),
    "pelvis": (0, 900, 270, 180, UNDERSUIT, "rounded"),
    "torso": (0, 1120, 300, 400, UNDERSUIT, "rounded"),
    "neck": (0, 1320, 90, 110, SKIN, "rounded"),
    "upperarm-front": (143, 1136, 95, 290, UNDERSUIT, "capsule"),
    "forearm-front": (170, 889, 85, 270, UNDERSUIT, "capsule"),
    "hand-front": (182, 725, 80, 110, SKIN, "ellipse"),
}
CLASSES = {
    "flamecaller": {"hair": "#1e1416", "staff": "#2b1d18", "gem": "#ff7a2a", "fx": "#ff8a3d"},
    "frostwarden": {"hair": "#d6dde8", "staff": "#d9e6f2", "gem": "#7fd3ff", "fx": "#9fe0ff"},
    "fateweaver": {"hair": "#3b2a55", "staff": "#5b3f7a", "gem": "#ffd36b", "fx": "#ffd98a"},
    "gravebound": {"hair": "#12160f", "staff": "#2a2418", "gem": "#7dff8a", "fx": "#8cff9a"},
}
HELMETS = {
    "apprentice-hood": ("#6b5038", "hood"), "seers-hood": ("#4b3568", "hood"),
    "iron-circlet": ("#8a8f98", "band"), "keen-circlet": ("#c9d2de", "band"), "crown-of-duels": ("#e2b84a", "crown"),
}
ARMORS = {
    "padded-robe": ("#8a7560", "long"), "leather-jerkin": ("#6e4a2f", "short"),
    "runeplate-vest": ("#7d8794", "short"), "shadowmail": ("#2b2f3a", "long"),
}
MANTLES = {
    "runebound-mantle": "#8c1f24", "wanderers-cloak": "#56603f", "stormcaller-mantle": "#2f4f7a", "moonlit-cloak": "#3c3f63",
}


def rot(x, y, deg):
    r = math.radians(deg)
    return x * math.cos(r) - y * math.sin(r), x * math.sin(r) + y * math.cos(r)


def local_bone(name):
    _, parent, x, y, r, length = WORLD[name]
    if parent is None:
        return {"name": name}
    _, _, px, py, pr, _ = WORLD[parent]
    lx, ly = rot(x - px, y - py, -pr)
    bone = {"name": name, "parent": parent, "length": length, "x": round(lx, 2), "y": round(ly, 2), "rotation": round(r - pr, 2)}
    return {k: v for k, v in bone.items() if v != 0 or k in ("name", "parent")}


def attachment(slot, path, cx, cy, w, h):
    bone = SLOT_BONE[slot]
    _, _, bx, by, br, _ = WORLD[bone]
    lx, ly = rot(cx - bx, cy - by, -br)
    return {"name": path, "x": round(lx, 2), "y": round(ly, 2), "rotation": round(-br, 2), "width": w, "height": h}


# ---------------------------------------------------------------- placeholder pictures
try:
    FONT = ImageFont.truetype("arial.ttf", 22)
except OSError:
    FONT = ImageFont.load_default()


def draw_part(path, w, h, colour, shape, label, accent=None):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    edge = (255, 255, 255, 110)
    box = (2, 2, w - 3, h - 3)
    if shape == "ellipse":
        d.ellipse(box, fill=colour, outline=edge, width=3)
    elif shape == "capsule":
        d.rounded_rectangle(box, radius=min(w, h) // 2, fill=colour, outline=edge, width=3)
    elif shape == "capsule-h":
        d.rounded_rectangle(box, radius=h // 2, fill=colour, outline=edge, width=3)
    elif shape == "rounded":
        d.rounded_rectangle(box, radius=28, fill=colour, outline=edge, width=3)
    elif shape == "trapezoid":
        d.polygon([(w * 0.28, 2), (w * 0.72, 2), (w - 3, h - 3), (2, h - 3)], fill=colour, outline=edge)
    elif shape == "hood":
        d.ellipse((2, 2, w - 3, h * 0.8), fill=colour, outline=edge, width=3)
        d.polygon([(w * 0.08, h * 0.45), (w * 0.92, h * 0.45), (w * 0.8, h - 3), (w * 0.2, h - 3)], fill=colour)
        d.ellipse((w * 0.3, h * 0.28, w * 0.86, h * 0.78), fill=(0, 0, 0, 0))   # the face opening
    elif shape == "band":
        d.rounded_rectangle(box, radius=h // 3, fill=colour, outline=edge, width=2)
        if accent:
            d.ellipse((w * 0.62, 4, w * 0.62 + h - 8, h - 4), fill=accent)
    elif shape == "crown":
        pts = [(2, h - 3), (2, h * 0.35), (w * 0.2, h * 0.7), (w * 0.35, 2), (w * 0.5, h * 0.6), (w * 0.65, 2), (w * 0.8, h * 0.7), (w - 3, h * 0.35), (w - 3, h - 3)]
        d.polygon(pts, fill=colour, outline=edge)
    elif shape == "head":
        d.ellipse((w * 0.08, h * 0.05, w * 0.92, h - 3), fill=colour, outline=edge, width=3)
        d.ellipse((w * 0.62, h * 0.42, w * 0.72, h * 0.52), fill="#2a1a14")   # an eye, so the facing direction shows
    elif shape == "hair":
        d.pieslice((2, 2, w - 3, h * 1.6), 180, 360, fill=colour, outline=edge, width=3)
        d.polygon([(2, h * 0.75), (w * 0.3, h * 0.75), (w * 0.12, h - 3)], fill=colour)
    elif shape == "staff":
        d.rounded_rectangle((w * 0.3, 40, w * 0.7, h - 3), radius=8, fill=colour, outline=edge, width=2)
        d.ellipse((2, 2, w - 3, 70), fill=accent, outline=edge, width=2)
    elif shape == "flame":
        for i in range(10, 0, -1):
            a = int(255 * (1 - i / 11) ** 0.6)
            inset = (10 - i) * (min(w, h) // 22)
            d.ellipse((inset, inset, w - inset, h - inset), fill=Image.new("RGBA", (1, 1), colour).getpixel((0, 0))[:3] + (a,))
    tw = d.textlength(label, font=FONT)
    if w > 70 and h > 40:
        d.text(((w - tw) / 2, h / 2 - 12), label, fill=(255, 255, 255, 220), font=FONT)
    full = os.path.join(IMAGES, path + ".png")
    os.makedirs(os.path.dirname(full), exist_ok=True)
    img.save(full)


def build():
    skins = {"default": {}}

    def put(skin, slot, key, path, cx, cy, w, h, colour, shape, label, accent=None):
        draw_part(path, w, h, colour, shape, label, accent)
        skins.setdefault(skin, {}).setdefault(slot, {})[key] = attachment(slot, path, cx, cy, w, h)

    for slot, (cx, cy, w, h, colour, shape) in BODY.items():
        put("default", slot, slot, f"body/{slot}", cx, cy, w, h, colour, shape, slot.split("-")[0])

    for name, c in CLASSES.items():
        skin = f"class/{name}"
        put(skin, "head", "head", f"class/{name}/head", 8, 1495, 230, 280, SKIN, "head", "")
        put(skin, "hair", "hair", f"class/{name}/hair", 0, 1580, 270, 190, c["hair"], "hair", "hair")
        put(skin, "staff", "staff", f"class/{name}/staff", 190, 960, 70, 1480, c["staff"], "staff", "", c["gem"])
        put(skin, "fx-flame", "fx-flame", f"class/{name}/fx-flame", 190, 1650, 300, 300, c["fx"], "flame", "")

    for key, (colour, shape) in HELMETS.items():
        if shape == "hood":
            put(f"helmet/{key}", "helmet", "helmet", f"equipment/helmet/{key}", 0, 1545, 320, 360, colour, "hood", "hood")
        elif shape == "band":
            put(f"helmet/{key}", "helmet", "helmet", f"equipment/helmet/{key}", 5, 1600, 250, 48, colour, "band", "", "#d64545" if key == "keen-circlet" else "#5fa0ff")
        else:
            put(f"helmet/{key}", "helmet", "helmet", f"equipment/helmet/{key}", 5, 1665, 250, 120, colour, "crown", "")

    for key, (colour, length) in ARMORS.items():
        put(f"armor/{key}", "armor-torso", "armor-torso", f"equipment/armor/{key}/torso", 0, 1115, 340, 430, colour, "rounded", "armor")
        if length == "long":
            put(f"armor/{key}", "armor-skirt", "armor-skirt", f"equipment/armor/{key}/skirt", 0, 640, 400, 600, colour, "trapezoid", "robe")
        else:
            put(f"armor/{key}", "armor-skirt", "armor-skirt", f"equipment/armor/{key}/skirt", 0, 830, 340, 230, colour, "trapezoid", "skirt")

    for key, colour in MANTLES.items():
        put(f"mantle/{key}", "mantle-back-upper", "mantle-back-upper", f"equipment/mantle/{key}/back-upper", -20, 1080, 470, 440, colour, "trapezoid", "cloak")
        put(f"mantle/{key}", "mantle-back-lower", "mantle-back-lower", f"equipment/mantle/{key}/back-lower", -35, 600, 560, 620, colour, "trapezoid", "cloak")
        put(f"mantle/{key}", "mantle-front", "mantle-front", f"equipment/mantle/{key}/front", 10, 1235, 410, 190, colour, "rounded", "mantle")

    slots = []
    for slot, bone in SLOTS:
        entry = {"name": slot, "bone": bone}
        if slot not in HIDDEN_AT_START:
            entry["attachment"] = slot
        slots.append(entry)

    skeleton = {
        "skeleton": {"spine": SPINE_VERSION, "x": -400, "y": -20, "width": 800, "height": 1900, "images": "./images/", "audio": ""},
        "bones": [local_bone(b[0]) for b in BONES],
        "slots": slots,
        "skins": [{"name": name, "attachments": attachments} for name, attachments in skins.items()],
        "animations": animations(),
    }
    with open(os.path.join(OUT, "mage.json"), "w", encoding="utf-8") as f:
        json.dump(skeleton, f, indent=1)
    return skeleton


# ---------------------------------------------------------------- animations
# Keys are sampled every 0.05 s from smooth curves, so the file uses plain straight-line keys
# (no bezier data), which every Spine 4.x editor and runtime reads the same way.
STEP = 0.05


def sample(duration, fn):
    n = round(duration / STEP)
    return [(round(i * STEP, 3), fn(i * STEP)) for i in range(n + 1)]


def ease(t):
    return 0.5 - 0.5 * math.cos(math.pi * max(0.0, min(1.0, t)))


def keys_through(points):
    """A smooth value through (time, value) points, eased between each pair."""
    def fn(t):
        for (t0, v0), (t1, v1) in zip(points, points[1:]):
            if t <= t1:
                return v0 + (v1 - v0) * ease((t - t0) / (t1 - t0) if t1 > t0 else 1)
        return points[-1][1]
    return fn


def rotate(duration, fn):
    return [{"time": t, "value": round(v, 2)} if t else {"value": round(v, 2)} for t, v in sample(duration, fn)]


def translate(duration, fx, fy):
    out = []
    for (t, x), (_, y) in zip(sample(duration, fx), sample(duration, fy)):
        key = {"x": round(x, 2), "y": round(y, 2)}
        if t:
            key["time"] = t
        out.append(key)
    return out


def scale(duration, fn):
    out = []
    for t, s in sample(duration, fn):
        key = {"x": round(s, 3), "y": round(s, 3)}
        if t:
            key["time"] = t
        out.append(key)
    return out


def animations():
    loop = 2.0
    wave = lambda amp, phase=0.0: (lambda t: amp * math.sin(2 * math.pi * (t / loop) + phase))
    zero = lambda t: 0.0
    idle = {"bones": {
        "hips": {"translate": translate(loop, zero, lambda t: -6 + 6 * math.cos(2 * math.pi * t / loop))},
        "torso": {"rotate": rotate(loop, wave(1.2))},
        "head": {"rotate": rotate(loop, wave(-1.8, 0.6))},
        "upperarm-back": {"rotate": rotate(loop, wave(2.5, 0.3))},
        "upperarm-front": {"rotate": rotate(loop, wave(-2.0, 0.3))},
        "forearm-front": {"rotate": rotate(loop, wave(2.0, 0.9))},
        "cloak": {"rotate": rotate(loop, wave(2.5, 1.2))},
        "cloak-tip": {"rotate": rotate(loop, wave(4.5, 2.0))},
        "staff": {"rotate": rotate(loop, wave(1.2, 0.5))},
    }}

    cast_len = 1.0
    cast = {"bones": {
        "torso": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.3, 5), (0.45, -7), (0.7, -4), (1.0, 0)]))},
        "hips": {"translate": translate(cast_len, keys_through([(0, 0), (0.3, -12), (0.45, 18), (1.0, 0)]), keys_through([(0, 0), (0.3, -10), (0.45, 4), (1.0, 0)]))},
        # Wind up with the staff raised overhead, then strike forward with the tip pointing at the rival.
        # The staff turns with the hand, so its own key cancels the arm's turn (world angle = 90 + arm + staff).
        "upperarm-front": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.3, 110), (0.45, 70), (0.75, 70), (1.0, 0)]))},
        "forearm-front": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.3, 20), (0.45, 5), (0.75, 0), (1.0, 0)]))},
        "staff": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.3, -120), (0.45, -130), (0.75, -120), (1.0, 0)]))},
        "head": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.3, 6), (0.45, -4), (1.0, 0)]))},
        "cloak-tip": {"rotate": rotate(cast_len, keys_through([(0, 0), (0.45, 9), (0.8, -4), (1.0, 0)]))},
        "fx": {"scale": scale(cast_len, keys_through([(0, 0.2), (0.3, 0.2), (0.45, 1.45), (0.65, 1.1), (0.85, 0.3), (1.0, 0.2)]))},
    }, "slots": {
        "fx-flame": {
            "attachment": [{"name": None}, {"time": 0.3, "name": "fx-flame"}, {"time": 0.85, "name": None}],
            "rgba": [{"color": "ffffff00"}, {"time": 0.3, "color": "ffffff00"}, {"time": 0.45, "color": "ffffffff"}, {"time": 0.65, "color": "ffffffdd"}, {"time": 0.85, "color": "ffffff00"}],
        },
    }}

    hit_len = 0.5
    flash = [{"color": "ffffffff"}, {"time": 0.05, "color": "ff7070ff"}, {"time": 0.3, "color": "ffffffff"}]
    hit = {"bones": {
        "hips": {"translate": translate(hit_len, keys_through([(0, 0), (0.08, -45), (0.5, 0)]), zero)},
        "torso": {"rotate": rotate(hit_len, keys_through([(0, 0), (0.08, 10), (0.5, 0)]))},
        "head": {"rotate": rotate(hit_len, keys_through([(0, 0), (0.1, 14), (0.5, 0)]))},
        "upperarm-front": {"rotate": rotate(hit_len, keys_through([(0, 0), (0.1, 18), (0.5, 0)]))},
        "upperarm-back": {"rotate": rotate(hit_len, keys_through([(0, 0), (0.1, -14), (0.5, 0)]))},
        "cloak-tip": {"rotate": rotate(hit_len, keys_through([(0, 0), (0.15, -10), (0.5, 0)]))},
    }, "slots": {s: {"rgba": flash} for s in ("torso", "armor-torso", "head", "hair", "helmet", "pelvis", "armor-skirt")}}

    win_len = 1.5
    victory = {"bones": {
        "hips": {"translate": translate(win_len, zero, keys_through([(0, 0), (0.25, -20), (0.45, 45), (0.65, 0), (1.5, 0)]))},
        "upperarm-front": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, 150), (1.5, 150)]))},
        "forearm-front": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, 20), (1.5, 20)]))},
        "staff": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, -165), (1.5, -165)]))},   # held straight up
        "torso": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, -4), (1.5, -3)]))},
        "head": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, 8), (1.5, 6)]))},
        "cloak-tip": {"rotate": rotate(win_len, keys_through([(0, 0), (0.45, 8), (0.9, -5), (1.5, 0)]))},
        "fx": {"scale": scale(win_len, keys_through([(0, 0.2), (0.45, 1.2), (1.5, 1.0)]))},
    }, "slots": {"fx-flame": {"attachment": [{"name": None}, {"time": 0.45, "name": "fx-flame"}]}}}

    return {"idle": idle, "cast": cast, "hit": hit, "victory": victory}


# ---------------------------------------------------------------- preview (a small forward-kinematics renderer)
def value_at(keys, t, field):
    prev = keys[0]
    for k in keys:
        if k.get("time", 0) <= t + 1e-9:
            prev = k
        else:
            t0, t1 = prev.get("time", 0), k.get("time", 0)
            if isinstance(prev.get(field), (int, float)) and isinstance(k.get(field), (int, float)):
                return prev[field] + (k[field] - prev[field]) * (t - t0) / (t1 - t0)
            return prev.get(field)
    return prev.get(field)


def pose(skeleton, anim, t):
    local = {b["name"]: b for b in skeleton["bones"]}
    timelines = skeleton["animations"][anim]["bones"] if anim else {}
    world = {}
    for b in skeleton["bones"]:
        name = b["name"]
        tl = timelines.get(name, {})
        r = b.get("rotation", 0) + (value_at(tl["rotate"], t, "value") if "rotate" in tl else 0)
        x = b.get("x", 0) + (value_at(tl["translate"], t, "x") if "translate" in tl else 0)
        y = b.get("y", 0) + (value_at(tl["translate"], t, "y") if "translate" in tl else 0)
        s = value_at(tl["scale"], t, "x") if "scale" in tl else 1.0
        if "parent" in b:
            px, py, pr, ps = world[b["parent"]]
            dx, dy = rot(x, y, pr)
            world[name] = (px + dx, py + dy, pr + r, s)
        else:
            world[name] = (x, y, r, s)
    return world


def render(skeleton, skin_names, anim, t, size=(1200, 1300), zoom=0.5, origin_x=420):
    canvas = Image.new("RGBA", size, (11, 14, 19, 255))
    world = pose(skeleton, anim, t)
    skins = {s["name"]: s["attachments"] for s in skeleton["skins"]}
    slots_tl = skeleton["animations"][anim].get("slots", {}) if anim else {}
    for slot in skeleton["slots"]:
        name = slot["name"]
        key = slot.get("attachment")
        if name in slots_tl and "attachment" in slots_tl[name]:
            key = value_at(slots_tl[name]["attachment"], t, "name")
        if not key:
            continue
        att = None
        for skin in skin_names:
            att = skins.get(skin, {}).get(name, {}).get(key) or att
        if att is None:
            continue
        bx, by, br, bs = world[slot["bone"]]
        img = Image.open(os.path.join(IMAGES, att["name"] + ".png")).convert("RGBA")
        tint = value_at(slots_tl[name]["rgba"], t, "color") if name in slots_tl and "rgba" in slots_tl[name] else None
        if tint:
            r, g, b, a = (int(tint[i:i + 2], 16) / 255 for i in range(0, 8, 2))
            bands = img.split()
            img = Image.merge("RGBA", [bands[0].point(lambda v: v * r), bands[1].point(lambda v: v * g), bands[2].point(lambda v: v * b), bands[3].point(lambda v: v * a)])
        w = max(1, int(img.width * zoom * bs))
        h = max(1, int(img.height * zoom * bs))
        img = img.resize((w, h)).rotate(br + att.get("rotation", 0), expand=True, resample=Image.BICUBIC)
        ox, oy = rot(att["x"] * bs, att["y"] * bs, br)
        cx, cy = (bx + ox) * zoom + origin_x, size[1] - 30 - (by + oy) * zoom
        canvas.alpha_composite(img, (int(cx - img.width / 2), int(cy - img.height / 2)))
    return canvas


def previews(skeleton):
    os.makedirs(PREVIEW, exist_ok=True)
    looks = [
        ("flamecaller", ["default", "class/flamecaller", "helmet/apprentice-hood", "armor/padded-robe", "mantle/runebound-mantle"]),
        ("frostwarden", ["default", "class/frostwarden", "helmet/iron-circlet", "armor/runeplate-vest", "mantle/stormcaller-mantle"]),
        ("fateweaver", ["default", "class/fateweaver", "helmet/seers-hood", "armor/shadowmail", "mantle/moonlit-cloak"]),
        ("gravebound", ["default", "class/gravebound", "helmet/crown-of-duels", "armor/leather-jerkin", "mantle/wanderers-cloak"]),
    ]
    sheet = Image.new("RGBA", (520 * len(looks), 1040), (11, 14, 19, 255))
    for i, (_, skins) in enumerate(looks):
        sheet.alpha_composite(render(skeleton, skins, None, 0, size=(520, 1040), origin_x=260), (520 * i, 0))
    sheet.convert("RGB").save(os.path.join(PREVIEW, "skins.png"))

    # Full-size paint-over templates: 1 rig unit = 1 pixel, feet at the bottom. Paint the real art over these in
    # Photoshop or Krita, then cut each part to its box (the same size as its placeholder picture).
    body_only = ["default", "class/flamecaller"]
    render(skeleton, body_only, None, 0, size=(1000, 1900), zoom=1, origin_x=500).save(os.path.join(PREVIEW, "template-body-1to1.png"))
    render(skeleton, looks[0][1], None, 0, size=(1000, 1900), zoom=1, origin_x=500).save(os.path.join(PREVIEW, "template-equipped-1to1.png"))

    flamecaller = looks[0][1]
    frames = []
    for anim, length, repeat in (("idle", 2.0, 1), ("cast", 1.0, 1), ("hit", 0.5, 2), ("victory", 1.5, 1)):
        for _ in range(repeat):
            t = 0.0
            while t <= length + 1e-9:
                frame = render(skeleton, flamecaller, anim, t).resize((600, 650))
                ImageDraw.Draw(frame).text((20, 20), anim, fill=(138, 164, 255, 255), font=FONT)
                frames.append(frame.convert("P", palette=Image.ADAPTIVE))
                t += 1 / 20
    frames[0].save(os.path.join(PREVIEW, "flamecaller-animations.gif"), save_all=True, append_images=frames[1:], duration=50, loop=0, disposal=2)


if __name__ == "__main__":
    os.makedirs(IMAGES, exist_ok=True)
    data = build()
    previews(data)
    count = sum(len(files) for _, _, files in os.walk(IMAGES))
    print(f"mage.json: {len(data['bones'])} bones, {len(data['slots'])} slots, {len(data['skins'])} skins, {len(data['animations'])} animations, {count} images")
