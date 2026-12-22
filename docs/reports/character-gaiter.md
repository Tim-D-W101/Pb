# The neck under the mask

A pass over the characters, looked at in motion, then one fix. First person stays the default view.
Third person stays the setting it already is.

## What was already fixed, and still is

Two faults from the earlier play-test were checked again before anything new was tried.

- **The first frame.** The poser keeps the last pass of the head, the hands and the hips, and the hands stay
  put when a grip hasn't been set. At 30 fps the gait check's first move (standing) changes the head by 0.3 cm
  going into it, and the wrists sit on the marker. The first drawn frame of that lane has the marker in the
  hands, not a T-pose.
- **A black body.** A model that comes in fully metallic, with no metallic map, is drawn with `Metallic = 0`.
  The third-person demo on the cold store, with the art on, still passes that check, and the body outdoors is
  the green jersey rather than black. This pass didn't go indoors, so a room's probe wasn't filmed again.

The gait check at 30 fps still passes on the same limits as before: feet slide at most 3.8 cm/s while down,
the worst jerk is 2.5 cm, and going into a move peaks at 4.0 cm on the crouch, which is the limit already set.
Ankles stay within 0.3 cm of their marks. Wrists stay on the grips.

## What the pictures showed

Walking, running, sprinting, strafing, backing off, crouching, turning on the spot and looking round are
recognisable, and the head follows the look. The feet plant. Nothing in that lane was a T-pose or an
untextured body.

The fault that showed was the neck. From behind, aiming, a pale flat strip sits between the bottom of the
mask and the collar, so the head reads as floating off the body.

![Before: a pale strip between the mask and the collar](character-gaiter/before-neck.jpg)

The strip is the generated mesh, and it is widest just under the mask. Measured round the bone there, the
three models reach about 11 cm, 10 cm and 8 cm. A ring of one size sits inside the wider ones. Two of the
models don't skin that strip to the neck bone at all, so a ring found by bone weight, the way an armband
finds a sleeve, isn't there.

A held foot that steps while the body is moving was tried and taken out. On a turn in place it made the
other foot worse (held 13.9 cm off its clip's path, where it had been 10.1 cm), because one foot stepping
blocks the other. Sharp turns still pivot the held foot, as the phase 5 notes already say.

## The gaiter

A dark cylinder on the neck bone, up under the mask (`CharacterModel.AddGaiter`). Its radius is the mesh's
own, per model, plus `gaiterGap_m`; `gaiterRadius_m` is the fallback. The colour and the length are
`gaiterColor` and `gaiterLength_m`. One mesh a character, twelve sides, and it casts no shadow, so it doesn't
give back the draw calls the phone pass took out.

On this build the fit prints:

- `opponent_a.glb`: 11.0 cm, drawn a little outside that
- `opponent_b.glb`: 9.8 cm
- `opponent_c.glb`: 8.1 cm (the third character of the time, replaced in Phase 8)

The third-person demo, with the art on, fails if the body has no gaiter. Headless, that demo passes, and so
does the gait check: the gaiter doesn't move the pose.

![After: the strip is covered](character-gaiter/after-neck.jpg)

![Before, the aim](character-gaiter/before-aim.jpg)

![After, the aim](character-gaiter/after-aim.jpg)

The same aim on the phone renderer (OpenGL ES, the mobile preset). The strip is covered there too.

![After, the aim, phone renderer](character-gaiter/after-neck-phone.jpg)

The collar is a plain cylinder. It is a little wider than the mask, which is what covers the strip, and it
reads as a band rather than cloth. Whether that reads as a gaiter or as a lump wants a real screen.

## How to see it

```bash
godot --path game res://scenes/Level.tscn -- --third-person-demo --level=cold_store --demo-shots=/tmp/neck
godot --headless --path game --fixed-fps 30 res://scenes/Level.tscn -- --gait-demo --gait-check
```

The third-person one is the picture above (vulkan, 1280 × 720). The gait check is the pose, and it doesn't
draw.
