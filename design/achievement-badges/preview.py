"""python preview.py key [key ...] : a quick contact sheet of every motion, to look at while designing."""
import sys, time, os
import numpy as np
from PIL import Image, ImageDraw
import models as M
from model import frames, final_clip, rotation, build
from motion import Skin
from studio import Studio
N=260; TMP=os.path.join(__import__('tempfile').gettempdir(), f'pv{os.getpid()}.png')
def proj(st,p):
    r,u=st.basis; q=np.asarray(p,float)-st.target
    return np.stack([q@r,q@u],-1)
def main(keys, last=None):
    st=Studio(samples=4,size=(N,N))
    for key in keys:
        m=build(M.MODELS[key]); tiles=[]
        for si,s in enumerate(m.steps):
            for mo in s.motions:
                if last is not None and si<last: continue
                c=frames(mo,[0,.5,1]); sk=Skin(c.mesh, c.D, c.X, m.spring)
                o=st.paper('p',c.mesh.A.outlines,m.colours,mo.A.marks)
                Ps=[sk.pose(c.X[k],c.D[k]) for k in range(3)]
                view=s.view or m.view
                st.load(o,sk,Ps[0])
                st.aim(*view,1)
                allp=np.vstack([proj(st,P) for P in Ps]); lo,hi=allp.min(0),allp.max(0)
                ctr=(lo+hi)/2; r,u=st.basis; tgt=r*ctr[0]+u*ctr[1]; sc=(hi-lo).max()*1.12
                st.aim(*view,sc,tgt)
                row=Image.new('RGB',(3*N,N),'#FBFAF7')
                for k in range(3):
                    if k: st.move(o,sk,Ps[k])
                    st.render(TMP); a=Image.open(TMP); row.paste(a,(k*N,0),a)
                d=ImageDraw.Draw(row)
                px=lambda p:tuple((proj(st,[*p,0])*[1,-1]/st.scale+.5)*N)
                for a,b,t in mo.lines: d.line([px(a),px(b)],fill='#c03030' if t=='mountain' else '#2040c0',width=2)
                for a,b in mo.arrows: d.line([px(a),px(b)],fill='#208030',width=1); x,y=px(b); d.ellipse([x-3,y-3,x+3,y+3],fill='#208030')
                d.text((4,2),f"{si+1} {mo.kind} {mo.checked} strain {c.strain:.3f} {getattr(c,'gap',0):.2f}",fill='black')
                tiles.append(row)
        row=Image.new('RGB',(3*N,N),'#FBFAF7'); st.scene.render.resolution_x=st.scene.render.resolution_y=N*2
        c=final_clip(m); sk=Skin(c.mesh, c.D, c.X, m.spring); P=sk.pose(c.X[0],c.D[0])@rotation(m.stand).T
        o=st.paper('p',c.mesh.A.outlines,m.colours,m.state.marks)
        st.load(o,sk,P)
        st.scene.cycles.samples=12
        for k,view in enumerate([m.badge,(m.badge[0],m.badge[1]+180),(20,-20)]):
            st.aim(*view,1); q=proj(st,P); lo,hi=q.min(0),q.max(0); ctr=(lo+hi)/2; r,u=st.basis
            st.aim(*view,(hi-lo).max()*1.15,r*ctr[0]+u*ctr[1]); st.render(TMP); a=Image.open(TMP).resize((N,N),1); row.paste(a,(k*N,0),a)
        ImageDraw.Draw(row).text((4,2),'FINAL badge / back / low',fill='black'); tiles.append(row)
        st.scene.render.resolution_x=st.scene.render.resolution_y=N; st.scene.cycles.samples=4
        w=2; h=(len(tiles)+w-1)//w
        im=Image.new('RGB',(w*(3*N+8),h*(N+6)),'#999')
        for i,t in enumerate(tiles): im.paste(t,((i%w)*(3*N+8),(i//w)*(N+6)))
        os.makedirs('.build',exist_ok=True); im.save(f'.build/preview-{key}.png'); print(key,len(tiles),'motions ok')
if __name__=='__main__':
    a=sys.argv[1:]; last=None
    if a[0].startswith('-'): last=int(a[0][1:]); a=a[1:]
    main(a,last)
