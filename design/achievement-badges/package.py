"""package.py : put the rendered set where the app and the API ship it, and draw the contact sheet.

package.py [--from folder] [key ...]

--from: a folder that render.py filled with badges; it makes no level marks. Without it, BADGE_FRAMES holds film.py's frames and BADGE_OUT cut.py's films.
It also writes the revision of every badge for the API, which hands out the addresses of all the pictures."""
import argparse, hashlib, io, json, os, shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from make_stickers import sticker
from models import LEVELS, MODELS

HERE = Path(__file__).resolve().parent
REPO = Path(os.environ.get("BADGE_REPO", HERE.parents[1]))
SRC = Path(os.environ.get("BADGE_FRAMES", HERE / ".build/frames")); CUT = Path(os.environ.get("BADGE_OUT", HERE / ".build/cut"))
BADGES = REPO / "frontend/public/badges"; GUIDES = REPO / "backend/Mizan.Infrastructure/FoldGuides"
REVISIONS = REPO / "backend/Mizan.Application/Achievements/badges.json"
FONT = REPO / "backend/Mizan.Infrastructure/Reports/Fonts/Archivo-400.ttf"
LIMIT = 120_000
AS_LEVEL = {"level-bronze": "bronze-badge", "level-silver": "silver-badge", "level-gold": "gold-badge"}


def shrink(im, size):
    """Lanczos on premultiplied colour, so that the clear pixels do not darken the edge."""
    a = np.asarray(im.convert("RGBA")).astype(np.float32) / 255; a[..., :3] *= a[..., 3:]
    b = np.dstack([np.asarray(Image.fromarray(a[..., i]).resize((size, size), Image.LANCZOS)) for i in range(4)]).clip(0, 1)
    b[..., :3] = np.divide(b[..., :3], b[..., 3:], out=np.zeros_like(b[..., :3]), where=b[..., 3:] > 0)
    return Image.fromarray((b.clip(0, 1) * 255).round().astype(np.uint8))


def save(im, path):
    """The smallest loss that fits: whole, then coarser colour steps, then a palette."""
    a = np.asarray(im)
    for step in (1, 2, 3, 4, 5, 6):
        b = a.copy(); b[..., :3] = (np.round(a[..., :3] / step) * step).clip(0, 255); b[a[..., 3] == 0] = 0
        f = io.BytesIO(); Image.fromarray(b).save(f, "PNG", optimize=True, compress_level=9)
        if f.tell() <= LIMIT: break
    else:
        for colours in (256, 192, 128, 96, 64):
            f = io.BytesIO(); im.quantize(colours, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE).save(f, "PNG", optimize=True)
            if f.tell() <= LIMIT: break
    path.write_bytes(f.getvalue()); return f.tell()


def sheet(names):
    """Every badge at 28 px, the size of the list, earned and still to earn, on both papers; and large."""
    W, row, cols = 1240, 52, 4; h = 40 + row * -(-len(names) // cols); f = ImageFont.truetype(str(FONT), 14)
    im = Image.new("RGB", (W, h * 2 + 40 + 156 * -(-len(names) // 8)), "#FBFAF7"); d = ImageDraw.Draw(im)
    for k, (paper, ink, muted) in enumerate((("#FBFAF7", "#22201D", (92, 92, 92)), ("#14161A", "#ECE7DD", (189, 189, 189)))):
        d.rectangle([0, h * k, W, h * (k + 1)], fill=paper)
        for i, n in enumerate(names):
            x, y = 24 + (i % cols) * (W // cols), h * k + 22 + (i // cols) * row
            b = Image.open(BADGES / "128" / f"{n}.png").convert("RGBA").resize((28, 28), Image.LANCZOS)
            im.paste(b, (x, y), b); im.paste(Image.new("RGB", (28, 28), muted), (x + 40, y), b.getchannel("A"))
            d.text((x + 80, y + 6), n.removeprefix("achievement-").replace("-", " "), font=f, fill=ink)
    for i, n in enumerate(names):
        b = Image.open(BADGES / "128" / f"{n}.png").convert("RGBA"); im.paste(b, (20 + (i % 8) * 152, h * 2 + 30 + (i // 8) * 156), b)
    im.save(HERE / "contact-sheet.png", optimize=True)


def revisions():
    """A badge's revision is a hash of its public files, so a picture that changed has a new address."""
    out = {}
    for p in sorted((BADGES / "512").glob("*.png")):
        files = [p, BADGES / "128" / p.name, *(BADGES / d / f"{p.stem}.{e}" for d, e in (("sticker", "webp"), ("fold", "webp"), ("sticker", "webm")))]
        out[p.stem] = hashlib.sha256(b"".join(f.read_bytes() for f in files if f.exists())).hexdigest()[:8]
    REVISIONS.write_text(json.dumps(out, indent=2) + "\n", newline="\n")


def main(keys, folder=None):
    def made(key, what):
        """Where a picture of a badge is: in render.py's folder, or where film.py and cut.py leave it."""
        if folder: return folder / f"{key}-{what}"
        kind, end = what.split("."); return SRC / key / "still.png" if kind == "still" else CUT / dict(sticker="video-sticker").get(kind, kind) / f"{key}.{end}"
    for p in (BADGES / "512", BADGES / "128", BADGES / "sticker", BADGES / "fold", GUIDES): p.mkdir(parents=True, exist_ok=True)
    pictures = {k if k in LEVELS else f"achievement-{k}": k for k in keys} | {n: k for n, k in AS_LEVEL.items() if k in keys}
    for name, key in pictures.items():
        im = Image.open(made(key, "still.png")); n = save(shrink(im, 512), BADGES / "512" / f"{name}.png"); save(shrink(im, 128), BADGES / "128" / f"{name}.png")
        s = BADGES / "sticker" / f"{name}.webp"; sticker(BADGES / "512" / f"{name}.png").save(s, "WEBP", quality=88, alpha_quality=100, method=6)
        print(name, n, s.stat().st_size)
    for k in keys:
        if k in LEVELS: continue
        shutil.copy(made(k, "fold.webp"), BADGES / "fold" / f"achievement-{k}.webp")
        shutil.copy(made(k, "sticker.webm"), BADGES / "sticker" / f"achievement-{k}.webm")
        for e in ("mp4", "json"): shutil.copy(made(k, f"guide.{e}"), GUIDES / f"{k}.{e}")
    revisions(); sheet([p.stem for p in sorted((BADGES / "512").glob("*.png"))])


if __name__ == "__main__":
    p = argparse.ArgumentParser(); p.add_argument("keys", nargs="*"); p.add_argument("--from", dest="folder", type=Path); a = p.parse_args()
    main(a.keys or ([*MODELS] if a.folder else [*MODELS, *LEVELS]), a.folder)
