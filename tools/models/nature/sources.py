"""Writes assets/nature/models/SOURCES.json. Usage: sources.py <polyhaven models.json> <polyhaven textures.json> <out> <asset ids...>
(ids found in neither list are ambientCG sets)."""
import json, sys
m, t = json.load(open(sys.argv[1])), json.load(open(sys.argv[2])); out = []
for a in sys.argv[4:]:
    d = m.get(a) or t.get(a)
    out.append(dict(asset=a, source='Poly Haven', url='https://polyhaven.com/a/' + a, authors=sorted(d['authors']), license='CC0-1.0') if d else dict(asset=a, source='ambientCG', url='https://ambientcg.com/a/' + a, authors=['Lennart Demes (ambientCG)'], license='CC0-1.0'))
json.dump(dict(note='Scans used by the NatureKit (assets/nature/models). Processed by tools/models/gltf_to_bgm.py and tools/models/nature/*.py; trees and bushes are procedural with twigs baked from the leaf scans.', sources=out), open(sys.argv[3], 'w'), indent=1)
