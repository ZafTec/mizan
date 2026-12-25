"""Turn the packaged 512 px badges into Telegram stickers.

A static sticker is a WebP with one side of exactly 512 px, a clear background and at most 512 KB.
Each badge is shrunk to leave room for a white edge, so the paper reads on any chat background, light or dark.

    uv run --with pillow --with numpy --with scipy python make_stickers.py
"""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

SIZE = 512
EDGE = 9
BADGES = Path(__file__).resolve().parents[2] / "frontend" / "public" / "badges"


def sticker(source: Path) -> Image.Image:
    badge = Image.open(source).convert("RGBA")
    badge = badge.crop(badge.getchannel("A").getbbox())
    scale = (SIZE - 2 * EDGE - 2) / max(badge.size)
    # Premultiplied, so that the clear pixels do not darken the edge when it is resized.
    pixels = np.asarray(badge).astype(np.float32) / 255
    pixels[..., :3] *= pixels[..., 3:]
    size = (round(badge.width * scale), round(badge.height * scale))
    bands = [
        np.asarray(Image.fromarray(pixels[..., i]).resize(size, Image.LANCZOS))
        for i in range(4)
    ]
    canvas = np.zeros((SIZE, SIZE, 4), np.float32)
    top, left = (SIZE - size[1]) // 2, (SIZE - size[0]) // 2
    canvas[top : top + size[1], left : left + size[0]] = np.clip(np.dstack(bands), 0, 1)

    # The edge is every point within EDGE px of the badge, with a one pixel soft rim.
    distance = ndimage.distance_transform_edt(canvas[..., 3] < 0.5)
    edge = np.clip(EDGE + 0.5 - distance, 0, 1)
    alpha = canvas[..., 3]
    out_alpha = alpha + edge * (1 - alpha)
    colour = canvas[..., :3] + (edge * (1 - alpha))[..., None]
    colour = np.divide(colour, out_alpha[..., None], out=np.zeros_like(colour), where=out_alpha[..., None] > 0)
    return Image.fromarray((np.dstack([colour, out_alpha]).clip(0, 1) * 255).round().astype(np.uint8))


def main() -> None:
    target = BADGES / "sticker"
    target.mkdir(exist_ok=True)
    for source in sorted((BADGES / "512").glob("*.png")):
        path = target / f"{source.stem}.webp"
        sticker(source).save(path, "WEBP", quality=88, alpha_quality=100, method=6, exact=False)
        assert path.stat().st_size <= 512_000, path
        print(path.name, path.stat().st_size)


if __name__ == "__main__":
    main()
