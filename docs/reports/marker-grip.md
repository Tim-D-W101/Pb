# The marker in the hands

The playthrough ([playthrough-findings.md](playthrough-findings.md)) filmed the marker floating beside the body,
and again up in the air once a player was out. This pass puts it in the hands. First person stays the default
view. Third person stays the setting it already is. No new art: the same marker and the same gloves.

## What was wrong

The generated marker is 0.70 m, barrel along the aim. The hitbox it was drawn in was 0.55 m deep, and the model
is placed with its muzzle on the front of that box, so about 0.15 m of stock stuck out of the back, through the
right shoulder. The wrist bone was already on the authored grip (the old check measured 0.0 cm), while the glove,
which has no finger bones, stayed on the clip and sat open beside the hopper.

Out, the marker was raised 0.45 m and pitched up 65°. That is past the arm's reach, so it hung between the two
hands.

![Before: the stock in the shoulder](playthrough-findings/marker-walk.jpg)

![Before: the marker between the hands](playthrough-findings/hands-up.jpg)

## Where it sits now

The marker's box is the model's own length. Its back, the stock, is 0.12 m in front of the eye and 0.22 m out to
the trigger side, just clear of the shoulder joint (that joint is about 0.17 m out and level with the eye's
plane). The loader and the tank moved with it. The ball leaves the front of that box (`muzzleOffset_m`
`[0.22, -0.18, 0.82]`).

The glove's bulk is about 10 cm along the hand from the wrist bone, so the wrist targets sit behind and below
the grips the palms should meet. The poser turns each hand: the trigger hand up the pistol grip with the palm
in, the support hand along the barrel and up onto the foregrip with the palm up. The trigger elbow tucks down
and back, and the support elbow reaches forward under the barrel. On a wheel the elbows stay down and out, as
before, and the hands keep the clip's grip.

Out, the marker comes up 0.12 m at 42°, which the trigger hand can still hold. The other hand goes up open,
0.32 m over the head and 0.38 m out, clear of the marker.

![After: walking, the tank clear of the shoulder](marker-grip/after-walk.jpg)

![After: the trigger hand on the pistol grip](marker-grip/after-grip.jpg)

![After: the same hold on the left shoulder](marker-grip/after-left.jpg)

![After: out, the marker in the trigger hand](marker-grip/after-up.jpg)

The gloves do not curl. There are no finger bones, so an open glove seated on the grip is as closed as this art
can look. A fist around the pistol grip, or fingers under the barrel, needs new hands.

## The checks

The gait check, with the art on, now fails a move when a hand that should be on the marker is further than 8 cm
from its mesh, or when the mesh comes within 10 cm of the spine at chest height. A turned torso leaves a wrist
short of the authored point (the arm only reaches so far): that miss is allowed out to 9 cm, and the mesh
distance is what says the glove has let go. Out, only the trigger hand is checked, because the other hand is
meant to leave the marker. With the art off there is no mesh to measure, so those two stay quiet; the smoke
test runs this with the art on.

At 30 fps, over the lane, the worst of it:

- a hand 5.0 cm from the mesh (a strafe; walking, running and crouching stay at 2.0 cm)
- the marker 20.8 cm off the spine at the closest (a crouched walk); walking sits at about 22 cm
- a wrist 8.7 cm off the authored point on that same strafe
- out, the trigger hand 4.2 cm from the mesh, and no part of the marker in the chest band

The same check passes at 120, 30 and 15 fps. The third-person demo on the cold store passes too: the two shots
land 0.07 m and 0.08 m from the crosshair's point (0.23 m allowed), the camera never has the body between it
and the head, and the ball behind cover breaks on the mark. The hitbox tests fire at the new shoulder line.

![After: first person, the viewmodel as it was, and the ball on the wall](marker-grip/after-first.jpg)

The first-person marker is its own mesh on the camera. It was already in the hands, and this pass left it
there. The world ball now starts at the front of the longer box; on that demo it still lands under the
crosshair, and the picture above is the shot that took the loader from 200 to 199.

## How to see it

```bash
godot --path game res://scenes/Level.tscn -- --third-person-demo --level=cold_store --demo-shots=/tmp/marker
godot --headless --path game --fixed-fps 30 res://scenes/Level.tscn -- --gait-demo --gait-check
```

The pictures above are the third-person demo at the shipped camera (2.4 m back), lavapipe, 1600 × 900, and the
gait demo's side camera for the hands-up hold. The gait check is the numbers, and it doesn't draw.
