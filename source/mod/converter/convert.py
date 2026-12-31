"""Turns a Minecraft (1.8 or older) world into a map file for the Hunger Games TABG mod.

    python3 convert.py <world folder> <map settings .json> <out folder>

Writes <id>.hgmap: pedestals, loot and everything players see and touch. Put it into
BepInEx/plugins/HungerGames.Maps on the server and in every player's game.
Needs numpy and numba.
"""
import sys,json,struct,zlib,collections,time
import numpy as np
from numba import njit
import mcworld,blocks as B,textures as TX
from walk import Walker

LINKED=B.FENCES|B.PANES|{139}
DIR6=[(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)]

@njit(cache=True)
def flood(open_,seeds):
    X,Y,Z=open_.shape; seen=np.zeros((X,Y,Z),np.bool_)
    stack=[(int(a),int(b),int(c)) for a,b,c in seeds]
    for a,b,c in stack: seen[a,b,c]=True
    while stack:
        a,b,c=stack.pop()
        for dx,dy,dz in ((1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)):
            x,y,z=a+dx,b+dy,c+dz
            if 0<=x<X and 0<=y<Y and 0<=z<Z and open_[x,y,z] and not seen[x,y,z]:
                seen[x,y,z]=True; stack.append((x,y,z))
    return seen

@njit(cache=True)
def rects(m,limit):
    """Covers equal labels (>0) of a 2D array with rectangles: (u,v,width,height,label)."""
    U,V=m.shape; m=m.copy(); out=[]
    for v in range(V):
        for u in range(U):
            k=m[u,v]
            if k<=0: continue
            eu=(u//limit+1)*limit; ev=(v//limit+1)*limit
            w=1
            while u+w<min(U,eu) and m[u+w,v]==k: w+=1
            h=1
            while v+h<min(V,ev):
                ok=True
                for a in range(u,u+w):
                    if m[a,v+h]!=k: ok=False; break
                if not ok: break
                h+=1
            m[u:u+w,v:v+h]=0
            out.append((u,v,w,h,k))
    return out

def join(rs):
    """Joins rectangles that share a whole edge, first along u, then along v."""
    for a,b in ((0,1),(1,0)):
        rows=collections.defaultdict(list)
        for r in set(rs): rows[r[b],r[b+2]].append((r[a],r[a+2]))
        rs=[]
        for (lo,hi),spans in rows.items():
            spans.sort(); cur=list(spans[0])
            for s,e in spans[1:]+[(1<<30,0)]:
                if s==cur[1]: cur[1]=e; continue
                rs.append((cur[0],lo,cur[1],hi) if a==0 else (lo,cur[0],hi,cur[1])); cur=[s,e]
    return rs

class Mesh:
    """Quads in 1/16 m, grouped by a key."""
    def __init__(self): self.q=collections.defaultdict(list); self.later=collections.defaultdict(list)
    def box_face(self,key,axis,sign,plane,u0,v0,u1,v1): self.later[key,axis,sign,plane].append((u0,v0,u1,v1))
    def flush(self):
        for (key,axis,sign,plane),rs in self.later.items():
            for r in join(rs): self.rect(key,axis,sign,plane,*r)
        self.later.clear()
    def rect(self,key,axis,sign,plane,u0,v0,u1,v1):
        # axes: u,v are the two others, in x,y,z order. Front is where the axis' sign points,
        # for Unity's clockwise triangles after z was flipped (see write()).
        def p(u,v):
            c=[u,v]; c.insert(axis,plane); return c
        a,b,c,d=p(u0,v0),p(u1,v0),p(u1,v1),p(u0,v1)
        self.q[key].append((a,b,c,d) if (sign>0)==(axis!=1) else (a,d,c,b))

def main(world,settings,out,fill=None):
    t0=time.time(); S=json.load(open(settings))
    cx,cy,cz=S['centre']; R=S['radius']; far=S['sceneryRadius']; half=(far+15)//16*16+16
    ch,tiles,_=mcworld.load(world); ids,dat=mcworld.grid(ch,-half,half,-half,half)
    H=int(np.flatnonzero((ids>0).any((0,2))).max())+4; ids=np.pad(ids,((0,0),(0,8),(0,0))); dat=np.pad(dat,((0,0),(0,8),(0,0))); ids=ids[:,:H].astype(np.int32); dat=dat[:,:H].astype(np.int32)
    X,Z=np.meshgrid(np.arange(-half,half)+.5,np.arange(-half,half)+.5,indexing='ij'); dist=np.hypot(X-cx,Z-cz)
    # Scenery nobody can reach is made of bigger cubes, the farther the bigger.
    for size,start in ((2,R+8),(4,R+28)):
        X4=ids.shape[0]//size; keep=dist[::size,::size]>start; keep=np.repeat(np.repeat(keep,size,0),size,1)
        HH=ids.shape[1]//size*size
        for arr in (ids,dat):
            c=arr[size//2::size,size//2:HH:size,size//2::size]; c=np.repeat(np.repeat(np.repeat(c,size,0),size,1),size,2)
            arr[:,:HH]=np.where(keep[:,None,:],c,arr[:,:HH])
    N=int(ids.max())+1
    full=np.array([B.is_full(i) for i in range(N)]); partial=np.array([i in B.PARTIAL for i in range(N)])
    leaves=np.array([i in B.LEAVES for i in range(N)]); glass=np.array([i in B.GLASS for i in range(N)]); water=np.array([i in B.WATER for i in range(N)])
    natural=np.array([i in B.NATURAL for i in range(N)])
    if fill is not None: ids[fill[:,:ids.shape[1]]]=1; dat[fill[:,:ids.shape[1]]]=0
    # Small holes in the crowns of trees cost a lot of faces and nobody misses them.
    for _ in range(2):
        L=leaves[ids]; n=np.zeros(ids.shape,np.int8)
        for a in range(3):
            for s_ in (1,-1): n+=np.roll(L,s_,a)
        hole=(ids==0)&(n>=4); below,above=np.roll(ids,1,1),np.roll(ids,-1,1)
        db,da=np.roll(dat,1,1),np.roll(dat,-1,1)
        use=hole&(leaves[below]|leaves[above]); dat=np.where(use,np.where(leaves[below],db,da),dat); ids=np.where(use,np.where(leaves[below],below,above),ids)
    # Under snow the sides of grass are white. Tall plants keep their kind in the lower half.
    dat=np.where(np.isin(ids,(2,110))&np.isin(np.roll(ids,-1,1),(78,80)),TX.SNOWY,dat)
    F=full[ids]
    openc=~F; inside=dist<=R+6
    openc&=(inside|(dist<=far)[:, :])[:,None,:]
    low=np.zeros_like(openc); low[:,S['sceneryFloor']:,:]=True
    openc&=low|inside[:,None,:]
    seen=flood(openc,np.argwhere(openc[:,H-1,:])[:,[0,1]].astype(np.int64)@np.array([[1,0,0],[0,0,1]]) + np.array([0,H-1,0]))
    print('open cells',seen.sum(),'%.1fs'%(time.time()-t0))

    # Looks of whole blocks, per direction.
    table=[]; index={}
    def lk(l,tex=None):
        l=(tuple(int(v) for v in l[0]),int(l[1]),tex)
        if l not in index: index[l]=len(table); table.append(l)
        return index[l]
    code=ids*16+dat; used=np.unique(code); face=np.zeros((6,N*16),np.int32)
    for k in used:
        i,d=int(k)>>4,int(k)&15
        if i in B.OMIT or i==166 or i in TX.PLANTS: continue
        a,b,c=B.looks(i,d); s=TX.sides(i,d)
        for n,l in enumerate((b,b,a,c,b,b)): face[n,k]=lk(l,s[n])+1
    plain=lk(((200,230,240),B.GLASSY))+1
    # Far away only the shape matters: one kind of rock merges into bigger pieces.
    rock=np.isin(code,[1*16+k for k in range(7)]+[13*16,3*16+1])
    vis=code.copy(); vis[rock&(dist>R+8)[:,None,:]]=16

    see=Mesh(); touch=Mesh(); CH=S.get('chunk',96)
    def ck(x,z): return (int(x)//CH,int(z)//CH,int(dist[min(int(x),2*half-1),min(int(z),2*half-1)]>R+8))
    solidfull=(F|(glass[ids])|(ids==166))
    kind=np.where(natural[ids],1,2)
    visible_cube=(F&(ids!=166))|leaves[ids]|glass[ids]
    for a,(dx,dy,dz) in enumerate(DIR6):
        axis=a//2; sign=1 if a%2==0 else -1
        nseen=np.roll(seen,(-dx,-dy,-dz),(0,1,2)); nids=np.roll(ids,(-dx,-dy,-dz),(0,1,2)); ndat=np.roll(dat,(-dx,-dy,-dz),(0,1,2))
        edge=[slice(None)]*3; edge[axis]=-1 if sign>0 else 0; nseen=nseen.copy(); nseen[tuple(edge)]=False
        L=face[a][vis]
        show=visible_cube&nseen
        show&=~(leaves[ids]&leaves[nids]); show&=~(glass[ids]&glass[nids])
        show&=(dist<=far-1)[:,None,:]
        # The glass round the map stays plain: frames all over the sky would only disturb.
        L=np.where(glass[ids]&(dist>R-6)[:,None,:],plain,L)
        L=np.where(show,L,0)
        T=np.where(solidfull&nseen&~(glass[nids]|(nids==166))&inside[:,None,:],kind,0)
        for s in range(ids.shape[axis]):
            plane=(s+(1 if sign>0 else 0))*16
            for arr,mesh in ((L,see),(T,touch)):
                m=np.take(arr,s,axis)
                if not m.any(): continue
                for u,v,w,h,k in rects(np.ascontiguousarray(m),CH):
                    x,z=(s,v) if axis==0 else (u,v) if axis==1 else (u,s)
                    mesh.rect((k-1,)+ck(x,z),axis,sign,plane,u*16,v*16,(u+w)*16,(v+h)*16)
    print('cubes: seen quads',sum(map(len,see.q.values())),'solid',sum(map(len,touch.q.values())),'%.1fs'%(time.time()-t0))

    # Everything else, box by box.
    ladders=set(map(tuple,np.argwhere(ids==65))); boxes={}
    def near_ladder(x,y,z): return any((x+a,y+b,z+c) in ladders for a in(-1,0,1) for b in(-2,-1,0,1) for c in(-1,0,1) if abs(a)+abs(c)<2)
    ramps=[]
    P=partial[ids]&seen&((dist<=R+3)[:,None,:])&(ids!=166)
    for x,y,z in np.argwhere(P):
        i,d=int(ids[x,y,z]),int(dat[x,y,z])
        if i in TX.PLANTS: continue
        chest=i in(54,146) and dist[x,z]<=R
        def near(a,b,y=y): return int(ids[x+a,y,z+b]),int(dat[x+a,y,z+b])
        bs,solid=B.shape(i,d,near,lambda n:bool(full[n]) if n<N else False,i in(96,167) and near_ladder(x,y,z))
        o=(x*16,y*16,z*16)
        ramp=i in B.STAIRS and not d&4
        if solid and not ramp: boxes[x,y,z]=bs
        for b in bs:
            for a,(dx,dy,dz) in enumerate(DIR6):
                axis=a//2; sign=1 if a%2==0 else -1; pl=b[axis+3] if sign>0 else b[axis]
                if pl==(16 if sign>0 else 0):
                    nx,ny,nz=x+dx,y+dy,z+dz
                    if 0<=ny<H and F[nx,ny,nz]: continue
                    if i in B.SLABS and axis!=1 and ids[nx,ny,nz] in B.SLABS and (dat[nx,ny,nz]&8)==(d&8): continue
                    if axis!=1 and ids[nx,ny,nz]==i and i in LINKED: continue
                    if axis==1 and 0<=ny<H and ids[nx,ny,nz]==i and i in LINKED: continue
                ax=[k for k in range(3) if k!=axis]
                args=(axis,sign,o[axis]+pl,o[ax[0]]+b[ax[0]],o[ax[1]]+b[ax[1]],o[ax[0]]+b[ax[0]+3],o[ax[1]]+b[ax[1]+3])
                args=tuple(int(round(v)) for v in args)
                if not chest: see.box_face((face[a,i*16+d]-1,)+ck(x,z),*args)
                if solid and not ramp and inside[x,z]: touch.box_face((1,)+ck(x,z),*args)
        if ramp and inside[x,z]: ramps.append((x,y,z,d&3,True))
    see.flush(); touch.flush()
    # Plants: two sheets that cross, with a front on either side.
    plants=0
    for x,y,z in np.argwhere(np.isin(ids,list(TX.PLANTS))&seen&(dist<=R+3)[:,None,:]):
        i,d=int(ids[x,y,z]),int(dat[x,y,z]); t=TX.plant(i,d,int(dat[x,y-1,z]) if ids[x,y-1,z]==i else None)
        l=(lk((B.colour(i,d),B.LEAF),t),)+ck(x,z); x0,y0,z0=x*16,y*16,z*16; x1,y1,z1=x0+16,y0+16,z0+16; plants+=1
        for (ax,az),(bx,bz) in (((x0,z0),(x1,z1)),((x0,z1),(x1,z0))):
            q=([ax,y0,az],[bx,y0,bz],[bx,y1,bz],[ax,y1,az]); see.q[l]+=[q,q[::-1]]
    print('plants',plants)
    # Water: its surface, and its columns for swimming.
    W=water[ids]&seen&(dist<=R+3)[:,None,:]
    for y in np.flatnonzero(W.any((0,2))):
        surf=W[:,y]&~water[ids[:,y+1]]
        for u,v,w,h,k in rects(np.where(surf,1,0),CH):
            see.rect((lk(((52,90,200),B.WATERY),TX.WATER),)+ck(u,v),1,1,int(y)*16+14,u*16,v*16,(u+w)*16,(v+h)*16)
    pools=[]
    for x,z in np.argwhere(W.any(1)):
        ys=np.flatnonzero(W[x,:,z]); cut=np.flatnonzero(np.diff(ys)>1)+1
        for run in np.split(ys,cut): pools.append((x,z,int(run[0])*16,int(run[-1])*16+14))
    # Natural steps get an invisible slope, so running uphill doesn't mean jumping on every block.
    passable=np.array([(i in B.OMIT) or (i in B.PARTIAL and i in B.SOFT_SMALL|B.RAILS|B.THIN|{65,106,68}) or i in B.LEAVES for i in range(N)])[ids]
    nat=natural[ids]&F
    G=nat&inside[:,None,:]
    up1=np.roll(passable,-1,1); up2=np.roll(passable,-2,1)
    lower=passable&np.roll(nat,1,1)&up1&up2      # stand here, on natural ground, with headroom
    for k,(dx,dz) in enumerate(B.DIRS):
        step=np.roll(nat&up1&up2,(-dx,-dz),(0,2))
        for x,y,z in np.argwhere(lower&step&seen&inside[:,None,:]): ramps.append((int(x),int(y),int(z),k,False))
    have={(r[0],r[1],r[2]):r[3] for r in ramps if r[4]}
    def closed(x,y,z): return bool(solidfull[x,y,z])
    slopes=collections.defaultdict(list)
    for x,y,z,k,isstair in ramps:
        kind_=1 if isstair else 0; cross=z if k<2 else x
        slopes[kind_,k,(x if k<2 else z),y,(x if k<2 else z)//CH,cross//CH].append(cross)
        if not isstair: continue
        x0,y0,z0=x*16,y*16,z*16; x1,y1,z1=x0+16,y0+16,z0+16; key=(1,)+ck(x,z); dx,dz=B.DIRS[k]
        if not closed(x+dx,y,z+dz):
            if k<2: touch.box_face(key,0,1 if k==0 else -1,x1 if k==0 else x0,y0,z0,y1,z1)
            else: touch.box_face(key,2,1 if k==2 else -1,z1 if k==2 else z0,x0,y0,x1,y1)
        if y>0 and not closed(x,y-1,z): touch.box_face(key,1,-1,y0,x0,z0,x1,z1)
        for s in (-1,1):
            n=(x,y,z+s) if k<2 else (x+s,y,z)
            if closed(*n) or have.get(n)==k: continue
            if k<2:
                lx,hx=(x0,x1) if k==0 else (x1,x0); zz=z0 if s<0 else z1
                t=[[lx,y0,zz],[hx,y0,zz],[hx,y1,zz],[hx,y1,zz]]; keep=(s>0)==(k==0)
            else:
                lz,hz=(z0,z1) if k==2 else (z1,z0); xx=x0 if s<0 else x1
                t=[[xx,y0,lz],[xx,y0,hz],[xx,y1,hz],[xx,y1,hz]]; keep=(s>0)==(k==3)
            touch.q[key].append(tuple(t) if keep else (t[0],t[3],t[2],t[1]))
    touch.flush()
    for (kind_,k,along,y,_,_),cs in slopes.items():
        cs=sorted(set(cs)); start=prev=cs[0]
        for c in cs[1:]+[None]:
            if c is not None and c==prev+1: prev=c; continue
            a0,a1,b0,b1=along*16,along*16+16,start*16,prev*16+16
            ya,yb=(y*16,y*16+16) if k in(0,2) else (y*16+16,y*16)
            q=([a0,ya,b0],[a1,yb,b0],[a1,yb,b1],[a0,ya,b1]) if k<2 else ([b0,ya,a0],[b1,ya,a0],[b1,yb,a1],[b0,yb,a1])
            touch.q[(kind_,)+(ck(along,start) if k<2 else ck(start,along))].append((q[0],q[3],q[2],q[1]))
            start=prev=c
    print('all: seen quads',sum(map(len,see.q.values())),'solid',sum(map(len,touch.q.values())),'ramps',len(ramps),'%.1fs'%(time.time()-t0))

    # ---------------------------------------------------------------- pedestals and loot
    walker=Walker(ids,dat,F|glass[ids]|(ids==166),boxes,ramps,ladders,W,passable|water[ids],dist,half,S)
    if S.get('seal') and fill is None:
        # This map is a thin shell over older ground: whoever fell through a hole would never get out.
        # So fill what one can enter but not leave, and begin again.
        fill=np.zeros((ids.shape[0],256+8,ids.shape[2]),bool)
        for x,z,k in np.argwhere(walker.lost):
            if walker.c[x,z,k]<90000: fill[x,walker.h[x,z,k]//16:walker.c[x,z,k]//16,z]=True
        print('sealed',fill.sum()); return main(world,settings,out,fill)
    # 'pedestals' of a scattered map only say where walking begins.
    scattered=S.get('style')=='scattered'
    (spots,S['pedestals']),chests=(walker.scatter(),[]) if scattered else ((None,S['pedestals']),[])
    if not scattered: spots,chests=walker.spots(tiles)
    opening={c[:3] for c in chests}
    for x,y,z in np.argwhere(np.isin(ids,(54,146))&seen&(dist<=R)[:,None,:]):
        if (x,y,z) in opening: continue
        o=np.array([x*16,y*16,z*16]); b=(1,0,1,15,14,15); k=ids[x,y,z]*16+dat[x,y,z]
        for a in range(6):
            axis=a//2; sign=1 if a%2==0 else -1; ax=[n for n in range(3) if n!=axis]
            see.rect((face[a,k]-1,)+ck(x,z),axis,sign,int(o[axis]+(b[axis+3] if sign>0 else b[axis])),int(o[ax[0]]+b[ax[0]]),int(o[ax[1]]+b[ax[1]]),int(o[ax[0]]+b[ax[0]+3]),int(o[ax[1]]+b[ax[1]+3]))
    # Players' games build the chests, since those open; here is only what makes the new ones solid.
    for x,y,z,_,_ in [c for c in chests if ids[c[0],c[1],c[2]] not in(54,146)]:
        o=np.array([x*16,y*16,z*16])
        b=(1,0,1,15,14,15)
        for a in range(6):
            axis=a//2; sign=1 if a%2==0 else -1; ax=[k for k in range(3) if k!=axis]
            touch.rect((1,)+ck(x,z),axis,sign,int(o[axis]+(b[axis+3] if sign>0 else b[axis])),int(o[ax[0]]+b[ax[0]]),int(o[ax[1]]+b[ax[1]]),int(o[ax[0]]+b[ax[0]+3]),int(o[ax[1]]+b[ax[1]+3]))

    # ---------------------------------------------------------------- files
    ox,oy,oz=(half+cx)*16,cy*16,(half+cz)*16
    def conv(q):  # Minecraft's south is +z, Unity's north is +z: flip it, which also turns the winding.
        a=np.array(q,np.float64); a[...,0]-=ox; a[...,1]-=oy; a[...,2]=oz-a[...,2]; return np.round(a[:,::-1]).astype('<i2')
    buf=bytearray(); low_,high_=0,0
    buf+=struct.pack('<H',len(table))
    def text(t): t=t.encode(); assert len(t)<128; return struct.pack('<B',len(t))+t
    for (c,p,t) in table: t=t or TX.Tex(''); buf+=struct.pack('<4B',*c,p)+text(t.name)+text(t.over)+struct.pack('<5B',*t.tint,t.map,t.flags)
    for mesh in (see,touch):
        buf+=struct.pack('<H',len(mesh.q))
        for key in sorted(mesh.q):
            a=conv(mesh.q[key]); buf+=struct.pack('<HBi',int(key[0]),key[3],len(a)); buf+=a.reshape(-1,3).T.tobytes(); low_=min(low_,int(a[...,1].min())) if not key[3] else low_; high_=max(high_,int(a[...,1].max())) if not key[3] else high_
    lad=[]
    for x,z in sorted({(a,c) for a,_,c in ladders if dist[a,c]<=R}):
        ys=sorted(b for a,b,c in ladders if (a,c)==(x,z)); st=[ys[0]]; pv=ys[0]
        runs=[]
        for v in ys[1:]+[None]:
            if v is None or v!=pv+1 or dat[x,v,z]!=dat[x,pv,z]:
                runs.append((st[0],pv+1)); st=[v]
            pv=v
        for a,b in runs:
            f={2:(0,1),3:(0,-1),4:(1,0),5:(-1,0)}.get(int(dat[x,a,z]),(0,1))   # towards the wall
            lad.append((x*16+8-ox,a*16-oy,oz-(z*16+8),b*16-oy,f[0],-f[1]))
    buf+=struct.pack('<H',len(lad))
    for l in lad: buf+=struct.pack('<4h2b',*[int(round(v)) for v in l])
    buf+=struct.pack('<i',len(pools))
    for x,z,a,b in pools: buf+=struct.pack('<4h',int(x*16+8-ox),int(oz-(z*16+8)),int(a-oy),int(b-oy))
    # First what the server needs, so that it doesn't have to unpack the rest.
    s=bytearray(b'HGM6'+bytes([1 if scattered else 0,16]))+text(S['title'])+text(S['by'])+struct.pack('<3f',R,low_/16,high_/16); st=S['pedestals']; s+=struct.pack('<H',len(st))
    for x,y,z in st: s+=struct.pack('<3f',x+.5-cx,y-cy,cz-(z+.5))
    spots=[q for q in spots if q[3]!=1]   # what chests hold is not on the map
    s+=struct.pack('<H',len(spots))
    for x,y,z,t in spots: s+=struct.pack('<3fB',x-cx,y-cy,cz-z,t)
    s+=struct.pack('<H',len(chests))
    for x,y,z,f,(a,b,c) in chests: s+=struct.pack('<3fB3f',x-half+.5-cx,y-cy,cz-(z-half+.5),f,a-cx,b-cy,cz-c)
    raw=bytes(s+buf); co=zlib.compressobj(9,zlib.DEFLATED,-15); z=co.compress(raw)+co.flush()
    open(f"{out}/{S['id']}.hgmap",'wb').write(z); print(S['id'],len(raw),'->',len(z),'heights',low_/16,high_/16)
    print('looks',len(table),'groups',len(see.q),len(touch.q),'%.1fs'%(time.time()-t0))

main(*sys.argv[1:4])
