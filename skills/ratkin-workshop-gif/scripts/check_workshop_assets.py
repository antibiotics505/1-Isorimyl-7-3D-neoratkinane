"""Small deterministic checks for Workshop title layers and GIF optimization."""
import argparse
from PIL import Image, ImageChops


def require(condition, message):
    if not condition:
        raise SystemExit(message)


def banner(args):
    width, height = map(int, args.size.lower().split("x"))
    alpha_threshold = [0] * 128 + [255] * 128
    with Image.open(args.title) as item:
        require(item.size == (width, height), f"title canvas is {item.size}, expected {(width, height)}")
        box = item.convert("RGBA").getchannel("A").point(alpha_threshold).getbbox()
    require(box is not None, "title layer is empty")
    cx = (box[0] + box[2]) / 2
    require(abs(cx - width / 2) <= args.tolerance, f"title center {cx:g}, expected {width / 2:g}")
    if args.portrait:
        with Image.open(args.portrait) as portrait:
            require(portrait.size == (width, height), "portrait and title canvases must match")
            for i in range(getattr(portrait, "n_frames", 1)):
                portrait.seek(i)
                bbox = portrait.convert("RGBA").getchannel("A").point(alpha_threshold).getbbox()
                require(bbox and bbox[0] <= args.left_margin, f"portrait not anchored left in frame {i}")
                require(box[0] - bbox[2] >= args.gap, f"title/portrait gap too small in frame {i}")
    print(f"PASS banner center={cx:g}, bounds={box}, canvas={width}x{height}")


def lossless(args):
    with Image.open(args.original) as old, Image.open(args.optimized) as new:
        n = getattr(old, "n_frames", 1)
        require(old.size == new.size, "canvas changed")
        require(n == getattr(new, "n_frames", 1), "frame count changed")
        require(old.info.get("loop") == new.info.get("loop"), "loop count changed")
        for i in range(n):
            old.seek(i)
            new.seek(i)
            a, b = old.convert("RGBA"), new.convert("RGBA")
            require(old.info.get("duration") == new.info.get("duration"), f"timing changed at frame {i}")
            require(ImageChops.difference(a.getchannel("A"), b.getchannel("A")).getbbox() is None,
                    f"alpha changed at frame {i}")
            rgb = ImageChops.difference(a.convert("RGB"), b.convert("RGB")).split()
            any_color = ImageChops.lighter(ImageChops.lighter(rgb[0], rgb[1]), rgb[2])
            visible = a.getchannel("A").point([0] + [255] * 255)
            require(ImageChops.multiply(any_color, visible).getbbox() is None,
                    f"visible pixels changed at frame {i}")
    print(f"PASS {n} frames: same visible RGB, alpha, frame delays and loop count")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    modes = cli.add_subparsers(dest="kind", required=True)
    layout = modes.add_parser("banner")
    layout.add_argument("title")
    layout.add_argument("--portrait")
    layout.add_argument("--size", default="1320x395")
    layout.add_argument("--tolerance", type=float, default=1.0)
    layout.add_argument("--left-margin", type=int, default=22)
    layout.add_argument("--gap", type=int, default=12)
    equiv = modes.add_parser("lossless")
    equiv.add_argument("original")
    equiv.add_argument("optimized")
    args = cli.parse_args()
    (banner if args.kind == "banner" else lossless)(args)


if __name__ == "__main__":
    main()
