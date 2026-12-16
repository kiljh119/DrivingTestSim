import numpy as np,pickle,sys,os,io
sys.path.insert(0,'.')
import strip as S
from scipy.ndimage import uniform_filter
from scipy.spatial import cKDTree
from PIL import Image
S.Z=17
X0,Y0=-900,-3500; st=4.0; nx,ny=1400,1125
D=pickle.load(open('out.pkl','rb')); ax=np.concatenate([l['p'][:,:2] for l in D['LANES'] if not l['leg']])
gx=X0+st*(np.arange(nx)+.5); gy=Y0+st*(np.arange(ny)+.5); X,Y=np.meshgrid(gx,gy); P=np.stack([X.ravel(),Y.ravel()],1)
d=cKDTree(ax).query(P,distance_upper_bound=450)[0]; m=d<440
acc=np.zeros((len(P),3)); acc2=np.zeros(len(P)); Q=P[m]
for ox in (-1.2,0,1.2):
    for oy in (-1.2,0,1.2):
        c=S.sample(Q+[ox,oy]).astype(float); acc[m]+=c/9; acc2[m]+=c.sum(1)**2/9
r,g,b=acc[:,0],acc[:,1],acc[:,2]; s=acc.sum(1)+1; tex=np.sqrt(np.maximum(0,acc2-acc.sum(1)**2))/s; ex=(2*g-r-b)/s
np.savez_compressed('gr.npz',ex=ex.reshape(ny,nx),s=s.reshape(ny,nx),tex=tex.reshape(ny,nx),m=m.reshape(ny,nx))
print(np.percentile(ex[m],[5,25,50,75,95]),np.percentile(s[m],[5,25,50,75,95]))
im=acc.reshape(ny,nx,3)[::-1].astype(np.uint8); Image.fromarray(im).save('gr_sat.png')
