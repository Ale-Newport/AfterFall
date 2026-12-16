from PIL import Image,ImageDraw,ImageFont
import json,os,math
from pathlib import Path
out=Path.cwd()
meta=json.loads(Path('export.json').read_text())
total=f"{meta['buildings']:,}".replace(',','.')
revision=meta['revision']
mapimg=Image.open("base.png")
mapimg.save('base.jpg',quality=93,subsampling=0)
N=4096
navy='#142f37'; ink='#1b353a';paper='#faf7ee';teal='#0b716d';muted='#476065'
def font(size,i=0):
 return ImageFont.truetype('/System/Library/Fonts/Avenir Next.ttc',size,index=i)
def ital(size):return ImageFont.truetype('/System/Library/Fonts/Supplemental/Georgia Italic.ttf',size)
canvas=Image.new("RGB",(4320,4760),paper);ox,oy=112,332
canvas.paste(mapimg,(ox,oy));del mapimg
d=ImageDraw.Draw(canvas)
def txt(x,y,s,sz=36,colour=ink,f=0,an='lm',stroke=0):
 d.text((x,y),s,font=font(sz,f) if f>=0 else ital(sz),fill=colour,anchor=an,stroke_width=stroke,stroke_fill=paper)
def tracked(x,y,s,size,spacing,clr,f=0,center=False):
 ft=font(size,f)
 if center:x-=(sum(ft.getlength(c) for c in s)+spacing*(len(s)-1))/2
 for c in s:
  d.text((x,y),c,font=ft,fill=clr,anchor='lm');x+=ft.getlength(c)+spacing
d.rectangle((0,0,4320,260),fill=navy)
tracked(112,65,'AFTERFALL',38,10,'#efbd74',0)
txt(106,168,'Kessel Basin',112,paper,0)
txt(4208,94,'MAPA GENERAL',52,paper,2,'rm')
txt(4208,178,'65,536 × 65,536 km    /    Norte arriba    /    Semilla 20261107',38,'#c1d9d4',5,'rm')
d.rectangle((ox-1,oy-1,ox+N,oy+N),outline=ink,width=4)
for i in range(8):
 u=ox+256+i*512;v=oy+256+i*512
 for y in (oy-35,oy+N+36):txt(u,y,chr(65+i),32,muted,2,'mm')
 for x in (ox-51,ox+N+51):txt(x,v,str(i+1),32,muted,2,'mm')
for i in range(1,8):
 for j in range(1,8):
  x=ox+i*512;y=oy+j*512
  d.line((x-13,y,x+13,y),fill='#627d73',width=2)
  d.line((x,y-13,x,y+13),fill='#627d73',width=2)
 for y in [oy,oy+N]:
  x=ox+i*512; d.line((x,y-9,x,y+9),fill=navy,width=3)
 for x in [ox,ox+N]:
  y=oy+i*512; d.line((x-9,y,x+9,y),fill=navy,width=3)
labels=json.load(open("labels.json"))
places={p['n']:p for p in labels}
for p in labels:
 name=p['n'];k=p['kind']
 x=ox+p['x']/16;y=oy+p['y']/16
 if k in ['forest','mountains','moor','badlands','lakes','marsh']:
  dx,dy={'mountains':(10,-500),'forest':(-35,-38),'moor':(-80,-225),'badlands':(-170,-380),'lakes':(10,-144),'marsh':(80,55)}[k]
  txt(x+dx,y+dy,name,57 if k!='marsh' else 41,'#284842',-1,'mm',4)
 if k in ['town','village','hamlet','outpost','residential','district','city']:
  if name=='Old Quarter':continue
  r=18 if k=='city' else 10 if k=='town' else 7
  if k=='district':
   # Adjacent subdivision labels share city anchors at this scale.
   dx,dy={'Willow Gardens':(35,-48),'Holly Green':(25,50),'Minster Gate':(44,-147),
          'Weavers Cross':(-213,-3),'Westford Civic Square':(33,60),'Briar Depot':(-45,-33)}.get(name,(0,0))
   if dx or dy:
    d.line((x,y,x+dx,y+dy),fill=ink,width=2)
    d.ellipse((x-5,y-5,x+5,y+5),fill=navy)
   txt(x+dx,y+dy,name,34,ink,2,'mm',4);continue
  d.ellipse((x-r-4,y-r-4,x+r+4,y+r+4),fill=paper,outline=ink,width=2)
  d.ellipse((x-r,y-r,x+r,y+r),fill=navy)
  if k=='city':
   txt(x,y-78,name.upper(),76,ink,0,'mm',7);continue
  tx=x;ty=y-45
  if name in ('Pinecrest','Ashford'):
   tx=ox+250;ty=oy+(3865 if name=='Pinecrest' else 4034)
   d.line((x,y,x+50,ty+28,tx+102,ty+28),fill=navy,width=3)
  if name=='Millbrook':
   d.line((x,y,x+84,y-84,x+375,y-84),fill=navy,width=4)
   tx=x+237;ty=y-117
  if name in ['Fenwick','High Tor','Dunmere','Gullhaven']:ty=y+46
  if name in ['Stonebridge','Cragholm','Saltcombe','Harrowgate']:ty=y-54
  txt(tx,ty,name,54 if k=='town' else 44,ink,0,'mm',5)
cx=ox+N-213;cy=oy+213
txt(cx,cy-98,"N",48,paper,0,'mm')
d.polygon([(cx,cy-60),(cx-36,cy+69),(cx,cy+44),(cx+36,cy+69)],fill=paper)
d.polygon([(cx,cy-60),(cx,cy+44),(cx+36,cy+69)],fill=navy)
y=4543
d.line((112,y-40,4208,y-40),fill='#9aaba5',width=2)
for x,t,c in [(112,'Viviendas','#985537'),(535,'Edificios','#364651'),(918,'Comercio y servicios','#b24434'),(1570,'Bosque y parques','#75a58a'),(2150,'Agua','#508fa5')]:
 d.rectangle((x,y+12,x+43,y+47),fill=c);txt(x+63,y+28,t,38,ink,2)
for x,t,c in [(112,'Carretera','#e1a34d'),(535,'Calle local','#ffffff'),(918,'Camino','#f7e4b6'),(1570,'Ferrocarril','#273f49')]:
 v=y+123;d.line((x,v,x+68,v),fill='#665849',width=16);d.line((x,v,x+68,v),fill=c,width=11)
 if t=='Ferrocarril':
  for i in range(0,60,25):d.line((x+i,v,x+i+12,v),fill=paper,width=7)
 txt(x+90,v,t,38,ink,2)
txt(4208,y+24,f'{total} edificios  ·  16.384 sectores',41,ink,2,'rm')
for i in range(4):
 x=3708+i*125
 d.rectangle((x,y+98,x+125,y+121),outline=ink,width=2,fill=ink if i%2==0 else paper)
for i in [0,2,4]:txt(3708+i*125,y+157,str(i*2)+(' km' if i==4 else ''),31,ink,2,'mm')
txt(112,canvas.height-30,f'R{revision}    /    © OpenStreetMap contributors · Overture Maps Foundation · Microsoft ML Buildings    /    ODbL 1.0    /    openstreetmap.org/copyright',26,muted,0,'lm')
canvas.save(out/'Kessel-Basin.jpg',quality=95,subsampling=0)
canvas.thumbnail((1310,1450),Image.Resampling.LANCZOS)
canvas.save('proof.jpg',quality=91)
