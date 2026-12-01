"""Run the shared FBX round-trip checks against this delivery."""
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0,str(ROOT.parent/'Stage4Ekranoplan_v1'))

import validate

validate.ROOT = ROOT
validate.validate(json.loads((ROOT/'manifest.json').read_text(encoding='utf-8')))
