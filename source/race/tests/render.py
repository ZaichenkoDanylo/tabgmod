import numpy as np,struct,sys
from PIL import Image
# palette by Mat order
C=[(62,64,70),(235,235,230),(205,45,40),(240,240,240),(225,228,232),(225,60,50),(150,150,155),(104,168,70),(74,130,54),(120,105,92),(98,74,44),(62,140,48),(30,200,255),(240,240,240),(245,180,40),(120,128,140),(0,0,0)]
b=open(sys.argv[1],'rb').read();o=0;T=[];N=[];K=[]
while o<len(b):
    m,n=struct.unpack_from('<ii',b,o);o+=8
    v=np.frombuffer(b,'<f4',n*3,o).reshape(-1,3,3);o+=n*12
    q=np.frombuffer(b,'<f4',n*3,o).reshape(-1,3,3)[:,0];o+=n*12
    T.append(v);N.append(q);K.append(np.full(len(v),m))
T=np.concatenate(T).astype(float);N=np.concatenate(N);K=np.concatenate(K)
def view(eye,at,fov,W,H,out):
    eye=np.array(eye,float);f=np.array(at,float)-eye;f/=np.linalg.norm(f);r=np.cross([0,1,0],f);r/=np.linalg.norm(r);u=np.cross(f,r)
    vis=np.einsum('ij,ij->i',N,eye-T[:,0])>0
    t=T[vis]-eye;k=K[vis];nn=N[vis]
    cam=np.stack([t@r,t@u,t@f],-1)
    s=H/2/np.tan(np.radians(fov/2))
    img=np.zeros((H,W,3),np.uint8);g=np.linspace(0,1,H)[:,None];img[:]=np.array([110,170,230])*(1-g[...,None])+np.array([200,225,245])*g[...,None]
    Z=np.full((H,W),1e9)
    lit=0.62+0.38*np.clip(nn@np.array([.4,.8,-.45]),0,1)
    out_t=[]
    for tri,m,l in zip(cam,k,lit):
        # near clip
        z=tri[:,2]
        if (z<.2).all():continue
        P=[]
        for i in range(3):
            a,c=tri[i],tri[(i+1)%3]
            if a[2]>=.2:P.append(a)
            if (a[2]>=.2)!=(c[2]>=.2):
                h=(.2-a[2])/(c[2]-a[2]);P.append(a+(c-a)*h)
        for i in range(1,len(P)-1):
            p=np.array([P[0],P[i],P[i+1]]);x=W/2+p[:,0]/p[:,2]*s;y=H/2-p[:,1]/p[:,2]*s
            x0,x1=int(max(0,x.min())),int(min(W-1,np.ceil(x.max())));y0,y1=int(max(0,y.min())),int(min(H-1,np.ceil(y.max())))
            if x1<x0 or y1<y0:continue
            d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
            if abs(d)<1e-9:continue
            X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1))
            A=((y[1]-y[2])*(X-x[2])+(x[2]-x[1])*(Y-y[2]))/d;B=((y[2]-y[0])*(X-x[2])+(x[0]-x[2])*(Y-y[2]))/d;Q=1-A-B
            iz=A/p[0,2]+B/p[1,2]+Q/p[2,2];ok=(A>=-1e-6)&(B>=-1e-6)&(Q>=-1e-6)&(iz>0)
            zz=np.where(ok,1/np.where(iz>0,iz,1),1e9);S=Z[y0:y1+1,x0:x1+1];w=zz<S
            if w.any():
                col=np.array(C[m],float)
                if m==13:
                    wp=np.stack([(X-W/2)*zz/s,(H/2-Y)*zz/s,zz],-1);ww=wp@np.stack([r,u,f])+eye
                    chk=(np.floor(ww[...,0]/1.0+.01)+np.floor(ww[...,2]/1.0+.01)+np.floor(ww[...,1]/.8))%2
                    c2=np.where(chk[...,None]>0,235,30)*l;img[y0:y1+1,x0:x1+1][w]=c2.repeat(3,-1)[w] if c2.shape[-1]==1 else c2[w]
                else: img[y0:y1+1,x0:x1+1][w]=col*l
                S[w]=zz[w]
    Image.fromarray(img).save(out)
view((-150,120,-190),(0,-5,0),50,1280,720,'/tmp/v1.png')
view((-108,3.2,-34),(-108,1.6,0),65,1280,720,'/tmp/v2.png')
view((62,3.5,14),(30,4,13),65,1280,720,'/tmp/v3.png')
