"""Turns two states of the fold engine into moving, thick paper."""
from __future__ import annotations

import numpy as np
import shapely
from shapely.geometry import LineString, Point, Polygon

from fold import EPS, GRID, Face, FoldError, State, ccw, edges_as_segs, key, make_faces, shared_edges

LAG = 38    # degrees that a flap one unit long bends while it moves
T = 0.0065  # distance between layers; the sheet is 2 units wide


def triangulate(poly):
    P = Polygon(poly)
    tris = shapely.constrained_delaunay_triangles(P)
    idx = {key(p): i for i, p in enumerate(poly)}
    out = []
    for t in tris.geoms:
        c = ccw(np.array(t.exterior.coords)[:-1])
        out.append([idx[key(p)] for p in c])
    return out


class Mesh:
    """The sheet cut along every crease of both states; vertices are welded in paper space."""

    def __init__(self, A: State, B: State, extra=(), subdivide=None):
        n = len(A.outlines)
        segs = [list(A.segs[s]) + list(B.segs[s]) for s in range(n)]
        for s, seg in extra:
            segs[s].append(seg)
        self.A, self.B = A, B
        self.V, self.sheet_of, self.F, self.sheet = [], [], [], []
        idx = {}
        def vid(s, p):
            k = (s, key(p))
            if k not in idx:
                idx[k] = len(self.V); self.V.append(np.array(p)); self.sheet_of.append(s)
            return idx[k]
        self.fa, self.fb = [], []
        self.tris, self.tri_face = [], []
        polys = make_faces(A.outlines, segs)
        for s, q in polys:
            pt = Polygon(q).representative_point()
            self.fa.append(next(i for i, f in enumerate(A.faces) if f.sheet == s and f.shape.buffer(1e-9).contains(pt)))
            self.fb.append(next(i for i, f in enumerate(B.faces) if f.sheet == s and f.shape.buffer(1e-9).contains(pt)))
        self.polys = polys
        self.sub = {}
        for f, (s, q) in enumerate(polys):
            if subdivide:
                q, inner, tris = refine(q, subdivide)
            else:
                inner, tris = np.zeros((0, 2)), triangulate(q)
            loop = [vid(s, p) for p in q]
            allv = loop + [vid(s, p) for p in inner]
            self.F.append(loop); self.sheet.append(s)
            for t in tris:
                self.tris.append([allv[i] for i in t]); self.tri_face.append(f)
        self.V = np.array(self.V)
        self.tris = np.array(self.tris); self.tri_face = np.array(self.tri_face)
        self._hinges()

    def _hinges(self):
        by = {}
        for t, tri in enumerate(self.tris):
            for k in range(3):
                i, j, o = tri[k], tri[(k + 1) % 3], tri[(k + 2) % 3]
                by.setdefault(frozenset((i, j)), []).append((t, i, j, o))
        self.bars = np.array([sorted(e) for e in by])
        self.L = np.linalg.norm(self.V[self.bars[:, 0]] - self.V[self.bars[:, 1]], axis=1)
        H, crease = [], []
        for v in by.values():
            if len(v) == 2:
                (t1, i, j, k), (t2, _, _, l) = v
                H.append((i, j, k, l))
                crease.append((self.tri_face[t1], self.tri_face[t2]) if self.tri_face[t1] != self.tri_face[t2] else (-1, -1))
        self.H = np.array(H).reshape(-1, 4); self.crease = np.array(crease).reshape(-1, 2)

    def flat(self, state, faces):
        X = np.zeros((len(self.V), 3)); done = np.zeros(len(self.V), bool)
        for tri, f in zip(self.tris, self.tri_face):
            g = state.faces[faces[f]]
            for v in tri:
                if not done[v]:
                    X[v, :2] = g.at(self.V[v]); done[v] = True
        return X

    def angles(self, state, faces):
        out = np.zeros(len(self.H))
        for h, (f, g) in enumerate(self.crease):
            if f < 0:
                continue
            i, j = faces[f], faces[g]
            if i == j or state.faces[i].up == state.faces[j].up:
                continue
            lower, upper = (i, j) if state.above[j, i] > 0 else (j, i)
            out[h] = np.pi if state.faces[lower].up > 0 else -np.pi
        return out

    def offsets(self, state, faces):
        lev = state.levels()
        return np.array([state.faces[faces[f]].up * lev[faces[f]] * T for f in range(len(self.F))], float)


def refine(q, h):
    """A face with extra points along its rim and inside, for paper that bends."""
    rim = []
    n = len(q)
    for k in range(n):
        a, b = q[k], q[(k + 1) % n]
        m = max(1, int(round(np.linalg.norm(b - a) / h)))
        # the same subdivision from both sides
        for i in range(m):
            rim.append(a + (b - a) * i / m)
    rim = np.array(rim)
    P = Polygon(rim)
    x0, y0, x1, y1 = P.bounds
    pts = []
    row = 0
    y = y0 + h * 0.45
    safe = P.buffer(-0.42 * h)
    while y < y1:
        x = x0 + (h * 0.5 if row % 2 else 0) + h * 0.25
        while x < x1:
            if not safe.is_empty and safe.contains(Point(x, y)):
                pts.append((x, y))
            x += h
        y += h * 0.866; row += 1
    inner = np.array(pts).reshape(-1, 2)
    allp = np.vstack([rim, inner])
    from scipy.spatial import Delaunay
    d = Delaunay(allp)
    tris = []
    grown = P.buffer(1e-7)
    for t in d.simplices:
        c = allp[t]
        area = 0.5 * ((c[1, 0] - c[0, 0]) * (c[2, 1] - c[0, 1]) - (c[2, 0] - c[0, 0]) * (c[1, 1] - c[0, 1]))
        if abs(area) < 1e-9 or not grown.contains(Point(*c.mean(0))):
            continue
        tris.append(list(t if area > 0 else t[::-1]))
    return rim, inner, tris


def dihedral(X, H):
    i, j, k, l = H.T
    e = X[j] - X[i]
    n1 = np.cross(e, X[k] - X[i])
    n2 = np.cross(-e, X[l] - X[j])
    Le = np.linalg.norm(e, axis=1)
    # positive when the front sides (counter-clockwise normals) close on each other
    th = np.arctan2(-np.einsum("ij,ij->i", np.cross(n1, n2), e / Le[:, None]), np.einsum("ij,ij->i", n1, n2))
    return th, n1, n2, e, Le


def dihedral_grad(X, H):
    th, n1, n2, e, Le = dihedral(X, H)
    i, j, k, l = H.T
    a1 = np.maximum(np.einsum("ij,ij->i", n1, n1), 1e-12)[:, None]
    a2 = np.maximum(np.einsum("ij,ij->i", n2, n2), 1e-12)[:, None]
    L = Le[:, None]
    gk = L * n1 / a1
    gl = L * n2 / a2
    ck = (np.einsum("ij,ij->i", X[k] - X[i], e) / Le**2)[:, None]
    cl = (np.einsum("ij,ij->i", X[l] - X[i], e) / Le**2)[:, None]
    gi = -(1 - ck) * gk - (1 - cl) * gl
    gj = -ck * gk - cl * gl
    return th, np.stack([gi, gj, gk, gl], 1)


class Solver:
    """Bars keep their length, creases seek an angle, faces resist bending. Solved step by step from the last pose."""

    def __init__(self, mesh, hold, k_bar=400.0, k_crease=0.6, k_face=2.5, k_hold=60.0, k_damp=0.04):
        self.m, self.hold = mesh, hold
        self.kb, self.kc, self.kf, self.kh, self.kd = k_bar, k_crease, k_face, k_hold, k_damp
        self.is_crease = mesh.crease[:, 0] >= 0
        self.wh = np.where(self.is_crease, self.kc, self.kf)
        a = mesh.V
        i, j = mesh.H[:, 0], mesh.H[:, 1]
        Le = np.linalg.norm(a[i] - a[j], axis=1)
        self.wh = self.wh * np.sqrt(np.clip(Le, 0.05, None))

    def step(self, X, target, iters=14, pulls=(), pressure=0.0, held=None, weights=None):
        m = self.m
        n = len(X)
        import scipy.sparse as sp
        from scipy.sparse.linalg import spsolve
        X0 = X.copy()
        X = X.copy()
        lam = 1e-4
        held = self.hold if held is None else held
        wh = self.wh if weights is None else self.wh * weights

        def parts(X):
            d = X[m.bars[:, 0]] - X[m.bars[:, 1]]
            l = np.linalg.norm(d, axis=1)
            rb = self.kb * (l - m.L)
            th, g = dihedral_grad(X, m.H)
            rh = wh * 2 * np.sin((th - target) / 2)
            return d, l, rb, th, g, rh

        def cost(X):
            d, l, rb, th, g, rh = parts(X)
            c = rb @ rb + rh @ rh + self.kd**2 * np.sum((X - X0) ** 2)
            for v, p, w in held:
                c += w**2 * np.sum((X[v] - p) ** 2)
            for a, b, dist, w in pulls:
                c += w**2 * (np.linalg.norm(X[a] - X[b]) - dist) ** 2
            return c

        c0 = cost(X)
        for _ in range(iters):
            d, l, rb, th, g, rh = parts(X)
            rows, cols, vals, res = [], [], [], []
            r0 = 0
            nb = len(l)
            u = self.kb * d / np.maximum(l, 1e-9)[:, None]
            for ax in range(3):
                rows += [np.arange(nb), np.arange(nb)]; cols += [m.bars[:, 0] * 3 + ax, m.bars[:, 1] * 3 + ax]
                vals += [u[:, ax], -u[:, ax]]
            res.append(rb); r0 += nb
            nh = len(th)
            c = (wh * np.cos((th - target) / 2))
            for q in range(4):
                for ax in range(3):
                    rows.append(r0 + np.arange(nh)); cols.append(m.H[:, q] * 3 + ax); vals.append(c * g[:, q, ax])
            res.append(rh); r0 += nh
            rows.append(r0 + np.arange(3 * n)); cols.append(np.arange(3 * n)); vals.append(np.full(3 * n, self.kd))
            res.append(self.kd * (X - X0).ravel()); r0 += 3 * n
            for v, p, w in held:
                rows.append(r0 + np.arange(3)); cols.append(v * 3 + np.arange(3)); vals.append(np.full(3, float(w)))
                res.append(w * (X[v] - p)); r0 += 3
            for a, b, dist, w in pulls:
                dv = X[a] - X[b]; ln = max(np.linalg.norm(dv), 1e-9)
                rows += [np.full(3, r0)] * 2; cols += [a * 3 + np.arange(3), b * 3 + np.arange(3)]
                vals += [w * dv / ln, -w * dv / ln]
                res.append(np.array([w * (ln - dist)])); r0 += 1
            J = sp.csr_matrix((np.concatenate(vals), (np.concatenate(rows), np.concatenate(cols))), shape=(r0, 3 * n))
            r = np.concatenate(res)
            Hm = (J.T @ J).tocsc()
            gr = J.T @ r
            if pressure:
                tri = m.tris
                nn = np.cross(X[tri[:, 1]] - X[tri[:, 0]], X[tri[:, 2]] - X[tri[:, 0]]) / 6 * pressure
                f = np.zeros_like(X)
                for q in range(3):
                    np.add.at(f, tri[:, q], nn)
                gr = gr - f.ravel()
            ok = False
            for _ in range(8):
                dx = spsolve(Hm + lam * sp.identity(3 * n, format="csc"), -gr).reshape(-1, 3)
                big = np.abs(dx).max()
                if big > 0.15:
                    dx *= 0.15 / big
                c1 = cost(X + dx)
                if c1 < c0 or pressure:
                    X = X + dx; ok = True; lam = max(lam / 4, 1e-6)
                    break
                lam *= 8
            if not ok or (c0 - c1) < 1e-9 * max(c0, 1) and not pressure:
                c0 = min(c0, c1)
                break
            c0 = c1
        return X

    def strain(self, X):
        l = np.linalg.norm(X[self.m.bars[:, 0]] - X[self.m.bars[:, 1]], axis=1)
        return float(np.abs(l / self.m.L - 1).max())


class Clip:
    """Frames of one motion: a mesh, positions per frame and layer offsets per frame."""

    def __init__(self, mesh, X, D, strain=0.0):
        self.mesh, self.X, self.D, self.strain = mesh, np.asarray(X), np.asarray(D), strain
        self.flex = [()] * len(self.X)      # flaps that curl, for each frame; see Skin.pose


def rot_about(p, q, ang):
    """Rotation about the horizontal axis p -> q (z = 0)."""
    p = np.array([*p, 0.0]); d = np.array([*q, 0.0]) - p; d /= np.linalg.norm(d)
    K = np.array([[0, -d[2], d[1]], [d[2], 0, -d[0]], [-d[1], d[0], 0]])
    R = np.eye(3) + np.sin(ang) * K + (1 - np.cos(ang)) * K @ K
    return R, p - R @ p


def clip_simple(A, B, line, valley, S):
    """Rigid: every facet whose place changes turns about the fold line."""
    m = Mesh(A, B)
    XA = m.flat(A, m.fa); XB = m.flat(B, m.fb)
    dA, dB = m.offsets(A, m.fa), m.offsets(B, m.fb)
    moving = np.zeros(len(m.V), bool)
    for tri, f in zip(m.tris, m.tri_face):
        if np.abs(XA[tri] - XB[tri]).max() > 1e-6:
            moving[tri] = True
    a, b = np.asarray(line[0]), np.asarray(line[1])
    probe = XA[moving][:, :2]
    s = np.sign(sum((b - a)[0] * (p - a)[1] - (b - a)[1] * (p - a)[0] for p in probe))
    X, D, flex = [], [], []
    e = np.array([*(b - a), 0.0]) / np.linalg.norm(b - a); side = np.array([-e[1], e[0], 0.0]) * s
    L = max(float(((XA[moving] - [*a, 0]) @ side).max()), 1e-6)
    facets = {f for f, loop in enumerate(m.F) if moving[loop].all()}
    for t in S:
        R, r = rot_about(a, b, (1 if valley else -1) * s * np.pi * t)
        Y = XA.copy(); Y[moving] = XA[moving] @ R.T + r
        X.append(Y); D.append(dA + (dB - dA) * t)
        d = R @ side; lead = (1 if valley else -1) * (np.cross(e, d) @ (R @ [0, 0, 1.0]))     # a moving flap trails behind the hand
        flex.append([(facets, np.array([*a, 0.0]), e, d, L, -lead * LAG * min(L, 1) * np.sin(np.pi * t))] if 0 < t < 1 else ())
    c = Clip(m, X, D); c.flex = flex; return c


def clip_collapse(A, B, S, hold=None, **kw):
    """Everything between two flat states that is not one straight fold. hold: paper points of facets that stay put."""
    m = Mesh(A, B)
    XA, XB = m.flat(A, m.fa), m.flat(B, m.fb)
    tA, tB = m.angles(A, m.fa), m.angles(B, m.fb)
    dA, dB = m.offsets(A, m.fa), m.offsets(B, m.fb)
    held = []
    still = np.zeros(len(m.V), bool)
    for tri, f in zip(m.tris, m.tri_face):
        same_place = np.abs(XA[tri] - XB[tri]).max() < 1e-6
        if hold is None:
            if same_place:
                still[tri] = True
        elif same_place and any(Polygon(m.polys[f][1]).buffer(1e-9).contains(Point(*h)) and m.sheet[f] == s for h, s in hold):
            still[tri] = True
    held = [(v, XA[v], 60.0) for v in np.flatnonzero(still)]
    sol = Solver(m, held, **kw)
    X, D, worst = [], [], 0.0
    fine = max(24, len(S) * 2)
    cur = XA.copy(); poses = [XA]; at = [0.0]
    for q in range(1, fine + 1):
        s = q / fine
        cur = sol.step(cur, tA + (tB - tA) * s)
        poses.append(cur.copy()); at.append(s)
        if s < 0.97:
            worst = max(worst, sol.strain(cur))
    gap = np.abs(poses[-1] - XB).max()
    poses, at = np.array(poses), np.array(at)
    for t in S:
        k = min(int(t * fine), fine - 1); u = t * fine - k
        Y = poses[k] * (1 - u) + poses[k + 1] * u
        w = np.clip((t - 0.7) / 0.3, 0, 1); w = w * w * (3 - 2 * w)
        X.append(Y + (XB - poses[-1]) * w)
        D.append(dA + (dB - dA) * t)
    c = Clip(m, X, D, worst); c.gap = gap
    return c


# ---- thick paper --------------------------------------------------------------------------------------------------

class Skin:
    """Render geometry for a mesh: every facet pulled back from its creases, joined by rounded strips."""

    K = 10          # flat pieces in one bend
    H = 0.07        # longest edge of the drawn paper
    SPRING = 1.6    # how far layers stand apart away from their folds, in layer gaps
    WAVE = 0.0075   # the paper is never quite flat

    def __init__(self, mesh, D=None, X=None, spring=None, wave=None):
        """D, X: layer offsets and points of the clip. A fold round many layers gets a wide bend, a fold round one a tight one."""
        m = self.mesh = mesh
        self.spring = self.SPRING if spring is None else spring; self.wave = self.WAVE if wave is None else wave
        nf = len(m.F)
        # facet neighbours along each rim edge
        rim = {}
        for f, loop in enumerate(m.F):
            for k in range(len(loop)):
                rim.setdefault(frozenset((loop[k], loop[(k + 1) % len(loop)])), []).append((f, k))
        inr = [max(1e-4, Polygon(q).area / Polygon(q).length * 2) for _, q in m.polys]
        ends = np.zeros((1, nf)) if D is None else np.asarray(D)[[0, -1]]
        N = None
        if X is not None:
            first = np.array([m.tris[m.tri_face == f][0] for f in range(nf)])
            N = [np.cross(P[first[:, 1]] - P[first[:, 0]], P[first[:, 2]] - P[first[:, 0]]) for P in np.asarray(X)[[0, -1]]]
        self.w = {}; self.reach = {}
        for e, v in rim.items():
            if len(v) < 2: self.w[e] = self.reach[e] = 0.0; continue
            f, g = v[0][0], v[1][0]
            gap = max(self._gap(d, None if N is None else N[i], f, g) for i, d in enumerate(ends))
            self.w[e] = min(max(0.0032, min(0.010, 0.8 * gap)), 0.33 * inr[f], 0.33 * inr[g])
            # a fold that wraps other folds goes a little past them, so that an inner one never shows through
            self.reach[e] = max(0.001, self.w[e] + min(0.005, 0.22 * gap - 0.0036))
        # vertices: per facet copy of each of its mesh vertices
        self.verts = []   # (tri index, barycentric) + facet
        self.uv, self.vf = [], []
        self.tris = []
        self.index = {}
        face_tris = {}
        for t, f in enumerate(m.tri_face):
            face_tris.setdefault(f, []).append(t)
        for f, loop in enumerate(m.F):
            n = len(loop)
            P = m.V[loop]
            off = {}
            for k in range(n):
                a, b, c = P[k - 1], P[k], P[(k + 1) % n]
                w1 = self.w[frozenset((loop[k - 1], loop[k]))]; w2 = self.w[frozenset((loop[k], loop[(k + 1) % n]))]
                d1 = (b - a) / np.linalg.norm(b - a); d2 = (c - b) / np.linalg.norm(c - b)
                n1, n2 = np.array([-d1[1], d1[0]]), np.array([-d2[1], d2[0]])
                M = np.array([n1, n2]); det = np.linalg.det(M)
                if abs(det) < 0.05:
                    o = (n1 * w1 + n2 * w2) / max(1, abs(n1 @ n2) * 2 if w1 and w2 else 1)
                else:
                    o = np.linalg.solve(M, [w1, w2])
                lim = 3.0 * max(w1, w2)
                L = np.linalg.norm(o)
                off[loop[k]] = b + (o * lim / L if L > lim > 0 else o)
            for v in {x for t in face_tris[f] for x in m.tris[t]}:
                p = off.get(v, m.V[v])
                best, bary = None, None
                for t in face_tris[f]:
                    A = m.V[m.tris[t]]
                    Mx = np.array([A[1] - A[0], A[2] - A[0]]).T
                    if abs(np.linalg.det(Mx)) < 1e-10:
                        continue
                    uv = np.linalg.solve(Mx, p - A[0])
                    bc = np.array([1 - uv.sum(), *uv])
                    if best is None or bc.min() > best:
                        best, bary, tb = bc.min(), bc, t
                self.index[(f, v)] = len(self.verts)
                self.verts.append((m.tris[tb], bary)); self.uv.append(p); self.vf.append(f)
            for t in face_tris[f]:
                self.tris.append([self.index[(f, v)] for v in m.tris[t]])
        self.nv = len(self.verts)
        self.vt = np.array([x[0] for x in self.verts]); self.vb = np.array([x[1] for x in self.verts])
        self.uv = [np.array(u) for u in self.uv]; self.vf = np.array(self.vf)
        # strips
        self.strips = []
        self.quads = []
        self.curve = {}
        for e, v in rim.items():
            if len(v) != 2:
                continue
            (f, k), (g, _) = v
            i, j = m.F[f][k], m.F[f][(k + 1) % len(m.F[f])]
            c0, c1 = self._curve(f, g, i, i, j), self._curve(f, g, j, i, j)
            for q in range(self.K):
                self.quads.append([c0[q + 1], c1[q + 1], c1[q], c0[q]])
        # fill the pinhole where creases meet
        around = {}
        for (f, g, v, _), ids in self.curve.items():
            around.setdefault(v, []).append((f, g, ids))
        self.caps = []; self.fans = []      # a cap closes the corner where creases meet, up to the corner itself
        base = self.nv + len(self.strips)
        for v, items in around.items():
            chain = self._loop(v, items)
            if not chain: continue
            chain, closed = chain
            q = np.array([self.uv[i] for i in chain] + ([] if closed else [m.V[v]]))
            area = np.sum(q[:, 0] * np.roll(q[:, 1], -1) - np.roll(q[:, 0], -1) * q[:, 1])
            if area < 0: chain = chain[::-1]
            c = base + len(self.caps); self.caps.append((v, sorted({x for f, g, _ in items for x in (f, g)}), chain)); self.uv.append(m.V[v])
            self.fans += [[chain[i], chain[(i + 1) % len(chain)], c] for i in range(len(chain) - (0 if closed else 1))]
        self.hinge = [(e, v[0][0], v[1][0]) for e, v in ((tuple(e), v) for e, v in rim.items()) if len(v) == 2]
        self.nc = len(self.strips)
        self.owner = np.r_[self.vf, np.array([x[0] for x in self.strips], int), np.array([c[1][0] for c in self.caps], int)]
        self._refine()

    def _refine(self):
        """Cut every long edge in two until none is longer than H. The fine points are fixed mixtures of the first ones."""
        import scipy.sparse as sp
        tr = [(*t, k) for k, t in enumerate(self.tris)] + [(*c, -1) for c in self.fans]
        T = np.array([t[:3] for t in tr]); own = np.array([0 if t[3] >= 0 else 1 for t in tr]); poly = self.owner[T[:, 0]]
        Q = np.array(self.quads, int).reshape(-1, 4); qf = self.owner[Q[:, 1]] if len(Q) else np.zeros(0, int)
        uv = np.array(self.uv); n0 = len(uv); W = sp.identity(n0, format="csr")
        for _ in range(9):
            E = np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]], Q[:, [0, 1]], Q[:, [2, 3]]]), 1); nt, nq = len(T), len(Q)
            U, inv = np.unique(E, axis=0, return_inverse=True); inv = inv.ravel()
            long = np.linalg.norm(uv[U[:, 0]] - uv[U[:, 1]], axis=1) > self.H
            for _ in range(self.K):     # a bend is cut straight across, so that its pieces stay square
                hit = long[inv[3 * nt:3 * nt + nq]] | long[inv[3 * nt + nq:]]; long[inv[3 * nt:3 * nt + nq][hit]] = True; long[inv[3 * nt + nq:][hit]] = True
            if not long.any(): break
            n = len(uv); new = np.full(len(U), -1); new[long] = n + np.arange(long.sum()); u = U[long]; k = len(u)
            M = sp.csr_matrix((np.full(2 * k, .5), (np.r_[np.arange(k), np.arange(k)], np.r_[u[:, 0], u[:, 1]])), shape=(k, n))
            W = sp.vstack([W, M @ W]).tocsr(); uv = np.vstack([uv, (uv[u[:, 0]] + uv[u[:, 1]]) / 2])
            m3 = new[inv[:3 * nt]].reshape(3, -1).T; mq = new[inv[3 * nt:]].reshape(2, -1); out, o2, p2 = [], [], []
            for (a, b, c), (x, y, z), o, p in zip(T.tolist(), m3.tolist(), own.tolist(), poly.tolist()):
                for _ in range(3):      # turn the triangle until its split edges come first
                    if x >= 0 and (z < 0 or y >= 0): break
                    a, b, c, x, y, z = b, c, a, y, z, x
                if x < 0: t = [(a, b, c)]
                elif y < 0: t = [(a, x, c), (x, b, c)]
                elif z < 0: t = [(x, b, y), (a, x, y), (a, y, c)]
                else: t = [(a, x, z), (x, b, y), (z, y, c), (x, y, z)]
                out += t; o2 += [o] * len(t); p2 += [p] * len(t)
            T, own, poly = np.array(out), np.array(o2), np.array(p2)
            cut = mq[0] >= 0; q, x, y = Q[cut], mq[0][cut], mq[1][cut]
            Q = np.vstack([Q[~cut], np.c_[q[:, 0], x, y, q[:, 3]], np.c_[x, q[:, 1], q[:, 2], y]]); qf = np.r_[qf[~cut], qf[cut], qf[cut]]
        T = np.vstack([T, Q[:, [0, 1, 2]], Q[:, [0, 2, 3]]]); own = np.r_[own, np.ones(2 * len(Q), int)]; poly = np.r_[poly, qf, qf]
        self.W, self.fine, self.bent, self.face_of, self.fuv = W, T, own == 1, poly, uv
        flat = np.zeros(len(uv), bool); flat[T[~self.bent].ravel()] = True
        self.on_facet = flat
        of = np.empty(len(uv), int); of[self.fine.ravel()] = np.repeat(np.array(self.mesh.sheet)[self.face_of], 3); self.sheet_of = of

    @staticmethod
    def _gap(d, N, f, g):
        """How far apart two joined facets lie once the crease between them is closed."""
        same, turned = abs(d[f] - d[g]), abs(d[f] + d[g])
        if N is None: return min(same, turned)
        c = N[f] @ N[g] / max(np.linalg.norm(N[f]) * np.linalg.norm(N[g]), 1e-12)
        return turned if c < -0.9 else same if c > 0.9 else min(same, turned)

    def on_stage(self, P):
        """The points of the sheets near the first one. A model of many equal sheets keeps the others far away until it needs them."""
        c = P[self.sheet_of == 0].mean(0)
        far = [s for s in set(self.mesh.sheet) if np.linalg.norm(P[self.sheet_of == s].mean(0) - c) > 5]
        return ~np.isin(self.sheet_of, far)

    def sheets(self):
        """The sheet that each triangle belongs to."""
        return [self.mesh.sheet[f] for f in self.face_of]

    def _curve(self, f, g, v, i, j):
        k = (f, g, v, frozenset((i, j)))
        for kk, ids in self.curve.items():
            if kk[2] == v and kk[0] == f and kk[1] == g and self._collinear(kk[3], (i, j)):
                return ids
        d = self.mesh.V[j] - self.mesh.V[i]; d = d / np.linalg.norm(d)
        out = np.array([d[1], -d[0]])  # away from facet f (counter-clockwise loop)
        a, b = self.index[(f, v)], self.index[(g, v)]
        ids = [a]
        for q in range(1, self.K):
            ids.append(self.nv + len(self.strips))
            self.strips.append((f, g, a, b, out, q / self.K, self.reach[frozenset((i, j))]))
            u = q / self.K
            self.uv.append(self.uv[a] * (1 - u) + self.uv[b] * u)
        ids.append(b)
        self.curve[k] = ids
        return ids

    def _collinear(self, e, f):
        V = self.mesh.V
        a, b = [V[x] for x in e]; c, d = V[f[0]], V[f[1]]
        u = (b - a) / np.linalg.norm(b - a); w = (d - c) / np.linalg.norm(d - c)
        return abs(u[0] * w[1] - u[1] * w[0]) < 1e-6

    def _loop(self, v, items):
        nxt = {}
        for f, g, ids in items:
            nxt.setdefault(f, []).append((g, ids)); nxt.setdefault(g, []).append((f, ids[::-1]))
        ends = [f for f, x in nxt.items() if len(x) == 1]
        if len(ends) == 2 and len(items) >= 2 and all(len(x) <= 2 for x in nxt.values()):
            # on the rim of the sheet: an open fan
            cur, prev, pts = ends[0], None, []
            for _ in range(len(items)):
                opts = [x for x in nxt[cur] if x[0] != prev]
                if not opts:
                    return None
                g, ids = opts[0]
                pts += ids if not pts else ids[1:]
                prev, cur = cur, g
            return (pts, False) if cur == ends[1] else None
        if any(len(x) != 2 for x in nxt.values()) or len(items) < 3:
            return None
        start = items[0][0]; cur, prev, pts = start, None, []
        for _ in range(len(items)):
            opts = [x for x in nxt[cur] if x[0] != prev] or nxt[cur]
            g, ids = opts[0]
            pts += ids[:-1]; prev, cur = cur, g
        return (pts, True) if cur == start else None

    def pose(self, X, D, flex=()):
        """flex: bends of whole flaps, [(facets, hinge point, hinge direction, flap direction, end of the flap, degrees)]."""
        self.tip = next((f[1:] for f in flex if f[0] == "tip"), None); flex = [f for f in flex if f[0] != "tip"]
        P, E = self._pose(X, D); m = self.mesh; F = self.W @ P
        if self.tip:        # in a fan of sheets, a point far out lies on its own sheet alone, so it does not float at the height of the pile
            c, r0, r1, Do, t = self.tip; w = np.clip((np.linalg.norm(F - c, axis=1) - r0) / (r1 - r0), 0, 1); F = F + (self.W @ self._field(Do - D)) * (t * w * w * (3 - 2 * w))[:, None]
        if self.spring:
            N = self.N0; g = np.full(len(F), 9.0)
            for (i, j), f, h in self.hinge:
                shut = max(0.0, -float(N[f] @ N[h]))
                if shut < .2: continue
                a, b = X[i], X[j]; d = b - a; t = np.clip((F - a) @ d / max(d @ d, 1e-12), 0, 1)
                g = np.minimum(g, np.linalg.norm(F - a - t[:, None] * d, axis=1) / .55 + (1 - shut) * 3)
            g = np.where(g > 8, 0, np.clip(g, 0, 1)); F = F + (self.W @ E) * (self.spring * g * g * (3 - 2 * g))[:, None]
        for facets, a, e, d, L, deg in flex:
            on = np.isin(self.owner, list(facets)).astype(float)
            for q, (f, g, *_) in enumerate(self.strips): on[self.nv + q] = f in facets and g in facets
            for q, (_, fs, _) in enumerate(self.caps): on[self.nv + len(self.strips) + q] = all(f in facets for f in fs)
            mv = self.W @ on > .999; a, e, d = (np.asarray(x, float) for x in (a, e, d)); n = np.cross(e, d); q = F[mv] - a
            s, z, y = np.maximum(q @ d, 0), q @ n, q @ e; k = np.radians(deg) / L
            if abs(k) < 1e-6: continue
            ph = k * s; low = np.minimum(q @ d, 0)
            F[mv] = a + y[:, None] * e + (low + np.sin(ph) / k - z * np.sin(ph))[:, None] * d + ((1 - np.cos(ph)) / k + z * np.cos(ph))[:, None] * n
        if self.wave:
            w = self.wave; x, y, z = F.T
            F = F + w * np.stack([.5 * np.sin(5.1 * y + 3.7 * z + 1.3), .5 * np.sin(4.7 * x - 4.1 * z + .4), np.sin(4.9 * x + 2.3 * y + .9) + .6 * np.sin(-3.1 * x + 6.3 * y + 2.2)], 1)
        return F

    def _field(self, D):
        """What a change of the layer offsets moves, at every first point. Use it after _pose."""
        E = self.N1 * D[self.vf][:, None]; out = [E]
        if self.strips: out.append(np.array([E[a] * (1 - u) + E[b] * u for _, _, a, b, _, u, _ in self.strips]))
        if self.caps: out.append(np.array([E[[self.index[(f, v)] for f in fs]].mean(0) for v, fs, _ in self.caps]))
        return np.vstack(out)

    def _pose(self, X, D):
        m = self.mesh
        tri = m.tris
        n = np.cross(X[tri[:, 1]] - X[tri[:, 0]], X[tri[:, 2]] - X[tri[:, 0]])
        # normal per facet vertex, averaged inside the facet
        nv = len(self.verts)
        N = np.zeros((nv, 3))
        idx = {}
        for t, f in enumerate(m.tri_face):
            for v in tri[t]:
                N[self.index[(f, v)]] += n[t]
        N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
        self.N1 = N; E = N * D[self.vf][:, None]; P = np.einsum("ij,ijk->ik", self.vb, X[self.vt]) + E
        self.N0 = np.zeros((len(m.F), 3))
        for t, f in enumerate(m.tri_face): self.N0[f] += n[t]
        self.N0 /= np.maximum(np.linalg.norm(self.N0, axis=1), 1e-12)[:, None]
        out, Eo = [P], [E]
        if self.strips:
            C = np.zeros((len(self.strips), 3))
            # in-surface direction of the paper vector `out` at each end
            for s, (f, g, a, b, o, u, reach) in enumerate(self.strips):
                ta, tb = self._dir(X, a, o), self._dir(X, b, -o)
                # round at a right angle, a full loop only when the fold is closed
                p0, p3 = P[a], P[b]
                # round where the two ends point at a shared corner, a full loop when the fold is closed
                r, c = p3 - p0, float(ta @ tb)
                dist = np.linalg.norm(r)
                open_, shut = max(0.0, 1 - 2 * c * c), max(0.0, c) ** 2
                ka = kb = 0.39 * dist
                if open_ > 0:
                    sa, sb = (r @ ta - c * (r @ tb)) / (1 - c * c), (c * (r @ ta) - r @ tb) / (1 - c * c)
                    ka += open_ * (1.05 * np.clip(sa, 0.1 * dist, dist) - ka); kb += open_ * (1.05 * np.clip(sb, 0.1 * dist, dist) - kb)
                p1, p2 = p0 + ta * (ka + (reach * 4 / 3 - ka) * shut), p3 + tb * (kb + (reach * 4 / 3 - kb) * shut)
                C[s] = (1 - u) ** 3 * p0 + 3 * (1 - u) ** 2 * u * p1 + 3 * (1 - u) * u**2 * p2 + u**3 * p3
            out.append(C); Eo.append(np.array([E[a] * (1 - u) + E[b] * u for _, _, a, b, _, u, _ in self.strips]))
        if self.caps:
            Q = np.vstack(out); C, G = [], []
            for v, fs, chain in self.caps:
                g = E[[self.index[(f, v)] for f in fs]].mean(0); p = X[v] + g; d = p - Q[chain].mean(0); L = np.linalg.norm(d)
                C.append(p + d * (min(.0035, .4 * L) / max(L, 1e-9))); G.append(g)
            out.append(np.array(C)); Eo.append(np.array(G))
        return np.vstack(out), np.vstack(Eo)

    def _dir(self, X, a, o):
        t = self.vt[a]
        A = self.mesh.V[t]
        Mx = np.array([A[1] - A[0], A[2] - A[0]]).T
        uv = np.linalg.solve(Mx, o)
        d = uv[0] * (X[t[1]] - X[t[0]]) + uv[1] * (X[t[2]] - X[t[0]])
        return d / max(np.linalg.norm(d), 1e-9)

    def solid(self, polys, n):
        """The sheet with its two sides and its cut edge: polygons on 2 * n points, what each is
        (0 front, 1 back, 2 edge) and which polygon it came from."""
        seen = {}
        for i, p in enumerate(polys):
            for a, b in zip(p, p[1:] + p[:1]):
                seen.setdefault((min(a, b), max(a, b)), []).append((a, b, i))
        cut = [e[0] for e in seen.values() if len(e) == 1]
        faces = polys + [[v + n for v in p[::-1]] for p in polys] + [[b, a, a + n, b + n] for a, b, _ in cut]
        side = [0] * len(polys) + [1] * len(polys) + [2] * len(cut)
        return faces, side, [*range(len(polys))] * 2 + [i for _, _, i in cut]

    def normals(self, P):
        """A facet keeps its own direction up to its rim; only the bends turn."""
        def add(T, w=None):
            n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); N = np.zeros_like(P)
            for k in range(3): np.add.at(N, T[:, k], n)
            return N
        N = add(self.fine[~self.bent])
        if self.bent.any(): B = add(self.fine[self.bent]); N = np.where(self.on_facet[:, None], N, B)
        return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]

    def thick(self, P, t):
        """Both sides of the paper."""
        N = self.normals(P); self.last = N
        return np.vstack([P + N * t / 2, P - N * t / 2])

    def polygons(self):
        return self.fine.tolist()
