# The title no longer says Phase 4

The playthrough ([playthrough-findings.md](playthrough-findings.md), §7) found the main menu, on a computer and on
every phone, ending with "Working title · Phase 4 build". The build being played is the phone work and the gaiter.
The game is still called PB on the mark, and the line under it is still "First-person paintball in an abandoned
compound". No other name has been chosen, so the stale phase stamp is gone rather than replaced with another one.

![The title on the notch phone](title-line/notch.jpg)

![The title on the wide phone](title-line/wide.jpg)

![The title on the short phone](title-line/short.jpg)

The menu's smoke test still passes. The three pictures are the title step of `--menu-tour` at the window's own size.

## The closed fist

The playthrough's open gloves are the character's hands. The glove mesh has no finger bones: `CharacterPoser` can
only turn the whole glove, which is what puts the palm on the grip. A closed fist would be a different hand. The
first-person hands are built in code and already wrap the grips; those are not the hands in the pictures. Nothing
here changes them, and no new art was made.
