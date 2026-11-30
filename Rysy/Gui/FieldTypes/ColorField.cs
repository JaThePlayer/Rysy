using Hexa.NET.ImGui;
using Rysy.Helpers;

namespace Rysy.Gui.FieldTypes;

public sealed record ColorField : Field, ILonnField, IListFieldExtender, IFieldConvertible<string>, IFieldConvertible<Color> {
    public static string Name => "color";

    public string? Default { get; set; }

    public bool XnaColorsAllowed { get; set; } = true;

    public ColorFormat Format { get; set; }

    public bool NullAllowed;

    public bool EmptyIsNull;

    public IReadOnlyList<Color> Options { get; set; } = [];
    
    public Func<Color, Searchable>? OptionToString { get; set; }

    public override object GetDefault() => Default!;

    public override void SetDefault(object newDefault) {
        if (newDefault is Color c) {
            Default = c.ToString(Format);
            return;
        }

        if (newDefault is string str) {
            Default = str;
            return;
        }

        Default = default;
    }

    public ValidationResult ValueToColor(object? value, out Color color) {
        var valueStr = ValueToString(value);
        if (string.IsNullOrWhiteSpace(valueStr)) {
            color = default;
            return NullAllowed ? ValidationResult.Ok : ValidationResult.MustBeColor(Format);
        }

        // ColorHelper supports 7-length colors due to frost helper backwards compat, but we shouldn't allow it anymore.
        if (valueStr.Length == 7) {
            color = default;
            return ValidationResult.MustBeColor(Format);
        }
        
        if (ColorHelper.TryGet(valueStr, Format, out color, XnaColorsAllowed))
            return ValidationResult.Ok;

        if (Format == ColorFormat.Rgb && ColorHelper.TryGet(valueStr, ColorFormat.Rgba, out color, XnaColorsAllowed)) {
            return ValidationResult.ShouldBeRgbButIsRgba;
        }

        return ValidationResult.MustBeColor(Format);
    }

    public override string ValueToString(object? value) {
        return value switch {
            "" when EmptyIsNull => null!,
            Color c => ColorHelper.ToString(c, Format),
            _ => base.ValueToString(value),
        };
    }

    public override ValidationResult IsValid(object? value) {
        if (value is null && !NullAllowed) 
            return ValidationResult.CantBeNull;

        return ValidationResult.Combine(
            base.IsValid(value),
            ValueToColor(value, out _)
        );
    }

    protected override object? DoRenderGui(string fieldName, object? value) {
        string? hexCodeOverride = value?.ToString() ?? "";
        
        if (ImGuiManager.ColorEditAllowEmpty(fieldName, ref hexCodeOverride, Format, Tooltip, Options, OptionToString)) {
            return hexCodeOverride;
        }

        return null;
    }

    public override Field CreateClone() => this with { };

    public ColorField AllowXnaColors() {
        XnaColorsAllowed = true;

        return this;
    }

    public ColorField AllowNull() {
        NullAllowed = true;

        return this;
    }
    
    public ColorField TreatEmptyAsNull() {
        EmptyIsNull = true;

        return this;
    }

    public ColorField WithOptions(params IEnumerable<Color> colors) {
        Options = colors.ToList();
        
        return this;
    }
    
    public ColorField WithOptions(params IEnumerable<(Color, Searchable)> colors) {
        return WithOptions(colors.SafeToDictionary(x => x.Item1, x => x.Item2));
    }
    
    public ColorField WithOptions(IReadOnlyDictionary<Color, Searchable> colors) {
        Options = colors.Select(x => x.Key).ToList();
        OptionToString = c => colors.GetValueOrDefault(c) ?? new Searchable(c.ToString(Format));
        return this;
    }

    public static Field Create(object? def, IUntypedData fieldInfoEntry) {
        var format = ColorFormat.Rgb;
        if (fieldInfoEntry.Bool("useAlpha") || fieldInfoEntry.Bool("showAlpha")) {
            format = ColorFormat.Rgba;
        }
        
        var allowXna = fieldInfoEntry.Bool("allowXNAColors", false);

        var colorField = new ColorField() {
            Format = format,
        };
        
        if (allowXna)
            colorField.AllowXnaColors();

        if (fieldInfoEntry.Bool("allowEmpty")) {
            colorField.AllowNull().TreatEmptyAsNull();
        }
        
        colorField.SetDefault(def?.ToString()!);

        return colorField;
    }

    private NumVector3 _hsvFilterStorage = default;

    public void RenderPostListElementsGui(ListFieldContext ctx) {
        if (!ImGui.BeginMenu("HSV Filter")) {
            _hsvFilterStorage = default;
            return;
        }

        var values = ctx.Values;

        ImGui.TextUnformatted("From:");
        ImGui.PushID("_from");
        foreach (var item in values) {
            ImGui.SameLine();

            if (ColorHelper.TryGet(item, Format, out var color)) {
                ImGui.ColorButton(item, color.ToNumVec4(), ImGuiColorEditFlags.NoTooltip);
            }
        }
        ImGui.PopID();

        ImGui.TextUnformatted("To:");
        ImGui.PushID("_to");
        foreach (var item in values) {
            ImGui.SameLine();

            if (ColorHelper.TryGet(item, Format, out var color)) {
                var cv = color.ToNumVec4();
                float h = 0f, s = 0f, v = 0f;
                ImGui.ColorConvertRGBtoHSV(cv.X, cv.Y, cv.Z, ref h, ref s, ref v);
                ImGui.ColorConvertHSVtoRGB(h + _hsvFilterStorage.X.Div(180f), s + _hsvFilterStorage.Y.Div(100f), v + _hsvFilterStorage.Z.Div(100f), ref cv.X, ref cv.Y, ref cv.Z);

                ImGui.ColorButton(item, cv, ImGuiColorEditFlags.NoTooltip);
            }
        }
        ImGui.PopID();

        ImGui.DragFloat("H", ref _hsvFilterStorage.X, 1f, vMin: -180f, vMax: 180f);
        ImGui.DragFloat("S", ref _hsvFilterStorage.Y, 1f, vMin: -100f, vMax: 100f);
        ImGui.DragFloat("V", ref _hsvFilterStorage.Z, 1f, vMin: -100f, vMax: 100f);

        if (ImGui.Button("Apply")) {
            for (int i = 0; i < values.Count; i++) {
                if (ColorHelper.TryGet(values[i], Format, out var color)) {
                    ctx.SetValue(i, ColorHelper.ToString(color.AddHsv(_hsvFilterStorage.X, _hsvFilterStorage.Y, _hsvFilterStorage.Z), Format));
                }
            }
            _hsvFilterStorage = default;
        }

        ImGui.EndMenu();
    }

    string IFieldConvertible<string>.ConvertMapDataValue(object value) 
        => ValueToString(value);

    Color IFieldConvertible<Color>.ConvertMapDataValue(object value) {
        if (ValueToColor(value, out var color).IsOk) {
            return color;
        }

        return Default.ToColorOr(default(Color), Format);
    }
}
