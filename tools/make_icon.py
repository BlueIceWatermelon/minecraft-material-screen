"""Draws the Material Screen app icon at 1024px and packs a multi-size Windows ICO."""

from pathlib import Path

from PIL import Image, ImageDraw


def build_icon() -> Image.Image:
    scale = 4
    size = 1024
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    def s(value: float) -> int:
        return int(round(value * scale))

    draw.rounded_rectangle(
        (s(8), s(8), s(248), s(248)),
        radius=s(56),
        fill="#1F2F27",
    )

    # Three diminishing bars suggest a queue of material rows.
    draw.rounded_rectangle((s(52), s(74), s(140), s(91)), radius=s(8.5), fill="#FFF8EA")
    softer = (235, 227, 211, 255)
    draw.rounded_rectangle((s(52), s(111), s(126), s(128)), radius=s(8.5), fill=softer)
    faint = (207, 202, 185, 255)
    draw.rounded_rectangle((s(52), s(148), s(112), s(165)), radius=s(8.5), fill=faint)

    # A mint tick badge sits on the tail of the queue.
    center = (s(173), s(164))
    radius = s(49)
    draw.ellipse(
        (center[0] - radius, center[1] - radius, center[0] + radius, center[1] + radius),
        fill="#82AD91",
    )
    tick = [(s(148), s(164)), (s(166), s(182)), (s(199), s(143))]
    tick_color = (255, 250, 239, 255)
    stroke = s(17)
    draw.line(tick, fill=tick_color, width=stroke, joint="curve")
    for point in tick:
        r = stroke // 2
        draw.ellipse((point[0] - r, point[1] - r, point[0] + r, point[1] + r), fill=tick_color)

    return image


def main() -> None:
    root = Path(__file__).resolve().parent.parent
    assets = root / "assets"
    assets.mkdir(parents=True, exist_ok=True)
    icon = build_icon()
    icon.save(
        assets / "app.ico",
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    icon.resize((256, 256), Image.Resampling.LANCZOS).save(assets / "app-icon-preview.png")
    print(f"Icon written to {assets / 'app.ico'}")


if __name__ == "__main__":
    main()
