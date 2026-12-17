// Build a self-contained field log out of completed screen captures from the macOS player.
const fs = require('node:fs');
const { join } = require('node:path');
const { execFileSync } = require('node:child_process');
const [prefix, dest] = process.argv.slice(2);
if (!prefix || !dest || !dest.endsWith('.html')) throw Error('Usage: node access.cjs Logs/links Builds/Cartografia/Landings/Recorrido.html');

function load(name) {
    const dir = prefix + '-' + name;
    const log = fs.readFileSync(join(dir, 'tour-report.txt'), 'utf8');
    if (!/^Errors logged: 0\s*$/m.test(log) || !log.includes('save folder untouched') ||
        !log.includes('1920x1080') || /FAIL:|Exception:/.test(log)) throw Error('Incomplete visit ' + dir);
    return { dir, log };
}
const cottage = load('cottage'), walk = load('walk'), landings = load('landings'), freight = load('freight');
const pictures = [];
function add(tour, file, title, note) {
    if (!tour.log.split(/\r?\n/).includes('Captured ' + file)) throw Error('Missing capture ' + file);
    const source = execFileSync('magick', [join(tour.dir, file + '.png'), '-strip', '-sampling-factor', '4:4:4',
        '-quality', '86', 'jpeg:-'], { maxBuffer: 12 * 1024 * 1024 });
    pictures.push({ title, note, data: 'data:image/jpeg;base64,' + source.toString('base64') });
}
function route(tour, name, title, last = 1) {
    if (!tour.log.includes(name + ' footpath leg ' + last + ' has a complete navigation path')) throw Error(name);
    const match = tour.log.match(new RegExp('Walked ' + name + ' leg ' + last + ', ([0-9.]+) m from target'));
    if (!match) throw Error(name);
    add(tour, 'walk_' + name + '_approach', title, 'Inicio del recorrido a pie');
    if (last === 2) add(tour, 'walk_' + name + '_street', title, 'Acceso desde la calle');
    add(tour, 'walk_' + name + '_door', title, 'Llegada a ' + match[1].replace('.', ',') + ' m del punto previsto');
}
for (const [x, label] of [[101, 'oeste'], [103, 'este']]) {
    if (!landings.log.includes('Opened cargo on the pier ' + x)) throw Error('Unverified cargo ' + x);
    route(landings, 'landing_' + x, 'Muelle ' + label + ' del Aldwater', 2);
}
route(freight, 'apron_west', 'Aeropuerto · acceso oeste');
route(freight, 'apron_east', 'Aeropuerto · acceso este');
route(freight, 'cargo_west', 'Aeropuerto · carga');
if (!cottage.log.includes('Used the cottage toilet') || !cottage.log.includes('recovered the empty bottle') ||
    !cottage.log.includes('bandage and open door survived restore')) throw Error('Unverified bathroom');
for (const [id, label] of [
    ['99z1_cottage_bedroom', 'Dormitorio'], ['99z2_cottage_kitchen', 'Cocina'],
    ['99z3_bathroom_doorway', 'Acceso al baño'], ['99z3_bathroom', 'Inodoro'],
    ['99z4_shower', 'Ducha'], ['99z5_basin', 'Lavabo y almacenamiento']
]) add(cottage, id, 'Millbrook', label);
route(walk, 'atlas_quay_01', 'Beacon Terrace');
for (let i = 1; i <= 14; i++) route(walk, 'atlas_market_' + String(i).padStart(2, '0'), 'Minster Gate · paso ' + i);

fs.writeFileSync(dest, `<!doctype html><html lang="es"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>ASTRA 3 · Accesos y mercancías</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#0f222a;color:#fff;font:15px system-ui}
main{max-width:1920px;margin:auto;padding:16px 3vw}
header,footer,nav{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
header{padding-bottom:14px}small{font-weight:bold;letter-spacing:.18em;color:#e8b570}h1{font-size:21px;margin:4px 0}
nav button,select,a{border:1px solid #56717a;background:#1b3742;border-radius:6px;padding:10px 13px;color:white;text-decoration:none;font:inherit;cursor:pointer}
button:hover,a:hover{background:#30505b}select{max-width:63vw}img{width:100%;height:min(72vh,53vw);object-fit:contain;background:#071418;display:block}
footer{padding:12px 0}p{margin:6px 0;color:#c6d5d6;font-size:13px}
</style><main><header><div><small>AFTERFALL / ASTRA 3</small><h1>Kessel Basin · Accesos y mercancías</h1></div>
<nav><button id="prev" aria-label="Anterior">←</button><select id="list" aria-label="Vista"></select>
<button id="next" aria-label="Siguiente">→</button></nav></header><img id="view" alt="">
<footer><div><strong id="label"></strong><p id="note"></p></div><a href="Kessel-Basin-revision.html">Abrir mapa</a></footer>
<p>Semilla 20261107 · Unity en macOS · 1920 × 1080. El personaje se traslada al inicio de cada ruta y recorre el tramo con el controlador del juego. Las capturas proceden de varias compilaciones de esta revisión.</p>
</main><script>
const pictures=${JSON.stringify(pictures)}, list=document.getElementById('list');
pictures.forEach((p,i)=>list.add(new Option((i+1)+' · '+p.title,i)));
function show(i){
 i=(i+pictures.length)%pictures.length;
 const p=pictures[i], img=document.getElementById('view');
 list.value=String(i);img.alt=p.title+' · '+p.note;img.src=p.data;
 document.getElementById('label').textContent=p.title+'  /  '+(i+1)+' de '+pictures.length;
 document.getElementById('note').textContent=p.note;
}
list.onchange=()=>show(+list.value);
document.getElementById('prev').onclick=()=>show(+list.value-1);
document.getElementById('next').onclick=()=>show(+list.value+1);
document.onkeydown=e=>{if(e.target!==list&&['ArrowLeft','ArrowRight'].includes(e.key))show(+list.value+(e.key==='ArrowRight'?1:-1))};
show(0)
</script></html>`);
console.log(pictures.length + ' checked captures');
