# Art guide: the layered Flamecaller

The current class portraits are single, flat pictures. A rig needs the mage **in separate parts**, all at the same scale and in one pose. This guide covers the Flamecaller. The other three classes work the same way.

## The pose and the scale

- **Pose:** a relaxed **A-pose**, three-quarter view **facing right**, like the placeholder. Stand straight, legs slightly apart, both arms hanging a little away from the body, and hold the staff upright in the **front (right-hand side) hand** at hip height. Mouth closed, calm face. The animations add the motion, so the picture should be neutral.
- **Scale:** 1 rig unit = 1 pixel. The mage is about **1800 px tall**, feet at the bottom. Paint over `mage/preview/template-body-1to1.png` (1000 × 1900 px), which shows exactly where every part sits.
- **Background:** transparent in the final parts. For AI images, ask for a plain flat light-grey background and cut it out afterwards.

## The parts

Each part is its own PNG, named and sized like the placeholder it replaces in `mage/images`. **Paint a little extra past each joint** (about 20 to 30 px), so no gap opens when a joint bends. Also **paint in what is hidden**: the shoulder under the cloak, the leg behind the robe, the hair under the hood.

### Body (`images/body/`), shared by every class
| File | Size (px) | What it is |
|---|---|---|
| `torso.png` | 300 × 400 | Chest and belly in the dark undersuit |
| `pelvis.png` | 270 × 180 | Hips and belt line |
| `neck.png` | 90 × 110 | Neck |
| `upperarm-front.png` / `-back.png` | 95 × 290 | Upper arms (the back one a little darker) |
| `forearm-front.png` / `-back.png` | 85 × 270 | Forearms with the sleeve cuff |
| `hand-front.png` / `-back.png` | 80 × 110 | Hands. The front hand is shaped to grip a staff |
| `thigh-front.png` / `-back.png` | 120 × 460 | Thighs |
| `shin-front.png` / `-back.png` | 105 × 430 | Shins with the boot tops |
| `foot-front.png` / `-back.png` | 190 × 80 | Boots, toes pointing right |

### Flamecaller (`images/class/flamecaller/`)
| File | Size (px) | What it is |
|---|---|---|
| `head.png` | 230 × 280 | Face, ears and jaw, no hair |
| `hair.png` | 270 × 190 | Messy dark hair, as its own layer |
| `staff.png` | 70 × 1480 | Blackened staff with the ember crystal at the top |
| `fx-flame.png` | 300 × 300 | A round burst of fire, for the cast flash (soft edges, mostly see-through) |

### Equipment (`images/equipment/`)
Each item fits over the body parts. Make each picture the same size as its placeholder.

| Item | Files and sizes |
|---|---|
| Helmets (`helmet/<key>.png`) | hoods 320 × 360, circlets 250 × 48, crown 250 × 120 |
| Armor (`armor/<key>/torso.png`, `skirt.png`) | torso 340 × 430; long robe skirt 400 × 600; short skirt 340 × 230 |
| Mantles (`mantle/<key>/back-upper.png`, `back-lower.png`, `front.png`) | 470 × 440, 560 × 620, 410 × 190 |

**Hoods hide hair.** If a hood should cover the hair, paint the hood so it fully covers the hair area. The rig draws the hood on top of the hair.

## Making it with AI images

AI image tools are bad at drawing separate parts directly. This works better:

1. **Make one full picture of the mage in the pose,** in the plain undersuit with no armor. Use the style prompt and the pose prompt together.
2. **Cut it into parts** in Photoshop, Krita or with the Adobe connector, using the template boxes. Paint in the hidden areas.
3. **Make each equipment item as its own picture,** worn by the same mage in the same pose. Then cut out only the item.

**Style** (the same as the class portraits, see `frontend/public/characters/README.txt`):
> Anime fantasy illustration in the same style as a painted JRPG key visual, clean ink linework, soft painterly cel shading, muted warm colours with one strong accent colour, plain flat light-grey background, no text, no frame, no scenery.

**Pose:**
> Full body, standing straight in a relaxed A-pose, three-quarter view facing right, legs slightly apart, both arms hanging slightly away from the body, holding a staff upright in the front hand at hip height, calm neutral face, mouth closed, nothing covering the arms or legs.

**Flamecaller base body:**
> A fierce young fire mage with messy dark hair and amber eyes, wearing a plain dark fitted undersuit and dark boots, holding a short blackened staff with an ember crystal at the tip.

**Equipment, each as its own picture of the same mage:**
- *Apprentice hood:* a simple brown cloth hood, face showing.
- *Iron circlet:* a plain band of iron around the forehead.
- *Seer's hood:* a deep purple hood woven with faint glowing threads.
- *Padded robe:* a quilted cloth robe in muted tan, reaching the shins.
- *Leather jerkin:* a short brown leather jerkin with straps, over the undersuit.
- *Runeplate vest:* grey metal plates etched with the Algiz rune.
- *Runebound mantle:* a dark red hooded mantle with a torn hem and a glowing rune embroidered on the back.

Write the remaining helmets, armor and mantles the same way, from their in-game descriptions.

## Checking a part

Drop the PNG into its folder with the same name. Spine reloads it, and the part appears on the rig. Play **idle** and **cast**: if a gap shows at a joint, paint more overlap. If a part sits in the wrong place, it doesn't match its template box.
