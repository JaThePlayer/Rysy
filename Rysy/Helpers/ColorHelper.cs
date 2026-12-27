using Hexa.NET.ImGui;

namespace Rysy.Helpers;

public static class ColorHelper {
    private static readonly Dictionary<string, Color> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Color>.AlternateLookup<ReadOnlySpan<char>> CacheSpan 
        = Cache.GetAlternateLookup<ReadOnlySpan<char>>();
    
    private static readonly Dictionary<string, Color[]> ColorArrayCache = new(StringComparer.OrdinalIgnoreCase);
    static ColorHelper() {
        foreach (var prop in typeof(Color).GetProperties())
            if (prop.GetValue(default(Color), null) is Color color)
                Cache[prop.Name] = color;
        Cache[""] = Color.White;
        ColorArrayCache[""] = null!;
    }


    /// <summary>
    /// Gets a <see cref="Color"/> from the <paramref name="color"/> string, by either using an XNA color name, or converting a hex code from a given format
    /// </summary>
    public static Color Get(ReadOnlySpan<char> color, ColorFormat format = ColorFormat.Rgba, bool allowXna = true) {
        if (allowXna && CacheSpan.TryGetValue(color, out var xnaColor))
            return xnaColor;

        return format switch {
            ColorFormat.Rgb => Rgb(color),
            ColorFormat.Rgba => Rgba(color),
            ColorFormat.Argb => Argb(color),
            _ => throw new NotImplementedException($"Unknown color format {format}"),
        };
    }

    /// <summary>
    /// Tries to convert a string to a color using the given format.
    /// </summary>
    public static bool TryGet(ReadOnlySpan<char> colorString, ColorFormat format, out Color color, bool allowXna = true) {
        try {
            color = Get(colorString, format, allowXna);
            return true;
        } catch {
            color = default;
            return false;
        }
    }

    /// <summary>
    /// Parses a <see cref="Color"/> from the <paramref name="hexCode"/>, encoded as RRGGBB
    /// Doesn't handle XNA Color names, use <see cref="ColorHelperExtensions.ToColor(ReadOnlySpan{char}, ColorFormat)"/> with <see cref="ColorFormat.Rgb"/> as the second parameter if this is needed
    /// </summary>
    public static Color Rgb(ReadOnlySpan<char> hexCode) {
        if (hexCode.IsEmpty)
            return Color.White;

        hexCode = PrepareSpan(hexCode);
        var packedValue = GetPacked(hexCode);
        return hexCode.Length switch {
            // allow 7-length as RGB because of Temple of Zoom from SC having 00bc000 as spinner tint... why
            6 or 7 => new Color((byte) (packedValue >> 16), (byte) (packedValue >> 8), (byte) packedValue), //rgb
            _ => throw new Exception($"Color with invalid length for RGB format: {hexCode}"),
        };
    }

    /// <summary>
    /// Parses a <see cref="Color"/> from the <paramref name="hexCode"/>, encoded as AARRGGBB.
    /// Doesn't handle XNA Color names, use <see cref="ColorHelperExtensions.ToColor(ReadOnlySpan{char}, ColorFormat)"/> with <see cref="ColorFormat.Argb"/> as the second parameter if this is needed
    /// </summary>
    public static Color Argb(ReadOnlySpan<char> hexCode) {
        hexCode = PrepareSpan(hexCode);
        var packedValue = GetPacked(hexCode);
        return hexCode.Length switch {
            6 => new Color((byte) (packedValue >> 16), (byte) (packedValue >> 8), (byte) packedValue), //rgb
            8 => new Color((byte) (packedValue >> 16), (byte) (packedValue >> 8), (byte) packedValue, (byte) (packedValue >> 24)), // argb
            _ => throw new Exception($"Color with invalid length for ARGB format: {hexCode}"),
        };
    }

    /// <summary>
    /// Parses a <see cref="Color"/> from the <paramref name="hexCode"/>, encoded as RRGGBBAA
    /// Doesn't handle XNA Color names, use <see cref="ColorHelperExtensions.ToColor(string, ColorFormat)"/> with <see cref="ColorFormat.Rgba"/> as the second parameter if this is needed
    /// </summary>
    public static Color Rgba(ReadOnlySpan<char> hexCode) {
        hexCode = PrepareSpan(hexCode);
        var packedValue = GetPacked(hexCode);
        return hexCode.Length switch {
            // allow 7-length as RGB because of Temple of Zoom from SC having 00bc000 as spinner tint... why
            6 or 7 => new Color((byte) (packedValue >> 16), (byte) (packedValue >> 8), (byte) packedValue), //rgb
            8 => new Color((byte) (packedValue >> 24), (byte) (packedValue >> 16), (byte) (packedValue >> 8), (byte) packedValue), // rgba
            _ => throw new Exception($"Color with invalid length for RGBA format: {hexCode}"),
        };
    }

    /*
// https://web.archive.org/web/20190422181017/http://chilliant.blogspot.com/2014/04/rgbhsv-in-hlsl-5.html
public static Color HsvToColor(float h, float s, float v) {
    float R = MathF.Abs(h * 6 - 3) - 1;
    float G = 2 - MathF.Abs(h * 6 - 2);
    float B = 2 - MathF.Abs(h * 6 - 4);
    return new Color((Saturate(new Vector3(R, G, B)) - Vector3.One) * s + Vector3.One) * v;
}*/

    //https://www.splinter.com.au/converting-hsv-to-rgb-colour-using-c/
    /// <summary>
    /// 
    /// </summary>
    /// <param name="h">The hue value (0-360)</param>
    /// <param name="s">The saturation value (0-1)</param>
    /// <param name="v">The v value (0-1)</param>
    /// <returns></returns>
    public static Color HsvToColor(float h, float s, float v) {
        while (h < 0)
            h += 360;

        while (h >= 360)
            h -= 360;

        float r, g, b;
        if (v <= 0)
            r = g = b = 0;
        else if (s <= 0)
            r = g = b = v;
        else {
            float hf = h / 60.0f;
            int i = (int) Math.Floor(hf);
            float f = hf - i;
            float pv = v * (1 - s);
            float qv = v * (1 - s * f);
            float tv = v * (1 - s * (1 - f));
            switch (i) {
                // Red is the dominant color
                case 0:
                    r = v;
                    g = tv;
                    b = pv;
                    break;

                // Green is the dominant color
                case 1:
                    r = qv;
                    g = v;
                    b = pv;
                    break;
                case 2:
                    r = pv;
                    g = v;
                    b = tv;
                    break;

                // Blue is the dominant color
                case 3:
                    r = pv;
                    g = qv;
                    b = v;
                    break;
                case 4:
                    r = tv;
                    g = pv;
                    b = v;
                    break;

                // Red is the dominant color
                case 5:
                    r = v;
                    g = pv;
                    b = qv;
                    break;

                // Just in case we overshoot on our math by a little, we put these here. Since its a switch it won't slow us down at all to put these here.
                case 6:
                    r = v;
                    g = tv;
                    b = pv;
                    break;
                case -1:
                    r = v;
                    g = pv;
                    b = qv;
                    break;

                // The color is not defined, we should throw an error.
                default:
                    r = g = b = v; // Just pretend its black/white
                    break;
            }
        }

        return new Color(r, g, b);
    }

    /// <summary>
    /// Gets the color of rainbow spinners in a given location in the room.
    /// </summary>
    public static Color GetRainbowColor(Room room, Vector2 pos) {
        if (room.GetOverridenRainbowColor(room.Pos + pos, 0f) is { } overridenRainbowColor)
            return overridenRainbowColor;
        
        float num = 280f;
        float value = ((room.Pos + pos).Length()) % num / num;
        return HsvToColor((0.4f + Easing.YoYo(value) * 0.4f) * 360f, 0.4f, 0.9f);
    }
    
    /// <summary>
    /// Gets the color of rainbow spinners in a given location in the room.
    /// </summary>
    public static Color GetRainbowColorAnimated(Room room, Vector2 pos) {
        var time = Time.Elapsed;
        if (room.GetOverridenRainbowColor(room.Pos + pos, time) is { } overridenRainbowColor)
            return overridenRainbowColor;
        
        float num = 280f;
        float value = ((room.Pos + pos).Length() + time * 50f) % num / num;
        return HsvToColor((0.4f + Easing.YoYo(value) * 0.4f) * 360f, 0.4f, 0.9f);
    }

    private static uint GetPacked(ReadOnlySpan<char> s)
        => uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static ReadOnlySpan<char> PrepareSpan(ReadOnlySpan<char> s) {
        s = s.Trim();
        if (s.StartsWith("#"))
            s = s[1..];

        return s;
    }

    /// <summary>
    /// Turns the given color into an rgba-formatted color hexcode. If color.A == 255, returns an rgb string instead.
    /// </summary>
    /// <param name="color"></param>
    /// <returns></returns>
    public static string ToRgbaString(Color color) {
        if (color.A == 255)
            return $"{color.R:x2}{color.G:x2}{color.B:x2}";

        return $"{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}";
    }

    /// <summary>
    /// Turns the given color into an argb-formatted color hexcode. If color.A == 255, returns an rgb string instead.
    /// </summary>
    /// <param name="color"></param>
    /// <returns></returns>
    public static string ToArgbString(Color color) {
        if (color.A == 255)
            return $"{color.R:x2}{color.G:x2}{color.B:x2}";

        return $"{color.A:x2}{color.R:x2}{color.G:x2}{color.B:x2}";
    }

    /// <summary>
    /// Converts a color into its hex representation, using the provided format
    /// </summary>
    public static string ToString(Color color, ColorFormat format) {
        return format switch {
            ColorFormat.Rgba => ToRgbaString(color),
            ColorFormat.Rgb => ToRgbaString(color),
            ColorFormat.Argb => ToArgbString(color),
            _ => throw new NotImplementedException(),
        };
    }
}

public enum ColorFormat {
    Rgb,
    Rgba,
    Argb,
}

public static class ColorHelperExtensions {
    // Legacy extensions on string instead of ReadOnlySpan<char> for plugins compiled against < 0.0.16
    extension(string hexCodeStr)
    {
        /// <summary>
        /// <inheritdoc cref="ColorHelper.Rgb"/>
        /// </summary>
        public Color FromRgb() => ColorHelper.Rgb(hexCodeStr);

        /// <summary>
        /// Same as <see cref="ColorHelperExtensions.FromRgb(string)"/>, but returns a default color in case <paramref name="hexCodeStr"/> is invalid.
        /// </summary>
        public Color FromRgbOr(Color def) => hexCodeStr.ToColorOr(def, ColorFormat.Rgb);
        
        /// <summary>
        /// <inheritdoc cref="ColorHelper.Get"/>
        /// </summary>
        public Color ToColor(ColorFormat format = ColorFormat.Rgba) => ColorHelper.Get(hexCodeStr, format);
    }

    extension(ReadOnlySpan<char> hexCode)
    {
        /// <summary>
        /// <inheritdoc cref="ColorHelper.Rgb"/>
        /// </summary>
        public Color FromRgb() => ColorHelper.Rgb(hexCode);

        /// <summary>
        /// <inheritdoc cref="ColorHelper.Rgba"/>
        /// </summary>
        public Color FromRgba() => ColorHelper.Rgba(hexCode);

        /// <summary>
        /// <inheritdoc cref="ColorHelper.Argb"/>
        /// </summary>
        public Color FromArgb() => ColorHelper.Argb(hexCode);
        
        /// <summary>
        /// <inheritdoc cref="ColorHelper.Get"/>
        /// </summary>
        public Color ToColor(ColorFormat format = ColorFormat.Rgba) => ColorHelper.Get(hexCode, format);
    }
    
    extension(string? maybeColor)
    {
        public Color ToColorOr(Color def, ColorFormat format = ColorFormat.Rgba) {
            return maybeColor is not null ? ColorHelper.TryGet(maybeColor, format, out var color) ? color : def : def;
        }

        public Color ToColorOr(string def, ColorFormat format = ColorFormat.Rgba) {
            return maybeColor is not null && ColorHelper.TryGet(maybeColor, format, out var color) ? color : def.ToColorOr(Color.White);
        }
        
        /// <summary>
        /// If <paramref name="maybeColor"/> is a valid color, returns the parsed value, otherwise returns null.
        /// </summary>
        public Color? ToColorNullable(ColorFormat format = ColorFormat.Rgba) {
            return maybeColor is not null && ColorHelper.TryGet(maybeColor, format, out var color) ? color : null;
        }
    }

    /// <summary>
    /// <inheritdoc cref="ColorHelper.TryGet"/>
    /// </summary>
    public static bool TryToColor(this string colorString, ColorFormat format, out Color color) => ColorHelper.TryGet(colorString, format, out color);

    /// <param name="color">The color to add to</param>
    extension(Color color)
    {
        /// <summary>
        /// <inheritdoc cref="ColorHelper.ToRgbaString"/>
        /// </summary>
        public string ToRgbaString() => ColorHelper.ToRgbaString(color);

        /// <summary>
        /// <inheritdoc cref="ColorHelper.ToString(Color, ColorFormat)"/>
        /// </summary>
        public string ToString(ColorFormat format) => ColorHelper.ToString(color, format);

        /// <summary>
        /// Adds an HSV value to this color, returning a new color.
        /// </summary>
        /// <param name="h">The hue value (0-180f)</param>
        /// <param name="s">The saturation value (0, 100f)</param>
        /// <param name="v">The value value (0, 100f)</param>
        /// <returns></returns>
        public Color AddHsv(float h, float s, float v) {
            var cv = color.ToNumVec4();
            float oh = 0f, os = 0f, ov = 0f;

            ImGui.ColorConvertRGBtoHSV(cv.X, cv.Y, cv.Z, ref oh, ref os, ref ov);
            ImGui.ColorConvertHSVtoRGB(oh + h.Div(180f), os + s.Div(100f), ov + v.Div(100f), ref cv.X, ref cv.Y, ref cv.Z);

            return new(cv.ToXna());
        }
        
        /// <summary>
        /// Multiplies this color's channels by another color's channels, including alpha.
        /// </summary>
        public Color Multiply(Color other) {
            return new Color(
                (byte)(color.R * other.R / 255f), 
                (byte)(color.G * other.G / 255f), 
                (byte)(color.B * other.B / 255f), 
                (byte)(color.A * other.A / 255f));
        }
    }
}

internal readonly struct RgbaOrXnaColor : ISpanParsable<RgbaOrXnaColor> {
    public Color Color { get; init; }
    
    public static RgbaOrXnaColor Parse(string s, IFormatProvider? provider) 
        => Parse(s.AsSpan(), provider);

    public static bool TryParse(string? s, IFormatProvider? provider, out RgbaOrXnaColor result) =>
        TryParse(s.AsSpan(), provider, out result);

    public static RgbaOrXnaColor Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
    {
        if (!TryParse(s, provider, out var parsed))
        {
            throw new Exception($"Invalid RGBA color: {s}");
        }

        return parsed;
    }

    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out RgbaOrXnaColor result) {
        if (!ColorHelper.TryGet(s.ToString(), ColorFormat.Rgba, out var color)) {
            result = default;
            return false;
        }
        
        result = new() { Color = color };
        return true;
    }
}
