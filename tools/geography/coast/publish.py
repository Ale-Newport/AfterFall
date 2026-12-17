"""Pack the production C# survey into the offline map."""

import json
import sys
from pathlib import Path

data = Path(sys.argv[1]).read_text()
survey = json.loads(data)
assert survey["totals"]["issues"] == 0
out = Path(sys.argv[2])
out.parent.mkdir(parents=True, exist_ok=True)
view = Path(__file__).with_name("viewer.html").read_text()
out.write_text(view.replace("/*SURVEY*/", data.replace("</", "<\\/")))
