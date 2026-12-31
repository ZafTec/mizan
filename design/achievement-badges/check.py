"""check.py [key ...] [--shake n] : fold every model on paper that cannot stretch, tear or pass through itself, and say which hold.

--shake folds each model n more times with every crease moved in the last digit. Another platform rounds the last digit
in its own way, so a model that needs it exact folds on one computer and stops on the next."""
import argparse, sys, traceback, numpy as np, fold as F, models as M
from model import build
ALL = {**M.MODELS, **M.LEVELS}
p = argparse.ArgumentParser(); p.add_argument("keys", nargs="*"); p.add_argument("--shake", type=int, default=0); a = p.parse_args()
simple_fold, bad = F.simple_fold, 0


def shaken(seed):
    r = np.random.default_rng(seed); move = lambda p: np.asarray(p, float) + r.integers(-3, 4, 2) * np.finfo(float).eps
    return lambda st, a, b, *rest, **kw: simple_fold(st, move(a), move(b), *rest, **kw)


for k in a.keys or ALL:
    for n in range(a.shake + 1):
        F._cells.clear(); F._points.clear(); F.simple_fold = shaken(n) if n else simple_fold
        try:
            m = build(ALL[k])
            if n == a.shake: print('ok ', k, len(m.steps), 'steps', sum(len(s.motions) for s in m.steps), 'motions', len(m.state.faces), 'facets', flush=True)
        except Exception as e:
            l = [t for t in traceback.extract_tb(e.__traceback__) if 'models.py' in t.filename][-1]; bad += 1; print('BAD', k, f'shake {n}' if n else '', type(e).__name__, e, 'line', l.lineno, l.line, flush=True); break
sys.exit(1 if bad else 0)
