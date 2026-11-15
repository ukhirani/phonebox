#if WINDOWS
using System.Drawing;
using Microsoft.Win32;

namespace PhoneBox.Agent;

/// <summary>Dominant colour of the desktop wallpaper, the panel's fallback seed when no media is playing.</summary>
static class Wallpaper
{
    static (string path, DateTime stamp, string? hex) _cache;

    public static string? SeedColor()
    {
        try
        {
            var path = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Themes\TranscodedWallpaper");
            if (!File.Exists(path)) return null;
            var stamp = File.GetLastWriteTimeUtc(path);
            if (_cache.path == path && _cache.stamp == stamp) return _cache.hex;

            using var src = Image.FromFile(path);
            using var bmp = new Bitmap(src, 48, 27);
            // weight by saturation so a grey desktop with one colourful subject still picks the subject
            double r = 0, g = 0, b = 0, wsum = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    double mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B));
                    if (mx < 25) continue;
                    double w = Math.Pow((mx - mn) / mx, 2) + 0.02;
                    r += c.R * w; g += c.G * w; b += c.B * w; wsum += w;
                }
            string? hex = wsum > 0 ? $"#{(int)(r / wsum):x2}{(int)(g / wsum):x2}{(int)(b / wsum):x2}" : null;
            _cache = (path, stamp, hex);
            return hex;
        }
        catch { return null; }
    }
}
#endif
