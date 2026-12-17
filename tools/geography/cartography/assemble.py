from pathlib import Path
import json, sys
index=Path(sys.argv[1])/'addresses.json'
addresses=json.loads(index.read_text())
if len(addresses)!=445: raise ValueError("Expected all 445 district addresses")
doc=Path(__file__).with_name('viewer.in').read_text().replace('@@addresses@@',json.dumps(addresses))
meta=json.loads(Path('export.json').read_text())
doc=doc.replace('@@revision@@',str(meta['revision'])).replace('@@total@@',f"{meta['buildings']:,}".replace(',','.'))
places=json.loads(Path('labels.json').read_text())
if Path('freight.json').exists():
 places.extend(json.loads(Path('freight.json').read_text()))
doc=doc.replace('@@labels@@',json.dumps(places))
for s in ('lakes','base','ground','build','paths'):
 doc=doc.replace('@@'+s+'@@',Path(s+('.json' if s in ('labels','lakes') else '.txt')).read_text())
Path('Kessel-Basin-zoom.html').write_text(doc)
