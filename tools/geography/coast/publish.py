"""Pack the production C# survey and optional Unity route evidence into the offline map."""

import csv
import json
import sys
from pathlib import Path

survey = json.loads(Path(sys.argv[1]).read_text())
assert survey["totals"]["issues"] == 0
if len(sys.argv) > 3:
    rooms = {b[11]: [None] * b[8] for b in survey["buildings"]}
    with Path(sys.argv[3]).open(newline="") as source:
        for row in csv.DictReader(source, delimiter="\t"):
            items = rooms[row["plan"]]
            n = int(row["room"])
            if n < 0 or items[n] is not None or int(row["steps"]) <= 0:
                raise ValueError(f"Invalid room evidence for {row['plan']} room {n}")
            items[n] = [int(row["floor"]), row["name"], float(row["x"]), float(row["z"])]
    if any(None in items for items in rooms.values()):
        raise ValueError("Missing rooms in Unity survey")
    survey["rooms"] = rooms

out = Path(sys.argv[2])
out.parent.mkdir(parents=True, exist_ok=True)
view = Path(__file__).with_name("viewer.html").read_text()
data = json.dumps(survey, ensure_ascii=False, separators=(",", ":"))
out.write_text(view.replace("/*SURVEY*/", data.replace("</", "<\\/")))
