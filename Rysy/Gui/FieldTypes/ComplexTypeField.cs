using Hexa.NET.ImGui;
using System.Diagnostics.CodeAnalysis;

namespace Rysy.Gui.FieldTypes;

/// <summary>
/// Abstract field type for fields which store more complex data types as strings.
/// </summary>
/// <typeparam name="T"></typeparam>
public abstract record ComplexTypeField<T> : Field, IFieldConvertible<T> {
    public T Default;

    /// <summary>
    /// Allows performing additional validation of the previously parsed data and provide the user with more detailed information on why the value is invalid.
    /// Only called whenever <see cref="TryParse"/> returns true.
    /// </summary>
    /// <param name="value">The previously parsed value to validate.</param>
    public virtual ValidationResult IsValid(T value) {
        return ValidationResult.Ok;
    }

    /// <summary>
    /// Tries to convert the string to T, should never throw exceptions.
    /// </summary>
    /// <param name="data">Data stored in the .bin file.</param>
    /// <param name="value">The parsed value, or null if it cannot be parsed.</param>
    /// <returns>Whether the value was parsed correctly.</returns>
    public abstract bool TryParse(string data, [NotNullWhen(true)] out T? value);
    
    /// <summary>
    /// Used as a placeholder value whenever data stored in the .bin file cannot be parsed by <see cref="TryParse"/>.
    /// </summary>
    /// <param name="unparsableData">The data which could not get parsed.</param>
    /// <returns>The placeholder value.</returns>
    public abstract T GetDefaultOnUnparsableData(string unparsableData);

    /// <summary>
    /// Converts the parsed data back into a string to be stored in the .bin file.
    /// </summary>
    public abstract string ConvertToString(T data);

    /// <summary>
    /// Renders the detailed window, which allows the user to edit the data.
    /// Returns whether the user made any changes.
    /// </summary>
    public abstract bool RenderDetailedWindow(ref T data);

    public override ValidationResult IsValid(object? value) {
        var baseResult = base.IsValid(value);
        if (!baseResult.IsOk)
            return baseResult;

        if (!TryParse(value.ToStringInvariant(), out var parsed))
            return ValidationResult.GenericError;

        return IsValid(parsed);
    }

    public override object GetDefault() => Default!;

    public override void SetDefault(object newDefault)
        => Default = ConvertMapDataValue(newDefault);

    protected override object? DoRenderGui(string fieldName, object value) {
        var str = value.ToString() ?? "";

        var data = TryParse(str, out var maybeData) ? maybeData : GetDefaultOnUnparsableData(str);

        var widgetHelper = new InputWidgetHelper(1, Tooltip);

        ImGui.BeginDisabled(true);
        ImGui.InputText($"##text{fieldName}", ref str, (uint)str.Length).WithTooltip(Tooltip);
        ImGui.EndDisabled();

        bool anyChanged = false;

        widgetHelper.Next();

        if (ImGui.BeginCombo($"##lcombo{fieldName}", "", ImGuiComboFlags.NoPreview).WithTooltip(Tooltip)) {
            var oldStyles = ImGuiManager.PopAllStyles();

            anyChanged = RenderDetailedWindow(ref data);

            ImGui.EndCombo();
            ImGuiManager.PushAllStyles(oldStyles);
        }

        widgetHelper.Label(fieldName);

        return anyChanged ? ConvertToString(data) : null;
    }

    public override Field CreateClone() => this with { };
    
    public T ConvertMapDataValue(object value)
        => TryParse(value.ToStringInvariant(), out var maybeData) ? maybeData : GetDefaultOnUnparsableData(value.ToStringInvariant());
}

/// <summary>
/// Field which combines several other fields and stores their value as a single string.
/// </summary>
internal sealed record ComplexField : ComplexTypeField<string[]> {
    public required char Separator { get; init; }
    
    public required IReadOnlyList<InnerField> InnerFields { get; init; }

    private object _default;

    public sealed record InnerField(string Name, string Tooltip, object? Default, Field Field) {
        public static InnerField Create(string langKey, Field field) {
            return new InnerField(langKey, $"{langKey}.tooltip", field.GetDefault(), field);
        }
    }

    public override bool TryParse(string data, out string[] value) {
        value = data.Split(Separator);
        return true;
    }

    public override string[] GetDefaultOnUnparsableData(string unparsableData) => [];

    public override string ConvertToString(string[] data) {
        return string.Join(Separator, data);
    }

    public override bool RenderDetailedWindow(ref string[] data) {
        var edited = false;

        foreach (var (idx, (name, tooltip, def, field)) in InnerFields.Index()) {
            ImGui.PushID(name);

            var val = data.ElementAtOrDefault(idx) ?? def ?? "";
            var valid = field.IsValid(val);

            field.Tooltip = Tooltip.CreateTranslatedOrNull(tooltip);
            field.Context = Context;
            
            try {
                var newVal = field.RenderGuiWithValidation(name.Translate(), val, valid);
                if (newVal is { }) {
                    if (data.Length <= idx)
                        Array.Resize(ref data, idx + 1);
                    data[idx] = newVal.ToStringInvariant();
                    edited = true;
                }
            } finally {
                ImGui.PopID();
            }
        }

        return edited;
    }

    public override object GetDefault() => _default;

    public override void SetDefault(object newDefault) {
        _default = newDefault;
    }

    public override Field CreateClone() {
        return new ComplexField { Separator = Separator, InnerFields = InnerFields, _default = _default };
    }
}
