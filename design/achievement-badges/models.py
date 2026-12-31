import numpy as np
import fold as F
from model import Model, SQUARE
R2 = np.sqrt(2.0)
MODELS = {}
def model(f):
    MODELS[f.__name__.replace("_", "-")] = f
    return f

LEVELS = {}      # level marks: a finished picture each, no guide
def level(f):
    LEVELS[f.__name__.replace("_", "-")] = f
    return f

def new(key, title, pigment, turn=0, up="cream", **kw):
    """up: which side faces you at the start."""
    col = [("cream", pigment)] if up == "cream" else [(pigment, "cream")]
    m = Model(key, title, colours=kw.pop("colours", col), **kw)
    if turn:
        m.state = m.start = F.turn(m.state, turn)[0]
    return m

@model
def first_meal():
    m = new("first-meal", "Paper cup", "clay", 45, stand=(90, 0, 0), badge=(28, 25))
    m.step("Lay the sheet with a corner towards you, coloured side down. Fold the bottom corner up to the top.")
    m.fold((-2, 0), (2, 0), (-.9, -.9))
    P = R2 * np.array([R2 - 1, 2 - R2]); A = R2 * np.array([-1, 0.])
    mid, d = (P + A) / 2, (P - A); n = np.array([-d[1], d[0]])
    L = (mid - n, mid + n); Rr = (L[0] * [-1, 1], L[1] * [-1, 1])
    m.step("Fold the left corner across to the right edge. Its upper edge ends up level.")
    m.fold_top(*L, (-1.2, .05), 2)
    m.step("Fold the right corner across to the left edge in the same way.")
    m.fold_top(*Rr, (1.2, .05), 2)
    y = R2 * (2 - R2)
    m.step("Fold the front corner at the top down over the flaps.")
    m.fold_top((-1, y), (1, y), (0, 1.3), 1)
    m.step("Fold the other corner down behind.")
    m.fold_top((-1, y), (1, y), (0, 1.3), 1, valley=False)
    m.step("Squeeze the sides to open the cup.", view=(35, 20))
    lo, hi = m.pt((0, .001), 0), None
    from shapely.ops import unary_union
    body = unary_union([f.fshape for f in m.state.faces])
    x0, y0, x1, y1 = body.bounds
    def width(yy):
        from shapely.geometry import LineString
        c = body.intersection(LineString([(-9, yy), (9, yy)])).bounds
        return max(1e-3, (c[2] - c[0]) / 2), (c[2] + c[0]) / 2
    def open_(p, level, s):
        yy = min(max(p[1], y0 + 1e-4), y1 - 1e-4); w, c = width(yy); t = .85 * s * ((yy - y0) / (y1 - y0)) ** .8 + 1e-6
        k = min(1, max(-1, (p[0] - c) / w)); side = 1 if level >= 1.5 else -1
        return np.array([c + w * np.sin(t * k) / t, p[1], side * w * (np.cos(t * k) - np.cos(t)) / t])
    m.shape(subdivide=.1, aim=open_, frames=24)
    return m

A4 = [(-1, -R2 / 2), (1, -R2 / 2), (1, R2 / 2), (-1, R2 / 2)]
A4P = [(-R2 / 2, -1), (R2 / 2, -1), (R2 / 2, 1), (-R2 / 2, 1)]
h = R2 / 2
OUT = .62     # where the points of the gold star turn out

WING, CURL = 60, 36      # how far a lifted wing turns, and how much it curls towards its tip, in degrees
t22 = R2 - 1   # tan 22.5

@model
def chefs_shelf():
    m = new("chefs-shelf", "Cook's paper hat", "bronze", outlines=[A4P], paper="one A4 or letter sheet")
    m.step("Coloured side down, fold the top edge down to the bottom edge.")
    m.fold((-2, 0), (2, 0), (0, .5))
    m.step("Fold both top corners down so that they meet on the middle line.")
    m.fold_top((0, 0), (-h, -h), (-.65, -.02), 2); m.fold_top((0, 0), (h, -h), (.65, -.02), 2)
    m.step("Fold the front layer of the bottom strip up.")
    m.fold_top((-1, -h), (1, -h), (.1, -.9), 1)
    m.step("Turn over and fold the other strip up.")
    m.flip(); m.fold_top((-1, -h), (1, -h), (.1, -.9), 1)
    m.step("Open the hat from below, so that it stands round.", view=(56, -10))
    m.relief(("bow", (0, -2), (0, 2), 2, 40))
    return m

@model
def three_day_runner():
    m = new("three-day-runner", "Paper dart", "verdigris", outlines=[A4P], paper="one A4 or letter sheet", stand=(0, -90, 0), badge=(34, 150))
    m.step("Coloured side down, fold in half lengthways and unfold.")
    m.crease((0, -2), (0, 2), (.4, 0))
    m.step("Fold both top corners to the middle line.")
    m.fold((0, 1), (h, 1 - h), (.7, .95)); m.fold((0, 1), (-h, 1 - h), (-.7, .95))
    m.step("Fold both slanted edges to the middle line.")
    m.fold((0, 1), (t22, 0), (.65, .2)); m.fold((0, 1), (-t22, 0), (-.65, .2))
    m.step("Fold in half, away from you.")
    m.fold((0, -2), (0, 2), (.05, 0), valley=False)
    m.step("Fold the wings down, one to each side, a finger's width from the fold. Lift them level.")
    x = -.16; q = (-.2, .3)
    front, back = m.half(q, 4)
    m.bend(((x, 0), (x, 1), front, 88), ((x, 0), (x, 1), back, -88))
    return m

@model
def one_week_warrior():
    q = R2
    m = new("one-week-warrior", "Samurai helmet", "verdigris", 45)
    m.step("Coloured side down, fold the top corner down to the bottom corner.")
    m.fold((-2, 0), (2, 0), (.9, .9))
    m.step("Fold the left and right corners down to the bottom corner.")
    m.fold_top((0, 0), (-1, -1), (-1.2, -.02), 2); m.fold_top((0, 0), (1, -1), (1.2, -.02), 2)
    m.step("Fold both loose tips up to the top.")
    m.fold_top((-1, -h), (1, -h), (-.05, -1.2), 2); m.fold_top((-1, -h), (1, -h), (.05, -1.2), 2)
    m.step("Fold the tips out to the sides. These are the horns.")
    m.fold_top((0, -h), (-t22, 1 - h), (-.02, -.1), 2); m.fold_top((0, -h), (t22, 1 - h), (.02, -.1), 2)
    m.step("Fold the front corner up, a little below the horns.")
    m.fold_top((-1, -.92), (1, -.92), (0, -1.2), 1)
    m.step("Fold the same layer up once more along the bottom of the horns.")
    m.fold_top((-1, -h), (1, -h), (0, -.8), 2)
    m.step("Fold the last corner up behind.")
    m.fold_top((-1, -h), (1, -h), (0, -1.2), 1, valley=False)
    m.step("Open the helmet from below, so that it stands round. Bend the horns towards you.", view=(54, -8))
    m.relief(("flap", (0, -h), (-t22, 1 - h), (-.35, -.34), 2, 16, 26), ("flap", (0, -h), (t22, 1 - h), (.35, -.34), 2, 16, 26), ("bow", (0, -2), (0, 2), 2, 38))
    return m

@model
def reactions():
    q = R2
    m = new("reactions", "Heart", "clay", 45, up="cream")
    m.step("Coloured side down, fold the top corner to the middle.")
    m.fold((-2, q / 2), (2, q / 2), (.95, .95))
    m.step("Fold the bottom corner up to the top edge.")
    m.fold((-2, -q / 4), (2, -q / 4), (-.95, -.95))
    m.step("Fold the right half of the bottom edge up along the middle line, then the left half.")
    m.fold_top((0, -q / 4), (1, 1 - q / 4), (.6, -.3), 9); m.fold_top((0, -q / 4), (-1, 1 - q / 4), (-.6, -.3), 9)
    m.step("Turn over. Fold the two tips down and the two outer corners in, to round the heart.")
    m.flip()
    y = .63 * q; X = 5 / 8 * q
    for s in (1, -1):
        m.fold_top((-2, y), (2, y), (s * .25 * q, .7 * q), 9)
    for s in (1, -1):
        m.fold_top((s * .5 * q, -2), (s * .56 * q, 2), (s * .61 * q, .375 * q), 9)
    m.step("Turn back to the smooth side.")
    m.flip()
    m.step("Bend the heart a little along the middle line.", view=(66, -10))
    c = m.middle()[0]; m.relief(("bow", (c[0], -2), (c[0], 2), 15, 22))
    return m

@model
def first_follower():
    q = R2
    m = new("first-follower", "Puppy", "bronze", 45, badge=(74, -10), stand=None)
    m.step("Coloured side down, fold the top corner down to the bottom corner.")
    m.fold((-2, 0), (2, 0), (.9, .9))
    m.step("Fold the left and right corners down. These are the ears.")
    e = .40 * q; k = np.array([np.cos(np.radians(43)), -np.sin(np.radians(43))])
    m.fold_top((-e, 0), (-e - k[0], k[1]), (-1.2, -.02), 2); m.fold_top((e, 0), (e + k[0], k[1]), (1.2, -.02), 2)
    m.step("Fold the tip of the front layer up. This is the muzzle.")
    y = -.72 * q; top = 2 * y + q
    m.fold_top((-1, y), (1, y), (0, -.95 * q), 1)
    m.step("Fold the end of the muzzle back down a little. This is the nose.")
    m.fold_top((-1, top - .15), (1, top - .15), (0, top - .05), 1)
    m.step("Fold the last corner behind.")
    m.fold_top((-1, y), (1, y), (0, -.9 * q), 1, valley=False)
    m.step("Lift the ears a little and bend the head along the middle. Then draw two eyes and colour the nose.", view=(70, -10))
    for x in (-.25, .25): m.draw((x, -.34 * q), .066)
    m.draw((0, top - .19), .2)
    ear = lambda s: m.half((s * (e + .10), -.30), 2)[0]
    m.bend(((-e, 0), (-e - k[0], k[1]), ear(-1), 26, 24), ((e, 0), (e + k[0], k[1]), ear(1), 26, 24),
           ((0, -2), (0, 2), m.half((-.3, -.5), 99)[0] + ear(-1), -15), ((0, -2), (0, 2), m.half((.3, -.5), 99)[0] + ear(1), -15))
    return m

@model
def ten_shares():
    m = new("ten-shares", "Paper banger", "bronze", stand=(0, 0, 20), badge=(66, 0), outlines=[A4], paper="one A4 or letter sheet, thin paper is loudest")
    m.step("Coloured side down, fold in half lengthways and unfold.")
    m.crease((-2, 0), (2, 0), (0, .5))
    m.step("Fold all four corners to the middle line.")
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.fold((sx, 0), (sx * (1 - h), sy * h), (sx * .95, sy * .68))
    m.step("Fold in half along the middle line.")
    m.fold((-2, 0), (2, 0), (0, -.5))
    m.step("Fold in half from side to side and unfold.")
    m.crease((0, -2), (0, 2), (.2, .3), (.2, -.3))
    m.step("Fold both points down along the middle line.")
    a = h
    m.fold_top((0, a), (-1, a - 1), (-.9, .02), 9); m.fold_top((0, a), (1, a - 1), (.9, .02), 9)
    m.step("Fold in half away from you. Hold the two points and swing it down hard.")
    m.fold_top((0, -2), (0, 2), (.2, .3), 9, valley=False)
    m.step("Let it spring open a little.", view=(60, 0))
    q = m.middle()[0] + (0, .1); m.relief(("flap", (0, -2), (0, 2), q, len(m.state.stack(q)) // 2, 38, -14))
    return m

@model
def template_ten():
    q = R2
    m = new("template-ten", "Envelope", "verdigris", 45)
    m.step("Coloured side down, fold the left and right corners to the middle.")
    m.fold((-q / 2, -2), (-q / 2, 2), (-.95, .95)); m.fold((q / 2, -2), (q / 2, 2), (.95, -.95))
    m.step("Fold the bottom corner up, a little past the middle.")
    m.fold_top((-2, -.42 * q), (2, -.42 * q), (.02, -.9 * q), 1)
    m.step("Fold the top corner down for the flap. A card with your program fits inside.")
    m.fold_top((-2, .37 * q), (2, .37 * q), (.02, .9 * q), 1)
    m.step("Lift the flap a little.", view=(60, -8))
    m.relief(("flap", (-2, .37 * q), (2, .37 * q), (.02, .3 * q), 1, 18, 14), ("bow", (0, -2), (0, 2), 3, 14))
    return m

@model
def getting_started():
    m = new("getting-started", "Masu box", "clay", 45, badge=(38, 35))
    e = .95
    m.step("Coloured side down, fold all four corners to the middle.")
    m.fold((-2, h), (2, h), (e, e)); m.fold((-2, -h), (2, -h), (-e, -e))
    m.fold((h, -2), (h, 2), (e, -e)); m.fold((-h, -2), (-h, 2), (-e, e))
    m.step("Fold each side to the middle and unfold. Do it for all four sides.")
    a = h / 2
    for A, B, q in (((-2, a), (2, a), (.1, .6)), ((-2, -a), (2, -a), (.1, -.6)), ((a, -2), (a, 2), (.6, .1)), ((-a, -2), (-a, 2), (-.6, .1))):
        m.fold_top(A, B, q, 9, back=True)
    m.step("Open the left and right corners out flat.")
    m.fold((h, -2), (h, 2), (e, -e), opening=True); m.fold((-h, -2), (-h, 2), (-e, e), opening=True)
    P = lambda x, y: tuple(np.array([x, y]) @ np.array([[h, h], [-h, h]]).T)   # table to paper
    four = [(sx, sy) for sx in (1, -1) for sy in (1, -1)]
    seg = lambda x0, y0, x1, y1, d: (P(x0, y0), P(x1, y1), d); g = 1.5 * h
    cr = [seg(sx * a, sy * a, sx * h, sy * h, 0) for sx, sy in four]            # gussets
    cr += [seg(sx * a, sy * a, sx * g, sy * a, 0) for sx, sy in four]           # beside the end walls
    cr += [seg(sx * a, -h, sx * a, h, 0) for sx in (1, -1)]                      # foot of the end walls
    cr += [seg(sx * a, h * sy, sx * a, g * sy, 0) for sx, sy in four]
    cr += [seg(sx * h, -h, sx * h, h, 0) for sx in (1, -1)]                      # rim of the end walls
    cr += [seg(sx * g, -a, sx * g, a, 0) for sx in (1, -1)]
    cr += [seg(-h, sy * a, h, sy * a, 0) for sy in (1, -1)] + [seg(-a, sy * g, a, sy * g, 0) for sy in (1, -1)]
    ex = [(p, q) for p, q, _ in cr]
    m.step("Stand the two long sides up.", view=(48, 25))
    foot = [seg(-g, sy * a, g, sy * a, 90) for sy in (1, -1)] + [seg(-a, sy * g, a, sy * g, -90) for sy in (1, -1)]
    m.shape(angles=foot, extra=ex, hold=[(0, 0)])
    m.step("Lift one end. The corners fold in by themselves. Fold the point over the wall and down to the middle.", view=(48, 25))
    def end(sx):
        A = [seg(sx * a, sy * a, sx * h, sy * h, -180) for sy in (1, -1)] + [seg(sx * a, sy * a, sx * g, sy * a, 180) for sy in (1, -1)]
        A += [seg(sx * a, -a, sx * a, a, 90)] + [seg(sx * a, sy * a, sx * a, sy * h, 90) for sy in (1, -1)] + [seg(sx * a, sy * h, sx * a, sy * g, -90) for sy in (1, -1)]
        B = [seg(sx * h, -a, sx * h, a, 180)] + [seg(sx * h, sy * a, sx * h, sy * h, -180) for sy in (1, -1)] + [seg(sx * g, -a, sx * g, a, -90)]
        return A, B
    for sx in (1, -1):
        if sx < 0: m.step("Do the same at the other end.", view=(48, 25))
        A, B = end(sx)
        m.shape(angles=A, hold=[(0, 0)], frames=30, goal=(0.01, 0.02))
        m.shape(angles=B, hold=[(0, 0)], frames=30, goal=(0.01, 0.02))
    return m

def _creases(m, *items):
    """Fold and unfold on a flat sheet. items: (paper a, paper b, paper point that moves, valley)."""
    for a, b, p, v in items:
        m.fold(m.at(a), m.at(b), p, valley=v, back=True)

def _square_base(m):
    m.step("Coloured side down, fold in half edge to edge and unfold. Do it both ways.")
    _creases(m, ((-1, 0), (1, 0), (.1, .9), True), ((0, -1), (0, 1), (.9, .1), True))
    m.step("Fold in half behind, corner to corner, along the level line. Unfold.")
    _creases(m, ((-1, -1), (1, 1), (.9, -.8), False))
    m.step("Bring the four corners together at the bottom along these creases. The sheet lies flat as a small square.")
    _prelim(m)

def _triangle_base(m, o=(0, 0), r=1.0, name="the sheet"):
    P = lambda x, y: (o[0] + r * x, o[1] + r * y)
    if r == 1.0: m.step("Coloured side down, fold in half corner to corner and unfold. Do it both ways.")
    else: m.step("Coloured side down, fold each top corner over to the opposite edge and unfold.")
    _creases(m, (P(-1, -1), P(1, 1), P(-.9, .95), True), (P(-1, 1), P(1, -1), P(.9, .95), True))
    m.step("Fold in half behind, top edge to bottom edge, and unfold." if r == 1.0 else "Fold the top edge behind, along a level line where the two creases cross. Unfold.")
    _creases(m, (P(-1, 0), P(1, 0), P(.1, .9), False))
    m.step("Push the two sides in along these creases and bring the top edge down. " + ("The sheet" if r == 1.0 else "The top half") + " lies flat as a triangle.")
    w = _waterbomb(m, o, r)
    m.collapse(on=w["on"], mv=w["mv"], hold=(.05, -.7))

def _petal_creases(m, sx, k=2 - R2):
    """The three creases that a petal fold needs: two on the front layers, one through everything."""
    c, E, G, O = m.at((sx, -sx)), m.at((sx * k, 0)), m.at((0, -sx * k)), m.at((0, 0))
    mid = (c + O) / 2
    for e in (E, G):
        side = e - mid; side = side - (O - c) * (side @ (O - c)) / ((O - c) @ (O - c))
        q = c + (O - c) * .30 + side / np.linalg.norm(side) * np.linalg.norm(O - c) * .24
        m.fold_top(c, e, q, 2, back=True)
    m.fold_top(E, G, O + (c - O) * .05, 99, back=True)

def _prelim(m, hold=(-.5, .6)):
    """Square base from a sheet whose front is the inside. The diagonal (-1,-1)-(1,1) folds back."""
    return m.collapse(on=[((-1, 0), (1, 0)), ((0, -1), (0, 1)), ((-1, -1), (1, 1))], hold=hold,
                      mv=[((-1, 0), (1, 0), "v"), ((0, -1), (0, 1), "v"), ((-1, -1), (1, 1), "m")])

def _petal(m, sx, k=2 - R2, **kw):
    """Petal fold of the flap whose corner is (sx, -sx)."""
    c = (sx, -sx); E, G = (sx * k, 0), (0, -sx * k); a, b = (sx, sx), (-sx, -sx)
    return m.collapse(on=[(c, E), (c, G), (a, E), (b, G), (E, G)], off=[(E, (sx, 0)), (G, (0, -sx))], hold=(sx * .1, -sx * .1),
                      mv=[(c, E, "v"), (c, G, "v"), (a, E, "v"), (b, G, "v"), (E, G, "m")], **kw)

@model
def quarter_year_habit():
    m = new("quarter-year-habit", "Crane", "gold", 135, stand=(90, 0, 0), badge=(31, 34))
    _square_base(m)
    m.step("Front layers only: fold the two lower edges to the middle line and unfold. Then fold the top point down and unfold.")
    _petal_creases(m, 1)
    m.step("Lift the front corner all the way up along these creases. The sides come in to the middle and it lies flat as a long diamond.")
    _petal(m, 1)
    m.step("Turn over. Make the same three creases on this side.")
    m.flip(); _petal_creases(m, -1)
    m.step("Lift this corner up in the same way.")
    _petal(m, -1)
    cx = m.at((0, 0))[0]; D = m.at((1, 1)); H = abs(m.at((2 - R2, 0))[0] - cx)
    m.step("Fold the two lower edges of the front layer to the middle line. The slit points down.")
    def narrow():
        for s in (-1, 1):
            m.fold_top(D, D + np.array([s * np.tan(np.pi / 16), 1]), (cx + s * .32, D[1] + .85), 1)
    narrow()
    m.step("Turn over and fold the edges in on the other side too.")
    m.flip(); cx = m.at((0, 0))[0]; D = m.at((1, 1)); narrow()
    O = m.at((0, 0))
    m.step("Fold each lower point up at a slant and unfold. Press hard, there are many layers.")
    V = O + np.array([0, -.52])
    for s in (-1, 1):
        m.fold_top(V, V + (s, .36), (cx + s * .06, D[1] + .5), 99, back=True)
    m.step("Push each point up between the front and back layers, along the crease you just made. One becomes the neck and one the tail.")
    for s in (-1, 1):
        p = m.pt((cx + s * .03, D[1] + .35)); sg = np.sign(p[0] + p[1])
        m.reverse(V, V + (s, .36), (.985 * sg, .985 * sg), between=[])
    tip = (-.985, -.985); t = m.at((-1, -1)); base = m.at((-.6, -.6)); u = (base - t) / np.linalg.norm(base - t)
    A = t + .3 * u; ang = np.radians(62) * -np.sign(t[0] - cx); d = np.array([[np.cos(ang), -np.sin(ang)], [np.sin(ang), np.cos(ang)]]) @ u
    m.step("Fold the end of one point down and unfold.")
    m.fold_top(A, A + d, t + .2 * u, 99, back=True)
    m.step("Open that point a little and push its end down between its two sides. This is the head.")
    m.reverse(A, A + d, tip, between=[])
    m.step("Fold the wings down, one to each side.", view=(30, 20))
    y = O[1] - .3; f, k = [], []
    for sx in (-.2, .2):
        for p in m.half(O + (sx, -.2), 99)[0]:
            d = p[0][0] - p[0][1]
            if abs(d) > .8:  # the wings are the paper near these two corners
                (f if d > 0 else k).append(p)
    up = 1 if m.state.stack(O + (.0, .2))[0] == m.state.face_at(f[0][0]) or m.pt(O + (.02, .3), 0)[0] > 0 else -1
    m.bend(((cx - 1, y), (cx + 1, y), f, WING * up, CURL * up), ((cx - 1, y), (cx + 1, y), k, -WING * up, -CURL * up))
    return m

# ---- four-fold bases

def _boat_form(m, windmill=False):
    """From two edges folded to the middle: the other two come in and the corners are pulled out."""
    on, off, mv = [], [], []
    c = [(.5, .5), (.5, -.5), (-.5, -.5), (-.5, .5)]
    for k in range(4):
        on.append((c[k], c[(k + 1) % 4])); mv.append((*on[-1], "v"))
        x, y = np.sign(c[k])
        on.append((c[k], (x, y))); mv.append((*on[-1], "v"))
        t = (x, 0) if not windmill or k % 2 == 0 else (0, y)
        on.append((c[k], t)); mv.append((*on[-1], "m"))
    for sx in (-.5, .5):
        off += [((sx, .5), (sx, 1)), ((sx, -.5), (sx, -1))]
    return on, off, mv

@model
def comments():
    r = .4; a = np.pi / 4; R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]); c = np.array([-1.75, -.2]); L = r * R2
    m = Model("comments", "Speech bubble", "one 15 cm square, and a 6 cm square for the tail", [SQUARE, [(-r, -r), (r, -r), (r, r), (-r, r)]],
              [("cream", "verdigris")] * 2, place=[(np.eye(2), (0, 0)), (R, c)])
    m.origin = "Original, made for Mizan"
    m.step("The bubble: coloured side down, fold the top and bottom edges of the big square to the middle.")
    m.fold((-9, .5), (9, .5), ((0, .9), 0)); m.fold((-9, -.5), (9, -.5), ((0, -.9), 0))
    m.step("Fold in the four corners.")
    k = .2
    for sx in (1, -1):
        for sy in (1, -1):
            m.fold_top((sx * (1 - k), sy * .5), (sx, sy * (.5 - k)), (sx * .97, sy * .48), 9)
    m.step("The tail: coloured side down, fold two edges of the small square to the middle line. It is a kite.")
    tip = c - (0, L)
    for sx in (1, -1):
        m.fold(tip, tip + (sx * t22, 1), ((r * .9, -r * .7) if sx > 0 else (-r * .7, r * .9), 1))
    m.step("Lay the kite on the bubble with its long point sticking out below.")
    m.place_over(np.array([-.42, -.36]) - c, [1])
    m.step("Fold the top of the kite down into the slot. It hooks over the edge and holds.")
    m.fold((-9, 0), (9, 0), ((r * .95, r * .95), 1), between=[((r * .95, r * .95), 1, (-.42, -.9), 0, -1)])
    m.step("Turn over.")
    m.flip()
    m.step("Draw three dots, and bow the bubble a little.", view=(66, -10))
    c, lo, hi = m.middle(); y = hi[1] - .5
    for x in (-.36, 0, .36): m.draw((c[0] + x, y), .085)
    m.relief(("bow", (c[0], -9), (c[0], 9), 5, 26))
    return m

@model
def workout_week():
    m = new("workout-week", "Pinwheel", "verdigris")
    _windmill(m)
    m.step("Lift the four points a little so that they catch the wind.", view=(45, 20))
    p = []
    for k in range(4):
        R = lambda q: np.linalg.matrix_power(np.array([[0, -1], [1, 0]]), k) @ np.array(q, float)
        p.append((R((.5, .5)), R((.5, 0)), [m.pt(R((.7, .1)), i) for i in range(len(m.state.stack(R((.7, .1)))))], 30, 46))
    m.bend(*p)
    return m

SQ = [((.5, .5), (.5, -.5), "v"), ((.5, -.5), (-.5, -.5), "v"), ((-.5, -.5), (-.5, .5), "v"), ((-.5, .5), (.5, .5), "v")]

def _windmill(m):
    m.step("Coloured side down, fold the left and right edges to the middle.")
    m.fold((-.5, -2), (-.5, 2), (-.9, .1)); m.fold((.5, -2), (.5, 2), (.9, .1))
    m.step("Fold the top and bottom edges to the middle and unfold. Then fold along both slanted lines and unfold.")
    m.fold_top((-1, .5), (1, .5), (.1, .9), 99, back=True); m.fold_top((-1, -.5), (1, -.5), (.1, -.9), 99, back=True)
    m.fold_top((-1, -1), (1, 1), (-.3, .8), 99, back=True); m.fold_top((-1, 1), (1, -1), (.3, .8), 99, back=True)
    m.step("Fold the top and bottom edges to the middle again. This time pull the loose corners out to the sides as you flatten it.")
    on, off, mv = _boat_form(m)
    m.collapse(on=on, off=off, hold=(.1, .1), mv=mv)
    m.step("Fold one point up on the left and one down on the right. You have a windmill.")
    for V, out, to in (((-.5, .5), (-1, 0), (0, 1)), ((.5, -.5), (1, 0), (0, -1))):
        m.collapse(on=[(V, to)], off=[(V, out)], hold=(.1, .1), mv=[(V, to, "m")] + SQ)

@model
def baseline_set():
    m = new("baseline-set", "House", "amber")
    _house(m)
    m.step("Draw a door and two windows. Lean the roof back, and fold the sides back a little.", view=(60, -10))
    c, lo, hi = m.middle(); g = (hi[1] - lo[1]) / 2
    for x in (-.043, .043): m.draw_box((c[0] + x, lo[1] + .17), .086, .34)      # one half on each side of the slit
    for x in (-.31, .31): m.draw_box((c[0] + x, lo[1] + .27), .17, .17)
    m.relief(("side", (-2, lo[1] + g), (2, lo[1] + g), hi, -34), ("side", (-.5, -2), (-.5, 2), lo, -24), ("side", (.5, -2), (.5, 2), hi, -24))
    return m

def _house(m):
    m.step("Coloured side down, fold the top edge down to the bottom edge.")
    m.fold((-2, 0), (2, 0), (.1, .9))
    m.step("Fold the left and right edges to the middle.")
    m.fold_top((-.5, -2), (-.5, 2), (-.9, -.5), 9); m.fold_top((.5, -2), (.5, 2), (.9, -.5), 9)
    m.step("Open the left flap at the top and press it flat into a roof. Do the same on the right.")
    for s in (-1, 1):
        V = (s * .5, 0)
        m.collapse(on=[(V, (s, .5)), (V, (s, -.5))], off=[(V, (s, 0)), (V, (s * .5, -1))], hold=(0, -.5))

@model
def half_grand():
    m = new("half-grand", "Organ", "gold", badge=(26, 28), stand=(90, 0, 0))
    _house(m)
    m.step("Fold the front layer between the roofs up to the top.")
    keys = [(0, .95), (.95, .95), (-.95, .95)]
    m.fold((-1, -.5), (1, -.5), *keys, opening=True)
    m.step("Fold its edge back down to the crease. This is the keyboard.")
    m.fold((-1, -.25), (1, -.25), *keys, opening=True)
    m.step("Stand the sides forward and pull the keyboard level.", view=(40, 25))
    l, r = m.pt((-.9, -.9)), m.pt((.9, -.9))
    m.bend(((-1, -.5), (1, -.5), keys, 90), ((-.5, -2), (-.5, 2), [l], 80), ((.5, -2), (.5, 2), [r], 80))
    return m

@model
def kitchen_opener():
    m = new("kitchen-opener", "Salt cellar", "clay", badge=(48, 20))
    m.step("Coloured side down, fold all four corners to the middle.")
    for a, b, s in (((0, 1), (1, 0), (.9, .9)), ((0, 1), (-1, 0), (-.9, .9)), ((0, -1), (1, 0), (.9, -.9)), ((0, -1), (-1, 0), (-.9, -.9))):
        m.fold(a, b, s)
    m.step("Turn over and fold all four corners to the middle again.")
    m.flip()
    for x, y in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        q = np.array([x, y]) * .5; d = np.array([-y, x])
        m.fold_top(q - d, q + d, np.array([x, y]) * .9, 9)
    m.step("Fold in half both ways and unfold.")
    m.fold_top((-1, 0), (1, 0), (.2, -.3), 99, back=True); m.fold_top((0, -1), (0, 1), (.2, -.3), 99, back=True)
    m.step("Turn over. Open the four pockets with your fingertips while the corners come together underneath.", view=(42, 20))
    m.flip()
    ax = [((-1, 0), (1, 0)), ((0, -1), (0, 1))]; dg = [((-1, -1), (1, 1)), ((-1, 1), (1, -1))]
    P = lambda x, y: np.array([x, y], float)
    # Each pocket opens into a four-sided cup; all lengths follow from that.
    u = R2 - 1; a = np.sqrt((2 - 2 * u) / 2); za = np.sqrt(1 - a * a)
    b = next(x for x in np.roots([2 * za * za + a * a, -2 * a, 1 - 2 * za * za]).real if x < .3); zb = (1 - a * b) / za
    O3, A3, C3, B3 = np.zeros(3), np.array([a, 0, -za]), np.array([0, a, -za]), np.array([b, b, -zb])
    ax3 = (A3 + C3) / 2 - B3; ax3 = ax3 / np.linalg.norm(ax3); D3 = B3 + 2 * ((O3 - B3) @ ax3) * ax3 - (O3 - B3)
    l = np.array([b - a, 0, -zb + za]); l = l / np.linalg.norm(l); G3 = A3 + 2 * ((O3 - A3) @ l) * l - (O3 - A3); H3 = G3[[1, 0, 2]]
    pts, tri = {}, []
    for sx in (1, -1):
        for sy in (1, -1):
            f = np.array([sx, sy]); g = np.array([sx, sy, 1]); K = lambda x, y: tuple(f * [x, y])
            q = {(0, 0): O3, (.5, 0): A3, (0, .5): C3, (.5, .5): B3, (1, 0): G3, (0, 1): H3, (1, .5): A3, (.5, 1): C3, (1, 1): D3}
            pts.update({K(*k): v * g / 2 for k, v in q.items()})
            for t in (((0, 0), (.5, 0), (.5, .5)), ((0, 0), (.5, .5), (0, .5)), ((.5, 0), (1, 0), (.5, .5)), ((0, .5), (.5, .5), (0, 1)),
                      ((1, 0), (1, .5), (.5, .5)), ((0, 1), (.5, .5), (.5, 1)), ((.5, .5), (1, .5), (1, 1)), ((.5, .5), (1, 1), (.5, 1))):
                tri.append(tuple(K(*k) for k in t))
    m.shape(extra=ax + dg, soft=ax + dg, frames=40, place=(pts, tri),
            pulls=[((.5 * sx, .5 * sy), (-.5 * sx, -.5 * sy), .5 * 2 * R2 * b, 3.0) for sx, sy in ((1, 1), (1, -1))])
    return m

@model
def ten_followers():
    m = new("ten-followers", "Yakko, the paper footman", "slate", 45)
    m.step("Coloured side down, fold all four corners to the middle.")
    e = .95
    m.fold((-2, h), (2, h), (e, e)); m.fold((-2, -h), (2, -h), (-e, -e)); m.fold((h, -2), (h, 2), (e, -e)); m.fold((-h, -2), (-h, 2), (-e, e))
    m.step("Turn over and fold all four corners to the middle.")
    m.flip()
    for x, y in ((1, 1), (1, -1), (-1, -1), (-1, 1)):
        m.fold_top((x * h, 0), (0, y * h), (x * .95 * h, y * .95 * h), 9)
    m.step("Turn over and fold all four corners to the middle once more.")
    m.flip()
    for x, y in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        q = np.array([x, y]) * h / 2; d = np.array([-y, x])
        m.fold_top(q - d, q + d, np.array([x, y]) * .95 * h, 9)
    m.step("Turn over, with a corner at the top.")
    m.flip(); m.turn(45)
    m.step("Open the left and right squares at their slits and press them flat. These are the sleeves.")
    def opened(K, n):
        K, n = np.array(K, float), np.array(n, float); t = np.array([-n[1], n[0]])
        P = lambda u, v: tuple(K + u * t - v * n)
        N = [P(.25, -.25), P(-.25, -.25)]
        m.collapse(on=[(N[0], N[1]), (N[0], P(.25, 0)), (N[1], P(-.25, 0))],
                   off=[(P(0, 0), N[0]), (P(0, 0), N[1]), (N[0], P(.5, 0)), (N[1], P(-.5, 0))], hold=(.05, .02))
    edges = {}
    for K, n in (((1, 0), (-1, 0)), ((-1, 0), (1, 0)), ((0, 1), (0, -1)), ((0, -1), (0, 1))):
        c = m.at(np.array(K) + .24 * np.array(n))
        edges["r" if c[0] > .1 + m.at((0, 0))[0] else "l" if c[0] < m.at((0, 0))[0] - .1 else "t" if c[1] > m.at((0, 0))[1] else "b"] = (K, n)
    opened(*edges["l"]); opened(*edges["r"])
    m.step("Open the lower square in the same way. The square left at the top is the head.")
    opened(*edges["b"])
    c, lo, hi = m.middle(); g = h / 2
    m.step("Draw two eyes. Bend the sleeves and the skirt back, and the head towards you.", view=(62, -8))
    for x in (-.085, .085): m.draw((c[0] + x, hi[1] - .30), .036)
    m.relief(("side", (c[0] - g, -2), (c[0] - g, 2), lo, -26, -16), ("side", (c[0] + g, -2), (c[0] + g, 2), hi, -26, -16), ("side", (-2, lo[1] + g), (2, lo[1] + g), lo, -20, -14))
    return m

@model
def century_club():
    m = new("century-club", "Four-point dish", "bronze", 135, badge=(38, 20))
    _square_base(m)
    m.step("Turn it round so that the open end is at the top.")
    m.turn(180)
    c = m.at((0, 0)); T = m.at((1, -1)); mid = (c + T) / 2; w = h / 2
    m.step("Fold the left and right corners to the middle line, front layers only.")
    for s in (-1, 1):
        m.fold_top(mid + (s * w, -1), mid + (s * w, 1), mid + (s * .62, 0), 2)
    m.step("Turn over and do the same.")
    m.flip(); c = m.at((0, 0)); T = m.at((1, -1)); mid = (c + T) / 2
    for s in (-1, 1):
        m.fold_top(mid + (s * w, -1), mid + (s * w, 1), mid + (s * .62, 0), 2)
    w2 = R2 * w; far = 1 - w2
    m.step("Fold the top corner of the front layer down. Turn over and do the same.")
    top = T - c; y = c[1] + R2 - w
    m.fold_top((-3, y), (3, y), T - (0, .1), 1)
    m.flip(); c = m.at((0, 0)); m.fold_top((-3, y), (3, y), (c[0] + .001, T[1] - .1), 1)
    m.step("Fold the bottom corner up and unfold.")
    m.fold_top((-3, c[1] + w), (3, c[1] + w), (c[0] + .01, c[1] + .1), 99, back=True)
    m.step("Open it from the top and flatten the bottom into a square. Fold the last two corners down outside.", view=(35, 25))
    D = [(1, -1), (-1, 1), (1, 1), (-1, -1)]
    ang, ex = [], []
    q = w2  # the corners of the square bottom lie on the middle lines of the sheet
    sq = [(q, 0), (0, q), (-q, 0), (0, -q)]
    for i in range(4):
        ang.append((sq[i], sq[(i + 1) % 4], 90)); ex.append((sq[i], sq[(i + 1) % 4]))
    for x, yy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ang.append(((0, 0), (x * q, yy * q), 0)); ang.append(((x * q, yy * q), (x, yy), 180))
    ang += [((0, 0), (1, 1), 0), ((0, 0), (-1, -1), 0)]
    for dx, dy in D:
        front = dx * dy < 0
        for p in ((dx * q, 0), (0, dy * q)):
            # the crease beside each wall, from a corner of the bottom to the rim
            e = (dx, dy * (1 - q)) if p[1] == 0 else (dx * (1 - q), dy)
            ang.append((p, e, -180 if front else 90))
        a1, a2 = (dx, dy * (1 - 2 * w * h - 0)), (dx * (1 - 2 * w * h - 0), dy)
        t = 1 - w2
        rim = ((dx, dy * t), (dx * t, dy))
        ex.append(rim); ang.append((*rim, -180 if front else 0))
    op = [((.5, 0), (0, .5), h, 20.0), ((-.5, 0), (0, -.5), h, 20.0), ((.75, -.75), (-.75, .75), h, 8.0), ((.75, .75), (-.75, -.75), h, 8.0)]
    m.shape(angles=ang, extra=ex, frames=40, pulls=op, goal=(.02, .01))
    m.shape(angles=[((dx, dy * .5), (dx * .5, dy), -170) for dx, dy in D[2:]], frames=24, goal=(.02, .01))
    return m

def _waterbomb(m, o=(0, 0), r=1.0, sheet=0):
    """Triangle base; the front of the sheet is the inside. o is the centre and r half the width of the square used."""
    P = lambda x, y: (o[0] + r * x, o[1] + r * y)
    return dict(on=[(P(-1, -1), P(1, 1)), (P(-1, 1), P(1, -1)), (P(-1, 0), P(1, 0))],
                mv=[(P(-1, -1), P(1, 1), "v"), (P(-1, 1), P(1, -1), "v"), (P(-1, 0), P(1, 0), "m")])

a4 = .25
def _cube():
    """Exact crease angles of the filled ball: a cube, a quarter of the sheet on each edge."""
    A = []
    for s in (-1, 1):
        A += [((s * a4, -a4), (s * a4, a4), 90), ((-a4, s * a4), (a4, s * a4), 90)]                    # round the top
        A += [((s * .75, -a4), (s * .75, a4), 90), ((-a4, s * .75), (a4, s * .75), 90)]                # round the bottom
        A += [((0, 0), (s, 0), 0), ((0, 0), (s * a4, a4), 0), ((0, 0), (s * a4, -a4), 0)]
        for t in (-1, 1):
            A += [((s * a4, t * a4), (s * .75, t * a4), 90)]                                             # upright edges
            A += [((s, 0), (s * .75, t * a4), 0), ((s * .75, t * a4), (s, t * a4), 90), ((s * a4, t * .75), (s * a4, t), -90)]
    return A
CUBE = dict(extra=[((x, -1), (x, 1)) for x in (-a4, a4)] + [((-1, y), (1, y)) for y in (-a4, a4)] + [((x, -a4), (x, a4)) for x in (-.75, .75)] + [((-a4, y), (a4, y)) for y in (-.75, .75)],
            angles=_cube(), pressure=2.0, frames=40, goal=(.05, .02))

@model
def volume():
    m = new("volume", "Paper balloon", "gold", badge=(30, 30))
    _triangle_base(m)
    def side():
        for s in (-1, 1):
            m.fold_top((0, -1), (s, 0), (s * .8, -.95), 2)
        for s in (-1, 1):
            m.fold_top((s * .25, -2), (s * .25, 2), (s * .45, -.5), 2)
        for s in (-1, 1):
            m.fold_top((-1, -.25), (1, -.25), (s * .06, -.12), 2)
        for s in (-1, 1):
            tip = m.pt((s * .03, -.42), 0); flap, under = m.pt((s * .2, -.55), 0), m.pt((s * .2, -.55), 1)
            m.fold((0, -.5), (s * .25, -.25), tip, between=[(m.pt((s * .05, -.32), 0), 0, flap, 0, -1), (m.pt((s * .05, -.32), 0), 0, under, 0, 1)])
    m.step("Front only: fold the loose corners up to the top, the side corners to the middle, then tuck the top tips into the pockets.")
    side()
    m.step("Turn over and do the same.")
    m.flip(); side()
    m.step("Fold the top and bottom points to the middle and unfold.")
    for y, ys in ((-.25, (-.08, -.2)), (-.75, (-.92, -.8))):
        every = [m.pt((x, z), i) for z in ys for x in (-.17, -.06, -.02, .02, .06, .17) if abs(x) < (-z if y > -.5 else 1 + z) for i in range(len(m.state.stack((x, z))))]
        m.fold((-1, y), (1, y), *every, back=True)
    m.step("Blow into the small hole and pull the sides apart. It fills out into a cube.", view=(30, 25))
    m.shape(**CUBE)
    return m

@model
def body_tracker():
    m = new("body-tracker", "Butterfly", "verdigris", 180, badge=(50, -20))
    _triangle_base(m)
    m.step("Fold the two front corners down at a slant. These are the lower wings.")
    a = np.radians(35)
    for s in (-1, 1):
        m.fold_top((0, 1), (s * np.cos(a), 1 - np.sin(a)), (s * .9, .97), 2)
    m.step("Fold in half and unfold.")
    m.fold_top((0, -2), (0, 2), (.3, .8), 99, back=True)
    m.step("Pinch a narrow body along the middle and lift the wings.", view=(40, 15))
    L, Rr = m.half((-.3, .6), 99)[0], m.half((.3, .6), 99)[0]
    x = .07
    m.bend(((-x, 0), (-x, 1), L, 30, 24), ((x, 0), (x, 1), Rr, 30, 24))
    return m

@model
def first_pr():
    m = new("first-pr", "Jumping frog", "leaf", outlines=[[(-.5, -1), (.5, -1), (.5, 1), (-.5, 1)]], paper="half a square sheet, 15 by 7.5 cm", badge=(44, 152))
    _triangle_base(m, (0, .5), .5)
    m.step("Fold the two loose points up to the top.")
    for s in (-1, 1):
        m.fold_top((0, 0), (s, 1), (s * .46, .015), 2)
    m.step("Fold both long edges to the middle.")
    for s in (-1, 1):
        m.fold((s * .25, -2), (s * .25, 2), (s * .45, -.5))
    m.step("Fold the two points at the top out to the sides. These are the front legs.")
    for s in (-1, 1):
        m.fold_top((0, .2), (s * .5, .2 + .5 * 3 ** .5), (s * .01, .47), 2)
    m.step("Fold the bottom edge up to where the two legs begin and unfold. Then fold along the two slanted lines and unfold.")
    m.fold_top((-1, -.75), (1, -.75), (.05, -.95), 99, back=True)
    for s in (-1, 1): m.fold_top((s * .25, -.75), (0, -.5), (s * .05, -.95), 99, back=True)
    m.step("Fold the bottom edge up again. This time pull its loose corners out to the sides as you flatten it.")
    on, off, mv = [((-.25, -.75), (.25, -.75))], [], [((-.25, -.75), (.25, -.75), "v")]
    for s in (-1, 1):
        V = (s * .25, -.75)
        on += [(V, (s * .5, -1)), (V, (s * .5, -.5))]; mv += [(V, (s * .5, -1), "v"), (V, (s * .5, -.5), "m")]; off += [(V, (s * .25, -1))]
    m.collapse(on=on, off=off, hold=(.05, -.3), mv=mv)
    m.step("Fold those two points down. These are the back legs.")
    a = np.radians(35)
    for s in (-1, 1):
        m.fold_top((0, -.5), (s * np.cos(a), -.5 - np.sin(a)), (s * .45, -.51), 2)
    m.step("Turn over. Pleat the back: away from you in the middle, then towards you. That is the spring. Draw two eyes.", view=(35, 25))
    m.flip()
    c, lo, hi = m.middle()
    for x in (-.1, .1): m.draw((c[0] + x, hi[1] - .30), .034)
    sd = m.half((.1, -.6), 99)[0]
    m.bend(((-1, -.52), (1, -.52), sd, -115), ((-1, -.2), (1, -.2), sd, 80))
    return m

def _star(m, crease, sheet=0, c=(0., 0.), r=1.0, trim=False, seed=lambda p: p):
    """Corners to the middle, then each tip folded back out: a two-coloured rosette. crease is where the tip turns, 0 to 1."""
    c = np.array(c, float); w = r * h; e = .97 * r
    tips = [((0, 1), (e, e)), ((1, 0), (e, -e)), ((0, -1), (-e, -e)), ((-1, 0), (-e, e))]
    def ring(at, n=1):
        for d, p in tips:
            d = np.array(d, float); q = c + d * at; t = np.array([-d[1], d[0]])
            m.fold(q - t, q + t, (p, sheet))
    ring(w)
    return ring

@model
def bronze_badge():
    m = new("bronze-badge", "Bronze rosette", "bronze-foil", 45, colours=[("bronze-foil", "bronze-foil")], paper="one square sheet, 15 cm, bronze on both sides", badge=(68, -12))
    m.step("Fold all four corners to the middle.")
    ring = _star(m, .5)
    m.step("Fold each tip back out to the edge.")
    ring(h / 2)
    m.step("Fold the four corners of the square behind.")
    t = .42 * h
    for sx, sy in ((1, 1), (1, -1), (-1, -1), (-1, 1)):
        m.fold_top((sx * h, sy * (h - t)), (sx * (h - t), sy * h), (sx * (h - .1 * t), sy * (h - .1 * t)), 99, valley=False)
    m.step("Crease the rosette from its middle: eight ridges, and eight valleys between them.", view=(66, -6))
    m.pleat((0, 0), 8, 24)
    return m

@model
def silver_badge():
    m = new("silver-badge", "Silver star", "silver-foil", 45, colours=[("silver-foil", "silver-foil")], paper="one square sheet, 15 cm, silver on both sides", badge=(70, -10))
    m.step("Fold all four corners to the middle.")
    ring = _star(m, .5)
    m.step("Fold each tip back out so that it stands past the edge, as far out as the corners.")
    ring(R2 / 2 * h)
    m.step("Crease the star from its middle: a ridge up to every point, a valley between two points.", view=(66, -6))
    m.pleat((0, 0), 8, 24)
    return m

def _kite_star(key, title, foil, paper):
    n, r = 8, .55; sq = [(-r, -r), (r, -r), (r, r), (-r, r)]; a = np.pi / 4; R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    far = [np.array([10. * k, 0]) for k in range(n)]
    m = Model(key, title, paper, [sq] * n, [("cream", foil)] * n, place=[(R, d) for d in far], badge=(70, -10))
    top = R2 * r
    m.step("You need eight small squares. Coloured side down, with a corner at the top, fold two corners in so that both upper edges meet on the middle line. This is a kite.")
    def kite(k):
        A = far[k] + (0, top)
        for s in (-1, 1): m.fold(A, A + (s * t22, -1), (tuple(R.T @ np.array([s * .97 * top, 0])), k))
    kite(0)
    m.step("Fold the other seven squares in the same way. Pile them up with their long points together.")
    m.quiet(lambda: [kite(k) for k in range(1, n)]); m.quiet(lambda: m.stack_up(range(n), far), "fold")
    m.step("Turn the kites one after the other about their square corner, like a fan. The edge of each one lies on the middle line of the next. Glue them.")
    c = np.array([0, -top]); m.fan(range(n), c, 45, (.70, 1.15))
    m.step("Crease the star from its middle: a ridge up to every point, a valley between two points.", view=(66, -6))
    m.pleat(c, n, 26, (.70, 1.15))
    return m

@model
def gold_badge():
    return _kite_star("gold-badge", "Gold star", "gold-foil", "eight square sheets, 7.5 cm, and a little glue")

@level
def level_platinum():
    return _kite_star("level-platinum", "Platinum star", "platinum-foil", "eight square sheets, 7.5 cm, and a little glue")

@level
def level_rookie():
    """One kite: the piece that the gold star has eight of."""
    m = new("level-rookie", "Kite", "verdigris", 45, paper="one square sheet, 7.5 cm", badge=(66, -14))
    top = R2
    m.step("Coloured side down, with a corner at the top, fold two corners in so that both upper edges meet on the middle line.")
    for s in (-1, 1): m.fold((0, top), (s * t22, top - 1), (s * .95, s * -.95))
    m.step("Lift the two flaps a little.")
    m.relief(*[("flap", (0, top), (s * t22, top - 1), (s * .2, top - 1), 1, 30, 10) for s in (-1, 1)], ("bow", (0, -2), (0, 2), 1, 24))
    return m

@model
def two_week_titan():
    q = R2
    m = new("two-week-titan", "Whale", "slate", 45)
    m.step("Coloured side down, with a corner at the right. Fold the two edges at that corner to the middle line.")
    m.fold((q, 0), (q - 1, t22), (.9, .95)); m.fold((q, 0), (q - 1, -t22), (-.95, -.9))
    m.step("Fold the left corner in until it touches the flaps.")
    m.fold_top((-1, -2), (-1, 2), (-1.2, .03), 1); 
    m.step("Fold in half, the lower half behind.")
    m.fold_top((-3, 0), (3, 0), (-.5, -.2), 99, valley=False)
    m.step("Fold the point up at a slant and unfold.")
    m.fold_top((.72, 0), (.72 + np.cos(np.radians(40)), np.sin(np.radians(40))), (1.3, .02), 99, back=True)
    m.step("Open the point a little and push it up between its two sides, along that crease. This is the tail.")
    m.reverse((.72, 0), (.72 + np.cos(np.radians(40)), np.sin(np.radians(40))), (.985, -.985), between=[])
    m.step("Draw an eye. Bend the head and the tail back a little.", view=(62, -8))
    m.draw((-.40, .20), .042)
    m.relief(("side", (-.25, -2), (-.25, 2), (-.9, 0), -5, -24), ("side", (.2, -2), (.2, 2), (.9, 0), -5, -34))
    return m

@model
def gym_regular():
    m = new("gym-regular", "T-shirt", "verdigris", outlines=[A4P], paper="one A4 or letter sheet")
    w = h / 2; y = 1 - w
    m.step("Coloured side down, fold the two long edges to the middle.")
    m.fold((-w, -2), (-w, 2), (-.65, .1)); m.fold((w, -2), (w, 2), (.65, .1))
    m.step("Fold the top edge down by half of the width and unfold. Then fold along the two slanted lines and unfold.")
    m.fold_top((-1, y), (1, y), (.05, .98), 99, back=True)
    for s in (-1, 1): m.fold_top((s * w, y), (0, 1 - h), (s * .05, .98), 99, back=True)
    m.step("Fold the top edge down again. This time pull its two loose corners out to the sides as you flatten it. These are the sleeves.")
    on, off, mv = [((-w, y), (w, y))], [], [((-w, y), (w, y), "v")]
    for s in (-1, 1):
        V = (s * w, y)
        on += [(V, (s * h, 1)), (V, (s * h, 1 - h))]; mv += [(V, (s * h, 1), "v"), (V, (s * h, 1 - h), "m")]; off += [(V, (s * w, 1))]
    m.collapse(on=on, off=off, hold=(.05, 0), mv=mv)
    m.step("Fold both shoulders behind at a slant.")
    for s in (-1, 1):
        m.fold_top((s * .17, y), (s * .6, y - .2), (s * .34, y - .02), 99, valley=False)
    m.step("Fold the points of the sleeves in behind.")
    for s in (-1, 1):
        m.fold_top((s * .57, -2), (s * .57, 2), (s * .66, .31), 99, valley=False)
    m.step("Fold the bottom edge up behind.")
    m.fold_top((-1, -.45), (1, -.45), (.1, -.9), 9, valley=False)
    m.step("Bend the sleeves back, and bow the shirt a little, as if somebody wears it.", view=(62, -8))
    m.relief(("side", (-.40, y + .1), (-.36, -2), (-.6, .3), -22, -12), ("side", (.40, y + .1), (.36, -2), (.6, .3), -22, -12), ("bow", (0, -2), (0, 2), 1, 28))
    return m

@model
def first_share():
    sq = [(-.8, -.8), (.8, -.8), (.8, .8), (-.8, .8)]
    a = np.pi / 4; R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    m = Model("first-share", "Tulip", "two square sheets: 12 cm for the flower, 15 cm for the stem", [sq, SQUARE], [("cream", "clay"), ("cream", "leaf")],
              place=[(R, (-1.4, .4)), (R, (1.4, 0))])
    X, Y, q = -1.4, .4, .8 * R2
    m.step("The flower: coloured side down, fold the bottom corner up to the top.")
    m.fold((-9, Y), (9, Y), (-.7, -.7))
    m.step("Fold the left and right corners up so that they stand beside the middle point.")
    for s in (-1, 1):
        c, d = np.cos(np.radians(31)), np.sin(np.radians(31))
        m.fold_top((X, Y), (X + s * c, Y + d), (X + s * .95, Y + .03), 2)
    m.step("The stem: coloured side down, fold two edges to the middle line.")
    P = np.array([1.4, R2])
    for s, e in ((-1, (-.9, .85)), (1, (.85, -.9))):
        m.fold(P, P + (s * t22, -1), (e, 1))
    m.step("Fold the same edges to the middle line once more.")
    t11 = np.tan(np.pi / 16)
    for s in (-1, 1):
        m.fold_top(P, P + (s * t11, -1), P + (s * .3, -1.0), 99)
    m.step("Fold the bottom up at a slant. This is the leaf.")
    m.fold_top((.8, -.62), (2.0, -.38), (1.4, -1.1), 99)
    m.step("Lay the flower on the top of the stem and fix it with a dab of glue.")
    m.place_over((2.8, R2 - .4 - .3), [0])
    m.step("Bend the two outer petals towards you, and the leaf away from the stem.", view=(60, -8))
    d = np.array([2.8, R2 - .7]); p = []
    for s in (-1, 1):
        o = np.array([X, Y]) + d; e = np.array([s * np.cos(np.radians(31)), np.sin(np.radians(31))]); p.append(("flap", o, o + e, o + e * .45 + (0, .12), 2, 26, 30))
    lo = np.array([.8, -.62]); m.relief(*p, ("flap", lo, (2.0, -.38), (1.3, -.38), 2, 24, 26))
    return m

@model
def monthly_master():
    m = Model("monthly-master", "Ninja star", "two square sheets, 15 cm", [SQUARE, SQUARE], [("cream", "slate"), ("cream", "silver")],
              place=[(np.eye(2), (-1.15, -.25)), (np.eye(2), (1.15, -.25))])
    m.step("Fold the top and bottom edges of both sheets to the middle, coloured side out. Then fold each in half to a strip.")
    for s, cx in ((0, -1.15), (1, 1.15)):
        m.fold((cx - 1, .25), (cx + 1, .25), ((0, .9), s)); m.fold((cx - 1, -.75), (cx + 1, -.75), ((0, -.9), s))
        m.fold((cx - 1, -.25), (cx + 1, -.25), ((.1, -.3), s), ((.1, -.8), s))
    m.step("Fold a corner in at each end of both strips. The two strips are mirror images.")
    q = lambda cx, u, v: np.array([cx + u, v])
    for cx, k in ((-1.15, -1), (1.15, 1)):
        m.fold_top(q(cx, k, -.25), q(cx, k * .5, .25), q(cx, k * .95, .2), 99)
        m.fold_top(q(cx, -k, .25), q(cx, -k * .5, -.25), q(cx, -k * .95, -.2), 99)
    m.step("Fold one end up and the other end down, so that the strips make a Z and its mirror image.")
    for cx, k in ((-1.15, -1), (1.15, 1)):
        m.fold_top(q(cx, 0, -.25), q(cx, k * .5, .25), q(cx, k * .6, 0), 99)
        m.fold_top(q(cx, 0, .25), q(cx, -k * .5, -.25), q(cx, -k * .6, 0), 99)
    m.step("Turn the dark one over, and turn the light one a quarter round.")
    m.flip_sheets([0]); m.turn_sheets(90, [1])
    m.step("Lay the light one across the dark one.")
    m.place_over((-2.3, 0), [1])
    c = m.at((0, 0), 0) * 0 + np.array([-1.15, 0.])
    m.step("Fold the two dark tips over the light strip and tuck them under its flaps.")
    m.tuck_tips(0, 1, c, True)
    m.step("Turn over. Fold the two light tips over and tuck them under the dark flaps.")
    m.flip(); ax = m.steps[-1].motions[-1].args["axis"]
    m.tuck_tips(1, 0, np.array([2 * ax - c[0], c[1]]), True)
    m.spring = 1.0
    m.step("Bow the star a little along two points, so that it flies.", view=(62, -8))
    c, lo, hi = m.middle(); P = np.vstack([f.folded for f in m.state.faces]); t = P[np.argmax(np.hypot(*(P - c).T))]
    m.relief(("bow", c, t, 1, 26))
    return m

def _bar_and_plates(key, title, plates, L, pig):
    """A strip and square plates that hold it under their corners."""
    outs, place, cols = [[(-L, -.44), (L, -.44), (L, .44), (-L, .44)]], [(np.eye(2), (0, -1.3))], [("cream", "slate")]
    a = np.pi / 4; R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    for r, x0, _ in plates:
        outs.append([(-r, -r), (r, -r), (r, r), (-r, r)]); place.append((R, (x0, .6))); cols.append(("cream", pig))
    return Model(key, title, "", outs, cols, place=place)

def _plate(m, sheet, c, r, closed="tblr"):
    """Fold corners of a plate to its middle. The sheet hangs by a corner, so paper (1,1) is at the top."""
    w = r * R2 / 2; k = .97 * r
    for name, d, p in (("t", (0, 1), (k, k)), ("b", (0, -1), (-k, -k)), ("r", (1, 0), (k, -k)), ("l", (-1, 0), (-k, k))):
        if name in closed:
            d = np.array(d); e = np.array([-d[1], d[0]]); q = c + d * w
            m.fold(q - e, q + e, (p, sheet))

def _trim(m, c, r, n=99):
    w = r * R2 / 2; t = w * .42
    for sx, sy in ((1, 1), (1, -1), (-1, -1), (-1, 1)):
        m.fold_top(c + (sx * w, sy * (w - t)), c + (sx * (w - t), sy * w), c + (sx * (w - .1 * t), sy * (w - .1 * t)), n)

@model
def first_rep():
    m = _bar_and_plates("first-rep", "Dumbbell", [(.62, -.95, 0), (.62, .95, 0)], .82, "verdigris")
    m.origin = "Original, made for Mizan"
    m.paper = "one sheet cut into two squares and a strip, or see the sizes in step 1"
    c = [np.array([-.95, .6]), np.array([.95, .6])]
    m.step("Two squares of 9 cm make the weights and a strip of 12 by 6 cm makes the bar. Coloured side down, fold the left and right corners of each square to its middle.")
    _plate(m, 1, c[0], .62, "lr"); _plate(m, 2, c[1], .62, "lr")
    m.step("Fold both long edges of the strip to the middle, then fold it in half.")
    m.fold((-3, -1.08), (3, -1.08), ((0, .4), 0)); m.fold((-3, -1.52), (3, -1.52), ((0, -.4), 0)); m.fold((-3, -1.3), (3, -1.3), ((0, -.05), 0), ((0, -.35), 0))
    m.step("Lay the bar on the middles of the two squares, close together.")
    m.slide((.28, 0), [1]); m.slide((-.28, 0), [2]); c = [c[0] + (.28, 0), c[1] - (.28, 0)]
    m.place_over((0, .6 + 1.3 - .11), [0])
    m.step("Fold the top and bottom corners of each square over the bar. A dab of glue holds them.")
    _plate(m, 1, c[0], .62, "tb"); _plate(m, 2, c[1], .62, "tb")
    m.step("Fold the four corners of each weight in to round it.")
    _trim(m, c[0], .62); _trim(m, c[1], .62)
    m.step("Turn over.")
    m.flip()
    m.step("Bend both weights back a little.", view=(64, -8))
    m.relief(("bow", (m.middle()[0][0], -9), (m.middle()[0][0], 9), 9, 24))
    return m

@model
def iron_habit():
    r, L, b, k = .8, 1.05, .25, .22; w = r * h; a = np.pi / 4; R = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
    y0, body = 1.6, np.array([0, -.6])
    m = Model("iron-habit", "Kettlebell", "one 15 cm square, and a strip of 20 by 8 cm", [[(-L, -2 * k), (L, -2 * k), (L, 2 * k), (-L, 2 * k)], [(-r, -r), (r, -r), (r, r), (-r, r)]],
              [("cream", "silver"), ("cream", "slate")], place=[(np.eye(2), (0, y0)), (R, body)], badge=(70, -10))
    m.origin = "Original, made for Mizan"
    m.step("The weight: coloured side down, fold all four corners of the square to its middle.")
    _plate(m, 1, body, r)
    m.step("Fold in the four corners of the small square to round it.")
    _trim(m, body, r)
    m.step("The handle: fold both long edges of the strip to the middle, then fold it in half.")
    m.fold((-3, y0 + k), (3, y0 + k), ((0, .4), 0)); m.fold((-3, y0 - k), (3, y0 - k), ((0, -.4), 0)); m.fold((-3, y0), (3, y0), ((0, -.05), 0), ((0, -.35), 0))
    m.step("Fold both ends down at a slant. The strip becomes an arch.")
    for s in (-1, 1): m.fold_top((s * b, y0 + k), (s * (b + k), y0), (s * .7, y0 + .1), 99, valley=False)
    m.step("Lay the ends of the arch on the weight and glue them.")
    m.place_over((0, body[1] + w - .34 - (y0 + b + k + k - L - .22)), [0])
    m.step("Turn over, and bend the weight back a little on both sides.", view=(66, -8))
    m.flip(); m.relief(("bow", (m.middle()[0][0], -9), (m.middle()[0][0], 9), 8, 40))
    return m
