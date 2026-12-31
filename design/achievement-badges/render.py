"""render.py key ... | all [--guide] [--jobs n] [--resume] [--out folder] : draw badges from start to end, and put the pictures where they can be looked at.

For each badge, in the folder: <key>-still.png (1024), <key>-fold.webp (420, plays once), <key>-sticker.webm (512),
<key>-frames.jpg (every frame of the fold, small, to look for faults), <key>-frames.zip (the same at full size, to cut again), and <key>-guide.mp4 with its .json when asked."""
import argparse, io, os, shutil, subprocess, sys, time, zipfile
from concurrent.futures import ThreadPoolExecutor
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


def one(key, a):
    t = time.time(); still = os.path.join(a.out, f"{key}-still.png")
    if a.resume and os.path.exists(os.path.join(a.out, f"{key}-frames.zip")): print(f"{key}: already there", flush=True); return
    shutil.rmtree(os.path.join(FRAMES, key), ignore_errors=True)      # film.py keeps frames it finds, so old ones must go
    os.makedirs(os.path.join(FRAMES, key), exist_ok=True); log = os.path.join(FRAMES, key, "log.txt")
    with open(log, "w") as f:
        for step in ([os.path.join(HERE, "film.py"), key, "still", "fold", *(["guide"] if a.guide else [])], [os.path.join(HERE, "cut.py"), key]):
            if subprocess.run([sys.executable, *step], cwd=HERE, stdout=f, stderr=subprocess.STDOUT).returncode: raise RuntimeError(f"{key} failed, see {log}")
    for src, name in ((os.path.join(FRAMES, key, "still.png"), still), (os.path.join(CUT, "fold", f"{key}.webp"), f"{key}-fold.webp"), (os.path.join(CUT, "video-sticker", f"{key}.webm"), f"{key}-sticker.webm"),
                      *([(os.path.join(CUT, "guide", f"{key}.{e}"), f"{key}-guide.{e}") for e in ("mp4", "json")] if a.guide else [])):
        shutil.copy(src, os.path.join(a.out, name))
    strip(key, os.path.join(a.out, f"{key}-frames")); card = next((l.strip() for l in open(log) if l.startswith("cycles:")), "")
    print(f"{key}: done in {time.time() - t:.0f} s, {card}", flush=True)


def main():
    p = argparse.ArgumentParser(); p.add_argument("keys", nargs="+", help="badge keys, or all"); p.add_argument("--guide", action="store_true"); p.add_argument("--jobs", type=int, default=1)
    p.add_argument("--resume", action="store_true", help="leave out the badges that are in the folder already"); p.add_argument("--out", default=os.path.join(HERE, ".build", "look")); a = p.parse_args()
    a.out = os.path.abspath(a.out); os.makedirs(a.out, exist_ok=True)
    if not shutil.which("ffmpeg"): sys.exit("ffmpeg is not on the path")
    if a.keys == ["all"]:
        from models import MODELS
        a.keys = list(MODELS)
    with ThreadPoolExecutor(a.jobs) as pool: runs = {k: pool.submit(one, k, a) for k in a.keys}
    bad = {k: r.exception() for k, r in runs.items() if r.exception()}
    for k, e in bad.items(): print(f"FAILED {k}: {e}")
    print(f"{len(a.keys) - len(bad)} of {len(a.keys)} badges are in {a.out}"); sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
