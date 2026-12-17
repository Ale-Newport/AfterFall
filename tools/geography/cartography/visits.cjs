// Offline gallery of one set of verified macOS player visits. No game saves are read.
const fs = require('node:fs');
const { join } = require('node:path');
const { execFileSync } = require('node:child_process');

const [prefix, output] = process.argv.slice(2);
if (!prefix || !output || !output.endsWith('.html'))
    throw Error('Usage: node visits.cjs Logs/dec17 Builds/Cartografia/Recorrido-ASTRA3.html');

function read(name) {
    const folder = prefix + '-' + name;
    const report = fs.readFileSync(join(folder, 'tour-report.txt'), 'utf8');
    if (/FAIL:|Exception:/.test(report) || !/^Errors logged: 0\s*$/m.test(report)
        || !report.includes('save folder untouched') || !report.includes('1920x1080'))
        throw Error('Incomplete or failed visit in ' + folder);
    return { folder, report, files: fs.readdirSync(folder) };
}

const house = read('archive'), paths = read('verified-paths');
const old = read('before'), current = read('priority');
const drive = read('archive-drive'), air = read('archive-air'), suites = read('archive-suites');
for (const tour of [old, current, air, suites]) {
    if (!tour.report.includes('1920x1080 quality High vsync 0 cap -1'))
        throw Error('Unexpected display settings in ' + tour.folder);
}
for (const tour of [current, air, suites]) {
    if (!tour.report.includes('/cottages1 1920x1080')) throw Error('Expected cottages1 in ' + tour.folder);
}
const referenceAtlas = required(old, /^Atlas (\S+) /m);
if (referenceAtlas + '/cottages1' !== required(current, /^Atlas (\S+) /m))
    throw Error('Expected the preceding revision of the same atlas');

function capture(tour, match) {
    const files = tour.files.filter(file => match instanceof RegExp ? match.test(file) : file === match + '.png');
    if (files.length !== 1 || !tour.report.split(/\r?\n/).includes('Captured ' + files[0].slice(0, -4)))
        throw Error('Missing or ambiguous capture in ' + tour.folder + ' for ' + match);
    const data = execFileSync('magick', [join(tour.folder, files[0]), '-strip', '-sampling-factor',
        '4:4:4', '-quality', '86', 'jpeg:-'], { maxBuffer: 8 * 1024 * 1024 });
    return 'data:image/jpeg;base64,' + data.toString('base64');
}

const groups = [];
function section(title, detail) {
    groups.push({ title, detail, shots: [] });
}
function picture(title, tour, id, reference) {
    groups.at(-1).shots.push({ title, image: capture(tour, id), before: reference && capture(reference, id) });
}
function required(tour, pattern) {
    const result = pattern.exec(tour.report);
    if (!result) throw Error('Missing check ' + pattern + ' in ' + tour.folder);
    return result[1];
}

required(house, /Bathroom basin identity, bandage and open door survived restore/);
section('La casa de Millbrook', 'Desde el dormitorio hasta la ducha y el lavabo. El último encuadre muestra la opción de buscar en el lavabo. El juego conservó el contenido y la puerta abierta al cargar.');
for (const [name, id] of [
    ['Dormitorio', '99z1_cottage_bedroom'], ['Cocina', '99z2_cottage_kitchen'],
    ['Puerta del baño', '99z3_bathroom_doorway'], ['Interior del baño', '99z3_bathroom'],
    ['Ducha y mampara', '99z4_shower'], ['Lavabo con almacenamiento', '99z5_basin']
]) picture(name, house, id);

section('Del camino a la puerta', 'Dos accesos comprobados a pie. La prueba aísla el recorrido de los enemigos y sitúa al personaje al principio de cada ruta.');
for (const [site, title] of [['millbrook', 'Millbrook'], ['riverbank', 'Ribera de Kesselmouth']]) {
    for (const [where, label] of [['street', 'Calle'], ['approach', 'Camino'], ['door', 'Puerta']])
        picture(title + ' · ' + label, paths, 'walk_' + site + '_' + where);
}

section('Fachadas', 'Abre Carver Avenue o Foundry Tower y mueve el deslizador para comparar la misma calle antes y después. Se usaron la misma semilla, la misma parada y los mismos ajustes gráficos. La hora del juego y la carga del fondo pueden variar.');
for (const [name, id] of [['Carver Avenue', 'stress_03'], ['Foundry Tower', 'stress_01']]) {
    const address = new RegExp('^Stress ' + id + ' (\\S+) ', 'm');
    if (required(current, address) !== required(old, address)) throw Error('Mismatched stop at ' + id);
    picture(name, current, id + '_street', old);
}
for (const [i, title] of [['03', 'Weaver Row'], ['04', 'Tanner Court'], ['05', 'North Mansions'], ['02', 'Pilgrim Stores']])
    picture(title, air, new RegExp('^atlas_' + i + '_.+_street[.]png$'));

section('Edificios de servicios', 'Once edificios. Cada serie reúne la fachada, la zona de circulación y la estancia visitada en la planta baja. El personaje caminó desde la calle. La prueba lo trasladó entre edificios.');
const rooms = new Map([
    ['Grocer', 'Tienda de alimentación'], ['Reception', 'Recepción'], ['Treatment', 'Sala de tratamiento'],
    ['Reading', 'Sala de lectura'], ['Council', 'Salón de plenos'], ['Dining', 'Comedor'],
    ['Interview', 'Sala de entrevistas'], ['Maintenance', 'Mantenimiento'], ['Loading', 'Zona de carga'],
    ['Baggage', 'Equipajes']
]);
const visits = [...suites.report.matchAll(/^Suite (.+) expected (.+), entered (.+), on NavMesh True/gm)];
if (visits.length !== 12 || visits[0][1] !== visits[11][1] || new Set(visits.map(v => v[1])).size !== 11)
    throw Error('Expected eleven suites and a return visit');
for (const [index, [, name, expected, actual]] of visits.entries()) {
    if (expected !== actual || !rooms.has(actual)) throw Error('Unexpected room in ' + name);
    if (index === 11) break;
    for (const [type, label] of [['street', 'Fachada'], ['hall', 'Vestíbulo'], ['suite', rooms.get(actual)]]) {
        const stem = '^atlas_' + String(index + 1).padStart(2, '0') + '_.+_';
        picture(name + ' · ' + label, suites, new RegExp(stem + type + '[.]png$'));
    }
}

const distance = value => Number(value).toLocaleString('es-ES', {useGrouping: 'always'});
const highway = distance(required(drive, /^Drove (\d+) m across highway sectors/m));
const flight = distance(required(air, /^Westbound flight (\d+) m/m));
section('Por carretera y por el aire', 'El coche recorrió ' + highway + ' m por la carretera de Millbrook. El vuelo libre desde la terminal cubrió ' + flight + ' m hacia el oeste.');
picture('Salida de Millbrook', drive, '90h_highway_drive');
picture('Llegada por carretera', drive, '90j_highway_arrival');
picture('Aeródromo regional', air, 'atlas_airfield_above');
picture('Vuelo hacia el oeste', air, 'atlas_flight_west');

function escape(text) {
    return text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
}
let count = 0;
function render({ title, image, before }) {
    const attr = before ? ' data-before="' + before + '"' : '';
    const action = before ? '<em>Comparar</em>' : '';
    const serial = String(++count).padStart(2, '0');
    return '<button class="shot"><img loading="lazy" width="1920" height="1080" alt="' + escape(title) +
        '" src="' + image + '"' + attr + '><span>' + action + '<b>' + serial + '</b>' + escape(title) + '</span></button>';
}
const nav = groups.map((g, i) => '<a href="#s' + i + '">' + escape(g.title) + '</a>').join('');
const sections = groups.map((g, i) =>
    '<section id="s' + i + '"><div class="head"><span>0' + (i + 1) + '</span><h2>' + escape(g.title) +
    '</h2></div><p>' + escape(g.detail) + '</p><div class="grid">' + g.shots.map(render).join('') + '</div></section>');
const template = fs.readFileSync(join(__dirname, 'visits.in'), 'utf8');
fs.writeFileSync(output, template.replace('%COUNT%', String(count)).replace('%NAV%', nav)
    .replace('%PANELS%', () => sections.join('\n')));
console.log(output, count, 'views');
