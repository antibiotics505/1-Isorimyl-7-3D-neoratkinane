"""Read-only: validate decoded canvas, round mask and timing; Pillow required."""
import argparse
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

def check(path, size, radius, still=False):
    w, h = size
    if not 1 <= radius <= min(w, h) // 2:
        raise ValueError("radius must be within the target canvas")
    # A one-pixel tolerance band accommodates GIF's binary transparency and
    # different superscaling/antialiasing methods without accepting square clips.
    ideal = Image.new("L", size)
    ImageDraw.Draw(ideal).rounded_rectangle((0, 0, w - 1, h - 1), radius, fill=255)
    allowed = Image.new("L", size)
    ImageDraw.Draw(allowed).rounded_rectangle((0, 0, w - 1, h - 1), max(0, radius - 1), fill=255)
    required = Image.new("L", size)
    ImageDraw.Draw(required).rounded_rectangle((1, 1, w - 2, h - 2), radius, fill=255)
    if ideal.getpixel((0, 0)) != 0 or allowed.getpixel((0, 0)) != 0:
        raise ValueError("rounded mask must visibly cut the corner; use the measured radius")
    with Image.open(path) as im:
        if im.size != size:
            raise ValueError(f"canvas {im.size}, expected {size}")
        frames = getattr(im, "n_frames", 1)
        if still:
            if frames != 1:
                raise ValueError("poster must be still")
        elif frames < 2 or im.info.get("loop") != 0:
            raise ValueError("showcase must have multiple frames and repeat continuously")
        total_ms = 0
        for i in range(frames):
            im.seek(i)
            alpha = im.convert("RGBA").getchannel("A")
            if any(alpha.getpixel(p) for p in ((0, 0), (w-1, 0), (0, h-1), (w-1, h-1))):
                raise ValueError(f"frame {i}: square/opaque corner")
            if ImageChops.subtract(alpha, allowed).getextrema()[1] > 32:
                raise ValueError(f"frame {i}: alpha outside rounded silhouette")
            if ImageChops.subtract(required, alpha).getextrema()[1] > 32:
                raise ValueError(f"frame {i}: opaque canvas or contour disappears")
            if not still:
                # Some Pillow formats expose duration only after loading pixels.
                ms = im.info.get("duration", 0)
                if ms <= 0:
                    raise ValueError(f"frame {i}: missing/non-positive duration")
                total_ms += ms
    return frames, total_ms

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("file", type=Path)
    p.add_argument("--size", required=True, help="expected native output size, e.g. 1760x590")
    p.add_argument("--radius", type=int, required=True, help="approved radius in output pixels")
    p.add_argument("--still", action="store_true")
    a = p.parse_args()
    try:
        dimensions = tuple(map(int, a.size.lower().split("x")))
        f, ms = check(a.file, dimensions, a.radius, a.still)
    except (ValueError, OSError) as err:
        p.exit(1, f"FAIL: {err}\n")
    print(f"PASS: {a.size}, four-corner mask, {f} frame(s), {ms} ms; destination playback review still required")
