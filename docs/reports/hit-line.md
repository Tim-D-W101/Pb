# One put-out, one line

The playthrough ([playthrough-findings.md](playthrough-findings.md), §5) filmed one elimination drawn twice. The
corner feed is the record: "You ▸ Badger · body · 6 m", and it already sat inside the safe area. A second line
under the crosshair said the same thing again, "HIT · Badger · body · 6 m · 1 left", and it was drawn through
"Referee: Game on!". With the scoreboard held, that line, the callout and the referee all read through the
card, because the card is translucent and they sit in the middle of the screen. The corner feed stays above
the card.

![Before: the put-out line through the referee](playthrough-findings/feed-wide.jpg)

![Before: the same lines through the scoreboard](playthrough-findings/feed-notch.jpg)

## What it does now

The line under the crosshair starts 36 px below the middle (`feedback.hitMarkers.lineBelow_px`), just under
the X, instead of 96 px down where the subtitles sit on a 900-tall window. If it would still cross them, it
gives way: the kill feed already has the words. While the scoreboard is up, the line and the subtitles are
both hidden, and they come back when the board goes down (a subtitle still on its timer is still said).

The X, the confirm sound and the corner feed are unchanged. The "HIT!" a player calls over their own head is
part of the world, so it still shows through the card the way the yard behind it does.

![After: the wide phone, the corner feed and the subtitles, and no second line through the referee](hit-line/line-clear.jpg)

![After: the scoreboard on the wide phone, the corner feed above it, nothing written through the card](hit-line/feed-wide.jpg)

## How it's checked

The round-card tour, which CI runs on the notch, the wide phone and the short phone with the scoreboard held,
fails if the put-out's line or the subtitles are visible through the board, and fails if the line crosses the
subtitles when the board is down. All three passed headless. The wide phone was filmed as well (326 frames,
smoke pass); the picture above is its feed step.
