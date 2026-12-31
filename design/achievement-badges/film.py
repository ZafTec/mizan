"""film.py key [guide|fold|still ...] : render every picture of one badge.

guide: the frames of the folding guide, 720 x 600, on clear ground.
fold:  the whole sheet turning into the badge, 720 x 720.
still: the finished badge, 1024 x 1024.

BADGE_QUICK=1 draws everything at a quarter of the size with few samples, to test the chain."""
import json, os, sys, time
import numpy as np
import models as M
from model import build, final_clip, frames, rotation
from motion import Skin
from studio import Studio

OUT = os.environ.get("BADGE_FRAMES", os.path.join(os.path.dirname(os.path.abspath(__file__)), ".build/frames"))
QUICK = os.environ.get("BADGE_QUICK") == "1"
SAMPLES = dict(still=256, fold=64, guide=48)
FPS = 20
COUNT = dict(simple=14, collapse=28, shape=28, flip=14, turn=10, slide=12, fan=32)
ease = lambda t: t * t * (3 - 2 * t)


class Set:
    """One clip at a time on the stage."""

    def __init__(self, m, size, samples, threads):
        if QUICK: size, samples = tuple(x // 4 for x in size), 6
        self.m = m; self.st = Studio(samples=samples, size=size, threads=threads); self.aspect = size[0] / size[1]

    def put(self, clip, marks, ink=False):
        sk = Skin(clip.mesh, clip.D, clip.X, self.m.spring)
        o = self.st.paper("paper", clip.mesh.A.outlines, self.m.colours, marks, self.m.ink if ink else ())
        self.sk, self.o, self.new = sk, o, True
        return sk

    def draw(self, t):
        """How far the ink marks are drawn, 0 to 1."""
        for f in self.st.inks: f.inputs[1].default_value = t

    def pose(self, P):
        if self.new: self.st.load(self.o, self.sk, P); self.new = False
        else: self.st.move(self.o, self.sk, P)

    def extent(self, view, Ps, sk):
        self.st.aim(*view, 1); r, u = self.st.basis; on = sk.on_stage(Ps[0]); Ps = [P[on] for P in Ps]
        q = np.vstack([np.stack([P @ r, P @ u], -1) for P in Ps]); return q.min(0), q.max(0)

    def frame(self, view, box, margin):
        """Camera that holds the box; the wider side of the picture sets the scale."""
        lo, hi = box; w, h = (hi - lo) * margin; a = self.aspect
        self.aim(view, (lo + hi) / 2, max(w, h * a) if a >= 1 else max(h, w / a))

    def aim(self, view, centre, scale):
        self.st.aim(*view, 1); r, u = self.st.basis
        self.st.aim(*view, scale, r * centre[0] + u * centre[1]); self.cam = (view, centre, scale)


def project(st, p, size):
    r, u = st.basis; q = np.asarray([*p, 0.0]) - st.target; s = size[0] / st.scale
    return [round(float(q @ r * s + size[0] / 2), 1), round(float(-(q @ u) * s + size[1] / 2), 1)]


def finished(m):
    c = final_clip(m); sk = Skin(c.mesh, c.D, c.X, m.spring); return c, sk.pose(c.X[0], c.D[0], c.flex[0]), sk


def guide(m, threads=1, only=None):
    size = (720, 600); S = Set(m, size, SAMPLES["guide"], threads); d = f"{OUT}/{m.key}/guide"; os.makedirs(d, exist_ok=True)
    plan = dict(key=m.key, title=m.title, paper=m.paper, origin=m.origin, fps=FPS, steps=[]); n = 0
    def shoot(P, on):
        nonlocal n
        S.pose(P); f = f"{d}/{n:04d}.png"
        if on and not os.path.exists(f): S.st.render(f)
        n += 1; return n - 1
    for si, step in enumerate(m.steps):
        view = step.view or m.view; on = only is None or si in only
        clips = []
        for mo in step.motions:
            if mo.quiet is True: continue
            k = 13 if mo.back else COUNT[mo.kind]
            c = frames(mo, [ease(t) for t in np.linspace(0, 1, k)]); sk = Skin(c.mesh, c.D, c.X, m.spring)
            clips.append((mo, c, [sk.pose(c.X[i], c.D[i], c.flex[i]) for i in range(k)], sk))
        box = [S.extent(view, Ps[:: max(1, len(Ps) // 6)] + [Ps[-1]], sk) for _, _, Ps, sk in clips]
        S_box = (np.min([b[0] for b in box], 0), np.max([b[1] for b in box], 0))
        out = dict(text=step.text, motions=[])
        for mo, c, Ps, _ in clips:
            inked = bool(m.ink) and si == len(m.steps) - 1 and mo is step.motions[-1]      # the last act of the last step draws the marks
            S.put(c, mo.A.marks, inked); S.frame(view, S_box, 1.16); ids = []
            for i, P in enumerate(Ps): S.draw(max(0, 2 * i / (len(Ps) - 1) - 1)); ids.append(shoot(P, on))
            out["motions"].append(dict(kind=mo.kind, back=mo.back, frames=ids,
                lines=[[project(S.st, a, size), project(S.st, b, size), t] for a, b, t in mo.lines],
                arrows=[[project(S.st, a, size), project(S.st, b, size)] for a, b in mo.arrows]))
        plan["steps"].append(out)
    # the finished model: stand it up, then look around it
    c, P, sk = finished(m); S.put(c, m.state.marks, True); on = only is None or len(m.steps) in only
    v0, v1 = np.array(m.steps[-1].view or m.view, float), np.array(m.badge, float)
    stand = np.array(m.stand or (0, 0, 0), float); ids = []
    for t in np.linspace(0, 1, 14):
        t = ease(t); Q = P @ rotation(stand * t).T; v = tuple(v0 + (v1 - v0) * t); S.frame(v, S.extent(v, [Q], sk), 1.3); ids.append(shoot(Q, on))
    Q = P @ rotation(stand).T; views = [(v1[0], v1[1] + a) for a in 28 * np.sin(np.linspace(0, 2 * np.pi, 44, endpoint=False))]
    sc = max(max((b[1] - b[0])[0], (b[1] - b[0])[1] * 1.2) for b in (S.extent(v, [Q], sk) for v in views)) * 1.2
    for i, v in enumerate(views):
        lo, hi = S.extent(v, [Q], sk); S.aim(v, (lo + hi) / 2, sc); ids.append(shoot(Q, on))
    plan["finish"] = ids
    json.dump(plan, open(f"{OUT}/{m.key}/plan.json", "w"))
    return n


def still(m, threads=1):
    os.makedirs(f"{OUT}/{m.key}", exist_ok=True)
    S = Set(m, (1024, 1024), SAMPLES["still"], threads); c, P, sk = finished(m); S.put(c, m.state.marks, True); Q = P @ rotation(m.stand).T
    S.frame(m.badge, S.extent(m.badge, [Q], sk), 1.07); S.pose(Q); S.st.render(f"{OUT}/{m.key}/still.png")


def fold(m, threads=1):
    """Two to three seconds: every fold once, creases left out, the camera ends where the badge picture is."""
    S = Set(m, (720, 720), SAMPLES["fold"], threads); d = f"{OUT}/{m.key}/fold"; os.makedirs(d, exist_ok=True)
    mos = [(s.view or m.view, mo) for s in m.steps for mo in s.motions if not mo.back and not mo.quiet]
    wt = np.array([dict(simple=1.0, collapse=2.4, shape=2.4, flip=1.3, turn=.8, slide=1.0, fan=4.0)[mo.kind] for _, mo in mos])
    total = int(np.clip(4.8 * wt.sum(), 42, 62)); cnt = np.maximum(3 if len(mos) <= 20 else 2, np.round(wt / wt.sum() * total)).astype(int)
    seq = []
    for (view, mo), k in zip(mos, cnt):
        c = frames(mo, [ease(t) for t in np.linspace(0, 1, k + 1)[1:]] if seq else [0] + [ease(t) for t in np.linspace(0, 1, k + 1)[1:]])
        sk = Skin(c.mesh, c.D, c.X, m.spring); Ps = [sk.pose(X, D, f) for X, D, f in zip(c.X, c.D, c.flex)]
        for i, P in enumerate(Ps): seq.append((c, mo.A.marks, P, np.array(view, float), sk))
    c, P, last_sk = finished(m); stand = np.array(m.stand or (0, 0, 0), float); v0, v1 = seq[-1][3], np.array(m.badge, float)
    if m.stand is not None and mos[-1][1].kind == "shape":      # it stands up while its last part takes shape, not after it
        n = len(Ps); seq[-n:] = [(a, b, Q @ rotation(stand * ease((i + 1) / n)).T, v0 + (v1 - v0) * ease((i + 1) / n) * .8, e) for i, (a, b, Q, _, e) in enumerate(seq[-n:])]; v0 = seq[-1][3]
        P0 = P; P = None
    for t in np.linspace(0, 1, 15 if P is not None else 11)[1:]:
        t = ease(t)
        if P is None: seq.append((c, m.state.marks, P0 @ rotation(stand).T, v0 + (v1 - v0) * t, last_sk)); continue
        seq.append((c, m.state.marks, P @ rotation(stand * t).T, v0 + (v1 - v0) * t, last_sk))
    V = np.array([s[3] for s in seq]); n = len(seq)
    ker = np.array([1, 2, 3, 2, 1.]); 
    def smooth(a):
        a = np.pad(a, ((2, 2), (0, 0)), mode="edge"); b = np.stack([np.convolve(a[:, i], ker / ker.sum(), "valid") for i in range(a.shape[1])], 1); b[-1] = a[-3]; return b
    V = smooth(V); box = []
    for s, v in zip(seq, V): lo, hi = S.extent(tuple(v), [s[2]], s[4]); box.append([*(lo + hi) / 2, (hi - lo).max() * 1.07])
    cam = smooth(np.array(box)); last = None
    for i, (s, v) in enumerate(zip(seq, V)):      # nothing leaves the picture
        lo, hi = S.extent(tuple(v), [s[2]], s[4]); cam[i, 2] = max(cam[i, 2], 2.05 * np.abs(np.array([lo, hi]) - cam[i, :2]).max())
    for i, s in enumerate(seq):
        if s[0] is not last: S.put(s[0], s[1], s[0] is c); last = s[0]
        S.draw(max(0, min(1, (i - n + 11) / 9)))
        S.aim(tuple(V[i]), cam[i, :2], cam[i, 2]); S.pose(s[2]); f = f"{d}/{i:03d}.png"
        if not os.path.exists(f): S.st.render(f)
    for f in os.listdir(d):
        if int(f[:3]) >= n: os.remove(f"{d}/{f}")
    return n


if __name__ == "__main__":
    key = sys.argv[1]; what = sys.argv[2:] or (["still"] if key in M.LEVELS else ["still", "fold", "guide"])
    t = time.time(); m = build({**M.MODELS, **M.LEVELS}[key]); os.makedirs(f"{OUT}/{key}", exist_ok=True); print(key, "built", round(time.time() - t), "s", flush=True)
    for w in what:
        t = time.time(); n = dict(guide=guide, fold=fold, still=still)[w](m, int(os.environ.get("THREADS", 1))); print(key, w, n, round(time.time() - t), "s", flush=True)
