using System;

namespace SettingsPresentation;

public static class V107OpeningCorners
{
    public const double CssRadius = 20;

    // Incoming frame pixels are straight RGBA. Keep the artwork and its inner shadow intact.
    public static void Apply(byte[] rgba, int width, int height, double scale)
    {
        if (rgba.Length != checked(width * height * 4) || width < 1 || height < 1 ||
            !double.IsFinite(scale) || scale <= 0)
            throw new ArgumentException("Invalid v107 frame geometry");
        var radius = Math.Min(CssRadius * scale, Math.Min(width, height) / 2.0);
        var count = (int)Math.Ceiling(radius);
        for (int y = 0; y < count; ++y)
        {
            double dy = radius - (y + 0.5);
            for (int x = 0; x < count; ++x)
            {
                double dx = radius - (x + 0.5);
                double coverage = Math.Clamp(radius + 0.5 - Math.Sqrt(dx * dx + dy * dy), 0, 1);
                if (coverage >= 1) continue;
                ScaleAlpha(rgba, (y * width + x) * 4 + 3, coverage);
                ScaleAlpha(rgba, (y * width + width - x - 1) * 4 + 3, coverage);
                ScaleAlpha(rgba, ((height - y - 1) * width + x) * 4 + 3, coverage);
                ScaleAlpha(rgba, ((height - y - 1) * width + width - x - 1) * 4 + 3, coverage);
            }
        }
    }

    static void ScaleAlpha(byte[] rgba, int offset, double coverage) =>
        rgba[offset] = (byte)(rgba[offset] * coverage + 0.5);
}
