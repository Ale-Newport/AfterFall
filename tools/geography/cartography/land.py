import numpy as np
from PIL import Image,ImageFilter
import json,struct
from pathlib import Path
N=4096
a=np.memmap("terrain",dtype=np.uint8,mode='r',shape=(N,N,12))
h=(a[:,:,0].astype('f')+a[:,:,1].astype('f')*256)/50
print('elevation percentiles',np.percentile(h,[1,10,20,50,80,95,99,100]))
trees=np.fromfile("trees",dtype=np.uint8).reshape(N,N)
print('trees',trees.sum(),trees.max())
def smooth(v,r):
 return np.array(Image.fromarray(np.minimum(v*1.,255).astype('uint8')).filter(ImageFilter.GaussianBlur(r)),dtype='f')/255
t=smooth(trees.astype('f')*42,1.25)
dy,dx=np.gradient(h,16)
shade=np.clip((dx+dy)*.96,-.45,.33)
rng=np.random.default_rng(45678)
out=np.zeros((N,N,3),np.uint8)
for j in range(0,N,256):
 s=slice(j,j+256)
 H=h[s]
 b=a[s,:,2:].astype('f')/255
 def rgb(n):return np.array([n>>16,(n>>8)&255,n&255],dtype='f')
 c=np.zeros((256,N,3),dtype='f')+rgb(0xe4e2c5)
 def mix(col,w):
  global c
  c+=(rgb(col)-c)*np.clip(w,0,1)[:,:,None]
 mix(0xe8d69e,b[:,:,1]*.91)
 mix(0xdab591,b[:,:,5]*.94)
 mix(0xcac2a6,b[:,:,7]*.7)
 mix(0xb6ad97,b[:,:,8]*.39+np.clip((H-125)/650,0,.65))
 mix(0x9ec4b5,b[:,:,4])
 mix(0xf7e3b5,b[:,:,6])
 mix(0x83a88b,b[:,:,0]*.8)
 mix(0x487b66,t[s]*1.55)
 mix(0xede6d5,b[:,:,2]*1.1)
 mix(0xf7f8f3,b[:,:,3])
 v=np.clip(np.hypot(dy[s],dx[s]),0,.5)
 lines=np.clip(1-abs((H+25)%50-25)/np.maximum(0.1,10*v),0,1)*np.minimum(1,15*v)
 c*= (1+shade[s]*.84-lines*.095)[:,:,None]
 water=(H<12)
 mix(0x70aebf,water)
 mix(0x468698,water*np.clip((12-H)/11,0,1)*.86)
 c+=rng.normal(0,1.8,(256,N,1))
 out[s]=np.clip(c,0,255)
out.tofile("ground.rgb")
Image.fromarray(out).save("ground.jpg",quality=91,subsampling=0)
with open("waters","wb") as f:
 for l in json.load(open('lakes.json')):f.write(struct.pack('fff',l['x'],l['y'],l['r']))
