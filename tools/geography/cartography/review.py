"""Attach the screen results to a local copy of the release viewer, without changing game data."""
import csv
import json
from pathlib import Path
import sys


def main(directory):
    types = ['Huella de otro edificio', 'Río o lago', 'Camino', 'Vía pavimentada',
             'Ferrocarril', 'Vía a más de 50 m']
    marks = []
    with Path('screen.csv').open() as stream:
        for row in list(csv.reader(stream))[1:]:
            mask = sum(int(flag) << i for i, flag in enumerate(row[3:]))
            marks.append([round(float(row[1])*16), round((65536-float(row[2]))*16), mask])
    document = (directory/'Kessel-Basin-zoom.html').read_text()
    for token in ('<div id="tip">', 'function draw(){', ' const rects=[];', ' ready=true;'):
        if document.count(token) != 1:
            raise ValueError(f'Incompatible map template at {token!r}')
    markup = """<style>aside{max-height:calc(100% - 32px);overflow:auto}</style>
<section id="filter"><strong>Revisión de huellas</strong>
<p>Posibles conflictos en planta. Comprueba la altura y los accesos en el juego.</p>
<select id="category" aria-label="Filtro de incidencias" style="width:100%;margin:10px 0;padding:9px 3px"></select>
<div style="display:flex;gap:5px"><button id="prev" aria-label="Anterior">←</button><button id="next">Siguiente →</button></div>
<p id="counter"></p></section>"""
    document = document.replace('<div id="tip">', markup+'<div id="tip">', 1)
    document = document.replace('function draw(){', """
const candidates=MARKS, groups=GROUPS;
let review=[], position=0;
for(const [i,name] of groups.entries()){
 const count=candidates.filter(p=>p[2]&(1<<i)).length;
 $('category').add(new Option(name+' ('+count.toLocaleString('es-ES')+')',i));
}
const first=groups.findIndex((_,i)=>candidates.some(p=>p[2]&(1<<i)));
if(first>=0)$('category').value=first;
function inspectSite(){
 if(!review.length){$('counter').textContent='Sin incidencias';requestAnimationFrame(draw);return}
 position=(position+review.length)%review.length;
 const [x,y]=review[position];cx=x/16;cy=y/16;s=clamp(Math.min(W,H)/115,fit,9);
 $('counter').textContent=(position+1).toLocaleString('es-ES')+' / '+review.length.toLocaleString('es-ES')+' edificios';
 $('places').value='';clearSelection();requestAnimationFrame(draw);
}
function switchLayer(){
 const mask=1<<Number($('category').value);
 review=candidates.filter(p=>p[2]&mask);position=0;inspectSite()
}
$('category').onchange=switchLayer;
$('prev').onclick=()=>{position--;inspectSite()};
$('next').onclick=()=>{position++;inspectSite()};
function draw(){
""".replace('MARKS', json.dumps(marks, separators=(',', ':'))).replace('GROUPS', json.dumps(types)), 1)
    document = document.replace(' const rects=[];', """
 if(review.length && vector){
  g.save();g.lineWidth=2.5;
  for(const [x,y] of review){
   const a=(x/16-x0)*s,b=(y/16-y0)*s;if(a<0||a>W||b<0||b>H)continue;
   g.strokeStyle='#c92550';g.fillStyle='#fee9eb';g.beginPath();g.arc(a,b,5,0,Math.PI*2);g.fill();g.stroke()
  }
  const [x,y]=review[position];
  g.strokeStyle='#152c3d';g.beginPath();g.arc((x/16-x0)*s,(y/16-y0)*s,12,0,Math.PI*2);g.stroke();g.restore()
 }
 const rects=[];""", 1)
    document = document.replace(' ready=true;', ' ready=true;switchLayer();', 1)
    (directory/'Kessel-Basin-revision.html').write_text(document)


if __name__ == '__main__':
    main(Path(sys.argv[1]))
