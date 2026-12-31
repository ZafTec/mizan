"""cut.py key ... : pictures and films from the rendered frames.

guide/<key>.mp4 with <key>.json (title, paper, steps with their start), fold/<key>.webp (plays once),
sticker/<key>.webm (Telegram video sticker), poster/<key>.webp."""
import json, os, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.environ.get("BADGE_FRAMES", f"{HERE}/.build/frames"); OUT = os.environ.get("BADGE_OUT", f"{HERE}/.build/cut")
FONTS = os.environ.get("BADGE_FONTS", f"{HERE}/../../backend/Mizan.Infrastructure/Reports/Fonts")
W, H, FPS, PIC = 720, 900, 20, 70                # PIC: top of the picture, which is 720 x 600
PAPER, INK, SOFT, LINE, MARK = "#FBFAF7", "#22201D", "#6E675D", "#E4DED2", "#1F6F68"
font = lambda w, s: ImageFont.truetype(f"{FONTS}/Archivo-{w}.ttf", s)


def wrap(d, text, f, width):
    out, line = [], ""
    for w in text.split():
        t = f"{line} {w}".strip()
        if d.textlength(t, font=f) <= width: line = t
        else: out.append(line); line = w
    return out + [line]


def dashes(d, a, b, kind, w):
    a, b = np.array(a, float), np.array(b, float); L = np.hypot(*(b - a)); u = (b - a) / max(L, 1e-6)
    pat = [(15, 9)] if kind == "valley" else [(15, 7), (3, 7)]; x, i = 0.0, 0
    while x < L:
        on, off = pat[i % len(pat)]; p, q = a + u * x, a + u * min(L, x + on)
        d.line([tuple(p), tuple(q)], fill=MARK, width=w); x += on + off; i += 1


def arrow(d, a, b, w):
    a, b = np.array(a, float), np.array(b, float); v = b - a; L = np.hypot(*v)
    if L < 26: return
    n = np.array([-v[1], v[0]]) / L; n = n if n[1] < 0 or (n[1] == 0 and n[0] > 0) else -n
    c = (a + b) / 2 + n * L * .28
    P = [(1 - t) ** 2 * a + 2 * t * (1 - t) * c + t * t * b for t in np.linspace(.04, .96, 28)]
    d.line([tuple(p) for p in P], fill=INK, width=w, joint="curve")
    e = P[-1] - P[-4]; e /= np.hypot(*e); m = np.array([-e[1], e[0]]); s = min(17, L * .22)
    d.polygon([tuple(P[-1] + e * 4), tuple(P[-1] - e * s + m * s * .55), tuple(P[-1] - e * s - m * s * .55)], fill=INK)


class Film:
    def __init__(self, key):
        self.key, self.dir = key, f"{SRC}/{key}"; self.plan = json.load(open(f"{self.dir}/plan.json")); self.cache = {}
        self.frames, self.starts = [], []

    def pic(self, i):
        if i not in self.cache:
            a = Image.open(f"{self.dir}/guide/{i:04d}.png").convert("RGBA"); im = Image.new("RGB", a.size, PAPER)
            # a soft shadow keeps the sheet on the table
            al = np.asarray(a.getchannel("A").resize((180, 150)), np.float32)
            from scipy.ndimage import gaussian_filter
            sh = Image.fromarray(np.clip(gaussian_filter(np.roll(al, 2, 0), 3) * .17, 0, 255).astype(np.uint8)).resize(a.size, Image.BICUBIC)
            im.paste("#5B4C38", (0, 0), sh); im.paste(a, (0, 0), a); self.cache[i] = im
            if len(self.cache) > 80: self.cache.pop(next(iter(self.cache)))
        return self.cache[i]

    def guided(self, i, mo, both=True):
        im = self.pic(i).resize((1440, 1200), Image.LANCZOS); d = ImageDraw.Draw(im)
        two = lambda p: (p[0] * 2, p[1] * 2)
        for a, b, t in mo["lines"]: dashes2 = dashes(d, two(a), two(b), t, 5)
        for a, b in mo["arrows"][:2]: arrow(d, two(a), two(b), 5)
        return im.resize((720, 600), Image.LANCZOS)

    def page(self, head, right, lines, size, step):
        im = Image.new("RGB", (W, H), PAPER); d = ImageDraw.Draw(im); n = len(self.plan["steps"])
        d.text((36, 26), head, font=font(600, 26), fill=INK); d.text((W - 36, 30), right, font=font(400, 22), fill=SOFT, anchor="ra")
        y = 700
        for l in lines: d.text((36, y), l, font=font(400, size), fill=INK); y += round(size * 1.34)
        gap, w = 6, (W - 72 - 6 * (n - 1)) / n
        for k in range(n):
            x = 36 + k * (w + gap); d.rounded_rectangle([x, H - 26, x + w, H - 21], 2, fill=MARK if k < step else LINE)
        return im

    def caption(self, text):
        d = ImageDraw.Draw(Image.new("RGB", (8, 8)))
        for s in (31, 29, 27, 25, 23):
            l = wrap(d, text, font(400, s), W - 72)
            if len(l) * s * 1.34 <= 160: break
        return l, s

    def add(self, base, pic, n=1, fade=None):
        im = base.copy(); im.paste(pic, (0, PIC)); self.frames += [im] * n

    def join(self, k=5):
        """Mark a cut: the last page dissolves into the next one."""
        self.cut = (len(self.frames), k)

    def close(self):
        at, k = self.cut
        if at == 0 or at >= len(self.frames): return
        a, b = self.frames[at - 1], self.frames[at]
        for i in range(min(k, len(self.frames) - at)):
            t = (i + 1) / (k + 1); self.frames[at + i] = Image.blend(a, self.frames[at + i], t * t * (3 - 2 * t))

    def make(self):
        p = self.plan; n = len(p["steps"]); steps = []
        # opening: the finished model and the paper it takes
        l, s = self.caption(f"You need {p['paper']}. Dashed lines fold towards you. Lines with dots fold away from you."); base = self.page(p["title"], f"{n} steps", l, s, 0)
        self.add(base, self.pic(p["finish"][14]), int(3.4 * FPS))
        for si, st in enumerate(p["steps"]):
            self.join(); steps.append(dict(text=st["text"], start=round(len(self.frames) / FPS, 2)))
            l, s = self.caption(st["text"]); base = self.page(p["title"], f"{si + 1} of {n}", l, s, si + 1)
            at = len(self.frames); body = []
            for mi, mo in enumerate(st["motions"]):
                f = mo["frames"]
                if mo["kind"] in ("flip", "turn", "slide", "fan") or not (mo["lines"] or mo["arrows"]): body.append((self.pic(f[0]), 5))
                else: body.append((self.guided(f[0], mo), 15 if mi < 2 else 9))
                body += [(self.pic(i), 1) for i in f]
                body.append((self.pic(f[-1]), 5))
                if mo["back"]: body += [(self.pic(i), 1) for i in f[::-1]]
            need = int(max(2.4, 1.0 + .27 * len(st["text"].split())) * FPS); have = sum(k for _, k in body); extra = max(0, need - have)
            body[0] = (body[0][0], body[0][1] + min(extra, 40)); body[-1] = (body[-1][0], body[-1][1] + 6 + max(0, extra - 40))
            for im, k in body: self.add(base, im, k)
            self.close()
        l, s = self.caption("Done. " + ("This is a traditional model." if p["origin"] == "Traditional" else "This model was made for Mizan.")); base = self.page(p["title"], "", l, s, n)
        for i in p["finish"]: self.add(base, self.pic(i))
        self.add(base, self.pic(p["finish"][14]), 14)
        return steps

    def write(self):
        steps = self.make(); os.makedirs(f"{OUT}/guide", exist_ok=True); path = f"{OUT}/guide/{self.key}.mp4"
        for crf in (24, 26, 28, 30, 33):
            ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-", "-an",
                "-c:v", "libx264", "-preset", "slow", "-tune", "animation", "-crf", str(crf), "-pix_fmt", "yuv420p", "-g", "60", "-movflags", "+faststart",
                "-map_metadata", "-1", "-fflags", "+bitexact", path], stdin=subprocess.PIPE)
            for im in self.frames: ff.stdin.write(im.tobytes())
            ff.stdin.close(); assert ff.wait() == 0
            if os.path.getsize(path) <= 1_000_000: break
        p = self.plan
        json.dump(dict(key=self.key, title=p["title"], paper=p["paper"], origin=p["origin"], seconds=round(len(self.frames) / FPS, 1), steps=steps),
                  open(f"{OUT}/guide/{self.key}.json", "w"), ensure_ascii=False, indent=1)
        self.frames[0].save(f"{OUT}/guide/{self.key}.webp", quality=80, method=6)
        return round(len(self.frames) / FPS, 1), os.path.getsize(path), crf


def fold(key):
    d = f"{SRC}/{key}/fold"; F = [Image.open(f"{d}/{f}").convert("RGBA") for f in sorted(os.listdir(d))]; os.makedirs(f"{OUT}/fold", exist_ok=True); os.makedirs(f"{OUT}/video-sticker", exist_ok=True)
    small = [f.resize((420, 420), Image.LANCZOS) for f in F]; path = f"{OUT}/fold/{key}.webp"
    for q in (80, 72, 64, 56, 48, 40, 34, 28):
        small[0].save(path, save_all=True, append_images=small[1:], duration=36, loop=1, quality=q, alpha_quality=60, method=6, minimize_size=False, kmin=9, kmax=17)
        if os.path.getsize(path) <= 400_000: break
    # a video sticker: at most 3 s, 256 KB, 512 px, clear ground
    n = len(F); assert n <= 87; seq = [f.resize((512, 512), Image.LANCZOS) for f in F]; seq += [seq[-1]] * (87 - n); st = f"{OUT}/video-sticker/{key}.webm"
    for crf in (24, 28, 32, 36, 42, 48, 54):
        ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", "512x512", "-r", "30", "-i", "-", "-an", "-c:v", "libvpx-vp9", "-pix_fmt", "yuva420p",
            "-b:v", "0", "-crf", str(crf), "-deadline", "good", "-cpu-used", "2", "-map_metadata", "-1", "-fflags", "+bitexact", st], stdin=subprocess.PIPE)
        for im in seq: ff.stdin.write(im.tobytes())
        ff.stdin.close(); assert ff.wait() == 0
        if os.path.getsize(st) <= 250_000: break
    return n, os.path.getsize(path), os.path.getsize(st)


if __name__ == "__main__":
    for k in sys.argv[1:]:
        if os.path.exists(f"{SRC}/{k}/plan.json"): print(k, "guide", *Film(k).write(), flush=True)
        if os.path.isdir(f"{SRC}/{k}/fold"): print(k, "fold", *fold(k), flush=True)
