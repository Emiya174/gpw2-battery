# Generates app.ico (multi-resolution) for GPW2 Battery using Pillow.
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def render(size):
    s = size
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # rounded dark tile
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.22), fill=(19, 26, 38, 255))
    d.rounded_rectangle([1, 1, s - 2, s - 2], radius=int(s * 0.22),
                        outline=(52, 70, 96, 255), width=max(1, int(s * 0.02)))
    # battery body outline
    w = max(2, int(s * 0.055))
    bx0, by0, bx1, by1 = int(s * 0.17), int(s * 0.30), int(s * 0.78), int(s * 0.70)
    d.rounded_rectangle([bx0, by0, bx1, by1], radius=int(s * 0.08),
                        outline=(232, 241, 250, 255), width=w)
    # terminal
    d.rounded_rectangle([bx1 + max(1, int(s * 0.02)), int(s * 0.42),
                         bx1 + int(s * 0.075), int(s * 0.58)],
                        radius=max(1, int(s * 0.02)), fill=(232, 241, 250, 255))
    # charge fill (~60%)
    pad = max(2, int(s * 0.04)) + w // 2
    fx1 = int(bx0 + (bx1 - bx0) * 0.60)
    d.rounded_rectangle([bx0 + pad, by0 + pad, fx1, by1 - pad],
                        radius=int(s * 0.04), fill=(62, 210, 140, 255))
    return img


def main():
    out = os.path.join(ROOT, "app.ico")
    img = render(256)
    img.save(out, format="ICO", sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)])
    img.save(os.path.join(ROOT, "assets", "app-256.png"))
    print("wrote", out)


if __name__ == "__main__":
    main()
