# Mizan achievement badges

Each badge is a sheet of paper folded into an origami model. The app shows the finished model, the sheet folds itself into it when a person opens the badge, and earning it unlocks a video that shows how to fold the same model in real paper. One description of the folds makes all three, so the picture, the animation and the guide cannot disagree.

There are 29 models, one for each achievement, and the three level marks use the bronze, silver and gold ones. `contact-sheet.png` shows every badge at 28 px, the size of the list, earned and still to earn, on light and dark paper.

Matte paper with a little grain, one soft light from the upper left, nothing under or around the model. The colours are the product's: clay, verdigris, leaf, ink, bronze, silver and gold, with cream for the back of the sheet, and none is pure black or white, because a badge lies on both papers. The shape comes first: two badges must differ at 28 px without their colour. A badge that is not earned is its shape in muted ink; the page does that, not a second file.

## The models

Every model is a traditional one that has no known designer, or was made for Mizan. Do not add a living designer's model, and do not copy a published diagram or video.

| Badge | Model | Badge | Model |
| --- | --- | --- | --- |
| first-meal | Paper cup | volume | Paper balloon |
| getting-started | Masu box | template-ten | Envelope |
| century-club | Four-point dish | baseline-set | House |
| half-grand | Organ | body-tracker | Butterfly |
| kitchen-opener | Salt cellar | bronze-badge | Bronze rosette |
| chefs-shelf | Cook's paper hat | silver-badge | Silver star |
| three-day-runner | Paper dart | gold-badge | Gold star with a rosette |
| one-week-warrior | Samurai helmet | first-share | Tulip |
| two-week-titan | Whale | ten-shares | Paper banger |
| monthly-master | Ninja star | first-follower | Puppy |
| quarter-year-habit | Crane | ten-followers | Yakko, the paper footman |
| first-rep | Dumbbell (made for Mizan) | reactions | Heart |
| gym-regular | T-shirt | comments | Speech bubble (made for Mizan) |
| iron-habit | Loaded barbell (made for Mizan) | workout-week | Pinwheel |
| first-pr | Jumping frog | | |

## How a model is checked

`fold.py` holds the paper as flat facets and moves them only by exact reflections, so a sheet cannot stretch. After every flat fold it checks that no crease has pulled apart and that no layer passes through another, and it stops with the step's name when a fold is impossible. `model.py` checks a finished three-dimensional shape in the same way where its facets stay flat: the crease angles must close around every corner. `check.py` runs all of it:

```sh
uv run --python 3.13 --with bpy --with numpy --with scipy --with shapely --with pillow --with python-sat python check.py
```

What the check does not know is how paper feels: whether a thick stack is hard to crease, or a pocket hard to open. Paper that bends in a curve (the mouth of the cup, the lifted wings) is drawn, not proved.

## The files that ship

| File | Where | What |
| --- | --- | --- |
| `achievement-<key>.png` | `frontend/public/badges/512` and `128` | The finished badge, clear background, at most 60 KB |
| `achievement-<key>.webp` | `frontend/public/badges/fold` | The fold, 360 px, about two seconds, plays once |
| `achievement-<key>.webp`, `.webm` | `frontend/public/badges/sticker` | Telegram stickers: still, and folding (at most 256 KB) |
| `<key>.mp4`, `<key>.json` | `backend/Mizan.Infrastructure/FoldGuides` | The guide: 720 by 900 px, and its steps with the second each starts |
| `level-<tier>.png` | `512`, `128`, `sticker` | The level marks |

The first four folders are public. A guide is not: only the API gives it out, to a person who earned the badge ([fold guides](../../docs/ARCHITECTURE.md#notifications)).

## Make them again

Blender runs as the Python package `bpy`; no installed Blender and no graphics card are needed. `ffmpeg` with x264 and VP9 must be on the path. Use the same `uv run --with ...` as above for each command:

```sh
python preview.py quarter-year-habit   # every fold on one sheet, in .build/, while you design
python film.py quarter-year-habit      # the pictures of one badge, into .build/frames
python cut.py quarter-year-habit       # its films, into .build/cut
python package.py quarter-year-habit   # into the app and the API, and the contact sheet
```

Without a key, `check.py` and `package.py` take every badge. A badge takes six to twenty minutes on one processor core, and badges can run side by side. `make_stickers.py` makes the still stickers alone.

## Add or change a badge

Write a function in `models.py` with the achievement's key as its name. Each `m.step("...")` is one step of the guide: write it for a person who has never folded paper, and put the creases that a later fold needs in a step of their own (`back=True` folds and unfolds). Then run the four commands. The backend test `EveryShippedBadgeFoldsItself_AndHasItsGuide` fails when a shipped badge lacks one of its files.

To give one record another picture without this, an administrator uploads it at `/admin/achievements/[slug]/edit`. An uploaded badge fades in, and has no fold guide.
