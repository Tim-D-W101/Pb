# Pb on Android

Pb runs on Android phones and tablets with a 64-bit ARM processor (arm64, nearly every phone since 2017) and Android 7.0
or later. It's one file, `Pb.apk` (about 230 MB): the game, its .NET runtime and all its art. It isn't in a store:
you put it on the phone yourself ("sideloading"), as below.

## Getting the APK

Open this on the phone: [Pb.apk](https://github.com/Tim-D-W101/Pb/releases/download/test-build/Pb.apk), the latest test
build. It's on the same page as the Windows game made from the same version, and only the same build can play together. A
[numbered release](https://github.com/Tim-D-W101/Pb/releases) has one too, and so does the page of a pull request you want
to try (`preview-<number>`).

(Every CI run also keeps it: in the repository's **Actions** tab, the run's **Artifacts**, **Pb-android**, a zip holding
`Pb.apk` and `HOW-TO-INSTALL.txt`. That needs you to be signed in to GitHub.)

## Installing it on the phone

Either of these:

**On the phone, from the file.**
1. Unzip `Pb-android.zip` (on the phone, the Files app opens a zip; on a computer, unzip it and copy `Pb.apk` to the
   phone's Download folder over USB, or send it any way you like).
2. Tap `Pb.apk`. Android asks you to allow the app you opened it from (the Files app, or the browser) to install
   apps: tap **Settings**, turn on **Allow from this source**, and go back.
3. Tap **Install**. Play Protect may say it doesn't know the developer: tap **More details**, then **Install anyway**
   (the game is signed with its own debug key, not a store's). When it's done, tap **Open**, or find **Pb** with your
   other apps.

**Over USB, with adb** (a computer with Android's platform tools):
1. On the phone, turn on **Developer options** (Settings, About phone, tap **Build number** seven times) and, in them,
   **USB debugging**; plug it in and allow the computer when it asks.
2. `adb install -r Pb.apk`

## Updating and removing it

A newer build installs over the old one the same way, keeping your settings: every build is signed with the same key
and numbered higher. If Android ever says the app isn't installed because it conflicts with one already there (a build
signed with another key, made on someone's own machine), uninstall Pb first. To remove it, hold its icon and tap
**Uninstall**, or `adb uninstall org.pbgame.pb`.

## Playing

It starts on the main menu, in landscape, full screen, drawn big enough to tap. Tap your way through it; a page that's
longer than the screen scrolls when you drag it, and a text box (your name, an address) brings up the keyboard. The
phone's **back** button goes back a screen, and on the title screen leaves the game. When you start a round, a card
with the place's picture shows a bar filling as the place is built; it takes a while.

In a round the screen is mostly the game. What's always there (the **Minimal** layout, the one a phone starts on):

- **Moving:** put your left thumb down anywhere on the left of the screen and a stick appears under it (there's nothing
  drawn there until you do); push it the way you want to go. Push it out past its ring to sprint.
- **Looking:** drag anywhere on the right that isn't a button. Dragging on **FIRE** while you hold it turns you too, so
  you can follow what you're shooting at. With your crosshair on or beside an opponent you can see, the drag turns you
  slower, so it's easier to stay on them.
- **FIRE**, **AIM** and **JUMP** by your right thumb. **Hold FIRE to keep firing**; a tap is one ball. **AIM** is a tap
  to aim and a tap to stop: the view closes in a little and turns slower, for a careful shot.
- **Crouching:** put a finger on **JUMP** and draw it down (the little arrow under the button). The button then says
  **STAND**: tap it to get up. Drawn down while you sprint, you slide and end up crouched. A plain tap on JUMP jumps.
- **Pause** (the two bars) and **···** in the top corner, with your paint and air beside them: the loader and how many
  balls are in it, a bar for each pod, and the air.

The rest comes up when it's wanted, and goes again:

- **GET IN**, **OPEN**, **SHUT**, **CLIMB**: a button that appears when there's something to use and says what.
- **RELOAD** appears when the loader is running low (the count turns amber). To refill before that, tap the paint and
  air readout in the top corner.
- **···** opens a row with **SCORES** (the scoreboard, while you hold it), **VIEW**, **SWAP**, **SEMI** (the fire
  mode), **CROUCH**, **RELOAD** and, playing with others, **CHAT**. Tap ··· again to shut it; left alone it shuts itself.
- **In a buggy** the stick drives it: forward to go, sideways to steer, back to brake and then reverse. That leaves your
  right thumb to look round and **FIRE** from the wheel, with a small **HANDBRAKE** beside it; **GET OUT** appears once
  you've slowed down. In a passenger's seat you shoot as on foot.

**The fire mode.** The marker starts in semi-automatic: one ball for each pull, seven a second while you hold FIRE.
The button that says **SEMI** (behind ···) changes it to ramping and then says **RAMP**: after three quick pulls the
marker fires at its full rate, ten and a half a second, for as long as the pulls keep coming, which holding FIRE sees to.
It uses paint and air half as fast again. In ramping mode a small RAMP shows by the air.

Buttons you haven't touched for a few seconds fade, out of the game's way; touch one and it's back. Your first three
rounds start with a line saying how to crouch and reload. The phone's back button pauses too, and so does leaving the game: if a call comes in, or you press home or pull the
notifications down, a round of your own stops and waits at the pause menu (a round with others carries on without
you). The phone buzzes when a
ball puts you out, and gives a shorter, lighter buzz when yours puts someone else out.

When you're out and your side plays on, **Next player** and **Skip to summary** sit along the bottom. They don't name
keys. At the end, the summary is a card that fits the screen: how it went, your numbers two pairs to a row, and
**Retry**, **Level select** and **Main menu** along the bottom of the card. **SCORES** (hold it) and **Settings** from
the pause menu are cards of the same kind, kept clear of a notch. The briefing still scrolls if it's taller than the
screen; **Start** is at the top. An elimination ("You ▸ Lark") is written in the top corner clear of a notch, and so
is the objective's line under the clock.

**Third person.** **VIEW** (behind ···) moves the camera out behind you and over your shoulder, so you see yourself
with the marker in your hands; tap it again to go back into your own eyes. The game remembers which you left it in, and
**Settings, Gameplay, View** sets it too. Everything else is as before: the same stick, the same buttons.

- The ball goes where the crosshair is. Where cover is in the marker's way that the camera can see over or round (you're
  crouched behind a wall, or just short of a corner), a small red ring shows where the ball will really break: move out
  until it goes.
- **AIM** brings the camera in close over the shoulder.
- **SWAP** (behind ···) puts the marker, and the camera with it, on your other shoulder, for a corner on your left.
- In a buggy the camera sits behind and above it.
- **Settings, Gameplay, Character** picks who you are (the same choice as in Play with others).

In **Settings, Controls** (at the top on a phone):

- **Layout**: **Minimal**, as above, or **Classic**: every button always on the screen (FIRE, AIM, JUMP, CROUCH, RELOAD
  and the fire mode; GAS, BRAKE, HANDBRAKE and FIRE in a buggy; pause, SCORES, VIEW and CHAT along the top), a ring
  where the stick waits, and the big paint and air panel.
- how fast dragging turns you, how big the buttons are and how see-through, and **Left-handed**, which swaps the sides;
- **Vibration**, on at first: the buzz when you're hit and the short one when your ball puts someone out. (If the
  phone's own vibration is turned off, or it's in a power-saving mode, there's none either way.)
- **Aim help**, on at first: dragging turns you half as fast while your crosshair is on an opponent you can see, or
  just beside one, within 40 m. It only slows your own drag: nothing pulls the crosshair, and the ball goes where
  you've aimed it.
- **Hold FIRE to keep firing**, on at first: the game pulls the trigger for you, seven times a second, while you hold
  the button. Off, a held button is one ball and every ball needs its own tap.
- **Tap to fire**: a quick tap on the looking side fires a ball. **Auto-fire**: the game fires for you while your
  crosshair is on an opponent you can see within 30 m. Both are off until you turn them on.

The buttons keep clear of a notch or a camera hole. **Settings, Video** has **Show frame rate**, a small figure in the
top corner.

**Play with others** works over Wi-Fi as on a computer: it lists the games on your network, or you join one by its
address (a game hosted on a computer, or a dedicated server).

A game pad (Bluetooth or USB) plays it as on a computer, with the same buttons: once you use it the touch controls go,
and they're back at your next touch of the screen.

## Graphics

A phone starts on the **Mobile** graphics preset, drawn by Godot's Compatibility renderer (OpenGL ES 3, which every
phone it runs on has): one sun shadow, nearer and coarser; none of the desktop's costlier effects (ambient occlusion,
glow, sunbeams, reflections); the trees drawn less far and made simpler sooner; fewer weeds; the 3D view drawn at the
screen's own resolution; and a cap of 30 frames a second, for a steady frame rate and a cooler phone. There's no 3D
scene behind the menus.

The game only draws when there's something new to draw. A menu you aren't touching isn't drawn again, and a paused
round is kept as a still picture under the pause menu, so a phone left in the menus or paused does next to no work.

If the phone can't keep up (the frame rate stays under the cap for a couple of seconds, in a busy place or once the
phone has grown hot), the game draws the 3D view a little smaller and scales it up: a tenth at a time, down to 60 % of
the screen's resolution. The picture gets a little softer and the frame rate comes back. When things are easy again it
tries a step sharper, and goes on up to full resolution if that holds. The menus and the HUD stay sharp throughout.
It's **Settings, Video, Lower it when frames drop**, on at first.

**Settings, Video** changes any of the rest. A fast phone can lift the **Frame cap** to 60. If a phone still stutters
or gets hot, keep the frame cap at 30 and set **Weeds** to **None**. A lower **Render scale** sets the most the view
is ever drawn at.

A 3D view drawn smaller than the screen hasn't been seen on a real phone yet. If the picture goes wrong when the game
lowers it (it shouldn't: it's the plainest kind of scaling), turn **Lower it when frames drop** off and say so.

## If something goes wrong

With the phone on USB (as for adb above), `adb logcat -s godot` shows what the game prints while it runs, its errors
among them; keep that when reporting a problem. Its `RENDER:` lines (one as the menu starts, one as each round starts)
say what drew the game: the renderer (`gl_compatibility` on a phone), its driver and the phone's GPU, the 3D view's scale
and how it's scaled up, MSAA, and the screen's size.

If a round can't start, the screen says why instead of staying grey. Tap it to go back to the menu; the log has the
whole report.

## Building it yourself

`tools/package/android-build.sh path/to/godot` (from the repository) makes `builds/android/Pb.apk`. It needs:
- Godot's Android export template: `tools/package/fetch-templates.py 4.7.2 android_release.apk`;
- the Android SDK's build tools (apksigner, zipalign, aapt2), with `ANDROID_HOME` pointing at the SDK, and a JDK;
- the .NET 9 SDK (Godot's Android template only takes net9.0; `game/Pb.csproj` targets it for Android only);
- an imported project (`tools/ci/import.sh path/to/godot`), which also makes each texture's phone formats (ETC2/ASTC).

The script signs it with `tools/package/android/debug.keystore` (password `android`), checks it (the signature, arm64
only, the network permission, the assemblies, the data and the art in their phone formats) and puts
`HOW-TO-INSTALL.txt` beside it. CI does the same on every run.
