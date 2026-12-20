"""Bundle unaltered captures from the Kessel Coast and original Basin tours."""

from html import escape
from pathlib import Path
from shutil import copyfile
import re
import sys

runs, output = map(Path, sys.argv[1:3])
metro = "--northbridge" in sys.argv[3:]
previous = Path(sys.argv[3]) if len(sys.argv) > 3 and not metro else None
images = output / "Capturas"
images.mkdir(parents=True, exist_ok=True)
parts = [
    """<!doctype html><html lang="es"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Kessel Coast · Pruebas de juego</title>
<style>
body{background:#f8f5ed;color:#173e38;font:16px/1.5 system-ui;margin:4% auto;width:92%;max-width:1320px}
nav,footer,small{font:600 .76rem/1.6 system-ui;letter-spacing:.08em}
a{color:#08645b;text-underline-offset:4px}h1,h2{font:normal clamp(2rem,6vw,4.8rem)/1 Georgia;margin:.5em 0}
h2{font-size:clamp(1.45rem,3vw,2rem);margin-top:1.5em}
section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(440px,100%),1fr));gap:22px}
p{max-width:80ch}figure{margin:0}img{width:100%;height:auto;aspect-ratio:16/9;display:block}
figcaption{margin:6px 0}b{font-weight:600}footer{margin-top:3rem;border-top:1px solid #92a69f;padding:1rem 0}
</style>
<nav>AFTERFALL &nbsp; / &nbsp; ASTRA 3 &nbsp; · &nbsp; <a href="Kessel-Coast.html">Mapa interactivo</a>
 &nbsp; <a href="Kessel-Coast-8K.png">Mapa en 8K</a></nav>
<h1>Kessel Coast</h1>
<small>20261107 &nbsp; · &nbsp; METAL &nbsp; · &nbsp; 1920 × 1080 &nbsp; · &nbsp; macOS</small>
<p>Capturas del jugador nativo. Pulsa cualquier imagen para verla a tamaño completo.
Los recorridos usan controles programados y llamadas a las acciones del juego.</p>"""
]


def capture(folder, stem, label):
    src = folder / (stem + ".png")
    name = folder.name + "-" + src.name
    copyfile(src, images / name)
    title = escape(label)
    url = "Capturas/" + name
    parts.append(
        f'<figure><a href="{url}"><img src="{url}" alt="{title}" loading="lazy"></a>'
        f"<figcaption>{title}</figcaption></figure>"
    )


def report(folder, label):
    name = folder.name + ".txt"
    text = (folder / "tour-report.txt").read_text(encoding="utf-8")
    (images / name).write_text(text.replace(str(Path.home()), "~"), encoding="utf-8")
    parts.append(f'<a href="Capturas/{name}">{escape(label)}</a> &nbsp; ')


def house_address(folder):
    report_text = (runs / folder / "tour-report.txt").read_text(encoding="utf-8")
    match = re.search(r"Entered (.+?), cb\|city_semi\|952_3657\|", report_text)
    if not match:
        raise ValueError("Expected the Gullhaven house entry check")
    return escape(match.group(1))


if metro:
    if (runs / "city/at_wheel.png").is_file():
        parts.append(
            '<h2>Semáforos y pasos de cebra</h2><p><a href="Northbridge.html#semaforos">'
            'Ver el ciclo en el cruce</a>. Las dos avenidas se alternan. Los peatones '
            'inician el cruce con los cuatro accesos en rojo.</p><section>'
        )
        for view, caption in [
            ("green", "Verde · Avance por la avenida"),
            ("amber", "Ámbar · Fin de la fase de paso"),
            ("red", "Rojo · Espera detrás de la línea"),
            ("walk", "Paso de peatones · Tráfico detenido"),
        ]:
            capture(runs / "city", view, caption)
        parts.append(
            '</section><h2>Al volante</h2><p>Apunta al coche y pulsa <b>E</b> para pedir al conductor '
            'que pare. Acércate con el coche detenido y pulsa <b>E</b> para conducir. '
            'Al guardar la partida, el coche conserva su identidad.</p><section>'
        )
        capture(runs / "city", "commute", "Vehículo en circulación")
        capture(runs / "city", "at_wheel", "Vehículo bajo control del jugador")
        parts.append("</section>")
    if (runs / "city/junction.png").is_file():
        parts.append(
            '<h2>Un paseo por el centro</h2><p><a href="Northbridge.html#trafico">Ver coches y peatones en el mapa</a></p><section>'
        )
        capture(runs / "city", "junction", "Cruce de Northbridge")
        if not (runs / "city/at_wheel.png").is_file():
            capture(runs / "city", "commute", "Tráfico de la mañana")
        parts.append("</section>")
    market = (runs / "city/market.png").is_file()
    if market:
        parts.append(
            '<h2>Los mercados</h2><p><a href="Northbridge.html#mercado">Explorar los puestos en el plano</a></p><section>'
        )
        capture(runs / "city", "market", "Plaza central · alimentación y tejidos")
        capture(runs / "city", "bookstall", "Librería y reparaciones")
        parts.append("</section>")
    parts[0] = parts[0].replace("Kessel-Coast.html", "Northbridge.html")
    if (output / "Northbridge-4K.png").is_file():
        parts[0] = parts[0].replace(
            "</nav>", ' &nbsp; <a href="Northbridge-4K.png">Northbridge en 4K</a></nav>'
        )
    parts.append(
        '<h2>Northbridge</h2><p><a href="Northbridge.html#northbridge">Ver los barrios en el mapa</a>'
        ' · <a href="Northbridge.html#vivienda">Explorar una vivienda por plantas</a></p><section>'
    )
    if (runs / "before/northbridge.png").exists():
        same_survey = "|5c," in (runs / "before/tour-report.txt").read_text(encoding="utf-8")
        if same_survey and (runs / "city/junction.png").is_file() and house_address("before") == house_address("city"):
            copyfile(Path(__file__).with_name("compare.html"), output / "Comparativa.html")
            parts[0] = parts[0].replace(
                "</nav>", ' &nbsp; <a href="Comparativa.html">Comparar antes y ahora</a></nav>'
            )
        capture(runs / "before", "northbridge", "Centro anterior · coast3" if same_survey else "Centro anterior · coast2")
        capture(runs / "city", "northbridge", "Centro actual · coast3" if market else "Nuevo trazado de Northbridge · coast3")
        capture(runs / "before", "high_street", "Cruce anterior")
        capture(runs / "city", "high_street", "Cruce del intercambiador")
        capture(runs / "city", "boulevard", "Vista desde la avenida")
        capture(runs / "city", "skyline", "Perfil del centro desde el noroeste")
    else:
        capture(runs / "city", "northbridge", "Centro urbano y plaza del intercambiador")
        capture(runs / "city", "high_street", "Avenida central a pie de calle")
    parts.append(
        f"</section><h2>{house_address('city')} · Gullhaven</h2>"
        f"<p>La misma parcela en dos partidas nuevas. Referencia anterior · {house_address('before')}. "
        "Las cámaras se colocan dentro de las "
        "estancias del juego para comparar la distribución. El recorrido del personaje "
        "comprueba la entrada. La prueba de paso por todas las estancias se documenta aparte.</p>"
    )
    for name, label in [
        ("kitchen-diner", "Cocina y comedor"),
        ("front_room", "Salón"),
        ("main_bedroom", "Dormitorio principal"),
        ("bathroom", "Baño y zona de lavado"),
    ]:
        parts.append(f"<h3>{label}</h3><section>")
        capture(runs / "before", "house_" + name, "Vivienda anterior")
        capture(runs / "city", "house_" + name, "Detalles actuales" if market else "Nueva distribución")
        parts.append("</section>")
    parts.append("<p>")
    report(runs / "before", "Medición anterior")
    report(runs / "city", "Medición actual")
    parts.append("</p>")

traffic = runs / ("fleet" if metro else "traffic")
if traffic.is_dir():
    movement = (traffic / "tour-report.txt").read_text(encoding="utf-8")
    bus = re.search(r"service:transit:Bus:([^:]+):([^:]+?) moved ", movement)
    route = f"Autobús de {bus.group(1)} a {bus.group(2)}" if bus else "Autobús"
    parts.append("<h2>Vehículos en circulación</h2><section>")
    for mode, label in [
        ("Bus", route),
        ("Rail", "Tren de Gullhaven a Ashford"),
        ("Ferry", "Ferri de Saltcombe a Kesselmouth"),
        ("Air", "Helicóptero de Greater Millbrook a Gullhaven"),
    ]:
        capture(traffic, "moving_" + mode, label)
    parts.append("</section><p>")
    report(traffic, "Movimiento de los cuatro vehículos")
    parts.append("</p>")

if (runs / "rooms").is_dir():
    copyfile(runs / "rooms/routes.tsv", images / "routes.tsv")
    parts.append(
        "<h2>Acceso a las viviendas y edificios públicos</h2>"
        "<p>En cada edificio se probó el paso desde fuera del portal hasta cada habitación "
        "con una cápsula del tamaño del personaje y las puertas abiertas. Las coordenadas "
        "del registro son locales al edificio.</p><p>"
    )
    report(runs / "rooms", "Resultado del recorrido")
    parts.append('<a href="Capturas/routes.tsv" download>Registro por habitación (TSV)</a></p>')

parts.append("<h2>Viajeros y mercancías</h2><section>")
trip = runs / ("trip" if metro else "final-trip")
capture(trip, "coast_Bus", "Salida de Gullhaven")
capture(trip, "coast_timetable", "Horarios y envío de carga")
for mode, origin, target in [
    ("Bus", "Gullhaven", "Northbridge" if metro else "Redrock"),
    ("Ferry", "Saltcombe", "Kesselmouth"),
    ("Rail", "Gullhaven", "Greater Millbrook"),
    ("Air", "Greater Millbrook", "Gullhaven"),
]:
    if mode != "Bus":
        capture(trip, "coast_" + mode, mode + " · " + origin)
    capture(trip, "coast_arrival_" + mode, mode + " · Llegada a " + target)
parts.append("</section><p>")
report(trip, "Viajes y guardado")
report(runs / "fit", "Colisiones del mobiliario")
if metro:
    if (runs / "drive/tour-report.txt").is_file():
        parts.append("</p><h2>Carretera del sur · Strandhall</h2><section>")
        capture(runs / "drive", "90h_highway_drive", "Conducción entre sectores")
        capture(runs / "drive", "90j_highway_arrival", "Llegada a la costa")
        parts.append("</section><p>")
        report(runs / "drive", "Tiempos de fotograma y carga de terreno")
    parts.append(
        '</p><footer>Datos geográficos de <a href="https://www.openstreetmap.org/copyright">'
        '© OpenStreetMap contributors</a> · <a href="https://opendatacommons.org/licenses/odbl/1-0/">'
        'ODbL 1.0</a> · Localidades ficticias</footer></html>'
    )
    (output / "Recorrido.html").write_text("\n".join(parts), encoding="utf-8")
    sys.exit(0)

parts.append("</p><h2>Carretera del sur</h2><section>")
capture(runs / "drive", "90h_highway_drive", "Salida en coche")
capture(runs / "drive", "90j_highway_arrival", "Final del recorrido")
parts.append("</section><p>")
report(runs / "drive", "Conducción costera")
parts.append("</p><h2>Kessel Basin · Partidas anteriores</h2>")
parts.append(
    "<p>El recorrido de control conserva la geografía original. La autopista de Millbrook "
    "y los cuatro distritos permiten comparar la misma etapa con la misma semilla.</p>"
)
for tour, shots in [
    ("drive", [("90h_highway_drive", "Autopista"), ("90j_highway_arrival", "Llegada")]),
    (
        "stress",
        [
            (f"stress_{i:02}_street", label)
            for i, label in enumerate(
                [
                    "Foundry Tower",
                    "Tanner Air Terminal",
                    "Carver Avenue",
                    "Tanner Arcade",
                ],
                1,
            )
        ],
    ),
]:
    new = runs / ("legacy" if tour == "drive" else tour)
    for shot, label in shots:
        parts.append(f"<h3>{label}</h3><section>")
        if previous:
            capture(previous / ("links-recovery-" + tour), shot, "Referencia · 5df336b")
        capture(new, shot, "Jugador nativo · IL2CPP")
        parts.append("</section>")
    report(
        new,
        "Informe de la autopista"
        if tour == "drive"
        else "Dos vueltas por los distritos",
    )
    if tour == "stress":
        for extra, label in [
            ("normal", "Con sincronización"),
            ("confirmnormal", "Repetición con sincronización"),
            ("confirmstress", "Repetición sin límite de FPS"),
        ]:
            if (runs / extra / "tour-report.txt").is_file():
                report(runs / extra, label)
parts.append(
    '<footer>Geografía adaptada de <a href="https://www.openstreetmap.org/copyright">'
    '© OpenStreetMap contributors</a> · <a href="https://opendatacommons.org/licenses/odbl/1-0/">'
    'ODbL 1.0</a> · <a href="https://download.geofabrik.de/europe/isle-of-man.html">'
    'Geofabrik</a> · Kessel Basin incorpora datos de <a href="https://docs.overturemaps.org/attribution/">'
    "Overture Maps Foundation</a> y Microsoft ML Buildings · Localidades ficticias</footer></html>"
)
(output / "Recorrido.html").write_text("\n".join(parts), encoding="utf-8")
