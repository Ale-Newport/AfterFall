// Use the shipped offline viewer for drawing and spatial indexing. No browser network access needed.
const { chromium } = require('playwright');
const { pathToFileURL } = require('node:url');
const { resolve } = require('node:path');
const { writeFileSync } = require('node:fs');

async function exportCentres(folder) {
    const browser = await chromium.launch({ channel: 'chrome', headless: true, timeout: 180000 });
    try {
        const page = await browser.newPage({ viewport: { width: 950, height: 940 } });
        page.setDefaultTimeout(180000);
        await page.goto(pathToFileURL(resolve(folder, 'Kessel-Basin-zoom.html')).href);
        await page.waitForFunction(() => ready && land.naturalWidth);
        const result = await page.evaluate(() => {
            const placesToDraw = [
                'Kesselmouth', 'Old Quarter', 'Docklands', 'Weavers Cross',
                'Millbrook', 'Ashford', 'Eastgate District', 'Pinecrest',
                'Harrowgate', 'Kingsmoor', 'Stonebridge', 'Ashby Cross',
                'Oxley', 'High Tor', 'Cragholm', 'Redrock',
                'Dunmere', 'Gullhaven', 'Saltcombe', 'Fenwick',
                'Holly Green', 'Westford Civic Square', 'Briar Depot', 'Kessel Regional Airfield'
            ];
            const rows = ['name,east_m,north_m,buildings,per_ha,footprint_m2,floor_area_m2,max_floors'];
            const sheet = document.createElement('canvas');
            sheet.width = 2560;
            sheet.height = 4300;
            const ctx = sheet.getContext('2d');
            function label(str, x, y, px, weight = 500, color = '#152f38') {
                ctx.font = weight + ' ' + px + 'px Arial';
                ctx.fillStyle = color;
                ctx.fillText(str, x, y);
            }
            ctx.fillStyle = '#f8f4e9';
            ctx.fillRect(0, 0, sheet.width, sheet.height);
            label('A F T E R F A L L     /     C A R T O G R A F Í A     0 2', 56, 58, 24, 700, '#9b4f33');
            label('Kessel Basin', 54, 148, 84, 700);
            label('24 centros urbanos y rurales   /   400 × 400 m por vista   /   Norte arriba', 56, 203, 33);
            label('Mundo 3   ·   '+document.querySelector('aside').textContent.match(/Mundo 3 · (R\d+)/)[1]+'   ·   20261107', 2054, 66, 31, 600);
            label('50 m', 2316, 201, 27, 700);
            ctx.fillRect(2425, 183, 75, 9);
            ordered.length = 0; // Each caption goes below its tile, clear of the geometry.
            map.width = map.height = W = H = 600;
            dpr = 1;
            s = 1.5;
            for (const [i, name] of placesToDraw.entries()) {
                const place = places.find(p => p.n === name);
                if (!place) throw Error('Missing place ' + name);
                cx = place.x;
                cy = place.y;
                const left = cx - 200, top = cy - 200;
                if (left < 0 || top < 0 || left + 400 > size || top + 400 > size) throw Error(name);
                let n = 0, area = 0, gross = 0, highest = 0;
                range(left, top, left + 400, top + 400, b => {
                    for (const v of bins[b]) {
                        if (kind(v) >= 17 || X(v) < left || X(v) >= left + 400 || Y(v) < top || Y(v) >= top + 400) continue;
                        const a = verts[v*6+2] * verts[v*6+3] / 10000;
                        area += a;
                        gross += a * floors[v];
                        highest = Math.max(highest, floors[v]);
                        n++;
                    }
                });
                rows.push([name,cx,65536-cy,n,(n/16).toFixed(2),Math.round(area),Math.round(gross),highest].join(','));
                draw();
                const x = 56 + 616 * (i % 4), y = 243 + 658 * Math.floor(i / 4);
                ctx.drawImage(map, x, y);
                label(name, x, y + 635, 27, 700);
                ctx.textAlign = 'right';
                label(n + ' edificios', x + 598, y + 635, 24, 600, '#815038');
                ctx.textAlign = 'left';
            }
            label('El recuento usa el centro de la huella. Una hilera de casas cuenta como un edificio.', 56, 4224, 26, 600);
            label('Datos © OpenStreetMap contributors   ·   Overture Maps Foundation   ·   Microsoft ML Buildings   ·   ODbL 1.0   ·   openstreetmap.org/copyright   ·   docs.overturemaps.org/attribution', 56, 4270, 24);
            return { csv: rows.join('\n') + '\n', png: sheet.toDataURL('image/png').split(',')[1] };
        });
        writeFileSync(resolve(folder, 'Kessel-Basin-centros.png'), Buffer.from(result.png, 'base64'));
        writeFileSync(resolve(folder, 'centres.csv'), result.csv);
        console.log(result.csv);
    } finally {
        await browser.close();
    }
}

exportCentres(process.argv[2]).catch(error => { console.error(error); process.exitCode = 1; });
