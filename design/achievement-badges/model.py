"""A model is a list of steps. Each step holds one or more motions, one sentence, and marks to draw over the picture."""
from __future__ import annotations
from shapely.geometry import Point

from dataclasses import dataclass, field

import numpy as np
from shapely.geometry import LineString, MultiPolygon, Polygon
from shapely.ops import unary_union

import fold as F
from motion import T, Clip, Mesh, Solver, clip_collapse, clip_simple

SQUARE = [(-1, -1), (1, -1), (1, 1), (-1, 1)]


@dataclass
class Motion:
    kind: str                 # simple | collapse | flip | turn | shape | slide
    A: F.State
    B: F.State
    args: dict = field(default_factory=dict)
    back: bool = False        # played forwards and then backwards: a crease
    lines: list = field(default_factory=list)   # [(a, b, 'valley'|'mountain')] folded space
    arrows: list = field(default_factory=list)  # [(from, to)] folded space
    checked: tuple = (0, 0)
    quiet: object = False     # True: done, but never drawn, as the same fold on another equal sheet. "fold": left out of the animation


@dataclass
class Step:
    text: str
    motions: list
    view: tuple | None = None     # (elevation, yaw) while this step plays


class Model:
    def __init__(self, key, title, paper="one square sheet, 15 cm", outlines=(SQUARE,), colours=(("clay", "cream"),), place=None,
                 origin="Traditional", view=(62, 0), badge=(62, -12), stand=None):
        self.key, self.title, self.paper, self.origin = key, title, paper, origin
        self.colours, self.view, self.badge = list(colours), view, badge
        self.stand = stand                 # rotation (x, y, z degrees) that stands the finished model up
        self.state = F.sheet_state(*outlines, place=place)
        self.start = self.state
        self.steps, self._open = [], None
        self.ink = []                      # drawn marks: (sheet, side 0 front | 1 back, paper point, radius)
        self.spring = None                 # how far layers stand apart (Skin.SPRING); less for a model whose tucked tips show through
        self.pose = None                   # (mesh, X, D) after a shaping step

    # ---- grouping
    def step(self, text, view=None):
        self.steps.append(Step(text, [], view))
        return self

    def _add(self, m):
        self.steps[-1].motions.append(m)
        self.state = m.B
        return self

    # ---- helpers in folded space
    def at(self, paper, sheet=0):
        return self.state.where(paper, sheet)

    def img(self, paper, toward, sheet=0):
        """Where a paper point on a crease or corner lies, read from the facet just towards `toward`."""
        p, q = np.asarray(paper, float), np.asarray(toward, float)
        return self.state.faces[self.state.face_at(p + 1e-3 * (q - p), sheet)].at(p)

    def _moved(self, A, B):
        """What moves, as shapes in A."""
        m = Mesh(A, B); XA, XB = m.flat(A, m.fa), m.flat(B, m.fb)
        out = []
        for f, loop in enumerate(m.F):
            if np.abs(XA[loop] - XB[loop]).max() > 1e-6:
                out.append(Polygon(XA[loop][:, :2]).buffer(1e-6))
        return unary_union(out)

    def _guides(self, A, B, a, b, valley):
        shape = self._moved(A, B)
        a, b = np.asarray(a, float), np.asarray(b, float)
        d = (b - a) / np.linalg.norm(b - a)
        cut = LineString([a - d * 9, a + d * 9]).intersection(shape.buffer(1e-4))
        lines = [(np.array(g.coords[0]), np.array(g.coords[-1]), "valley" if valley else "mountain")
                 for g in (getattr(cut, "geoms", None) or [cut]) if g.length > 0.02]
        arrows = []
        for g in (getattr(shape, "geoms", None) or [shape]):
            pts = np.array(g.exterior.coords)
            dist = np.abs([F.side(a, b, p) for p in pts])
            far = pts[dist > dist.max() - 1e-6].mean(0)
            R, r = F.reflection(a, b)
            arrows.append((far, R @ far + r))
        return lines, arrows[:2]

    # ---- folds
    def reverse(self, a, b, *seeds, between, arrows=None, still=None, **solver):
        """An inside reverse fold: every layer of the tip turns along a-b, and the tip ends between the layers it came from.

        between: [(paper point of the tip, paper point of the body, 1 over | -1 under)]"""
        A = self.state
        s = [x if isinstance(x[0], (tuple, list, np.ndarray)) else (x, 0) for x in seeds]
        rule = [(p, 0, q, 0, o) if len(r) == 3 else r for r in between for p, q, o in [r[:3]]]
        B = F.simple_fold(A, a, b, s, True, rule)
        lines, arr = self._guides(A, B, a, b, True)
        return self._add(Motion("collapse", A, B, dict(solver=solver, still=still), False, lines, arr if arrows is None else arrows, B.checked))

    def fold(self, a, b, *seeds, valley=True, back=False, between=None, arrows=None, opening=False):
        """Fold along a-b (folded space). seeds are paper points, or (point, sheet), on the parts that move."""
        A = self.state
        s = [x if isinstance(x[0], (tuple, list, np.ndarray)) else (x, 0) for x in seeds]
        B = F.simple_fold(A, a, b, s, valley, between, opening)
        lines, arr = self._guides(A, B, a, b, valley)
        m = Motion("simple", A, B, dict(line=(a, b), valley=valley), back, lines, arr if arrows is None else arrows, B.checked)
        self._add(m)
        if back:
            self.state = F.State(A.outlines, A.segs, A.faces, A.above, B.marks)
            m.after = self.state
        return self

    def fold_top(self, a, b, q, n=1, valley=True, **kw):
        """Fold the top n layers found at the folded point q (from the back when valley is False)."""
        st = self.state.stack(q)
        if not valley:
            st = st[::-1]
        seeds = []
        if not st:
            raise F.FoldError(f"no paper at {q}")
        for i in st[:n]:
            f = self.state.faces[i]
            seeds.append((np.linalg.solve(f.M, np.asarray(q, float) - f.t), f.sheet))
        return self.fold(a, b, *seeds, valley=valley, **kw)

    def half(self, q, k=None):
        """Paper seeds of the front half and of the back half of the layers at the folded point q."""
        st = self.state.stack(q); n = len(st)
        pt = lambda i: (tuple(np.linalg.solve(self.state.faces[i].M, np.asarray(q, float) - self.state.faces[i].t)), self.state.faces[i].sheet)
        k = n // 2 if k is None else k
        return [pt(i) for i in st[:k]], [pt(i) for i in st[k:]]

    def pt(self, q, k=0):
        """The paper point of layer k (from the top, negative from the back) at the folded point q."""
        f = self.state.faces[self.state.stack(q)[k]]
        return tuple(np.linalg.solve(f.M, np.asarray(q, float) - f.t))

    def draw(self, q, radius):
        """A dot of ink on the layer that lies on top at the folded point q."""
        i = self.state.stack(q)[0]; f = self.state.faces[i]
        self.ink.append((f.sheet, 0 if f.up > 0 else 1, tuple(np.linalg.solve(f.M, np.asarray(q, float) - f.t)), radius))
        return self

    def draw_box(self, q, w, h):
        """A filled box of ink, w by h, upright on the finished model."""
        i = self.state.stack(q)[0]; f = self.state.faces[i]; q = np.asarray(q, float)
        self.ink.append((f.sheet, 0 if f.up > 0 else 1, [tuple(np.linalg.solve(f.M, q + (x * w / 2, y * h / 2) - f.t)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], None))
        return self

    def cling(self, q, *cuts):
        """Pulls that keep the layers at the folded points q together, except where a cut opens them.

        cuts are layer counts from the top: cling([p], 3) keeps layers 0-2 together and the rest together."""
        out = []
        for p in q:
            n = len(self.state.stack(p)); ks = [0] + [c if c >= 0 else n + c for c in cuts] + [n]
            for a, b in zip(ks[:-1], ks[1:]):
                pts = [self.pt(p, k) for k in range(a, b)]
                out += [(u, v, 0.0, 3.0) for u, v in zip(pts[:-1], pts[1:])]
        return out

    def crease(self, a, b, *seeds, valley=True):
        return self.fold(a, b, *seeds, valley=valley, back=True)

    def collapse(self, on=(), off=(), hold=None, hints=(), sheet=0, segs=None, arrows=(), lines=None, still=None, mv=(), top=(), bottom=(), rigid=False, **solver):
        A = self.state
        B = F.refold(A, on, off, hold, hints, sheet, segs=segs, mv=mv, top=top, bottom=bottom)
        if lines is None:
            lines = self._new_creases(A, B)
        m = Motion("collapse", A, B, dict(solver=solver, still=None if rigid else still if still is not None else ([(hold, sheet)] if hold is not None else None)),
                   False, lines, list(arrows), B.checked)
        return self._add(m)

    def _new_creases(self, A, B):
        """Creases that are folded in B and flat in A, where they lie in A."""
        m = Mesh(A, B); tA, tB = m.angles(A, m.fa), m.angles(B, m.fb); XA = m.flat(A, m.fa)
        top = []
        for h, (i, j, _, _) in enumerate(m.H):
            if m.crease[h, 0] >= 0 and tA[h] == 0 and tB[h] != 0:
                f = m.fa[m.crease[h, 0]]
                up = A.faces[f].up
                mid = (XA[i] + XA[j])[:2] / 2
                n = np.array([-(XA[j] - XA[i])[1], (XA[j] - XA[i])[0]]); n = n / np.linalg.norm(n) * 0.01
                st = A.stack(mid + n)
                if st and st[0] == f:
                    top.append((XA[i][:2], XA[j][:2], "valley" if tB[h] * up > 0 else "mountain"))
        return top

    def flip(self):
        A = self.state
        B, cx = F.flip(A)
        return self._add(Motion("flip", A, B, dict(axis=cx)))

    def turn(self, degrees):
        A = self.state
        B, c = F.turn(A, degrees)
        return self._add(Motion("turn", A, B, dict(angle=degrees, centre=c)))

    def slide(self, delta, sheets):
        A = self.state
        B = F.shift(A, delta, sheets)
        return self._add(Motion("slide", A, B, dict(delta=np.asarray(delta, float), sheets=sheets)))

    def place_over(self, delta, sheets, over=True):
        """Slide whole sheets until they overlap the others, on top or underneath."""
        A = self.state
        B = F.shift(A, delta, sheets)
        n = len(B.faces); above = B.above.copy()
        for i, j in F.overlap_pairs(B.faces):
            si, sj = B.faces[i].sheet in sheets, B.faces[j].sheet in sheets
            if si != sj:
                v = (1 if si else -1) * (1 if over else -1); above[i, j], above[j, i] = v, -v
        F.verify(B.faces, above); B.above = above
        return self._add(Motion("slide", A, B, dict(delta=np.asarray(delta, float), sheets=sheets, over=over)))

    def shape(self, angles=(), pulls=(), subdivide=None, pressure=0.0, hold=(), frames=30, extra=(), relax=0.0, soft=(), k_face=None,
              arrows=(), post=20, k_crease=None, goal=None, free=(), place=None, aim=None):
        """Bring the flat model into three dimensions.

        angles: [(paper a, paper b, degrees[, sheet])] creases on that segment seek this angle.
        pulls: [(paper p, paper q, distance[, weight])]. hold: paper points of facets that stay flat on the table."""
        A = self.state
        m = Motion("shape", A, A, dict(angles=list(angles), pulls=list(pulls), subdivide=subdivide, pressure=pressure, hold=list(hold),
                                       frames=frames, extra=list(extra), relax=relax, soft=list(soft), k_face=k_face, post=post,
                                       k_crease=k_crease, goal=goal, free=list(free), place=place, aim=aim, start=self.pose), arrows=list(arrows))
        self.steps[-1].motions.append(m)
        m.solved = solve_shape(m)
        self.pose = m.solved
        return self


def _bend(self, *parts, frames=24, arrows=()):
    """Turn parts of the flat model out of its plane without folding them flat.

    parts: [(a, b, paper seeds, degrees)] about the folded-space line a-b; positive lifts towards you. A part that
    carries another one must come after it. A fifth number curls the part towards its end, in degrees."""
    A = self.state
    extra, Bs = [], []
    curls = [(p[4] if len(p) > 4 else 0) for p in parts]; parts = [p[:4] for p in parts]
    for a, b, seeds, deg in parts:
        s = [x if isinstance(x[0], (tuple, list, np.ndarray)) else (x, 0) for x in seeds]
        B = F.simple_fold(A, a, b, s, deg > 0, dry=True, opening=True)
        Bs.append(B)
        for sh, segs in enumerate(B.segs):
            extra += [(p, q, sh) for p, q in segs]
    m = Motion("shape", A, A, {}, arrows=list(arrows))
    lines = []
    mesh = Mesh(A, A, extra=[(e[2], (e[0], e[1])) for e in extra])
    X0 = mesh.flat(A, mesh.fa); D = mesh.offsets(A, mesh.fa)
    moves = []
    from shapely.geometry import Point
    for (a, b, seeds, deg), B in zip(parts, Bs):
        mv = np.zeros(len(mesh.V), bool)
        for f, (s, q) in enumerate(mesh.polys):
            pt = Polygon(q).representative_point()
            fb = next(g for g in B.faces if g.sheet == s and g.shape.buffer(1e-9).contains(pt))
            fa = A.faces[mesh.fa[f]]
            if np.abs(fb.at(q) - fa.at(q)).max() > 1e-6:
                mv[mesh.F[f]] = True
        a, b = np.asarray(a, float), np.asarray(b, float)
        pr = X0[mv][:, :2]
        sg = np.sign(sum((b - a)[0] * (p - a)[1] - (b - a)[1] * (p - a)[0] for p in pr))
        moves.append((a, b, mv, sg, deg))
        l, _ = self._guides(A, B, a, b, deg > 0); m.lines += l
    X, flex = [], []
    from motion import rot_about
    for q in range(frames + 1):
        Y = X0.copy(); fl = []
        for (a, b, mv, sg, deg), curl in zip(moves, curls):
            R, r = rot_about(a, b, sg * np.radians(deg) * q / frames)
            Y[mv] = Y[mv] @ R.T + r
            facets = {f for f, loop in enumerate(mesh.F) if mv[loop].all()}
            fl = [(fs, R @ p + r, R @ e, R @ d, L, c) if fs <= facets else (fs, p, e, d, L, c) for fs, p, e, d, L, c in fl]
            if curl:
                e = np.array([*(b - a), 0.0]) / np.linalg.norm(b - a); side = np.array([-e[1], e[0], 0.0]) * sg; L = float(((X0[mv] - [*a, 0]) @ side).max())
                fl.append((facets, np.array([*a, 0.0]), e, R @ side, L, sg * curl * q / frames))
        X.append(Y); flex.append(fl)
    from motion import dihedral
    t0 = mesh.angles(A, mesh.fa); th = dihedral(X[-1], mesh.H)[0]
    target = np.where(np.abs(t0) > 3, t0, np.where(mesh.crease[:, 0] >= 0, th, 0))
    m.solved = dict(mesh=mesh, X=np.array(X), D=D, target=target, strain=0.0, flex=flex)
    self.pose = m.solved
    self.steps[-1].motions.append(m)
    return self


Model.bend = _bend


def _side(self, a, b, q):
    """Paper seeds of everything that lies on the side of the folded-space line a-b where q is."""
    a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a) / np.linalg.norm(b - a); n = np.array([-d[1], d[0]]) * np.sign(F.side(a, b, q)); far = 50
    half = Polygon([a - d * far, a + d * far, a + d * far + n * far, a - d * far + n * far]); out = []
    for f in self.state.faces:
        x = f.fshape.intersection(half)
        if x.area > 1e-5:
            p = max(getattr(x, "geoms", None) or [x], key=lambda g: g.area).representative_point()
            out.append((tuple(np.linalg.solve(f.M, np.array([p.x, p.y]) - f.t)), f.sheet))
    return out


def _relief(self, *parts, frames=24):
    """The last touch: turn the flat model a little out of its plane.

    ("flap", a, b, q, n, degrees[, curl]): the top n layers at q, towards you. ("side", a, b, q, degrees[, curl]): everything
    on that side of a-b, towards you when positive. ("bow", a, b, degrees[, curl]): both sides of a-b go back alike."""
    out = []
    for kind, a, b, *r in parts:
        if kind == "flap":
            q, n, deg, *c = r; st = self.state.stack(q)[:n]
            seeds = [(tuple(np.linalg.solve(self.state.faces[i].M, np.asarray(q, float) - self.state.faces[i].t)), self.state.faces[i].sheet) for i in st]; out.append((a, b, seeds, deg, *c))
        elif kind == "side": q, deg, *c = r; out.append((a, b, self.side_of(a, b, q), deg, *c))
        else:
            deg, *c = r; d = np.asarray(b, float) - a; n = np.array([-d[1], d[0]])
            for s in (1, -1): out.append((a, b, self.side_of(a, b, np.asarray(a, float) + s * n), -deg, *[-x for x in c]))
    return self.bend(*out, frames=frames)


def _middle(self):
    q = np.vstack([f.folded for f in self.state.faces]); return (q.min(0) + q.max(0)) / 2, q.min(0), q.max(0)


Model.side_of, Model.relief, Model.middle = _side, _relief, _middle


def exact_pose(mesh, target, X0, root):
    """Carry every facet from the root one with exact crease angles. Returns positions and the largest gap where loops meet."""
    from collections import defaultdict, deque
    V3 = np.c_[mesh.V, np.zeros(len(mesh.V))]
    tris = [tuple(t) for t in mesh.tris]
    edge = defaultdict(list)
    for t, tr in enumerate(tris):
        for i in range(3):
            edge[frozenset((tr[i], tr[(i + 1) % 3]))].append(t)
    ang = {frozenset((int(i), int(j))): float(th) for (i, j, _, _), th in zip(mesh.H, target)}
    t0 = next(t for t in range(len(tris)) if mesh.tri_face[t] == root)
    idx = list(tris[t0])
    P, Q = V3[idx], X0[idx]
    def frame(A):
        u = A[1] - A[0]; u /= np.linalg.norm(u); w = np.cross(u, A[2] - A[0]); w /= np.linalg.norm(w)
        return np.array([u, np.cross(w, u), w]).T
    FP = frame(P)
    if FP[2, 2] < 0:
        idx = [idx[1], idx[0], idx[2]]; P, Q = V3[idx], X0[idx]; FP = frame(P)
    R = frame(Q) @ FP.T; r = Q[0] - R @ P[0]
    pose = {t0: (R, r)}; todo = deque([t0]); gap = 0.0
    pos = [[] for _ in V3]
    while todo:
        t = todo.popleft(); R, r = pose[t]; tr = tris[t]
        for i in range(3):
            a, b, c = tr[i], tr[(i + 1) % 3], tr[(i + 2) % 3]
            k = frozenset((a, b))
            for u in edge[k]:
                if u in pose or u == t: continue
                o = V3[b] - V3[a]; o /= np.linalg.norm(o)
                # turn so that the edge has triangle t on its left
                if np.cross(o, V3[c] - V3[a])[2] < 0: o = -o
                th = ang.get(k, 0.0)      # + = front sides close
                K = np.array([[0, -o[2], o[1]], [o[2], 0, -o[0]], [-o[1], o[0], 0]])
                # the far side lies right of the edge direction; lifting it to +z turns by -th about o
                H = np.eye(3) + np.sin(-th) * K + (1 - np.cos(-th)) * K @ K
                pose[u] = (R @ H, R @ (V3[a] - H @ V3[a]) + r); todo.append(u)
    for t, (R, r) in pose.items():
        for v in tris[t]: pos[v].append(R @ V3[v] + r)
    mesh.poses = [pose.get(int(np.flatnonzero(mesh.tri_face == f)[0])) for f in range(len(mesh.F))]
    G = X0.copy(); seen = np.zeros(len(V3), bool)
    for v, p in enumerate(pos):
        if p:
            p = np.array(p); G[v] = p.mean(0); seen[v] = True
            gap = max(gap, float(np.linalg.norm(p - p.mean(0), axis=1).max()))
    return G, gap, seen


def place_pose(mesh, place, X0, target):
    """Finished pose given by hand: {paper point: position} and triangles between those points, all of the right size."""
    from motion import dihedral
    pts, tris = place
    pts = {k: np.asarray(v, float) for k, v in pts.items()}
    look = lambda p: next(v for k, v in pts.items() if np.hypot(k[0] - p[0], k[1] - p[1]) < 1e-6)
    for t in tris:
        for i in range(3):
            a, b = np.array(t[i]), np.array(t[(i + 1) % 3]); d = np.linalg.norm(look(a) - look(b)) - np.linalg.norm(a - b)
            assert abs(d) < 1e-6, f"placed points stretch the paper by {d:.5f} between {a} and {b}"
    Tm = [(np.array([[*p, 1] for p in t], float), np.array([look(p) for p in t]), Polygon(t).buffer(1e-7)) for t in tris]
    maps = [np.linalg.inv(A) @ B for A, B, _ in Tm]
    G = np.array([np.r_[v, 1] @ next(M for M, (_, _, P) in zip(maps, Tm) if P.contains(Point(v))) for v in mesh.V])
    poses = []
    for f, (s, q) in enumerate(mesh.polys):
        c = Polygon(q).representative_point(); M = next(M for M, (_, _, P) in zip(maps, Tm) if P.contains(c))
        R = np.c_[M[0], M[1], np.cross(M[0], M[1])]; poses.append((R, M[2]))
    mesh.poses = poses
    th = dihedral(G, mesh.H)[0]
    # a crease that is shut keeps the way it was folded
    th = np.where((np.abs(np.abs(th) - np.pi) < 1e-3) & (target != 0), np.abs(th) * np.sign(target), th)
    # bring the placed pose over the model on the table
    a, b = G - G.mean(0), X0 - X0.mean(0); U, _, Vt = np.linalg.svd(a[:, :2].T @ b[:, :2]); Q = U @ Vt
    if np.linalg.det(Q) < 0: U[:, -1] *= -1; Q = U @ Vt
    Z = np.eye(3); Z[:2, :2] = Q
    r = X0.mean(0) - G.mean(0) @ Z
    mesh.poses = [(Z.T @ R, t @ Z + r) for R, t in poses]
    return G @ Z + r, np.ones(len(G), bool), th


def relayer(mesh, A, target, late, D0):
    """Layer offsets for a model whose facets stand in several planes: each plane gets its own pile."""
    from motion import T
    n = len(mesh.F); PO = mesh.poses
    par = list(range(n))
    def root(i):
        while par[i] != i: i = par[i]
        return i
    fold, stand = [], set()
    for (f, g), th in zip(mesh.crease, target):
        if f < 0: continue
        d = abs(np.degrees(th))
        if d < 1: par[root(f)] = root(g)
        elif d > 165: fold.append((f, g, np.sign(th)))
        else: stand |= {f, g}
    N = [R[:, 2] for R, _ in PO]; C = [R @ np.r_[mesh.V[mesh.F[f]].mean(0), 0] + r for f, (R, r) in enumerate(PO)]
    fa = [A.faces[k] for k in mesh.fa]
    D, todo, unknown = np.array(D0, float), set(range(n)), 0
    while todo:
        f0 = min(todo); n0 = N[f0]
        grp = [f for f in todo if abs(abs(N[f] @ n0) - 1) < 2e-2 and abs((C[f] - C[f0]) @ n0) < 2e-2]
        todo -= set(grp)
        u = np.eye(3)[np.argmin(np.abs(n0))]; u = u - n0 * (u @ n0); u /= np.linalg.norm(u); w = np.cross(n0, u)
        S = {}
        for f in grp:
            R, r = PO[f]; q = (np.c_[mesh.V[mesh.F[f]], np.zeros(len(mesh.F[f]))] @ R.T + r); S[f] = Polygon(np.c_[q @ u, q @ w])
        sg = {f: np.sign(N[f] @ n0) for f in grp}
        up, guess = {}, []
        for f, g, s in fold:
            if f in S and g in S: up[(f, g)] = -s * sg[f]          # s > 0: g on the front of f
        for i, f in enumerate(grp):
            for g in grp[i + 1:]:
                if (f, g) in up or (g, f) in up or F.overlap(S[f], S[g]).area < 1e-5: continue
                a = A.above[mesh.fa[f], mesh.fa[g]]
                # still in the same position towards each other as in the flat model?
                x = np.r_[mesh.V[mesh.F[g]].mean(0)]
                Rf, rf = PO[f]; Rg, rg = PO[g]
                now = (Rf.T @ (Rg @ np.r_[x, 0] + rg - rf))[:2]
                y = fa[g].at(x) - fa[f].at(np.zeros(2)); Mf = np.array([fa[f].at(e) - fa[f].at(np.zeros(2)) for e in np.eye(2)])
                then = Mf @ y
                if a and np.linalg.norm(now - then) < 2e-2: up[(f, g)] = a * fa[f].up * sg[f]
                else:
                    guess.append((float((late[mesh.F[f]].mean(0) - late[mesh.F[g]].mean(0)) @ n0), f, g)); unknown += 1
        rt = {f: root(f) for f in grp}
        for merged in (True, False):
            k = (lambda f: rt[f]) if merged else (lambda f: f)
            E = {(k(f), k(g)) if s > 0 else (k(g), k(f)) for (f, g), s in up.items()}      # (upper, lower)
            def over(a, b):
                seen, todo2 = {a}, [a]
                while todo2:
                    x = todo2.pop()
                    if x == b: return True
                    for p, q in E:
                        if p == x and q not in seen: seen.add(q); todo2.append(q)
                return False
            for d, f, g in sorted(guess, key=lambda x: -abs(x[0])):
                a, b = (k(f), k(g)) if d > 0 else (k(g), k(f))
                if a != b and not over(b, a): E.add((a, b))
            lev = {k(f): 0 for f in grp}; ok = False
            for _ in range(len(grp) + 2):
                new = {q: max([lev[b] + 1 for a, b in E if a == q], default=0) for q in lev}
                if new == lev: ok = True; break
                lev = new
            if ok: break
        base = [lev[k(f)] for f in grp if f in stand]
        ref = float(np.median(base)) if base else 0.0
        for f in grp: D[f] = sg[f] * (lev[k(f)] - ref) * T
    return D, unknown


def solve_shape(m):
    a = m.args
    prev = a["start"]
    if prev is None:
        mesh = Mesh(m.A, m.A, extra=[(e[2] if len(e) > 2 else 0, (tuple(e[0]), tuple(e[1]))) for e in a["extra"]], subdivide=a["subdivide"])
        X0 = mesh.flat(m.A, mesh.fa); D = mesh.offsets(m.A, mesh.fa)
        start = mesh.angles(m.A, mesh.fa)
    else:
        mesh, Xs, D, start = prev["mesh"], prev["X"], prev["D"], prev["target"]
        X0 = Xs[-1]
    target = start.copy(); weight = np.ones(len(target)); hit = 0
    V = mesh.V
    if a["relax"]:
        target = target * (1 - a["relax"])
    for spec in list(a["angles"]) + [(*s, None) for s in a["soft"]]:
        p, q, deg = np.asarray(spec[0], float), np.asarray(spec[1], float), spec[2] if len(spec) > 2 else None
        sheet = spec[3] if len(spec) > 3 and spec[3] is not None else 0
        line = LineString([p, q]).buffer(1e-6)
        n = 0
        for h, (i, j, _, _) in enumerate(mesh.H):
            if mesh.crease[h, 0] >= 0 and mesh.sheet_of[i] == sheet and line.contains(LineString([V[i], V[j]])):
                if deg is None:
                    weight[h] = 0.02
                else:
                    target[h] = np.radians(deg)
                n += 1
        if n == 0:
            raise F.FoldError(f"no crease on {spec}")
    held = []
    for p in a["hold"]:
        pt = Polygon([(p[0] - 1e-6, p[1] - 1e-6), (p[0] + 1e-6, p[1] - 1e-6), (p[0], p[1] + 1e-6)])
        for f, (s, q) in enumerate(mesh.polys):
            if s == (p[2] if len(p) > 2 else 0) and Polygon(q).intersects(pt):
                for t in np.flatnonzero(mesh.tri_face == f):
                    held += [(v, X0[v], 60.0) for v in mesh.tris[t]]
                break
    near = lambda p: int(np.argmin(np.linalg.norm(V - np.asarray(p[:2], float), axis=1) + 9 * (np.array(mesh.sheet_of) != (p[2] if len(p) > 2 else 0))))
    root = None
    if a.get("goal") is not None:
        s0, p0 = (a["goal"][2] if len(a["goal"]) > 2 else 0), Point(a["goal"][:2])
        root = next(f for f, (s, q) in enumerate(mesh.polys) if s == s0 and Polygon(q).buffer(1e-9).contains(p0))
        G, gap, seen = exact_pose(mesh, target, X0, root)
        if gap > 1e-6: raise F.FoldError(f"these angles do not close around a corner: the paper would tear by {gap:.4f}")
        m.gap = gap
        for p in a["free"]:
            for v in range(len(V)):
                if np.linalg.norm(V[v] - np.asarray(p[:2], float)) < 1e-6: seen[v] = False
    if a.get("place"):
        root = 0
        G, seen, target = place_pose(mesh, a["place"], X0, target); m.gap = 0.0
    kw = {}
    if a["k_face"]: kw["k_face"] = a["k_face"]
    if a["k_crease"]: kw["k_crease"] = a["k_crease"]
    sol = Solver(mesh, held, **kw)
    X, cur = [X0], X0.copy()
    P0 = [(near(x[0]), near(x[1]), x[2], x[3] if len(x) > 3 else 4.0) for x in a["pulls"]]
    L0 = [np.linalg.norm(X0[i] - X0[j]) for i, j, _, _ in P0]
    rng = np.random.default_rng(1)
    cur = cur + rng.normal(size=cur.shape) * 1e-5
    n, post = a["frames"], a["post"]
    soft = None
    if a.get("aim"):
        lev = m.A.levels(); at = {}
        for t, f in zip(mesh.tris, mesh.tri_face):
            for v in t: at.setdefault(int(v), []).append(lev[mesh.fa[f]])
        soft = lambda s: [(v, a["aim"](X0[v][:2], np.mean(L), s), 2.5) for v, L in at.items()]
    for q in range(1, n + post + 1):
        s = min(1.0, q / n)
        pulls = [(i, j, l0 + (d - l0) * s, w) for (i, j, d, w), l0 in zip(P0, L0)]
        held = soft(s) if soft else None
        if root is not None and s > .3:
            w = 30.0 * ((s - .3) / .7) ** 3
            held = sol.hold + [(v, G[v], w) for v in np.flatnonzero(seen)]
        if soft:
            cur = X0.copy()
            for v, p, _ in soft(s): cur[v] = p
            if q <= n: X.append(cur.copy())
            continue
        cur = sol.step(cur, start + (target - start) * s, iters=8, pulls=pulls, pressure=a["pressure"] * s, weights=weight, held=held)
        if q <= n:
            X.append(cur.copy())
    if root is not None:
        cur[seen] = G[seen]
        n0 = int(n * .6)
        for q in range(n0, n):
            u = (q - n0) / (n - n0)
            X[q] = X[q] + (cur - X[-1]) * u * u * (3 - 2 * u)
        D1, m.unsure = relayer(mesh, m.A, target, X[int(n * .8)], D)
        Ds = [D + (D1 - D) * min(1, max(0, q / n * 2 - .6)) for q in range(n + 1)]
        X[-1] = cur
        return dict(mesh=mesh, X=np.array(X), D=D1, Ds=Ds, target=target, strain=sol.strain(cur))
    X[-1] = cur
    # spread the last settling over the clip
    return dict(mesh=mesh, X=np.array(X), D=D, target=target, strain=sol.strain(cur))


def frames(m: Motion, S):
    """Clip of one motion at the parameters S (0..1)."""
    if m.kind == "simple":
        return clip_simple(m.A, m.B, m.args["line"], m.args["valley"], S)
    if m.kind == "collapse":
        return clip_collapse(m.A, m.B, S, hold=m.args["still"], **m.args["solver"])
    if m.kind == "shape":
        q = m.solved; n = len(q["X"]) - 1
        X, D, Ds = [], [], q.get("Ds") or [q["D"]] * (n + 1)
        for t in S:
            k = min(int(t * n), n - 1); u = t * n - k
            X.append(q["X"][k] * (1 - u) + q["X"][k + 1] * u); D.append(Ds[k] * (1 - u) + Ds[k + 1] * u)
        c = Clip(q["mesh"], X, D, q["strain"])
        if q.get("flex") and q["flex"][-1] and q["flex"][-1][0][0] == "tip": c.flex = [q["flex"][-1]] * len(S)
        elif q.get("flex"): c.flex = [[(*p[:5], p[5]) if t in (0, 1) else tuple((x if j in (0, 4) else x * (1 - u) + y * u) for j, (x, y) in enumerate(zip(p, r)))
                                     for p, r in zip(q["flex"][min(int(t * n), n - 1) + (t == 1)], q["flex"][min(int(t * n), n - 1) + 1])] for t in S for u in [t * n - min(int(t * n), n - 1)]]
        return c
    mesh = Mesh(m.A, m.A)
    XA, D = mesh.flat(m.A, mesh.fa), mesh.offsets(m.A, mesh.fa)
    X, DD = [], []
    DB = mesh.offsets(m.B, mesh.fa)
    for t in S:
        if m.kind == "slide":
            Y = XA.copy(); d = m.args["delta"]
            mv = np.isin(np.array(mesh.sheet_of), list(m.args["sheets"]))
            Y[mv, :2] += d * t
            lift = m.args.get("over")
            if lift is not None:
                Y[mv, 2] += (0.25 if lift else -0.25) * np.sin(np.pi * t)
            X.append(Y); DD.append(D + (DB - D) * t)
        elif m.kind == "fan":
            c = m.args["centre"]; Y = XA.copy(); so = np.array(mesh.sheet_of)
            for sh, deg in m.args["angles"].items():
                a = np.radians(deg * t); R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]); Y[so == sh, :2] = (XA[so == sh, :2] - c) @ R.T + c
            X.append(Y); DD.append(D + (DB - D) * t)
        elif m.kind == "turn":
            a = np.radians(m.args["angle"] * t); c = m.args["centre"]
            R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
            Y = XA.copy(); mv = np.isin(np.array(mesh.sheet_of), list(m.args.get("sheets", set(mesh.sheet_of))))
            Y[mv, :2] = (XA[mv, :2] - c) @ R.T + c
            X.append(Y); DD.append(D)
        elif m.kind == "flip":
            a = np.pi * t; cx = m.args["axis"]
            Y = XA.copy(); mv = np.isin(np.array(mesh.sheet_of), list(m.args.get("sheets", set(mesh.sheet_of))))
            Y[mv, 0] = cx + (XA[mv, 0] - cx) * np.cos(a); Y[mv, 2] = -(XA[mv, 0] - cx) * np.sin(a)
            X.append(Y); DD.append(D + (DB - D) * t)
    c = Clip(mesh, X, DD)
    if m.kind == "fan": c.D = c.D * (1 - (1 - PILE) * np.asarray(S))[:, None]; own = _own(mesh, m.B) * T; c.flex = [[("tip", np.array([*m.args["centre"], 0.0]), *m.args["clear"], own, t)] for t in S]
    return c


def _flip_sheets(self, sheets):
    """Turn some sheets over in place."""
    A = self.state
    pts = np.vstack([f.folded for f in A.faces if f.sheet in sheets]); cx = (pts[:, 0].min() + pts[:, 0].max()) / 2
    R, r = np.diag([-1.0, 1.0]), np.array([2 * cx, 0.0])
    faces = [F.Face(f.sheet, f.poly, R @ f.M, R @ f.t + r) if f.sheet in sheets else f for f in A.faces]
    ab = A.above.copy()
    for i, f in enumerate(faces):
        for j, g in enumerate(faces):
            if f.sheet in sheets and g.sheet in sheets:
                ab[i, j] = -ab[i, j]
    return self._add(Motion("flip", A, F.State(A.outlines, A.segs, faces, ab, A.marks), dict(axis=cx, sheets=sheets)))


def _turn_sheets(self, degrees, sheets):
    A = self.state
    pts = np.vstack([f.folded for f in A.faces if f.sheet in sheets]); c = (pts.min(0) + pts.max(0)) / 2
    a = np.radians(degrees); R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    faces = [F.Face(f.sheet, f.poly, R @ f.M, R @ (f.t - c) + c) if f.sheet in sheets else f for f in A.faces]
    return self._add(Motion("turn", A, F.State(A.outlines, A.segs, faces, A.above, A.marks), dict(angle=degrees, centre=c, sheets=sheets)))


def _tuck_tips(self, mover, under, c, valley):
    """Ninja star: each tip of sheet `mover` folds over the other strip and slides under that strip's flap."""
    A = self.state
    tips = []
    for i, f in enumerate(A.faces):
        if f.sheet == mover:
            for p in f.folded:
                tips.append((round(np.linalg.norm(p - c), 6), tuple(np.round(p, 6))))
    far = sorted(set(tips), key=lambda t: (-t[0], t[1]))[:2]
    for _, p in far:
        p = np.array(p); ax = int(np.argmax(np.abs(p - c))); sg = np.sign(p[ax] - c[ax])
        e = np.zeros(2); e[1 - ax] = 1; q = np.array(c, float); q[ax] += sg * .25
        S = self.state
        inner = p - np.eye(2)[ax] * sg * .06 + (c - p) * np.eye(2)[1 - ax] * .0
        # a point well inside the tip
        tri = [f for f in S.faces if f.sheet == mover and np.abs(f.folded - p).max(1).min() < 1e-6]
        w = np.mean([f.folded.mean(0) for f in tri], 0); w = p + (w - p) * .25
        seeds = [(tuple(np.linalg.solve(S.faces[i].M, w - S.faces[i].t)), mover) for i in S.stack(w)]
        # where the end of the tip lands, the top flap of the other sheet must lie over it
        R, r = F.reflection(q, q + e); land = R @ w + r
        flap = next(i for i in S.stack(land) if S.faces[i].sheet == under)
        fp = tuple(np.linalg.solve(S.faces[flap].M, land - S.faces[flap].t))
        body = [i for i in S.stack(land) if S.faces[i].sheet == under]
        lower = body[len(body) // 2 + 0]
        lp = tuple(np.linalg.solve(S.faces[lower].M, land - S.faces[lower].t))
        self.fold(q - e, q + e, *seeds, valley=valley, between=[(seeds[0][0], mover, fp, under, -1)])


Model.flip_sheets, Model.turn_sheets, Model.tuck_tips = _flip_sheets, _turn_sheets, _tuck_tips


def rotation(deg):
    from math import cos, radians, sin
    R = np.eye(3)
    for ax, d in enumerate((0, 0, 0) if deg is None else deg):
        c, s = cos(radians(d)), sin(radians(d))
        M = [np.array([[1, 0, 0], [0, c, -s], [0, s, c]]), np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]), np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])][ax]
        R = M @ R
    return R


def build(make, budget=0.075):
    """Make a model twice: once to count its layers, once with a layer gap that keeps thick stacks slim."""
    import motion
    motion.T = 0.0052
    F._cells.clear(); F._points.clear()
    m = make()
    top = max(max(mo.B.levels(), default=0) for s in m.steps for mo in s.motions)
    motion.T = min(0.0052, budget / max(1, top))
    m = make(); m.gap = motion.T
    return m


def final_clip(m: Model):
    """The finished model as one frame, before it is stood up."""
    if m.pose is not None:
        q = m.pose
        c = Clip(q["mesh"], [q["X"][-1]], [q["D"]]); c.flex = [q["flex"][-1] if q.get("flex") else ()]; return c
    mesh = Mesh(m.state, m.state)
    return Clip(mesh, [mesh.flat(m.state, mesh.fa)], [mesh.offsets(m.state, mesh.fa)])


# ---- many equal units: fold one, then fan them out into a star

def _quiet(self, fold, where=True):
    """Do folds that nobody has to watch, because another sheet has shown them. where: "fold" keeps them out of
    the short animation alone."""
    n = len(self.steps[-1].motions); fold()
    for m in self.steps[-1].motions[n:]: m.quiet = where
    return self


def _stack(self, order, over):
    """Lay whole sheets on each other: order gives the sheets from the bottom up, over the place of the first one."""
    A = self.state; at = {s: i for i, s in enumerate(order)}; base = next(f for f in A.faces if f.sheet == order[0])
    faces = []
    for f in A.faces:
        d = over[f.sheet]; faces.append(F.Face(f.sheet, f.poly, f.M, f.t - np.asarray(d, float)))
    return self._layered(A, faces, at, Motion("slide", A, None, dict(delta=np.zeros(2), sheets=())))


def _layered(self, A, faces, at, motion):
    ab = np.zeros((len(faces),) * 2, int)
    for i, f in enumerate(faces):
        for j, g in enumerate(faces):
            if f.sheet == g.sheet: ab[i, j] = A.above[i, j]
    for i, j in F.overlap_pairs(faces):
        a, b = at[faces[i].sheet], at[faces[j].sheet]
        if a != b: ab[i, j] = 1 if a > b else -1; ab[j, i] = -ab[i, j]
    F.verify(faces, ab); motion.B = F.State(A.outlines, A.segs, faces, ab, A.marks)
    return self._add(motion)


def _fan(self, order, centre, degrees, clear):
    """Turn each sheet of a pile about one point, the k-th by k times the angle. clear: from where to where, from that point, the sheets
    stop lying on each other."""
    A = self.state; c = np.asarray(centre, float); at = {s: i for i, s in enumerate(order)}; faces = []
    for f in A.faces:
        a = np.radians(degrees * at[f.sheet]); R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
        faces.append(F.Face(f.sheet, f.poly, R @ f.M, R @ (f.t - c) + c))
    return self._layered(A, faces, at, Motion("fan", A, None, dict(centre=c, clear=clear, angles={s: degrees * k for s, k in at.items()})))


PILE = .5      # a glued fan of sheets is pressed flat: its layers lie closer than loose ones


def _own(mesh, A):
    """Layer offsets of each sheet by itself."""
    lev = A.levels(); low = {}
    for f, l in zip(A.faces, lev): low[f.sheet] = min(low.get(f.sheet, 9999), l)
    return np.array([A.faces[k].up * (lev[k] - low[A.faces[k].sheet]) for k in mesh.fa], float)


def _pleat(self, centre, points, lift, clear=None, first=90.0, frames=24):
    """Crease a flat star from its middle, up to every point and down between them. Each slice stays flat and keeps its
    angle, so nothing stretches. lift: how far the points fall back behind the middle, in degrees."""
    A = self.state; c = np.asarray(centre, float); half = np.pi / points; extra = []
    for f in A.faces:
        for k in range(2 * points):
            a = np.radians(first) + k * half; ray = LineString([c, c + 9 * np.array([np.cos(a), np.sin(a)])]).intersection(f.fshape)
            for g in (getattr(ray, "geoms", None) or [ray]):
                if g.length > 1e-6 and g.geom_type == "LineString":
                    p, q = (tuple(np.linalg.solve(f.M, np.array(x) - f.t)) for x in (g.coords[0], g.coords[-1])); extra.append((f.sheet, (p, q)))
    mesh = Mesh(A, A, extra=extra); X0 = mesh.flat(A, mesh.fa); D = mesh.offsets(A, mesh.fa) * (PILE if clear else 1); X = []
    q = X0[:, :2] - c; r = np.hypot(*q.T); u = ((np.arctan2(q[:, 1], q[:, 0]) - np.radians(first)) / half) % (2 * points); k = np.floor(u + 1e-7); u = (u - k) * half
    for i in range(frames + 1):
        al = np.radians(lift) * i / frames; cs = np.cos(half)
        R = np.hypot(np.cos(al) * cs, np.sin(al)); be = np.arctan2(np.sin(al), np.cos(al) * cs) - np.arccos(min(1, cs / R))    # the valleys, so that a slice keeps its angle
        be = al if i == 0 else be
        ray = lambda j: np.stack([np.cos(np.radians(first) + j * half) * np.where(j % 2, np.cos(be), np.cos(al)), np.sin(np.radians(first) + j * half) * np.where(j % 2, np.cos(be), np.cos(al)), -np.where(j % 2, np.sin(be), np.sin(al))], 1)
        P, Q = ray(k), ray(k + 1); X.append(np.c_[np.broadcast_to(c, (len(r), 2)), np.zeros(len(r))] + (r / np.sin(half))[:, None] * (np.sin(half - u)[:, None] * P + np.sin(u)[:, None] * Q))
    from motion import dihedral
    t0 = mesh.angles(A, mesh.fa); target = np.where(np.abs(t0) > 3, t0, np.where(mesh.crease[:, 0] >= 0, dihedral(X[-1], mesh.H)[0], 0))
    L = np.linalg.norm(X[-1][mesh.bars[:, 0]] - X[-1][mesh.bars[:, 1]], axis=1); strain = float(np.abs(L / mesh.L - 1).max())
    if strain > 1e-6: raise F.FoldError(f"the pleats stretch the paper by {strain:.6f}")
    m = Motion("shape", A, A, {}); m.solved = dict(mesh=mesh, X=np.array(X), D=D, target=target, strain=strain,
        flex=[[("tip", np.array([*c, 0.0]), *clear, _own(mesh, A) * T, 1.0)] if clear else []] * (frames + 1)); self.pose = m.solved
    self.steps[-1].motions.append(m); return self


Model.quiet, Model.stack_up, Model._layered, Model.fan, Model.pleat = _quiet, _stack, _layered, _fan, _pleat
