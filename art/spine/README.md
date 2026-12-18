# Rune Duel mage rig (Spine)

One skeleton for every mage. Equipment changes how the mage looks by swapping **skins**, like a paper doll. The pictures in `mage/images` are **placeholders**: coloured shapes with labels. They are there so the bones, skins and animations can be tested before the real art exists.

![Skins](mage/preview/skins.png)

`mage/preview/flamecaller-animations.gif` shows the four animations: **idle**, **cast**, **hit** and **victory**.

## Open it in Spine

1. In Spine choose **File > Import Data**.
2. Pick `art/spine/mage/mage.json` and keep **New project** selected. Spine finds the pictures in `mage/images`.
3. Turn on the skins in the **Skins** panel. Show `class/flamecaller` plus one helmet, one armor and one mantle at the same time. Spine 4.x can show several skins at once.
4. To play an animation, open **Animate** mode and pick it in the **Animations** list.
5. **Save** the project as `art/spine/mage/mage.spine`, next to the JSON.

The file is in the Spine 4.x format. If your Spine says the version is too old or too new, say which version you have (**Help > About**).

## How it is built

| Skin | What it holds | Slots |
|---|---|---|
| `default` | The body in a plain undersuit | limbs, pelvis, torso, neck |
| `class/<name>` | Face, hair, staff and the spell flash for one class | head, hair, staff, fx-flame |
| `helmet/<item key>` | One head item | helmet |
| `armor/<item key>` | One body armor | armor-torso, armor-skirt |
| `mantle/<item key>` | One cloak | mantle-back-upper, mantle-back-lower, mantle-front |

Item keys are the game's own item keys (`apprentice-hood`, `padded-robe`, `runebound-mantle`...), so the game can pick the skin straight from what a player has equipped: `class/flamecaller` + `helmet/<helmet>` + `armor/<armor>` + `mantle/<mantle>`. A new item needs a new skin with the same name pattern. Rings, charms and sigils are too small to show on the body.

The cloak hangs from two bones (`cloak`, then `cloak-tip`), so it sways in two parts. On Spine Professional you can swap the two cloak pieces for one mesh with weights, for a softer bend.

## Putting the real art in

Read **[ART-GUIDE.md](ART-GUIDE.md)**. In short: paint each part, save it as a PNG with the **same name and the same pixel size** as the placeholder it replaces, and put it in the same folder. Spine reloads changed pictures on its own, so the part shows up on the rig straight away. Everything else (bones, skins, animations) stays the same.

## Rebuilding

`tools/build_mage.py` writes `mage.json`, the placeholder pictures and the previews. It needs Python 3 and Pillow:

```
python art/spine/tools/build_mage.py
```

**Careful:** running it again **overwrites** `mage.json`, the placeholder pictures and the previews. After you start editing in Spine (moving bones, changing animations) or put real art in `mage/images`, don't run it again. From then on, the Spine project is the original.
