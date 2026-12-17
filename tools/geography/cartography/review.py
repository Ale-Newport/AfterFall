"""Attach the screen results to a local copy of the release viewer, without changing game data."""
from collections import Counter
import csv
import math
import struct
import json
from pathlib import Path
import sys


def records(directory):
    """Retain raw float bits and duplicate roads when comparing two complete exports."""
    for name in ['network', *(f'streets{i:03}' for i in range(128))]:
        data = (directory / name).read_bytes()
        offset = 0
        while offset < len(data):
            kind, _, count = struct.unpack_from('<ifi', data, offset)
            end = offset + 12 + count * 8
            if count < 0 or end > len(data):
                raise ValueError(f'Invalid record in {name}')
            if kind in (1, 2, 3, 4) and count >= 2:
                yield data[offset:end]
            offset = end


def additions(previous):
    if Path('export.json').read_bytes() != (previous / 'export.json').read_bytes():
        raise ValueError('Compare the same seed, sector count, revision and building count')
    old = Counter(records(previous))
    added = []
    for record in records(Path('.')):
        if old[record]:
            old[record] -= 1
            continue
        points = list(struct.iter_unpack('<ff', record[12:]))
        length = sum(math.dist(a, b) for a, b in zip(points, points[1:]))
        pixels = [[round(x*16), round(y*16)] for x, y in points]
        xs, ys = zip(*pixels)
        added.append([(min(xs)+max(xs))/2, (min(ys)+max(ys))/2, 256, pixels, round(length, 2)])
    if any(old.values()):
        raise ValueError('Previous routes removed or changed')
    print(f'{len(added)} new routes, {sum(item[4] for item in added):.2f} metres')
    return added


def main(directory, previous=None):
    types = ['Huella de otro edificio', 'Río o lago', 'Camino', 'Vía pavimentada',
             'Ferrocarril', 'Vía a más de 50 m']
    marks = []
    with Path('screen.csv').open() as stream:
        for row in list(csv.reader(stream))[1:]:
            mask = sum(int(flag) << i for i, flag in enumerate(row[3:]))
            marks.append([round(float(row[1])*16), round((65536-float(row[2]))*16), mask])
    if Path('connectivity.json').exists():
        types.extend(['Red inicial a más de 50 m', 'Tramos aislados'])
        with Path('approaches.csv').open() as stream:
            for row in csv.DictReader(stream):
                if int(row['far_from_strip_group']):
                    marks.append([round(float(row['east_m'])*16), round((65536-float(row['north_m']))*16), 64])
        with Path('detached.csv').open() as stream:
            for row in csv.DictReader(stream):
                if not int(row['off_strip']):
                    continue
                points = json.loads(row['points'])
                xs, ys = zip(*points)
                marks.append([(min(xs)+max(xs))/2, (min(ys)+max(ys))/2, 128, points, float(row['length_m'])])
        if previous:
            types.append('Nuevos enlaces')
            marks.extend(additions(previous))
    document = (directory/'Kessel-Basin-zoom.html').read_text()
    for token in ('<div id="tip">', 'function draw(){', ' const rects=[];', ' ready=true;'):
        if document.count(token) != 1:
            raise ValueError(f'Incompatible map template at {token!r}')
    markup = """<style>aside{max-height:calc(100% - 32px);overflow:auto;width:238px}
#filter select{max-width:100%;font-size:13px;background:#eeebdf}
#filter button{flex:1;padding:8px 2px;font-size:12px;background:#e3ece9}
#counter{font-variant-numeric:tabular-nums;white-space:pre-line}</style>
<section id="filter"><strong>Huellas y accesos</strong>
<p id="scope"></p>
<select id="category" aria-label="Filtro de incidencias" style="width:100%;margin:10px 0;padding:9px 3px"></select>
<div style="display:flex;gap:5px"><button id="prev">← Anterior</button><button id="next">Siguiente →</button></div>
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
 const [x,y,,points,length]=review[position];cx=x/16;cy=y/16;
 s=clamp(Math.min(W,H)/Math.max(115,(length||0)*1.65),fit,9);
 const unit=points?' tramos · '+length.toLocaleString('es-ES')+' m':' edificios';
 const location=points?'\\nE '+Math.round(x/16)+' · N '+Math.round(65536-y/16):'';
 $('counter').textContent=(position+1).toLocaleString('es-ES')+' / '+review.length.toLocaleString('es-ES')+unit+location;
 $('places').value='';clearSelection();requestAnimationFrame(draw);
}
function switchLayer(){
 const mask=1<<Number($('category').value);
 $('scope').textContent=mask===256?'Enlaces añadidos a la versión anterior. El trazo resaltado muestra el recorrido seleccionado. Incluye zonas de servicio y vías peatonales.':mask>=64?'La red inicial nace junto al punto de partida e incluye caminos peatonales. El trazo rojo indica el tramo seleccionado. Los cruces a distinta altura pueden aparecer unidos.':'Posibles conflictos en planta. Comprueba la altura y los accesos en el juego.';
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
  for(const item of review){
   const [x,y,,points]=item;
   if(points){
    g.beginPath();g.lineCap='round';g.lineJoin='round';
    for(const [px,py] of points)g.lineTo((px/16-x0)*s,(py/16-y0)*s);
    g.strokeStyle=item===review[position]?'#bc1746':'#cf8158';g.lineWidth=item===review[position]?5:2.5;g.stroke();
    continue;
   }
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
    main(Path(sys.argv[1]), Path(sys.argv[2]) if len(sys.argv) > 2 else None)
