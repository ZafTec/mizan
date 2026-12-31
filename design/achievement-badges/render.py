"""render.py key ... [--guide] [--out folder] : draw badges from start to end, and put the pictures where they can be looked at.

For each badge, in the folder: <key>-still.png (1024), <key>-fold.webp (480, plays once), <key>-sticker.webm (512),
<key>-frames.jpg (every frame of the fold, small, to look for faults), <key>-frames.zip (the same at full size, to cut again), and <key>-guide.mp4 with its .json when asked."""
import argparse, io, os, shutil, subprocess, sys, time, zipfile
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault("PYTHONUTF8", "1")
FRAMES = os.environ.setdefault("BADGE_FRAMES", os.path.join(HERE, ".build", "frames")); CUT = os.environ.setdefault("BADGE_OUT", os.path.join(HERE, ".build", "cut"))


def strip(key, path, size=200, cols=10):
    d = os.path.join(FRAMES, key, "fold"); fs = sorted(os.listdir(d)); im = Image.new("RGB", (size * cols, size * -(-len(fs) // cols)), "#FBFAF7")
    for i, f in enumerate(fs):
        a = Image.open(os.path.join(d, f)).convert("RGBA").resize((size, size), Image.LANCZOS); im.paste(a, (i % cols * size, i // cols * size), a)
    im.save(path + ".jpg", quality=90)
    with zipfile.ZipFile(path + ".zip", "w") as z:
        for f in fs:
            b = io.BytesIO(); Image.open(os.path.join(d, f)).convert("RGBA").save(b, "WEBP", quality=94, alpha_quality=100, method=4); z.writestr(f.replace(".png", ".webp"), b.getvalue())


def main():
    p = argparse.ArgumentParser(); p.add_argument("keys", nargs="+"); p.add_argument("--guide", action="store_true"); p.add_argument("--out", default=os.path.join(HERE, ".build", "look")); a = p.parse_args()
    os.makedirs(a.out, exist_ok=True)
    if not shutil.which("ffmpeg"): sys.exit("ffmpeg is not on the path")
    for key in a.keys:
        t = time.time(); shutil.rmtree(os.path.join(FRAMES, key), ignore_errors=True)      # film.py keeps frames it finds, so old ones must go
        for step in ([os.path.join(HERE, "film.py"), key, "still", "fold", *(["guide"] if a.guide else [])], [os.path.join(HERE, "cut.py"), key]):
            subprocess.run([sys.executable, *step], check=True, cwd=HERE)
        for src, name in ((os.path.join(FRAMES, key, "still.png"), f"{key}-still.png"), (os.path.join(CUT, "fold", f"{key}.webp"), f"{key}-fold.webp"), (os.path.join(CUT, "video-sticker", f"{key}.webm"), f"{key}-sticker.webm"),
                          *([(os.path.join(CUT, "guide", f"{key}.{e}"), f"{key}-guide.{e}") for e in ("mp4", "json")] if a.guide else [])):
            shutil.copy(src, os.path.join(a.out, name))
        strip(key, os.path.join(a.out, f"{key}-frames")); print(f"{key}: done in {time.time() - t:.0f} s", flush=True)


if __name__ == "__main__":
    main()
