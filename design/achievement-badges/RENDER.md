# Render the badges on a computer with a graphics card

Issue #386. The owner saw three samples and asked for the full set.

FULL SET READY

You need `uv`, `git`, and `ffmpeg` on the path with `libx264` and `libvpx-vp9`. Blender itself comes as the Python package `bpy`; do not install Blender.

The commands are for PowerShell 5.1, from `design/achievement-badges`, on the newest commit of `feat/badge-fidelity`.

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

- `--jobs 3` draws three badges side by side. That is safe: one badge needs less than 2 GB of memory on the card, and the card waits for the processor most of the time. Use `--jobs 4` or `5` when the processor has twelve cores or more. Go down to 2 if the card runs out of memory.
- `--resume` leaves out the badges that are in the folder already. After a stop, run the same command again.
- A badge that fails does not stop the others. Its log is `.build/frames/<key>/log.txt`. Send the end of that log with your report, and do not change the code.

For each badge, `.build/full` gets:

| File | What |
| --- | --- |
| `<key>-still.png` | The finished badge, 1024 px, 256 samples, clear background |
| `<key>-fold.webp` | The fold, 420 px, 28 frames a second, plays once, at most 400 KB |
| `<key>-sticker.webm` | The folding Telegram sticker, 512 px, at most 256 KB |
| `<key>-guide.mp4`, `<key>-guide.json` | The guide video, 720 by 900 px, and its steps |
| `<key>-frames.jpg` | Every frame of the fold, small, to look for faults |
| `<key>-frames.zip` | Every frame at 720 px, to cut the films again |

Keep `.build/frames` until the pull request is merged. A badge may need another cut.

## 3. Hand the pictures over

Put the content of `.build/full` in the folder `full` on the branch `render/badge-fidelity`, which is never merged. Commit after every eight to ten badges and push, so that the check can start early. Do not commit pictures to `feat/badge-fidelity`.

Say which badges failed, and how long the set took.

## The graphics card

`studio.py` tries OptiX, then CUDA, HIP, oneAPI and Metal, and falls back to the processor. To force one, set `$env:BADGE_DEVICE` to `OPTIX`, `CUDA` or `CPU`. An NVIDIA card needs a current driver, and nothing else: no CUDA toolkit. If OptiX fails and CUDA works, use CUDA; the pictures are the same.
