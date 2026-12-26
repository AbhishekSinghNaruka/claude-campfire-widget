# Ideas

New ideas for Claude Campfire, in one place. Nothing here is built until the owner says yes. Then it moves into [PLAN.md](PLAN.md) as a feature, with its tests, and [SPEC.md](SPEC.md) and [campfire.html](campfire.html) are updated to match.

**Status words:** idea, chosen (the owner wants it, not planned yet), planned (in PLAN.md), dropped.

## Chosen

| # | Idea | Added | Status | Notes |
|---|---|---|---|---|
| I1 | Forest clearing under and behind the campfire, with stars and a moon at night | 24 Dec 2026 | planned | F22 in PLAN.md. [Picture of all four moods](backgrounds/forest-moods.png) |

## Future ideas

| # | Idea | Added | Status | Notes |
|---|---|---|---|---|
| I2 | An option to cycle through several animations and backgrounds | 24 Dec 2026 | planned | Four backgrounds are saved for it: [Soft meadow, Pixel grass, Little window, Fading sky](backgrounds/saved-backgrounds.png). Little window has a box, which the spec doesn't allow today. The owner asked for both on 26 Dec 2026: pick one, or change by itself every x hours or x days. Approved on 26 Dec 2026, PLAN.md section 11 |
| I3 | An easy way to pause the widget, or switch it off and on | 24 Dec 2026 | idea | Partly planned: the menu (F17) can turn off the animation and quit the widget, and motion pauses by itself when it is covered or locked (F16). New here: one quick switch that also stops the usage checks, and an easy way to switch back on |

## Revisit later

Quick decisions that are good enough to build with now. The owner wants to look at each one again.

| # | Decision for now | Decided | Why look again |
|---|---|---|---|
| R1 | Night runs from 6 PM to 6 AM on the laptop's clock | 24 Dec 2026 | The real sunset moves through the year. Fixed hours, hours you can set, or following the Windows dark theme are all possible |
| R2 | The campfire moves in steps, about 5 or 6 pictures a second. The owner tried it: good enough for now | 24 Dec 2026 | Smoother motion goes over the limit of 2% of one processor core. A higher limit, or a different way of drawing, could make it smoother |
| R3 | The hover text leaves out the run-out forecast ("Weekly may run out Fri, about 1 AM"). It is still worked out, but shown nowhere | 24 Dec 2026 | Without a day it was confusing. A clearer wording could bring it back, or its code can be removed |
| R4 | Scenes are picked in the right-click menu, under **Scene**, with a small window for your own time. Good enough for now | 26 Dec 2026 | The owner wants a friendlier way to pick and choose an animation. Small pictures of each scene to click on is one possibility |

To see the backgrounds move, open [backgrounds.html](backgrounds/backgrounds.html) in a browser.

Things left out of the first version on purpose are listed in [SPEC.md](SPEC.md).

## Adding an idea

Add a row with the next number, today's date and one plain sentence. Never delete a row: mark it "dropped" and say why.
