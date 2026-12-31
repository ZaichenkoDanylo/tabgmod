"""Where a player can stand and walk, to put loot only where someone can get to it (and back)."""
import numpy as np, math
from numba import njit
K=14; TALL=29; NONE=-1

@njit(cache=True)
def surfaces(full,extra_lo,extra_hi,ramp,water,X,Y,Z):
    h=np.full((X,Z,K),NONE,np.int32); c=np.full((X,Z,K),99999,np.int32); f=np.zeros((X,Z,K),np.int8)
    for x in range(X):
        for z in range(Z):
            n=0; last=-1; flag=0   # last: top of the solid below
            for y in range(Y+1):
                lo=-1; hi=-1; fl=0
                if y==Y: lo=99999; hi=99999
                elif full[x,y,z]: lo=y*16; hi=lo+16
                elif extra_hi[x,y,z]>0: lo=y*16+extra_lo[x,y,z]; hi=y*16+extra_hi[x,y,z]; fl=1
                elif ramp[x,y,z]: lo=y*16; hi=lo+8; fl=2
                elif water[x,y,z]:
                    last=y*16+14; flag=3; continue
                if lo<0: continue
                if last>=0 and lo-last>=TALL and n<K:
                    h[x,z,n]=last; c[x,z,n]=lo; f[x,z,n]=flag; n+=1
                last=hi; flag=fl
    return h,c,f

@njit(cache=True)
def reach(h,c,lad,starts,back,jump):
    X,Z,_=h.shape; seen=np.zeros(h.shape,np.bool_); st=[]
    for i in range(len(starts)):
        x,z,k=starts[i]; seen[x,z,k]=True; st.append((x,z,k))
    while st:
        x,z,k=st.pop(); a=h[x,z,k]; ca=c[x,z,k]
        for dx,dz in ((1,0),(-1,0),(0,1),(0,-1)):
            u,v=x+dx,z+dz
            if not(0<=u<X and 0<=v<Z): continue
            for m in range(K):
                b=h[u,v,m]
                if b==NONE: break
                if seen[u,v,m]: continue
                up=(a-b) if back else (b-a)
                if up>jump: continue
                t=max(a,b)+TALL
                if t<=ca and t<=c[u,v,m]: seen[u,v,m]=True; st.append((u,v,m))
        for i in range(len(lad)):
            lx,lz,y0,y1=lad[i]
            if abs(lx-x)+abs(lz-z)<=1 and y0-20<=a<=y1+16:
                for u in range(max(0,lx-1),min(X,lx+2)):
                    for v in range(max(0,lz-1),min(Z,lz+2)):
                        if abs(u-lx)+abs(v-lz)>1: continue
                        for m in range(K):
                            b=h[u,v,m]
                            if b==NONE: break
                            if not seen[u,v,m] and y0-20<=b<=y1+16: seen[u,v,m]=True; st.append((u,v,m))
    return seen

class Walker:
    def __init__(s,ids,dat,full,boxes,ramps,ladders,water,passable,dist,half,S):
        X,Y,Z=ids.shape; lo=np.zeros(ids.shape,np.int8); hi=lo.copy(); r=np.zeros(ids.shape,np.bool_)
        for (x,y,z),bs in boxes.items():
            if bs: lo[x,y,z]=int(min(b[1] for b in bs)); hi[x,y,z]=int(max(b[4] for b in bs))+(8 if ids[x,y,z] in (85,113,139,188,189,190,191,192) else 0)
        for x,y,z,k,st in ramps:
            if st: r[x,y,z]=True
        s.full=full; s.half=half; s.S=S; s.dist=dist; s.ids=ids; s.dat=dat; s.passable=passable
        s.h,s.c,s.f=surfaces(full,lo,hi,r,water,X,Y,Z)
        L=[]
        for x,y,z in sorted(ladders,key=lambda t:(t[0],t[2],t[1])):
            if L and L[-1][0]==x and L[-1][1]==z and L[-1][3]==y*16: L[-1][3]=y*16+16
            else: L.append([x,z,y*16,y*16+16])
        s.lad=np.array([l for l in L if dist[l[0],l[1]]<S['radius']],np.int64).reshape(-1,4)
        s.st=[]
        for x,y,z in S['pedestals']:
            k=[k for k in range(K) if s.h[x+half,z+half,k]==round(y*16)]
            assert k,('no room on pedestal',x,y,z,s.h[x+half,z+half]); s.st.append((x+half,z+half,k[0]))
        wall=dist>S['radius']-1.5; s.h[wall]=NONE
        st=np.array(s.st); no=np.zeros((0,4),np.int64)
        # Pedestals over water can't be climbed again, so the way back is counted to the middle of the map.
        go=reach(s.h,s.c,s.lad,st,False,16); near=np.argwhere(go&(np.abs(s.h-S['floor']*16)<=16*2))
        assert len(near),'nobody gets off the pedestals'
        # Not the top of some table there, but the spot with the most of the map behind it.
        best=0
        for p in near[np.argsort(dist[near[:,0],near[:,1]])[:60:6]]:
            n=(go&reach(s.h,s.c,s.lad,p[None],True,16)).sum()
            if n>best: best,mid=n,p[None]
        print('from the middle, m',round(float(dist[mid[0,0],mid[0,1]]),1))
        def both(l,j): return reach(s.h,s.c,l,st,False,j)&reach(s.h,s.c,l,mid,True,j)
        s.ok=both(s.lad,16); a=both(no,16); b=both(s.lad,8); n=(s.h!=NONE)
        print('standable',n.sum(),'reachable',s.ok.sum(),'without ladders',a.sum(),'without jumping',b.sum(),'one way in',(go&~s.ok).sum(),'pedestals off',[i for i in range(len(st)) if reach(s.h,s.c,s.lad,st[i:i+1],False,16).sum()<1000])
        s.easy=a; s.lost=go&~s.ok

    def scatter(s):
        """For the 'scattered' style: random starts, and weapons on the floor, wherever one can walk."""
        rng=np.random.default_rng(7); S=s.S; H=s.half
        idx=np.argwhere(s.ok&(s.h%16==0)&(s.f<2)); hh=s.h[tuple(idx.T)]; d=s.dist[idx[:,0],idx[:,1]]
        idx,hh=idx[d<S['radius']-4],hh[d<S['radius']-4]
        def level(x,z,h): return any(s.ok[x,z,k] and s.h[x,z,k]==h for k in range(K))
        def around(x,z,h): return sum(level(x+a,z+b,h) for a in(-1,0,1) for b in(-1,0,1) if a or b)
        def pick(gap,limit,room):
            got=[]
            for i in rng.permutation(len(idx)):
                if len(got)>=limit: break
                x,z,_=idx[i]; h=int(hh[i])
                if all((x-q[0])**2+(z-q[2])**2+9*(h/16-q[1])**2>=gap*gap for q in got) and around(x,z,h)>=room: got.append((int(x),h/16,int(z)))
            return got
        starts=[(x-H,y,z-H) for x,y,z in pick(S.get('startGap',10),S.get('starts',40),8)]
        loot=[(x+.5-H,y+.3,z+.5-H,3) for x,y,z in pick(S.get('lootGap',6),S.get('loot',150),6)]
        for n,p in(('starts',starts),('loot',loot)):
            u,c=np.unique([int(q[1]) for q in p],return_counts=True); print(n,len(p),'by height',dict(zip(u.tolist(),c.tolist())))
        return loot,starts

    def spots(s,tiles):
        rng=np.random.default_rng(4); S=s.S; H=s.half; out=[]; chests=[]
        cx,cy,cz=S['centre']; R=S['radius']
        idx=np.argwhere(s.ok); hh=s.h[tuple(idx.T)]; cc=s.c[tuple(idx.T)]; ff=s.f[tuple(idx.T)]; d=s.dist[idx[:,0],idx[:,1]]
        def level(x,z,h): return any(s.ok[x,z,k] and abs(s.h[x,z,k]-h)<=2 for k in range(K))
        def around(x,z,h): return sum(level(x+a,z+b,h) for a in(-1,0,1) for b in(-1,0,1) if a or b)
        taken=[]
        def far(p,m): return all((p[0]-q[0])**2+(p[2]-q[2])**2+4*(p[1]-q[1])**2>=m*m for q in taken)
        def pick(cand,m,limit,test):
            got=[]
            for i in rng.permutation(cand):
                if len(got)>=limit: break
                x,z,_=idx[i]; h=int(hh[i]); p=(x,h/16,z)
                if far(p,m) and test(x,z,h): taken.append(p); got.append(p)
            return got
        flat=ff<2
        # The middle, first come first served.
        mid=np.flatnonzero(flat&(d<S.get('cornucopiaRadius',9))&(d>1.5)&(abs(hh-S['floor']*16)<=S.get('floorPlay',10)))
        # Its chests, which fill up again and again. Room all around, so that they block no way.
        def front(x,y,z):
            sides=[k for k in range(4) if level(x+[1,-1,0,0][k],z+[0,0,1,-1][k],int(y)*16)]
            return max(sides,key=lambda k:(x+.5-H-cx)*[1,-1,0,0][k]+(z+.5-H-cz)*[0,0,1,-1][k])
        for gap in (4,3,2):
            if len(chests)<S.get('centreChests',6):
                for x,y,z in pick(mid,gap,S.get('centreChests',6)-len(chests),lambda x,z,h:h%16==0 and around(x,z,h)>=8 and s.ids[x,h//16,z]==0): chests.append((int(x),int(y),int(z),front(x,y,z)))
        new=len(chests)
        for x,y,z in pick(mid,1.7,S.get('cornucopia',28),lambda x,z,h:True): out.append((x+.5-H,y+.35,z+.5-H,0))
        taken.clear()
        # Chests that stand in the world.
        for t in tiles:
            if t['id'] not in('Chest','minecraft:chest') : continue
            x,y,z=t['x']+H,t['y'],t['z']+H
            near=any(0<=x+a<s.h.shape[0] and s.ok[x+a,z+b,k] and abs(s.h[x+a,z+b,k]/16-y)<1.3 for a in(-1,0,1) for b in(-1,0,1) for k in range(K))
            if near and s.c.shape and far((x,y,z),S.get('ownSpacing',5)) and s.ids[x,y+1,z]==0 and s.dist[x,z]<S['radius']-6 and len(out)<98: taken.append((x,y,z)); out.append((x+.5-H,y+1.15,z+.5-H,1))
        print('own chests',sum(1 for o in out if o[3]==1))
        roof=(cc-hh<11*16)
        ins=np.flatnonzero(flat&roof&(d>S.get('startRing',17)+7)&(d<R-6)&(hh%16==0))
        def bywall(x,z,h):
            y=h//16; return (any(s.full[x+a,y,z+b] and s.full[x+a,y+1,z+b] for a,b in((1,0),(-1,0),(0,1),(0,-1)))) and around(x,z,h)>=5
        for x,y,z in pick(ins,S.get('chestSpacing',8),S.get('chests',134)-sum(o[3]==1 for o in out),bywall):
            y0=int(y); f=max(range(4),key=lambda k:level(x+[1,-1,0,0][k],z+[0,0,1,-1][k],y0*16))
            chests.append((int(x),y0,int(z),f)); out.append((x+.5-H,y+1.15,z+.5-H,1))
        # Chests of the world itself, whether or not loot was counted for them. Then where things fall out of each.
        FACE={2:3,3:2,4:1,5:0}
        for x,y,z in np.argwhere(np.isin(s.ids,(54,146))&(s.dist<=R)[:,None,:]): chests.append((int(x),int(y),int(z),FACE.get(int(s.dat[x,y,z]),2)))
        def outside(x,y,z,f):
            for k in [f]+[k for k in range(4) if k!=f]:
                a,b=[1,-1,0,0][k],[0,0,1,-1][k]
                if level(x+a,z+b,y*16): return (x+.5+a*.95-H,y+.35,z+.5+b*.95-H)
            near=any(s.ok[x+a,z+b,k] and abs(s.h[x+a,z+b,k]/16-y)<2 for a in range(-2,3) for b in range(-2,3) for k in range(K))
            return (x+.5-H,y+1.15,z+.5-H) if near and s.passable[x,y+1,z] else None
        # One that nobody gets to, or with no room to open, stays a mere decoration.
        chests=[c+(outside(*c),) for c in chests]; chests=[c for c in chests if c[4]]
        # 4 marks those of the middle: the new ones, and the world's own that stand there.
        def middle(c): return s.dist[c[0],c[2]]<S.get('cornucopiaRadius',9) and abs(c[1]-S['floor'])*16<=S.get('floorPlay',10)+16
        chests=[c[:3]+(c[3]+4 if middle(c) else c[3],c[4]) for c in chests]
        print('chests in the middle',sum(c[3]>=4 for c in chests),'of them new',new,[(c[0]-H,c[1],c[2]-H) for c in chests if c[3]>=4])
        gr=np.flatnonzero(flat&~roof&(d>S.get('startRing',17)+9)&(d<R-6)&(ff==0))
        for x,y,z in pick(gr,S.get('groundSpacing',19),S.get('ground',90),lambda x,z,h:around(x,z,h)>=7): out.append((x+.5-H,y+.3,z+.5-H,2))
        rooms=0
        for x,y,z in pick(ins,S.get('indoorSpacing',4.5),S.get('indoors',110),lambda x,z,h:around(x,z,h)>=5): out.append((x+.5-H,y+.3,z+.5-H,4)); rooms+=1
        print('chests',len(chests),'open onto their top',sum(c[4][1]>c[1]+.5 for c in chests),'indoors',rooms)
        print('loot',{t:sum(1 for o in out if o[3]==t) for t in(0,1,2,4)},'of them only by ladder',sum(1 for o in out if not self_easy(s,o,H)))
        return out,chests

def self_easy(s,o,H):
    x,z=int(math.floor(o[0]+H)),int(math.floor(o[2]+H))
    return any(s.easy[x+a,z+b,k] and abs(s.h[x+a,z+b,k]/16-o[1])<1.6 for a in(-1,0,1) for b in(-1,0,1) for k in range(K))
