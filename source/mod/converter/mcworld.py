import zlib,gzip,struct,sys,os,numpy as np
def nbt(b):
    p=0
    def s():
        nonlocal p
        n=struct.unpack_from('>H',b,p)[0];p+=2+n;return b[p-n:p].decode('utf8','replace')
    def v(t):
        nonlocal p
        f={1:'b',2:'h',3:'i',4:'q',5:'f',6:'d'}.get(t)
        if f:
            x=struct.unpack_from('>'+f,b,p)[0];p+=struct.calcsize(f);return x
        if t==8:return s()
        if t in(7,11,12):
            n=struct.unpack_from('>i',b,p)[0];p+=4;w={7:1,11:4,12:8}[t];x=np.frombuffer(b,dtype={7:'u1',11:'>i4',12:'>i8'}[t],count=n,offset=p);p+=n*w;return x
        if t==9:
            k=b[p];n=struct.unpack_from('>i',b,p+1)[0];p+=5;return [v(k) for _ in range(n)]
        if t==10:
            d={}
            while True:
                k=b[p];p+=1
                if k==0:return d
                name=s();d[name]=v(k)
        raise ValueError(t)
    t=b[p];p+=1;s();return v(t)
def nib(a):
    o=np.empty(a.size*2,np.uint8);o[0::2]=a&15;o[1::2]=a>>4;return o
def load(d):
    out={};tes=[];ents=[]
    for f in sorted(os.listdir(d+'/region')):
        if not f.endswith('.mca'):continue
        b=open(d+'/region/'+f,'rb').read()
        for i in range(min(1024,len(b)//4)):
            o=struct.unpack_from('>I',b,i*4)[0]
            if not o:continue
            q=(o>>8)*4096
            if q+5>len(b):continue
            n=struct.unpack_from('>I',b,q)[0];raw=b[q+5:q+4+n]
            try:c=nbt(zlib.decompress(raw) if b[q+4]==2 else gzip.decompress(raw))
            except Exception as e:print('bad chunk',f,i,e);continue
            c=c.get('Level',c);out[c['xPos'],c['zPos']]=c;tes+=c.get('TileEntities',[]);ents+=c.get('Entities',[])
    return out,tes,ents
def grid(ch,x0,x1,z0,z1):
    ids=np.zeros((x1-x0,256,z1-z0),np.uint16);dt=np.zeros_like(ids,dtype=np.uint8)
    for (cx,cz),c in ch.items():
        X=cx*16-x0;Z=cz*16-z0
        if X<0 or Z<0 or X+16>ids.shape[0] or Z+16>ids.shape[2]:continue
        for s in c.get('Sections',[]):
            y=s['Y']*16
            a=s['Blocks'].astype(np.uint16)
            if 'Add' in s:a=a|(nib(s['Add']).astype(np.uint16)<<8)
            ids[X:X+16,y:y+16,Z:Z+16]=a.reshape(16,16,16).transpose(2,0,1)
            dt[X:X+16,y:y+16,Z:Z+16]=nib(s['Data']).reshape(16,16,16).transpose(2,0,1)
    return ids,dt
