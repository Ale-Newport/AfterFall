import numpy as np,glob,gzip,base64
from pathlib import Path
def save(b,n):
 Path(n+'.txt').write_bytes(base64.b64encode(gzip.compress(b,compresslevel=4,mtime=0)))
rows=np.concatenate([np.fromfile(f,dtype='f4').reshape(-1,7) for f in sorted(glob.glob('houses???'))])
k=rows.view('i4')[:,5]
total=int(np.count_nonzero(k<17))
import json
expected=json.loads(Path('export.json').read_text())['buildings']
if total!=expected or len(glob.glob("houses???"))!=128:
 raise ValueError(f"Expected {expected} buildings across 128 rows, found {total}")
print('buildings',total)
order=np.lexsort((rows[:,0],np.floor(rows[:,1]/512),np.floor(rows[:,0]/512)))
a=rows[order]
packed=np.zeros((len(a),6),dtype='<u2')
xy=np.clip(np.rint(a[:,:2]*16),0,65536*16-1).astype('i4')
packed[:,0:2]=xy%65536
packed[:,2:4]=np.rint(a[:,2:4]*100)
packed[:,4]=np.rint((a[:,4]%360)*100)
packed[:,5]=(xy[:,0]>>16)+((xy[:,1]>>16)<<4)+(a.view('i4')[:,5]<<8)
raw=packed.tobytes()+a.view('i4')[:,6].astype('u1').tobytes()
save(raw,'build')
paths=b''.join(Path(p).read_bytes() for p in ['network']+sorted(glob.glob('streets???')))
save(paths,'paths')
for tag in ['base','ground']:
 Path(tag+'.txt').write_bytes(base64.b64encode(Path(tag+'.jpg').read_bytes()))
