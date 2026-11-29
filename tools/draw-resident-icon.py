from pathlib import Path
from PIL import Image, ImageDraw

# Small native-style population silhouette, drawn locally without external assets.
root = Path(__file__).resolve().parents[1]
im = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
outline = "#23332f"
d.polygon([(4, 9), (8, 4), (24, 4), (28, 9), (28, 26), (24, 29), (8, 29), (4, 26)], fill=outline)
d.rectangle((6, 10, 25, 25), fill="#466453")
d.rectangle((9, 6, 22, 9), fill="#466453")
d.rectangle((9, 26, 22, 27), fill="#304b42")
# Three citizens with different hair, clothes and skin shades.
for x, y, skin, hair, cloth in [(10, 12, "#c39b78", "#49382d", "#9b7650"), (22, 12, "#e0b892", "#c9a465", "#727f91"), (16, 16, "#efcaa5", "#674d38", "#c4b9a0")]:
    d.rectangle((x-3, y-5, x+2, y+1), fill=outline)
    d.rectangle((x-2, y-4, x+1, y), fill=skin)
    d.rectangle((x-2, y-5, x+1, y-4), fill=hair)
    d.rectangle((x-4, y+2, x+3, y+7), fill=outline)
    d.rectangle((x-3, y+3, x+2, y+6), fill=cloth)
    d.rectangle((x-1, y+1, x, y+2), fill=skin)
    d.point((x-1, y-2), fill=outline)
    d.point((x+1, y-2), fill=outline)
im.save(root / "src/AOT_TITAN_GRAPPLE/GameResources/aot/icons/resident.png")
