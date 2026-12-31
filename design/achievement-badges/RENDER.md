# Render the badges on a computer with a graphics card

FULL SET READY, SECOND RUN (issue #386). The first run showed a fault in `studio.py`: creases and ink that come after the first fold were not drawn in the films, so the house had no door and "the middle line" could not be seen. It is mended. Stop the first run, pull this commit, and draw all 29 again into a new folder:

```powershell
uv run --python 3.13 --with-requirements requirements.txt python render.py all --guide --jobs 10 --resume --out .build/full2
```

Push the badges of `.build/full2` to the folder `full` on `render/badge-fidelity` as they come in, over the first ones, and begin the commit message with "second run". Leave out the `-frames.zip` files. (This paragraph goes before the merge.)

The whole set takes a processor most of a day and a graphics card about an hour. `package.py` then puts the pictures into the app and the API.

You need `uv`, `git`, and `ffmpeg` on the path with `libx264` and `libvpx-vp9`. Blender itself comes as the Python package `bpy`; do not install Blender.

The commands are for PowerShell 5.1, from `design/achievement-badges`.

## 1. Test the chain

A small drawing of one badge, about two minutes. The log line at the end names the graphics card. If it says `using the processor`, read "The graphics card" below first.

```powershell
$env:BADGE_QUICK = "1"
uv run --python 3.13 --with-requirements requirements.txt python render.py gold-badge --guide --out .build/quick
Remove-Item Env:BADGE_QUICK
```

## 2. Draw the full set

All 29 badges, each with its still, its fold, its sticker and its guide video.

```powershell
uv run --python 3.13 --with-requirements requirements.txt python render.py all --guide --jobs 3 --resume --out .build/full
```

- `--jobs 3` draws three badges side by side. One badge needs about 1.5 GB of memory on the card, and the card waits for the processor most of the time, so a processor with twelve cores and a card with 20 GB can draw ten. Use fewer if the card runs out of memory.
- `--resume` leaves out the badges that are in the folder already. After a stop, run the same command again.
- A badge that fails does not stop the others. Its log is `.build/frames/<key>/log.txt`.

For each badge, `.build/full` gets:

| File | What |
| --- | --- |
| `<key>-still.png` | The finished badge, 1024 px, 256 samples, clear background |
| `<key>-fold.webp` | The fold, 420 px, 28 frames a second, plays once, at most 400 KB |
| `<key>-sticker.webm` | The folding Telegram sticker, 512 px, at most 256 KB |
| `<key>-guide.mp4`, `<key>-guide.json` | The guide video, 720 by 900 px, and its steps |
| `<key>-frames.jpg` | Every frame of the fold, small, to look for faults |
| `<key>-frames.zip` | Every frame at 720 px, to cut the films again |

The two level marks that are not medals (`level-rookie`, `level-platinum`) are one picture each: `python film.py level-rookie`, then `python package.py level-rookie`.

## 3. Look, then package

Look at every still at full size and at 28 px on light and dark paper, at every `-frames.jpg`, and at the guide videos. Then:

```powershell
uv run --python 3.13 --with-requirements requirements.txt python package.py --from .build/full
```

It writes the pictures, the guides, the revisions and the contact sheet.

## The graphics card

`studio.py` tries OptiX, then CUDA, HIP, oneAPI and Metal, and falls back to the processor. To force one, set `$env:BADGE_DEVICE` to `OPTIX`, `CUDA` or `CPU`. An NVIDIA card needs a current driver, and nothing else: no CUDA toolkit. If OptiX fails and CUDA works, use CUDA; the pictures are the same.
