# Render the badges on a computer with a graphics card

Work in progress for issue #386. Three samples come first: the crane, the puppy and the gold star. The other badges wait until the owner approves the look.

You need `uv`, `git`, and `ffmpeg` on the path with `libx264` and `libvpx-vp9`. Blender itself comes as the Python package `bpy`; do not install Blender. The first run downloads about 400 MB of Python packages.

The commands are for PowerShell 5.1, from `design/achievement-badges`. They also work in a Linux shell, except for the `$env:` lines.

## 1. Test the chain

Small pictures with few samples. The first line that starts with `cycles:` names the graphics card. If it says `using the processor`, stop and read "The graphics card" below.

```powershell
$env:BADGE_QUICK = "1"
uv run --python 3.13 --with-requirements requirements.txt python render.py first-follower
Remove-Item Env:BADGE_QUICK
```

## 2. Draw the three samples

```powershell
uv run --python 3.13 --with-requirements requirements.txt python render.py quarter-year-habit first-follower gold-badge
```

This makes, for each badge, in `.build/look`:

| File | What |
| --- | --- |
| `<key>-still.png` | The finished badge, 1024 px, 256 samples, clear background |
| `<key>-fold.webp` | The fold, 480 px, 28 frames a second, plays once |
| `<key>-sticker.webm` | The folding Telegram sticker, 512 px, at most 256 KB |
| `<key>-frames.jpg` | Every frame of the fold, small, to look for faults |
| `<key>-frames.zip` | Every frame at 720 px, 64 samples, to cut the films again |

The sizes and samples are set in `film.py` (`SAMPLES`). Do not lower them on a graphics card. Two badges at a time are fine when the card has memory to spare: run the command in two windows with different keys.

## 3. Hand the pictures over

Put the content of `.build/look` in a folder `look` on the branch `render/badge-fidelity`. That branch is never merged. Do not commit pictures to `feat/badge-fidelity`. A branch in a separate folder keeps the two apart; run this at the top of the repository:

```powershell
git worktree add --detach ..\mizan-render origin/feat/badge-fidelity
cd ..\mizan-render
git switch --orphan render/badge-fidelity
New-Item -ItemType Directory -Force look | Out-Null
Copy-Item ..\mizan\design\achievement-badges\.build\look\* look\
git add look
git commit -m "chore: add sample badge renders"
git push -u origin render/badge-fidelity
```

Change `..\mizan` when the repository has another folder name. Say which graphics card drew the pictures and how long each badge took.

## The graphics card

`studio.py` tries OptiX, then CUDA, HIP, oneAPI and Metal, and falls back to the processor. To force one, set `$env:BADGE_DEVICE` to `OPTIX`, `CUDA` or `CPU`. An NVIDIA card needs a current driver, and nothing else: no CUDA toolkit. If OptiX fails and CUDA works, use CUDA; the pictures are the same.

On the processor a sample badge takes about an hour.
