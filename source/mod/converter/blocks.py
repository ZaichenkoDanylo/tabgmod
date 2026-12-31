"""What each Minecraft 1.8 block becomes: boxes (in 1/16 m), looks and whether it is solid."""
from ids import look as colour, D16

OMIT = {0,30,31,32,175,55,63,64,71,69,77,143,93,94,149,150,107,131,132,193,194,195,196,197,183,184,185,186,187}
STAIRS = {53,67,108,109,114,128,134,135,136,156,163,164,180}
FENCES = {85,113,188,189,190,191,192}
PANES = {101,102,160}
SLABS = {44,126,182}
LEAVES = {18,161}
WATER = {8,9}
GLASS = {20,95}
RAILS = {27,28,66,157}
THIN = {171,70,72,147,148,111,78}
SOFT_SMALL = {37,38,39,40,50,75,76,51,59,141,142,140,144,83,92,117,127,176,177}
NATURAL = {1,2,3,12,13,82,60,14,15,16,21,24,4,48,56,73,74,79,80,88,110,121,174,179}
PARTIAL = STAIRS|FENCES|PANES|SLABS|RAILS|THIN|SOFT_SMALL|{139,96,167,65,106,68,54,146,26,145,116,151,154,10,11,166}

def is_full(i):
    """Opaque whole cubes: they hide what is behind them."""
    return i not in OMIT and i not in PARTIAL and i not in LEAVES and i not in WATER and i not in GLASS

PLAIN,PLANKS,BRICKS,LOG,LEAF,METAL,SMOOTH,ROOFY,CLOTH,GLASSY,WATERY,SHELF,HAY,COBBLE = range(14)
def pattern(i,d):
    if i in (5,125,126,188,189,190,191,192,53,134,135,136,163,164,85,58,54,96) or i==44 and d&7==2: return PLANKS
    if i in (45,98,108,109,112,113,114) or i in(43,44) and d&7 in (4,5,6): return BRICKS
    if i in (17,162): return LOG
    if i in LEAVES or i==106: return LEAF
    if i in (42,101,71,167,148,147,154,145,118): return METAL
    if i in (155,156,43,44,1,24,128) and not (i==1 and d in (0,1,3,5)): return SMOOTH
    if i in (35,171,26): return CLOTH
    if i in (20,95,102,160): return GLASSY
    if i in (79,80,78,174,165,169,172,181,179): return SMOOTH
    if i in WATER: return WATERY
    if i == 47: return SHELF
    if i == 170: return HAY
    if i in (4,48,67,139): return COBBLE
    return PLAIN

def looks(i,d):
    """(top, side, bottom), each ((r,g,b), pattern)."""
    c=colour(i,d); p=pattern(i,d); a=(c,p)
    dirt=((134,96,67),PLAIN)
    if i==2: return a,((118,112,64),PLAIN),dirt
    if i==3 and d==2: return a,dirt,dirt
    if i in (17,162) and d&12==0:
        end=(tuple(min(255,int(v*1.35)) for v in c),SMOOTH); return end,a,end
    if i==47: return ((162,130,78),PLANKS),a,((162,130,78),PLANKS)
    return a,a,a

# Directions: 0 +x, 1 -x, 2 +z, 3 -z (as in a stair's data).
DIRS=[(1,0),(-1,0),(0,1),(0,-1)]
def half(dr,lo,hi):
    """The half of a block on side dr."""
    return {0:(8,lo,0,16,hi,16),1:(0,lo,0,8,hi,16),2:(0,lo,8,16,hi,16),3:(0,lo,0,16,hi,8)}[dr]
def quarter(a,b,lo,hi):
    x,z=half(a,lo,hi),half(b,lo,hi)
    return (max(x[0],z[0]),lo,max(x[2],z[2]),min(x[3],z[3]),hi,min(x[5],z[5]))

def stair(i,d,near):
    dr,up=d&3,d&4
    base=(0,8,0,16,16,16) if up else (0,0,0,16,8,16)
    lo,hi=(0,8) if up else (8,16)
    def st(k):
        n,m=near(*DIRS[k]); return (m&3) if n in STAIRS and m&4==up else None
    opp=dr^1
    back=st(dr)
    if back is not None and back>>1!=dr>>1: return [base,quarter(dr,back,lo,hi)]       # outer corner
    front=st(opp)
    if front is not None and front>>1!=dr>>1: return [base,half(dr,lo,hi),quarter(opp,front,lo,hi)]  # inner corner
    return [base,half(dr,lo,hi)]

def arms(c,w,lo,hi,links):
    a,b=8-w,8+w; out=[c] if c else []
    for k,on in enumerate(links):
        if on: out.append([(8,lo,a,16,hi,b),(0,lo,a,8,hi,b),(a,lo,8,b,hi,16),(a,lo,0,b,hi,8)][k])
    return out

def shape(i,d,near,full,ladder_near):
    """(boxes, solid) of a block that isn't a whole cube."""
    if i in SLABS: return [(0,8,0,16,16,16) if d&8 else (0,0,0,16,8,16)],True
    if i in STAIRS: return stair(i,d,near),True
    if i in FENCES|PANES or i==139:
        links=[]
        for dx,dz in DIRS:
            n,_=near(dx,dz)
            links.append(full(n) or (i in FENCES and (n in FENCES or n==107)) or (i in PANES and (n in PANES or n in GLASS)) or (i==139 and n in (139,107)))
        if i in FENCES: return arms((6,0,6,10,16,10),1.5,6,15,links),True
        if i==139: return arms((4,0,4,12,16,12),3,0,14,links),True
        if not any(links): links=[True]*4
        return arms(None,1,0,16,links),True
    if i in RAILS or i in (171,111): return [(0,0,0,16,1,16)],False
    if i in (70,72,147,148): return [(1,0,1,15,1,15)],False
    if i==78: return [(0,0,0,16,2*(d&7)+2,16)],d&7>1
    if i==83: return [(3,0,3,5,16,5),(11,0,10,13,16,12)],False
    if i==92: return [(1,0,1,15,8,15)],False
    if i==117: return [(7,0,7,9,14,9),(3,0,3,13,2,13)],False
    if i==127: return [(5,5,5,11,12,11)],False
    if i==176: return [(7,0,7,9,16,9)],False
    if i==177: return [{2:(1,0,14,15,13,16),3:(1,0,0,15,13,2),4:(14,0,1,16,13,15),5:(0,0,1,2,13,15)}.get(d,(1,0,14,15,13,16))],False
    if i in (37,38,39,40): return [(7,0,7,9,7,9),(5,7,5,11,12,11)],False
    if i in (50,75,76): return [(7,0,7,9,10,9)],False
    if i==51: return [(3,0,3,13,12,13)],False
    if i in (59,141,142): return [(3,0,3,13,3+(d&7)*1.5,13)],False
    if i==140: return [(5,0,5,11,6,11)],False
    if i==144: return [{2:(4,4,8,12,12,16),3:(4,4,0,12,12,8),4:(8,4,4,16,12,12),5:(0,4,4,8,12,12)}.get(d&7,(4,0,4,12,8,12))],False
    if i in (96,167):
        if ladder_near: return [],False
        if d&4: return [{0:(0,0,13,16,16,16),1:(0,0,0,16,16,3),2:(13,0,0,16,16,16),3:(0,0,0,3,16,16)}[d&3]],False
        return [(0,13,0,16,16,16) if d&8 else (0,0,0,16,3,16)],True
    if i==65: return [{2:(0,0,14,16,16,16),3:(0,0,0,16,16,2),4:(14,0,0,16,16,16),5:(0,0,0,2,16,16)}.get(d,(0,0,14,16,16,16))],False
    if i==68: return [{2:(0,4,14,16,12,16),3:(0,4,0,16,12,2),4:(14,4,0,16,12,16),5:(0,4,0,2,12,16)}.get(d,(0,4,14,16,12,16))],False
    if i==106: return [b for k,b in ((1,(0,0,15,16,16,16)),(2,(0,0,0,1,16,16)),(4,(0,0,0,16,16,1)),(8,(15,0,0,16,16,16))) if d&k],False
    if i in (54,146): return [(1,0,1,15,14,15)],True
    if i==26: return [(0,0,0,16,9,16)],True
    if i==145: return [(2,0,2,14,4,14),(5,4,5,11,10,11),(3,10,0,13,16,16)],True
    if i==116: return [(0,0,0,16,12,16)],True
    if i==151: return [(0,0,0,16,6,16)],True
    if i==154: return [(0,10,0,16,16,16),(4,4,4,12,10,12)],True
    if i in (10,11): return [(0,0,0,16,14,16)],True
    raise KeyError(i)
