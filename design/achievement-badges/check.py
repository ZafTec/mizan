"""check.py [key ...] : fold every model on paper that cannot stretch, tear or pass through itself, and say which hold."""
import sys, traceback, models as M
from model import build
ALL = {**M.MODELS, **M.LEVELS}
for k in (sys.argv[1:] or ALL):
    try: m=build(ALL[k]); print('ok ',k,len(m.steps),'steps',sum(len(s.motions) for s in m.steps),'motions', len(m.state.faces),'facets')
    except Exception as e:
        tb=traceback.extract_tb(e.__traceback__); l=[t for t in tb if 'models.py' in t.filename][-1]; print('BAD',k,type(e).__name__,e,'line',l.lineno,l.line)
