from pathlib import Path
import sys
from PIL import Image

fixture, out = map(Path, sys.argv[1:])
frames = [Image.open(item).convert("RGB") for item in sorted(fixture.glob("motion-*.png"))]
durations = [70] * len(frames)
durations[0], durations[-1] = 240, 460
path = out / "AnaV317Skills.gif"
frames[0].save(path, save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=True)
with Image.open(path) as preview:
    assert preview.n_frames >= 14
    print(f"{preview.n_frames} skill preview frames.")







