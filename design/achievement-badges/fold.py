"""An exact flat-folding engine.

A model starts as one or more flat sheets. A step may only fold, unfold, turn or shape the paper. After every flat
step the engine proves three things, or refuses the step:

1. nothing stretches: each facet is moved by an isometry of the plane;
2. nothing tears: two facets that share an edge of the sheet still share it after the step;
3. nothing passes through itself: a layer order exists that satisfies Justin's non-crossing conditions.
"""
from __future__ import annotations

from dataclasses import dataclass, field, replace
from itertools import combinations

import numpy as np
import shapely
from shapely.geometry import LineString, Point, Polygon
from shapely.ops import polygonize

GRID = 1e-8
EPS = 1e-6


class FoldError(Exception):
    pass


_cells = {}
_points = []


def key(p):
    """One number per point of the paper: points closer than 4e-7 are the same point."""
    x, y = float(p[0]), float(p[1])
    cx, cy = int(np.floor(x * 1e4)), int(np.floor(y * 1e4))
    for i in (0, -1, 1):
        for j in (0, -1, 1):
            for k in _cells.get((cx + i, cy + j), ()):
                q = _points[k]
                if abs(q[0] - x) < 4e-7 and abs(q[1] - y) < 4e-7:
                    return k
    _points.append((x, y)); _cells.setdefault((cx, cy), []).append(len(_points) - 1)
    return len(_points) - 1


def canon(p):
    return _points[key(p)]


def reflection(a, b):
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = (b - a) / np.linalg.norm(b - a)
    M = 2 * np.outer(d, d) - np.eye(2)
    return M, a - M @ a


def side(a, b, p):
    a, b, p = np.asarray(a, float), np.asarray(b, float), np.asarray(p, float)
    d = (b - a) / np.linalg.norm(b - a)
    return d[0] * (p[1] - a[1]) - d[1] * (p[0] - a[0])


@dataclass
class Face:
    sheet: int
    poly: np.ndarray  # paper coordinates, counter-clockwise
    M: np.ndarray
    t: np.ndarray

    @property
    def up(self):
        return 1 if np.linalg.det(self.M) > 0 else -1

    def at(self, p):
        return np.asarray(p, float) @ self.M.T + self.t

    @property
    def folded(self):
        return self.at(self.poly)

    @property
    def shape(self):
        if not hasattr(self, "_s"):
            self._s = Polygon(self.poly)
        return self._s

    @property
    def fshape(self):
        if not hasattr(self, "_f"):
            self._f = Polygon(self.folded)
        return self._f

    @property
    def inner(self):
        return np.array(self.shape.representative_point().coords[0])


def ccw(poly):
    a = np.asarray(poly, float)
    x, y = a[:, 0], a[:, 1]
    if np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y) < 0:
        a = a[::-1]
    return a


def make_faces(outlines, segs):
    """Cut each sheet along its folded creases."""
    out = []
    for s, outline in enumerate(outlines):
        ring = LineString(np.vstack([outline, outline[:1]]))
        lines = [ring] + [LineString(x) for x in segs[s]]
        lines = [LineString([canon(c) for c in g.coords]) for g in lines]
        noded = shapely.union_all(lines, grid_size=GRID)
        for p in polygonize(noded):
            ks = [key(c) for c in p.exterior.coords[:-1]]
            ks = [k for i, k in enumerate(ks) if k != ks[i - 1]]
            if len(ks) > 2:
                q = ccw([_points[k] for k in ks])
                if Polygon(q).area > 1e-7:
                    out.append((s, q))
    return out


def shared_edges(faces):
    """[(i, j, a, b)] for facets of one sheet that share the edge a-b (paper coordinates)."""
    by = {}
    for i, f in enumerate(faces):
        n = len(f.poly)
        for k in range(n):
            a, b = f.poly[k], f.poly[(k + 1) % n]
            by.setdefault((f.sheet, frozenset((key(a), key(b)))), []).append((i, a, b))
    out = []
    for v in by.values():
        if len(v) == 2:
            out.append((v[0][0], v[1][0], v[0][1], v[0][2]))
        elif len(v) > 2:
            raise FoldError("an edge with three facets")
    return out


@dataclass
class State:
    outlines: list
    segs: list            # per sheet: folded crease segments, paper coordinates
    faces: list
    above: np.ndarray     # above[i, j] = 1 when facet i lies over facet j, -1 under, 0 when they do not overlap
    marks: list = field(default_factory=list)  # per sheet: every crease pressed into the paper so far

    # ---- queries
    def face_at(self, paper, sheet=0):
        p = Point(*paper)
        for i, f in enumerate(self.faces):
            if f.sheet == sheet and f.shape.buffer(1e-9).contains(p):
                return i
        raise FoldError(f"no facet at paper point {paper}")

    def where(self, paper, sheet=0):
        return self.faces[self.face_at(paper, sheet)].at(paper)

    def stack(self, q):
        """Facets under the folded point q, from the top down."""
        p = Point(*q)
        idx = [i for i, f in enumerate(self.faces) if f.fshape.contains(p)]
        import functools
        return sorted(idx, key=functools.cmp_to_key(lambda i, j: -int(self.above[i, j])))

    def levels(self):
        """Height of each facet. Interlocked flaps (a over b over c over a) have no single height: there the
        smallest overlap gives way, which only moves the picture by a paper's thickness."""
        n = len(self.faces)
        up = {(i, j) for i in range(n) for j in range(n) if self.above[i, j] > 0}
        while True:
            lev, ok = np.zeros(n, int), False
            for _ in range(n + 2):
                new = np.zeros(n, int)
                for i, j in up:
                    new[i] = max(new[i], lev[j] + 1)
                if (new == lev).all():
                    ok = True
                    break
                lev = new
            if ok:
                return lev
            # facets still climbing are on or above a cycle; walk down to find one
            i = int(np.argmax(lev)); seen = []
            while i not in seen:
                seen.append(i)
                i = max((j for a, j in up if a == i), key=lambda j: lev[j])
            ring = seen[seen.index(i):] + [i]
            area = lambda p: overlap(self.faces[p[0]].fshape, self.faces[p[1]].fshape).area
            up.remove(min(zip(ring[:-1], ring[1:]), key=area))

    def bounds(self):
        pts = np.vstack([f.folded for f in self.faces])
        return pts.min(0), pts.max(0)


def overlap(a, b):
    """The common part of two facets. The grid is needed: without it GEOS can answer with a whole facet when two facets
    only share an edge and their corners differ in the last digit, as they do from one platform to another."""
    return shapely.intersection(a, b, grid_size=GRID / 10)


def overlap_pairs(faces):
    n = len(faces)
    boxes = [f.fshape.bounds for f in faces]
    out = {}
    for i, j in combinations(range(n), 2):
        a, b = boxes[i], boxes[j]
        if a[2] < b[0] + EPS or b[2] < a[0] + EPS or a[3] < b[1] + EPS or b[3] < a[1] + EPS:
            continue
        x = overlap(faces[i].fshape, faces[j].fshape)
        if x.area > 1e-6:
            out[(i, j)] = x
    return out


def constraints(faces, pairs):
    """Justin's conditions as (equalities, parities, triples) over facet pairs."""
    edges = []
    for i, j, a, b in shared_edges(faces):
        edges.append((i, j, faces[i].at(a), faces[i].at(b)))
        if np.abs(faces[i].at(a) - faces[j].at(a)).max() > 1e-6 or np.abs(faces[i].at(b) - faces[j].at(b)).max() > 1e-6:
            raise FoldError(f"the paper tears between facets {i} and {j} at {a} {b}")
    shrunk = [f.fshape.buffer(-1e-5) for f in faces]
    has = lambda i, j: (min(i, j), max(i, j)) in pairs
    equal, parity = [], []
    for i, j, p, q in edges:
        folded = faces[i].up != faces[j].up
        line = LineString([p, q])
        for c in range(len(faces)):
            if c in (i, j) or shrunk[c].is_empty:
                continue
            if shrunk[c].intersection(line).length > 1e-4 and has(i, c) and has(j, c):
                equal.append((i, j, c))
    for (i, j, p, q), (k, l, r, s) in combinations(edges, 2):
        if len({i, j, k, l}) < 4:
            continue
        if abs(side(p, q, r)) > 1e-6 or abs(side(p, q, s)) > 1e-6:
            continue
        d = (q - p) / np.linalg.norm(q - p)
        u = sorted([0.0, float((q - p) @ d)])
        v = sorted([float((r - p) @ d), float((s - p) @ d)])
        if min(u[1], v[1]) - max(u[0], v[0]) < 1e-5:
            continue
        f1, f2 = faces[i].up != faces[j].up, faces[k].up != faces[l].up
        if f1 and f2:
            if has(i, k) and has(i, l) and has(j, k) and has(j, l):
                parity.append((i, j, k, l))
        elif f1 != f2:
            if not f1:
                i, j, k, l = k, l, i, j
            for c in (k, l):  # an unfolded sheet runs across the crease of i and j
                if has(i, c) and has(j, c):
                    equal.append((i, j, c))
    near = {}
    for a, b in pairs:
        near.setdefault(a, set()).add(b)
        near.setdefault(b, set()).add(a)
    triples = []
    for (a, b), x in pairs.items():
        for c in near[a] & near[b]:
            if c > b and overlap(x, faces[c].fshape).area > 1e-6:
                triples.append((a, b, c))
    return equal, parity, triples


def verify(faces, above, pairs=None):
    pairs = pairs if pairs is not None else overlap_pairs(faces)
    equal, parity, triples = constraints(faces, pairs)
    for i, j in pairs:
        if above[i, j] == 0:
            raise FoldError(f"facets {i} and {j} overlap without an order")
    for i, j, c in equal:
        if above[i, c] != above[j, c]:
            raise FoldError(f"facet {c} passes through the crease between {i} and {j}")
    for i, j, k, l in parity:
        if above[i, k] * above[i, l] * above[j, k] * above[j, l] < 0:
            raise FoldError(f"creases {i}-{j} and {k}-{l} cross")
    for a, b, c in triples:
        if above[a, b] == above[b, c] == -above[a, c]:
            raise FoldError(f"facets {a}, {b}, {c} form a cycle")
    return len(pairs), len(equal) + len(parity) + len(triples)


def solve_layers(faces, hard=(), soft=()):
    """Find a layer order. hard: [(i, j)] i over j. soft: [(i, j, weight)]."""
    from pysat.examples.rc2 import RC2
    from pysat.formula import WCNF

    pairs = overlap_pairs(faces)
    var = {p: k + 1 for k, p in enumerate(pairs)}
    lit = lambda i, j: var[(i, j)] if i < j else -var[(j, i)]
    has = lambda i, j: (min(i, j), max(i, j)) in var
    equal, parity, triples = constraints(faces, pairs)
    w = WCNF()
    for i, j, c in equal:
        a, b = lit(i, c), lit(j, c)
        w.append([-a, b]); w.append([a, -b])
    for i, j, k, l in parity:
        v = [lit(i, k), lit(i, l), lit(j, k), lit(j, l)]
        for m in range(16):
            signs = [(m >> q) & 1 for q in range(4)]
            if sum(signs) % 2:
                w.append([-x if s else x for x, s in zip(v, signs)])
    for a, b, c in triples:
        x, y, z = lit(a, b), lit(b, c), lit(a, c)
        w.append([-x, -y, z]); w.append([x, y, -z])
    for i, j in hard:
        if not has(i, j):
            raise FoldError(f"hint on facets {i}, {j} that do not overlap")
        w.append([lit(i, j)])
    for i, j, weight in soft:
        if has(i, j):
            w.append([lit(i, j)], weight=weight)
    with RC2(w) as s:
        model = s.compute()
        if model is None:
            raise FoldError("no layer order exists: the paper would pass through itself")
        cost = s.cost
    truth = set(model)
    n = len(faces)
    above = np.zeros((n, n), int)
    for (i, j), v in var.items():
        above[i, j] = 1 if v in truth else -1
        above[j, i] = -above[i, j]
    return above, cost


def propagate(outlines, segs, anchors):
    """Fold flat along every segment, holding anchors[(sheet)] = (paper point, M, t) still."""
    faces = [Face(s, q, np.eye(2), np.zeros(2)) for s, q in make_faces(outlines, segs)]
    adj = {}
    for i, j, a, b in shared_edges(faces):
        adj.setdefault(i, []).append((j, a, b))
        adj.setdefault(j, []).append((i, a, b))
    done = {}
    for s, (pt, M, t) in anchors.items():
        root = next((i for i, f in enumerate(faces) if f.sheet == s and f.shape.contains(Point(*pt))), None)
        if root is None:
            raise FoldError(f"the held point {pt} lies on a crease")
        done[root] = (np.asarray(M, float), np.asarray(t, float))
        todo = [root]
        while todo:
            i = todo.pop()
            M0, t0 = done[i]
            for j, a, b in adj.get(i, []):
                R, r = reflection(a @ M0.T + t0, b @ M0.T + t0)
                M1, t1 = R @ M0, R @ t0 + r
                if j in done:
                    if np.abs(done[j][0] - M1).max() > 1e-5 or np.abs(done[j][1] - t1).max() > 1e-5:
                        raise FoldError(f"these creases do not fold flat around {a} {b}")
                else:
                    done[j] = (M1, t1)
                    todo.append(j)
    if len(done) != len(faces):
        raise FoldError("a facet is not connected to the sheet")
    return [Face(f.sheet, f.poly, *done[i]) for i, f in enumerate(faces)]


def inherit(new, old_faces, old_above, reverse=False):
    """Carry the layer order of old facets to new ones wherever both overlapped before."""
    pairs = overlap_pairs(new)
    kids = []
    for f in new:
        kids.append([k for k, g in enumerate(old_faces)
                     if g.sheet == f.sheet and overlap(g.shape, f.shape).area > 1e-7])
    out = {}
    for (i, j) in pairs:
        votes = set()
        for a in kids[i]:
            for b in kids[j]:
                if a != b and old_above[a, b] != 0:
                    # do the parts of a in i and of b in j overlap?
                    pa = overlap(old_faces[a].shape, new[i].shape)
                    pb = overlap(old_faces[b].shape, new[j].shape)
                    fa = shapely.transform(pa, new[i].at)
                    fb = shapely.transform(pb, new[j].at)
                    if overlap(fa, fb).area > 1e-7:
                        votes.add(int(old_above[a, b]))
        out[(i, j)] = votes
    return pairs, out


def sheet_state(*outlines, place=None):
    outs = [ccw(np.asarray(o, float)) for o in outlines]
    faces = []
    for s, o in enumerate(outs):
        M, t = (np.eye(2), np.zeros(2)) if place is None else place[s]
        faces.append(Face(s, o, np.asarray(M, float), np.asarray(t, float)))
    n = len(faces)
    st = State(outs, [[] for _ in outs], faces, np.zeros((n, n), int), [[] for _ in outs])
    if overlap_pairs(faces):
        raise FoldError("sheets must start side by side")
    return st


def edges_as_segs(faces, nsheets):
    segs = [[] for _ in range(nsheets)]
    for i, j, a, b in shared_edges(faces):
        if faces[i].up != faces[j].up or np.abs(faces[i].M - faces[j].M).max() > 1e-6:
            segs[faces[i].sheet].append((tuple(a), tuple(b)))
    return segs


def add_marks(marks, segs):
    out = []
    for m, s in zip(marks, segs):
        have = {frozenset((key(a), key(b))) for a, b in m}
        out.append(m + [x for x in s if frozenset((key(x[0]), key(x[1]))) not in have])
    return out


def simple_fold(st: State, a, b, seeds, valley=True, between=None, opening=False, dry=False):
    """Fold along the folded-space line a-b. seeds: [(paper point, sheet)] parts that move; what is joined to them moves too.

    valley lands the moving part on top of everything it meets, a mountain fold puts it underneath.
    between=[(paper p, sheet, paper q, sheet, 1|-1)] overrides the landing order for a tuck: facet of p over/under facet of q."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    seedpts = [(np.asarray(p, float), s) for p, s in seeds]
    q0 = st.where(*seedpts[0])
    sign = np.sign(side(a, b, q0))
    if sign == 0:
        raise FoldError("the seed lies on the fold line")
    pieces, parent, moving = [], [], []
    d = (b - a) / np.linalg.norm(b - a)
    far = 50.0
    nrm = np.array([-d[1], d[0]]) * sign
    half = Polygon([a - d * far, a + d * far, a + d * far + nrm * far, a - d * far + nrm * far])
    cut = []
    for i, f in enumerate(st.faces):
        sd = np.array([side(a, b, p) for p in f.folded]) * sign
        if sd.max() <= 1e-6:
            cut.append((f, i, False))
        elif sd.min() >= -1e-6:
            cut.append((f, i, True))
        else:
            Minv = f.M.T
            back = lambda pts, Minv=Minv, f=f: (np.asarray(pts) - f.t) @ Minv.T
            hp = Polygon(back(np.array(half.exterior.coords)[:-1]))
            for part, mv in ((f.shape.intersection(hp), True), (f.shape.difference(hp), False)):
                geoms = [part] if part.geom_type == "Polygon" else list(getattr(part, "geoms", []))
                for g in geoms:
                    if g.geom_type == "Polygon" and g.area > 1e-9:
                        cut.append((Face(f.sheet, ccw(np.array(g.exterior.coords)[:-1]), f.M, f.t), i, mv))
    # node the pieces so that neighbours share whole edges
    segs = [[] for _ in st.outlines]
    for f, _, _ in cut:
        n = len(f.poly)
        for k in range(n):
            segs[f.sheet].append((f.poly[k], f.poly[(k + 1) % n]))
    base = []
    for s, q in make_faces(st.outlines, segs):
        rp = Polygon(q).representative_point()
        f, i, mv = next(x for x in cut if x[0].sheet == s and x[0].shape.buffer(1e-9).contains(rp))
        base.append((Face(s, q, f.M, f.t), i, mv))
    faces = [x[0] for x in base]
    adj = {}
    for i, j, u, v in shared_edges(faces):
        fu, fv = faces[i].at(u), faces[i].at(v)
        if opening and abs(side(a, b, fu)) < 1e-6 and abs(side(a, b, fv)) < 1e-6:
            continue  # a flap opens about an old crease that lies on the fold line
        adj.setdefault(i, []).append(j); adj.setdefault(j, []).append(i)
    moved = set()
    for p, s in seedpts:
        i = next((k for k, f in enumerate(faces) if f.sheet == s and f.shape.buffer(1e-9).contains(Point(*p)) and base[k][2]), None)
        if i is None:
            raise FoldError(f"seed {p} is not on the moving side")
        todo = [i]
        while todo:
            k = todo.pop()
            if k in moved:
                continue
            moved.add(k)
            todo += [m for m in adj.get(k, []) if base[m][2] and m not in moved]
    R, r = reflection(a, b)
    new = [Face(f.sheet, f.poly, R @ f.M, R @ f.t + r) if k in moved else f for k, f in enumerate(faces)]
    n = len(new)
    if dry:  # only what moves: for a part that is lifted and never lies flat
        return State(st.outlines, edges_as_segs(new, len(st.outlines)), new, np.zeros((n, n), int), st.marks)
    ab = np.zeros((n, n), int)
    pairs = overlap_pairs(new)
    for i, j in pairs:
        mi, mj = i in moved, j in moved
        if mi and mj:
            v = -st.above[base[i][1], base[j][1]]
        elif not mi and not mj:
            v = st.above[base[i][1], base[j][1]]
        else:
            v = (1 if valley else -1) * (1 if mi else -1)
        ab[i, j], ab[j, i] = v, -v
    if between:
        # re-solve with the tuck as a hard rule and everything else as it would land
        find = lambda p, s: next(k for k, f in enumerate(new) if f.sheet == s and f.shape.buffer(1e-9).contains(Point(*p)))
        hard = []
        for p, s, q, s2, o in between:
            i, j = find(p, s), find(q, s2)
            hard.append((i, j) if o > 0 else (j, i))
        soft = []
        for i, j in pairs:
            same = (i in moved) == (j in moved)
            soft.append((i, j, 20 if same else 1) if ab[i, j] > 0 else (j, i, 20 if same else 1))
        ab, _ = solve_layers(new, hard, soft)
    return finish(st, new, ab, pieces=(faces, new, moved, (a, b), valley))


def finish(st, new, ab, pieces=None):
    """Merge pieces that no fold separates any more, verify, and return the next state."""
    segs = edges_as_segs(new, len(st.outlines))
    anchors = {}
    for f in new:
        anchors.setdefault(f.sheet, None)
    merged = []
    for s, q in make_faces(st.outlines, segs):
        P = Polygon(q)
        src = [k for k, f in enumerate(new) if f.sheet == s and P.buffer(1e-9).contains(Point(*f.inner))]
        merged.append((Face(s, q, new[src[0]].M, new[src[0]].t), src))
    faces = [m[0] for m in merged]
    n = len(faces)
    above = np.zeros((n, n), int)
    pairs = overlap_pairs(faces)
    for i, j in pairs:
        votes = {int(ab[x, y]) for x in merged[i][1] for y in merged[j][1]} - {0}
        if len(votes) != 1:
            raise FoldError(f"facets {i} and {j} would pass through each other")
        v = votes.pop()
        above[i, j], above[j, i] = v, -v
    counts = verify(faces, above, pairs)
    out = State(st.outlines, segs, faces, above, add_marks(st.marks, segs))
    out.checked = counts
    return out


def refold(st: State, on=(), off=(), hold=None, hints=(), sheet=0, keep_order=True, segs=None, mv=(), top=(), bottom=()):
    """Collapse to the crease set (old - off + on), holding the paper point `hold` still.

    hints: [(paper p, paper q)] p must end up over q (optionally (p, sheet, q, sheet))."""
    if segs is None:
        cur = [list(x) for x in st.segs]
        node = shapely.union_all([LineString(x) for x in cur[sheet]] + [LineString(x) for x in on], grid_size=GRID) if (cur[sheet] or on) else None
        parts = [] if node is None else (list(node.geoms) if hasattr(node, "geoms") else [node])
        # cut again at the ends of the "off" segments
        offs = [LineString(x) for x in off]
        if offs:
            node = shapely.union_all(parts + offs, grid_size=GRID)
            parts = list(node.geoms) if hasattr(node, "geoms") else [node]
        old = [LineString(x) for x in cur[sheet]]
        ons = [LineString(x) for x in on]
        keep = []
        for g in parts:
            c = np.array(g.coords)
            for u, v in zip(c[:-1], c[1:]):
                m = Point(*((u + v) / 2))
                is_off = any(o.distance(m) < 1e-6 for o in offs)
                is_on = any(o.distance(m) < 1e-6 for o in ons)
                was = any(o.distance(m) < 1e-6 for o in old)
                if is_on or (was and not is_off):
                    keep.append((tuple(u), tuple(v)))
        cur[sheet] = keep
        segs = cur
    anchors = {}
    for s in range(len(st.outlines)):
        if s == sheet and hold is not None:
            f = st.faces[st.face_at(hold, s)]
            anchors[s] = (np.asarray(hold, float), f.M, f.t)
        else:
            f = next(f for f in st.faces if f.sheet == s)
            anchors[s] = (f.inner, f.M, f.t)
    faces = propagate(st.outlines, segs, anchors)
    find = lambda p, s: next(k for k, f in enumerate(faces) if f.sheet == s and f.shape.buffer(1e-9).contains(Point(*p)))
    hard = []
    for h in hints:
        p, s1, q, s2 = h if len(h) == 4 else (h[0], sheet, h[1], sheet)
        hard.append((find(p, s1), find(q, s2)))
    # top / bottom: paper points whose facet must end up over / under everything it meets there
    for pts, sgn in ((top, 1), (bottom, -1)):
        for p in pts:
            i = find(p, sheet); q = Point(*faces[i].at(p))
            for j, g in enumerate(faces):
                if j != i and g.fshape.buffer(-1e-6).contains(q):
                    hard.append((i, j) if sgn > 0 else (j, i))
    # mv: [(paper a, paper b, 'v' | 'm')], the crease direction seen from the front of the sheet
    lines = [(LineString([a, b]).buffer(1e-6), d) for a, b, d in mv]
    used = set()
    for i, j, a, b in shared_edges(faces):
        if faces[i].sheet != sheet or faces[i].up == faces[j].up:
            continue
        for k, (ln, d) in enumerate(lines):
            if ln.contains(LineString([a, b])):
                used.add(k)
                down, up = (i, j) if faces[i].up < 0 else (j, i)
                hard.append((down, up) if d == "v" else (up, down))
    if len(used) != len(lines):
        raise FoldError(f"mv names a crease that is not folded: {[mv[k] for k in range(len(lines)) if k not in used]}")
    soft = []
    if keep_order:
        pairs, votes = inherit(faces, st.faces, st.above)
        for (i, j), v in votes.items():
            if len(v) == 1:
                o = v.pop()
                soft.append((i, j, 3) if o > 0 else (j, i, 3))
    above, cost = solve_layers(faces, hard, soft)
    counts = verify(faces, above)
    out = State(st.outlines, edges_as_segs(faces, len(st.outlines)), faces, above, None)
    out.marks = add_marks(st.marks, out.segs)
    out.checked = counts
    return out


def flip(st: State, axis=None):
    lo, hi = st.bounds()
    cx = (lo[0] + hi[0]) / 2 if axis is None else axis
    R, r = np.diag([-1.0, 1.0]), np.array([2 * cx, 0.0])
    faces = [Face(f.sheet, f.poly, R @ f.M, R @ f.t + r) for f in st.faces]
    return State(st.outlines, st.segs, faces, -st.above, st.marks), cx


def turn(st: State, degrees, centre=None):
    lo, hi = st.bounds()
    c = (lo + hi) / 2 if centre is None else np.asarray(centre, float)
    a = np.radians(degrees)
    R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    faces = [Face(f.sheet, f.poly, R @ f.M, R @ (f.t - c) + c) for f in st.faces]
    return State(st.outlines, st.segs, faces, st.above, st.marks), c


def shift(st: State, delta, sheets=None):
    delta = np.asarray(delta, float)
    faces = [Face(f.sheet, f.poly, f.M, f.t + (delta if sheets is None or f.sheet in sheets else 0)) for f in st.faces]
    return State(st.outlines, st.segs, faces, st.above, st.marks)


def fold_angles(st: State):
    """{edge key: signed fold angle}: +pi where the front sides meet (valley seen from the front), -pi mountain."""
    out = {}
    for i, j, a, b in shared_edges(st.faces):
        if st.faces[i].up == st.faces[j].up:
            continue
        lower, upper = (i, j) if st.above[j, i] > 0 else (j, i)
        out[(st.faces[i].sheet, frozenset((key(a), key(b))))] = np.pi if st.faces[lower].up > 0 else -np.pi
    return out
