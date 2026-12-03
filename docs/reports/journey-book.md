# The circuit: the data and the save

The ten stops from [journey.md](../journey.md) are in `game/data/journey.jsonc`. Each one names an area, a place,
an objective, a difficulty and a size the game already has, with a comment saying why it is there. Stop 9 is their
flag with a side, and last one standing on your own, on the whole rail yard. Escort is not on the list. A hold at
Thornwick is not either.

`JourneyBook` reads that file and `user://journey.json` is `JourneySave`, beside the profile and not inside it.
The open stop is the first id missing from that run. A win of it appends the id. A loss leaves the list, and so
does winning a stop already cleared, or one that is not open yet. The solo run and the team run do not unlock
each other. A file that cannot be read starts afresh, and an id the book does not have is dropped.

A stop that names an area, a place, a size, a difficulty or an objective the game does not have fails to load, and
so does a retrieve or a hold whose place has nowhere to play it. The tests cover the shipped ten and those failures.

Nothing on the menu changes in this step. Free play is as it was. The screen is the next step.
