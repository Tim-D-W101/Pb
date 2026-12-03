# The circuit, on the title

The title has **The circuit**, next to Play. Free play is unchanged: every area, place, mode and difficulty
is still open, and a free-play round does not write the circuit. A game with others does not either.

The list is the ten stops. On your own and with a side are kept apart. A cleared stop offers Again. The
open stop's Start is pinned under the list, inside the safe area, so it stays put while the list scrolls.
A later stop shows its place and what you would do there, and has nothing that starts it. Start stores the
stop the way the level list stores a round, and adds the stop id. The briefing card is the one that already
exists.

A win of the open stop is written to `user://journey.json` at the same moment as the records. The summary
then offers Next, which starts the stop that just opened. A loss offers Again. Back returns to the list.
Quitting before the round ends writes nothing. First person stays the default.

The menu smoke counts the ten stops. It checks that a loss and a win of a later stop leave stop 1 open,
that winning stop 1 opens stop 2 and leaves stop 3 locked, and that the other run is still on stop 1.
Start is inside the safe area, and it is not in the scrolling list. The same check runs on the notch phone
(1920 × 1080, safe area 0,0,140,0), the wide phone (2400 × 1080, safe area 110,0,110,50) and the short
phone (1600 × 720).

![The circuit on the notch phone](circuit-screen/notch.jpg)

![The circuit on the wide phone](circuit-screen/wide.jpg)

![The circuit on the short phone](circuit-screen/short.jpg)

The pictures are `--circuit-shots`, the window's own size. Stop 9's two rounds (eliminate on your own,
the flag with a side) are the next step. Both runs already start from this screen.
