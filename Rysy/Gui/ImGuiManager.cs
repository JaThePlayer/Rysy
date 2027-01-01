using Hexa.NET.ImGui;
using Microsoft.Xna.Framework.Input;
using Rysy.Graphics;
using Rysy.Helpers;
using Rysy.Mods;
using Rysy.Platforms;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.Gui;

public static class ImGuiManager {
    public static Themes Themes { get; set; }
    
    public static ImGuiRenderer GuiRenderer { get; private set; }
    
    public static IImGuiResourceManager GuiResourceManager { get; set; }

    public static float MenubarHeight { get; set; }

    public static uint CentralDockingSpaceId { get; private set; }

    public static ImGuiWindowFlags WindowFlagsResizable =>
        //ImGuiWindowFlags.NoDecoration |
        ImGuiWindowFlags.NoScrollbar |
        //ImGuiWindowFlags.NoResize |
        //ImGuiWindowFlags.NoTitleBar |
        //ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.None;

    public static ImGuiWindowFlags WindowFlagsUnresizable =>
        //ImGuiWindowFlags.NoDecoration |
        ImGuiWindowFlags.NoScrollbar |
        ImGuiWindowFlags.NoResize |
        //ImGuiWindowFlags.NoTitleBar |
        //ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.None;

    public static ImGuiTableFlags TableFlags =>
        ImGuiTableFlags.BordersV | ImGuiTableFlags.BordersOuterH |
        ImGuiTableFlags.Resizable | ImGuiTableFlags.RowBg |
        ImGuiTableFlags.NoBordersInBody | ImGuiTableFlags.Hideable;

    public static bool WantCaptureMouse => RysyState.ImGuiAvailable && ImGui.GetIO().WantCaptureMouse;
    public static bool WantTextInput => RysyState.ImGuiAvailable && ImGui.GetIO().WantTextInput;
    
    public static void Load(IComponentRegistry components) {
        GuiRenderer = new ImGuiRenderer();
        GuiResourceManager = GuiRenderer;

        Themes = components.AddIfMissing<Themes>();
        Themes.SetFontSize(Settings.Instance.FontSize);
        Themes.LoadThemeFromFile(Settings.Instance.Theme);

        RysyState.ImGuiAvailable = true;
    }

    public static Rectangle GetCentralNodeBounds() {
        ImGuiDockNodePtr node = ImGuiP.DockBuilderGetCentralNode(CentralDockingSpaceId);
        var pos = node.Pos;
        var size = node.Size;
        return new Rectangle((int)pos.X, (int)pos.Y, (int)size.X, (int)size.Y);
    }
    
    #region Styles

    public static void PushWindowStyle() {
        //ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        //ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        //ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
    }

    public static void PopWindowStyle() {
        //ImGui.PopStyleVar(3);
    }

    /// <summary>
    /// Calls <see cref="PushInvalidStyle"/> if <paramref name="condition"/> is true.
    /// Returns <paramref name="condition"/>
    /// </summary>
    public static bool PushInvalidStyleIf(bool condition) {
        if (condition)
            PushInvalidStyle();

        return condition;
    }

    private static int _invalidStyleEnabled;
    public static void PushInvalidStyle() {
        PushStyleColor(ImGuiCol.Text, ThemeColors.FormInvalidColor);
        PushStyleColor(ImGuiCol.Border, ThemeColors.FormInvalidColor);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1);
        _invalidStyleEnabled++;
    }

    public static void PopInvalidStyle() {
        if (_invalidStyleEnabled > 0) {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
            _invalidStyleEnabled--;
        }
    }
    
    private static int _warnStyleEnabled;
    public static void PushWarningStyle() {
        PushStyleColor(ImGuiCol.Text, ThemeColors.FormWarningColor);
        PushStyleColor(ImGuiCol.Border, ThemeColors.FormWarningColor);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1);
        _warnStyleEnabled++;
    }

    public static void PopWarningStyle() {
        if (_warnStyleEnabled > 0) {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
            _warnStyleEnabled--;
        }
    }

    private static int _editedStylePushed;
    public static void PushEditedStyle() {
        PushStyleColor(ImGuiCol.Text, ThemeColors.FormEditedColor);
        PushStyleColor(ImGuiCol.Border, ThemeColors.FormEditedColor);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1);
        _editedStylePushed++;
    }

    public static void PopEditedStyle() {
        if (_editedStylePushed > 0) {
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
            _editedStylePushed--;
        }
    }

    private static int _nullStylePushed;
    public static void PushNullStyle() {
        PushStyleColor(ImGuiCol.Text, ThemeColors.FormNullColor);
        PushStyleColor(ImGuiCol.Border, ThemeColors.FormNullColor);
        _nullStylePushed++;
    }

    public static void PopNullStyle() {
        if (_nullStylePushed > 0) {
            ImGui.PopStyleColor(2);
            //ImGui.PopStyleVar(2);
            _nullStylePushed--;
        }
    }

    private static readonly Stack<(TextEmphasis, TextEmphasisPushCtx)> Emphases = new();
    public static void PushEmphasis(TextEmphasis emphasis) {
        Emphases.Push((emphasis, emphasis.PushToImgui()));
    }

    public static TextEmphasis? PopEmphasis() {
        if (Emphases.TryPop(out var ret)) {
            ret.Item1.PopFromImgui(ret.Item2);
            return ret.Item1;
        }

        return null;
    }

    public struct StyleHolder {
        public int Null { get; set; }
        public int Edited { get; set; }
        public int Invalid { get; set; }
        
        public int Warning { get; set; }
        
        public TextEmphasis? Emphasis { get; set; }
    }

    public static void PushAllStyles(StyleHolder holder) {
        if (holder.Null > 0) {
            PushNullStyle();
        } else {
            PopNullStyle();
        }

        if (holder.Edited > 0) {
            PushEditedStyle();
        } else {
            PopEditedStyle();
        }

        if (holder.Invalid > 0) {
            PushInvalidStyle();
        } else {
            PopInvalidStyle();
        }
        
        if (holder.Warning > 0) {
            PushWarningStyle();
        } else {
            PopWarningStyle();
        }

        PopEmphasis();
        if (holder.Emphasis is { } emphasis)
            PushEmphasis(emphasis);
    }

    public static StyleHolder PopAllStyles() {
        var holder = new StyleHolder() {
            Null = _nullStylePushed,
            Edited = _editedStylePushed,
            Invalid = _invalidStyleEnabled,
            Warning = _warnStyleEnabled,
        };

        PopEditedStyle();
        PopInvalidStyle();
        PopNullStyle();
        PopWarningStyle();
        holder.Emphasis = PopEmphasis();

        return holder;
    }
    
    #endregion

    #region Lists And Combos
    public static NumVector2 GetDropdownWindowSize(int sourceCount) {
        return GetDropdownWindowSize(new GuiSize(80, sourceCount).Calculate(), sourceCount);
    }
    
    public static NumVector2 GetDropdownWindowSize(NumVector2 size, int sourceCount) {
        return new(size.X.AtLeast(320f), ImGui.GetTextLineHeightWithSpacing() * 16.AtMost(sourceCount + 1).AtLeast(3) + ImGui.GetFrameHeight());
    }

    public static void List<T>(IEnumerable<T> source, Func<T, Searchable> itemNameGetter, ComboCache<T>? cache, Action<T> onClick) {
        cache ??= new();

        var sourceList = source.ToListIfNotList();
        var search = cache.Search;
        
        if (RenderSearchBarInDropdown(ref search)) {
            cache.Search = search;
        }

        ImGui.BeginChild("##list_ref", ImGui.GetContentRegionAvail(), ImGuiChildFlags.None);
        
        var filtered = cache.GetValue(sourceList, itemNameGetter, search);

        foreach (var (item, name) in filtered) {
            if (name.RenderImGuiMenuItem()) {
                onClick(item);
            }
        }
        
        ImGui.EndChild();
    }

    /// <summary>
    /// Creates a menu with <see cref="ImGui.BeginMenu(string)"/> using elements from the <paramref name="source"/>.
    /// </summary>
    public static void DropdownMenu<T>(string name, IEnumerable<T> source, Func<T, string> itemNameGetter, Action<T> onClick, ImGuiIcons? icon = null) {
        if (icon is { } ? ImGui.BeginMenu(Interpolator.Utf8($"{(char)icon.Value} {name}")) : ImGui.BeginMenu(name)) {
            foreach (var item in source) {
                if (ImGui.MenuItem(itemNameGetter(item).ToImguiEscaped())) {
                    onClick(item);
                }
            }
            ImGui.EndMenu();
        }
    }
    
    public static bool EnumComboTranslated<T>(ReadOnlySpan<char> prefix, ref T value) where T : struct, Enum {
        var values = Enum.GetValues<T>();
        var ret = false;
        
        if (ImGui.BeginCombo((prefix.TranslateOrNull() ?? prefix).ToString(), value.ToString().TranslateOrHumanize(prefix)).WithTranslatedTooltip($"{prefix}.tooltip")) {
            foreach (var item in values) {
                var itemStr = item.ToString();
                if (TranslatedMenuItem(itemStr, prefix)) {
                    value = item;
                    ret = true;
                }
            }
            ImGui.EndCombo();
        }

        return ret;
    }
    
    public static bool EnumComboTranslated<T>(ReadOnlySpan<T> values, ReadOnlySpan<char> prefix, ref T value) where T : struct, Enum {
        var ret = false;
        
        if (ImGui.BeginCombo((prefix.TranslateOrNull() ?? prefix).ToString(), value.ToString().TranslateOrHumanize(prefix)).WithTranslatedTooltip($"{prefix}.tooltip")) {
            foreach (var item in values) {
                var itemStr = item.ToString();
                if (TranslatedMenuItem(itemStr, prefix)) {
                    value = item;
                    ret = true;
                }
            }
            ImGui.EndCombo();
        }

        return ret;
    }
    
    public static bool Combo<T>(string name, ref T? value, IDictionary<T, Searchable> values, 
        ref string search, Tooltip tooltip = default, ComboCache<T>? cache = null,
        RenderMenuItem<T>? menuItemRenderer = null) where T : notnull {

        menuItemRenderer ??= static (_, valueName, selected) => valueName.RenderImGuiSelectable(selected);
        
        if (value is null || !values.TryGetValue(value, out var valueName)) {
            valueName = new Searchable(value?.ToString() ?? "");
        }
        
        cache ??= new();
        bool changed = false;
        var size = cache.GetSize(values.Select(x => x.Value));
        var dropdownSize = GetDropdownWindowSize(size, values.Count);
        ImGui.SetNextWindowSize(dropdownSize);
        
        if (ImGui.BeginCombo(name, valueName.TextWithMods).WithTooltip(tooltip)) {
            RenderListContents(name, ref value, ref search, ref changed, cache, values.Select(x => x.Key), 
                t => values[t], menuItemRenderer);
            ImGui.EndCombo();
        }

        return changed;
    }

    public static bool Combo<T>(string name, ref T value, IReadOnlyList<T> values, Func<T, Searchable> toString, Tooltip tooltip = default) where T : notnull {
        string? search = null;
        return Combo(name, ref value, values, toString, ref search, tooltip);
    }

    public static bool Combo<T>(string name, ref T value, IReadOnlyList<T> values, Func<T, Searchable> toString, 
        [NotNullIfNotNull(nameof(search))] ref string? search, Tooltip tooltip = default,
        ComboCache<T>? cache = null, RenderMenuItem<T>? renderMenuItem = null, ImGuiComboFlags comboFlags = ImGuiComboFlags.None) {
        var valueName = toString(value);
        bool changed = false;
        renderMenuItem ??= static (_, valueName, selected) => valueName.RenderImGuiSelectable(selected);

        cache ??= new();
        search ??= "";
        var size = cache.GetSize(values.Select(x => toString(x).TextWithMods));
        var dropdownSize = GetDropdownWindowSize(size, values.Count);
        ImGui.SetNextWindowSize(dropdownSize);
        if (ImGui.BeginCombo(name, valueName.TextWithMods, comboFlags).WithTooltip(tooltip)) {
            RenderListContents(name, ref value!, ref search, ref changed, cache, values, toString, renderMenuItem);
            ImGui.EndCombo();
        }

        return changed;
    }

    private static readonly Tooltip SearchInputTooltip = Tooltip.CreateTranslatedMarkdown("rysy.search.tooltip");

    public static bool SearchInput(ref string search, string persistenceKey = "", bool focusKeyboard = false) {
        var searchText = "rysy.search".Translate();
        search ??= "";
        var pos = ImGui.GetCursorPos();
        
        ImGui.PushStyleColor(ImGuiCol.Text, 0);
        if (focusKeyboard)
            ImGui.SetKeyboardFocusHere();
        var ret = ImGui.InputText(persistenceKey.IsNullOrWhitespace() 
            ? Interpolator.TempU8($"##{searchText}") 
            : Interpolator.TempU8($"##{searchText}_{persistenceKey}"), ref search, 512);
        ImGui.PopStyleColor(1);
        ImGui.SameLine();
        ImGui.TextUnformatted(searchText);
        
        ImGui.SameLine();
        ImGui.TextDisabled("(?)"u8);
        SearchInputTooltip.RenderIfHovered();
        
        ImGui.SetCursorPos(pos + ImGui.GetStyle().FramePadding);
        var parsed = SearchHelper.ParseSearch(search);
        parsed.RenderImGui();
        if (string.IsNullOrEmpty(search)) {
            ImGui.NewLine();
        }
        
        return ret;
    }

    public static bool RenderSearchBarInDropdown(ref string search, string persistenceKey = "", bool focusKeyboard = false) {
        var xPadding = ImGui.GetStyle().FramePadding.X;
        var searchText = "rysy.search.withQuestionMark".Translate();
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(searchText).X - xPadding * 2);
        search ??= "";
        var ret = SearchInput(ref search, persistenceKey, focusKeyboard);
        ImGui.Separator();
        return ret;
    }

    public delegate bool RenderMenuItem<T>(T item, Searchable searchable, bool isSelected);
    
    private static bool RenderListContents<T>(string name, ref T? value, ref string search, ref bool changed,
        ComboCache<T> cache, IEnumerable<T> values, 
        Func<T, Searchable> toString, RenderMenuItem<T> renderMenuItem) {
        var oldStyles = PopAllStyles();
        
        search ??= "";
        RenderSearchBarInDropdown(ref search, focusKeyboard: ImGui.IsWindowAppearing());

        ImGui.BeginChild($"comboInner{name}");

        // Preserve order if we're currently not searching.
        // When searching, the order is dictated by relevancy anyway, so preserving order doesn't make sense.
        var filtered = search.IsNullOrWhitespace() 
            ? values.Select(x => (x, toString(x))) 
            : cache.GetValue(values, toString, search);

        int id = 0;
        foreach (var (item, searchable) in filtered) {
            using var _ = ScopedImGui.Id(id++);
            var isSelected = EqualityComparer<T>.Default.Equals(item, value);
            if (renderMenuItem(item, searchable, isSelected)) {
                value = item;
                changed = true;
            }
        }

        ImGui.EndChild();
            
        PushAllStyles(oldStyles);

        return changed;
    }
    

    public static bool EditableCombo<T>(string name, ref T value, IReadOnlyList<T> values, Func<T, Searchable> toString, Func<string, T> stringToValue,
        [NotNullIfNotNull(nameof(search))] ref string? search, Tooltip tooltip = default,
        ComboCache<T>? cache = null, RenderMenuItem<T>? renderMenuItem = null,
        Func<T, string>? textInputStringGetter = null) {
        bool changed = false;
        var widgetHelper = new InputWidgetHelper(1, tooltip);

        renderMenuItem ??= static (_, valueName, selected) => valueName.RenderImGuiSelectable(selected);
        
        var valueToString = textInputStringGetter is {} ? new Searchable(textInputStringGetter(value)) : toString(value);
        
        var valueToStringText = valueToString.Text;
        if (ExpandingTextInput($"##text{name}", ref valueToStringText, 256, tooltip)) {
            value = stringToValue(valueToStringText);
            changed = true;
        }

        cache ??= new();

        widgetHelper.Next();

        var size = cache.GetSize(values.Select(x => toString(x).TextWithMods));
        var dropdownSize = GetDropdownWindowSize(size, values.Count);
        ImGui.SetNextWindowSize(dropdownSize);
        if (ImGui.BeginCombo($"##combo{name}", valueToString.TextWithMods, ImGuiComboFlags.NoPreview).WithTooltip(tooltip)) {
            search ??= "";
            RenderListContents(name, ref value!, ref search, ref changed, cache, values, toString, renderMenuItem);
            ImGui.EndCombo();
        }

        widgetHelper.Label(name);

        return changed;
    }

    public static bool EditableCombo<T>(string name, ref T? value, IDictionary<T, Searchable> values, Func<string, T> stringToValue, 
        ref string search, Tooltip tooltip = default, ComboCache<T>? cache = null,
        RenderMenuItem<T>? menuItemRenderer = null, Func<T?, string>? tToString = null)
        where T : notnull {

        bool changed = false;
        var widgetHelper = new InputWidgetHelper(1, tooltip);

        menuItemRenderer ??= static (_, valueName, selected) => valueName.RenderImGuiSelectable(selected);

        var valueToString = tToString?.Invoke(value) ?? value?.ToString() ?? "";

        if (typeof(T) == typeof(int)) {
            if (InputInt($"##text{name}", ref valueToString, tooltip)) {
                value = stringToValue(valueToString);
                changed = true;
            }
        } else {
            if (ExpandingTextInput($"##text{name}", ref valueToString, 128, tooltip)) {
                value = stringToValue(valueToString);
                changed = true;
            }
        }

        cache ??= new();

        widgetHelper.Next();

        var size = cache.GetSize(values.Values);
        var dropdownSize = GetDropdownWindowSize(size, values.Count);
        ImGui.SetNextWindowSize(dropdownSize);
        if (ImGui.BeginCombo($"##combo{name}", valueToString, ImGuiComboFlags.NoPreview).WithTooltip(tooltip)) {
            var oldStyles = PopAllStyles();
            
            RenderSearchBarInDropdown(ref search);

            ImGui.BeginChild($"comboInner{name}");

            var filtered = cache.GetValue(values, search);

            foreach (var item in filtered) {
                if (menuItemRenderer(item.Key, item.Value, item.Key.Equals(value))) {
                    value = item.Key;
                    changed = true;
                }
            }

            ImGui.EndChild();
            ImGui.EndCombo();
            
            PushAllStyles(oldStyles);
        }
        
        widgetHelper.Label(name);

        return changed;
    }
    
    #endregion

    public static bool ColorSelectable(Color color, Searchable label, bool isSelected) {
        bool pressed = false;
        
        pressed |= ImGui.ColorButton(label.TextWithMods, color.ToNumVec4());
        ImGui.SameLine();
        
        ImGui.PushID(1);
        pressed |= ImGui.Selectable(label.TextWithMods, isSelected, ImGuiSelectableFlags.AllowOverlap);
        ImGui.PopID();
        
        return pressed;
    }
    
    public static bool SpriteSelectable(ISprite sprite, Searchable label, bool selected, ITooltip? tooltip = null, ModMeta? currentMod = null) {
        bool pressed = false;

        var cursorStart = ImGui.GetCursorPos();
        const int previewHeight = 32;

        var displayName = label.TextWithMods;
        if (ImGui.Selectable(Interpolator.TempU8($"##{displayName}"), selected, 
                ImGuiSelectableFlags.AllowOverlap, new NumVector2(0, previewHeight))) {
            pressed = true;
        }
        var nextLineCursorPos = ImGui.GetCursorPos();
        var visible = ImGui.IsItemVisible();

        if (!visible)
            return pressed;
        
        if (ImGui.IsItemHovered()) {
            SpriteTooltip("SpriteSelectable_tooltip", sprite);
            if (ImGui.BeginTooltip()) {
                tooltip?.RenderIfHovered();
                label.RenderImGuiInfo(EditorState.Current, currentMod);
                ImGui.EndTooltip();
            }
        }

        ImGui.SameLine();
        ImGui.SetCursorPos(cursorStart);
        
        XnaWidgetSprite(label.TextWithMods, sprite, new Point(previewHeight, previewHeight), center: true);
        ImGui.SameLine();

        
        // center the text
        var centerPos = cursorStart;
        centerPos.Y = ImGui.GetCursorPos().Y;
        centerPos.Y += previewHeight / 2f - ImGui.GetFontSize() / 2f;
        ImGui.SetCursorPosY(centerPos.Y);
        label.RenderImGuiText(EditorState.Current?.Map?.Mod);
        ImGui.Dummy(new NumVector2(0, 0));
        ImGui.SetCursorPos(nextLineCursorPos);
        
        return pressed;
    }
    
    public static bool ColorEditTranslated(string label, ref Color color, ColorFormat format, string tooltipId,
        string? hexCodeOverride = null) {
        return ColorEdit(label.Translate(), ref color, format, new Tooltip(tooltipId.Translate()) , hexCodeOverride);
    }
    
    public static bool ColorEdit(string label, ref Color color, ColorFormat format, Tooltip tooltip = default, string? hexCodeOverride = null) {
        var colorHex = hexCodeOverride ?? ColorHelper.ToString(color, format);
        bool edited = false;
        var widgetHelper = new InputWidgetHelper(1, tooltip);

        if (ImGui.InputText(Interpolator.TempU8($"##text{label}"), ref colorHex, 24).WithTooltip(tooltip)) {
            if (ColorHelper.TryGet(colorHex, format, out var newColor)) {
                color = newColor;
            }
            edited = true;
        }

        widgetHelper.Next();

        switch (format) {
            case ColorFormat.Rgb:
                var colorN3 = color.ToNumVec3();
                if (ImGui.ColorEdit3($"##combo{label}", ref colorN3, ImGuiColorEditFlags.NoInputs).WithTooltip(tooltip)) {
                    color = new Color(colorN3.ToXna());
                    edited = true;
                }
                break;
            case ColorFormat.Rgba:
            case ColorFormat.Argb:
                var colorN4 = color.ToNumVec4();
                if (ImGui.ColorEdit4($"##combo{label}", ref colorN4, ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.NoInputs).WithTooltip(tooltip)) {
                    color = new Color(colorN4.ToXna());
                    edited = true;
                }
                break;
            default:
                break;
        }

        widgetHelper.Label(label);

        return edited;
    }
    
    public static bool ColorEditAllowEmpty(string label, ref string colorStr, ColorFormat format, Tooltip tooltip = default,
        IReadOnlyList<Color>? recommendedColors = null, Func<Color, Searchable>? recommendedColorToString = null) {
        bool edited = false;

        var widgetHelper = new InputWidgetHelper(widgetAmt: recommendedColors is { Count: > 0 } ? 2 : 1);
        if (ImGui.InputText(Interpolator.TempU8($"##text{label}"), ref colorStr, 24).WithTooltip(tooltip)) {
            edited = true;
        }
        ColorHelper.TryGet(colorStr, format, out var color);

        string search = "";
        if (recommendedColors is { Count: > 0 }) {
            widgetHelper.Next();
            
            if (Combo("##dropdown", ref color, recommendedColors, 
                    recommendedColorToString ?? (t => new Searchable(t.ToString(format))), ref search, tooltip, null, 
                    ColorSelectable, ImGuiComboFlags.NoPreview)) {
                colorStr = color.ToString(format);
                edited = true;
            }
        }
        
        widgetHelper.Next();
        switch (format) {
            case ColorFormat.Rgb:
                var colorN3 = color.ToNumVec3();
                if (ImGui.ColorEdit3($"##combo{label}", ref colorN3, ImGuiColorEditFlags.NoInputs).WithTooltip(tooltip)) {
                    colorStr = new Color(colorN3.ToXna()).ToString(format);
                    edited = true;
                }
                break;
            case ColorFormat.Rgba:
            case ColorFormat.Argb:
                var colorN4 = color.ToNumVec4();
                if (ImGui.ColorEdit4($"##combo{label}", ref colorN4, ImGuiColorEditFlags.AlphaBar | ImGuiColorEditFlags.NoInputs).WithTooltip(tooltip)) {
                    colorStr = new Color(colorN4.ToXna()).ToString(format);
                    edited = true;
                }
                break;
        }

        widgetHelper.Label(label);
        true.WithTooltip(tooltip);

        return edited;
    }

    public static bool InputFloat(string fieldName, ref string stringVal, Tooltip tooltip = default) {
        if (ImGui.InputText(fieldName, ref stringVal, 64)) {
            if (stringVal.StartsWith('=')) {
                // Evaluate expression
                var valid = MathExpression.TryEvaluate(stringVal.AsSpan()[1..], out var result);
                if (!valid.IsOk) {
                    tooltip = tooltip.WrapWithValidation(valid);
                }

                stringVal = result.ToStringInvariant();
            }

            true.WithTooltip(tooltip);
            return true;
        }

        true.WithTooltip(tooltip);
        return false;
        
    }
    
    public static bool InputInt(string fieldName, ref string stringVal, Tooltip tooltip = default) {
        using var _ = ScopedImGui.Id(fieldName);
        var displayedField = GetDisplayedText(fieldName).ToString();

        var widgetHelper = new InputWidgetHelper(widgetAmt: 2, tooltip);

        bool ret = false;
        
        if (ImGui.InputText("##txt"u8, ref stringVal, 64)) {
            if (stringVal.StartsWith('=')) {
                // Evaluate expression
                var valid = MathExpression.TryEvaluate(stringVal.AsSpan()[1..], out var result);
                if (!valid.IsOk) {
                    tooltip = tooltip.WrapWithValidation(valid);
                }

                stringVal = ((int)result).ToStringInvariant();
            }

            true.WithTooltip(tooltip);
            ret = true;
        } else {
            true.WithTooltip(tooltip);
        }
        
        var step = Input.Global.Keyboard.Ctrl() ? 100 : Input.Global.Keyboard.Shift() ? 10 : 1;
        
        ImGui.PushItemFlag(ImGuiItemFlags.ButtonRepeat, true);
        if (widgetHelper.Button("-"u8)) {
            stringVal = (stringVal.CoerceToInt(0) - step).ToStringInvariant();
            ret = true;
        }

        if (widgetHelper.Button("+"u8)) {
            stringVal = (stringVal.CoerceToInt(0) + step).ToStringInvariant();
            ret = true;
        }
        ImGui.PopItemFlag();

        widgetHelper.Label(displayedField);
        
        return ret;
    }

    public static ReadOnlySpan<char> GetDisplayedText(ReadOnlySpan<char> textMaybeWithId) {
        var displayedText = textMaybeWithId.IndexOf("##", StringComparison.Ordinal) is var splitIdx and >= 0
            ? textMaybeWithId[..splitIdx]
            : textMaybeWithId;

        return displayedText;
    }
    
    public static NumVector2 GetDisplayedTextSize(string textMaybeWithId) {
        var displayedText = GetDisplayedText(textMaybeWithId);
        
        return ImGui.CalcTextSize(Interpolator.TempU8($"{displayedText}"));
    }

    public static bool ExpandingTextInput(string fieldName, ref string input, uint maxLen, Tooltip tooltip = default) {
        var xPadding = ImGui.GetStyle().FramePadding.X;
        var targetWidth = ImGui.CalcItemWidth();
        
        var textWidth = GetDisplayedTextSize(input).X;
        
        var fieldNameWidth = GetDisplayedTextSize(fieldName).X;
        bool ret = false;

        var id = ImGui.GetID(Interpolator.TempU8($"##{fieldName}cc_isOpen"));
        var storage = ImGui.GetStateStorage();
        var isOpen = storage.GetBool(id, false);

        var optimalWidth = float.Min(float.Max(textWidth + xPadding * 12, targetWidth), ImGui.GetContentRegionAvail().X);

        ImGui.BeginChild(Interpolator.TempU8($"##{fieldName}cc"), new NumVector2(
            x: (isOpen ? optimalWidth : targetWidth) + fieldNameWidth + (fieldNameWidth > 0 ? xPadding * 2 : 0f), 
            y: ImGui.GetTextLineHeightWithSpacing() + ImGui.GetStyle().FramePadding.Y
        ));
        
        if (isOpen || ImGui.IsWindowFocused())
            ImGui.SetNextItemWidth(optimalWidth);
        // Delay resizing the field a bit,
        // so that clicking on a dropdown window that got moved by this input being larger still works.
        isOpen = ImGui.IsWindowFocused() || (isOpen && Input.Global.Mouse.LeftHoldTime is > 0f and < 0.1f);

        ret = ImGui.InputText(fieldName, ref input, uint.Max(maxLen, (uint)input.Length + 16)).WithTooltip(tooltip);
            
        ImGui.EndChild();

        storage.SetBool(id, isOpen);

        return ret;
    }

    public static float BottomBarHeight() => ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().FramePadding.Y * 2f;
    
    public static void WithBottomBar(Action renderMain, Action renderBottomBar, uint? id = null) {
        var height = BottomBarHeight();
        var posy = ImGui.GetContentRegionAvail().Y - height;

        id ??= (uint) renderMain.Method.GetHashCode();

        ImGui.BeginChild(id.Value, new(0, posy), ImGuiChildFlags.None, ImGuiWindowFlags.NoResize);
        ImGui.Dummy(new(0, ImGui.GetStyle().WindowPadding.Y));
        try {
            renderMain();
        } finally {
            ImGui.EndChild();
        }

        ImGui.Separator();
        renderBottomBar();
    }

    public static float CalcListHeight(int count) => ImGui.GetTextLineHeightWithSpacing() * count + ImGui.GetFrameHeightWithSpacing() * 2;

    public static NumVector2 CalcListSize(IEnumerable<string> strings) {
        int i = 1;
        string longest = "";

        foreach (var str in strings) {
            if (str.Length > longest.Length)
                longest = str;

            i++;
        }

        var style = ImGui.GetStyle();

        return new(
            ImGui.CalcTextSize(longest).X + style.WindowPadding.X * 2 + style.ItemSpacing.X,
            CalcListHeight(i)
        );
    }

    private struct WidgetData {
        public RenderTarget2D Target;
        public nint Id; 
        public bool CrashLogged;
    }
    
    private static readonly Dictionary<string, Timestamped<WidgetData>> Targets = new(StringComparer.Ordinal);

    public static void XnaWidget(XnaWidgetDef def)
        => XnaWidget(def.Id, def.W, def.H, def.RenderFunc, def.Camera, def.Rerender);

    public static unsafe void XnaWidget(string id, int w, int h, Action renderFunc, Camera? camera = null, bool rerender = true) {
        if (w <= 0 || h <= 0)
            return;

        bool isNew = false;

        ref var widgetDataTimestamped = ref CollectionsMarshal.GetValueRefOrAddDefault(Targets, id, out var existed);
        widgetDataTimestamped ??= new Timestamped<WidgetData>(default);
        var widgetData = widgetDataTimestamped.Value;
        
        if (!existed || widgetData.Target.IsDisposed || widgetData.Target.Width != w || widgetData.Target.Height != h) {
            if (widgetData.Target is { IsDisposed: false }) {
                GuiResourceManager.UnbindTexture(widgetData.Id);
                widgetData.Target.Dispose();
            }

            widgetData.Target = new(RysyState.GraphicsDevice, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            widgetData.Id = widgetData.Id == 0 ? GuiResourceManager.BindTexture(widgetData.Target) : GuiResourceManager.RebindTexture(widgetData.Target, widgetData.Id);
            isNew = true;
            widgetDataTimestamped = widgetData;
            
            //Logger.Write("ImGuiManager.XnaWidget", LogLevel.Debug, $"New xna widget: '{id}', id={widgetData.Id}. Total: {Targets.Count}");
        }

        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
        var oldCursorPos = ImGui.GetCursorPos();
        ImGui.Image(new ImTextureRef(null, widgetData.Id), new(w, h));
        ImGui.PopStyleVar(1);
        
        if ((rerender || isNew) && ImGui.IsItemVisible()) {
            var newCursorPos =  ImGui.GetCursorPos();
            ImGui.SetCursorPos(oldCursorPos);
            
            var g = RysyState.GraphicsDevice;
            g.SetRenderTarget(widgetData.Target);
            g.Clear(Color.Transparent);
            Gfx.BeginBatch(camera);
            try {
                renderFunc();
            } catch (Exception ex) {
                if (!widgetData.CrashLogged) {
                    widgetData.CrashLogged = true;
                    widgetDataTimestamped.Value = widgetData;
                    Logger.Error("ImGuiManager.XnaWidget", ex, $"Failed to render XnaWidget '{id}'");
                }
            }

            Gfx.TryEndBatch();
            g.SetRenderTarget(null);
            
            ImGui.SetCursorPos(newCursorPos);
            ImGui.SameLine(0, 0);
            ImGui.Dummy(new NumVector2(0, 0));
        }
    }

    public static void DisposeXnaWidget(string id) {
        if (Targets.TryGetValue(id, out var t)) {
            GuiResourceManager.UnbindTexture(t.Value.Id);
            t.Value.Target?.Dispose();
            Targets.Remove(id);
            //Logger.Write("ImGuiManager.XnaWidget", LogLevel.Debug, $"Disposed xna widget: '{id}', id={t.Value.Id}. Total: {Targets.Count}");
        }
    }

    public static void DisposeWidgetsUnusedSince(long timestamp) {
        foreach (var (key, _) in Targets.EnumerateNotAccessedSince(timestamp)) {
            DisposeXnaWidget(key);
        }
    }

    public static void XnaWidgetSprite(string id, ISprite sprite, Point? size = null, bool rerender = true, bool center = false) {
        if (!sprite.IsLoaded) {
            if (size is not null) {
                ImGui.Dummy(size.Value.ToVector2().ToNumerics());
            }
            return;
        }
        
        var c = sprite.GetCollider().Rect;
        int w, h;
        Camera? camera = null;
        
        if (size is null) {
            w = c.Width;
            h = c.Height;
            
            while (w * h < 64 * 64) {
                camera ??= new Camera(new Viewport(0, 0, w, h));
                camera.Scale *= 2f;
                w *= 2;
                h *= 2;
            }
            
            while (w * h > 320 * 180) {
                camera ??= new Camera(new Viewport(0, 0, w, h));
                camera.Scale /= 1.5f;
                w = w * 2 / 3;
                h = h * 2 / 3;
            }
        } else {
            w = size.Value.X;
            h = size.Value.Y;
            var imgW = c.Width;
            var imgH = c.Height;
            
            while (imgW * 2 < size.Value.X && imgH * 2 < size.Value.Y) {
                camera ??= new Camera(new Viewport(0, 0, w, h));
                camera.Scale *= 2f;
                imgW *= 2;
                imgH *= 2;
            }
        }
        
        if (c.X != 0 || c.Y != 0) {
            camera ??= new Camera();
            camera.Move(new(c.X, c.Y));
        }
        
        var camOffset = new NumVector2(0, 0);
        if (center) {
            camOffset.X += -w / 2f + c.Center.X;
            camOffset.Y += -h / 2f + c.Center.Y;
        }

        if (camOffset.X != 0 || camOffset.Y != 0) {
            camera ??= new Camera();
            camera.Move(new(camOffset.X / camera.Scale / camera.Scale, camOffset.Y / camera.Scale / camera.Scale));
        }
        
        XnaWidget(id, w, h, () => sprite.Render(SpriteRenderCtx.Default()), camera, rerender);
    }

    public static void SpriteTooltip(string id, ISprite? sprite) {
        if (sprite is null)
            return;
        
        if (ImGui.BeginTooltip()) {
            XnaWidgetSprite(id, sprite);
            ImGui.EndTooltip();
        }
    }

    #region Translated
    public static bool TranslatedButton(string id) {
        return ImGui.Button(id.Translate()).WithTranslatedTooltip($"{id}.tooltip");
    }

    public static bool TranslatedCheckbox(string id, ref bool v) {
        return ImGui.Checkbox(id.Translate(), ref v).WithTranslatedTooltip($"{id}.tooltip");
    }

    public static bool TranslatedInputText(string id, ref string v, uint maxLen, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) {
        return ImGui.InputText(id.Translate(), ref v, maxLen, flags).WithTranslatedTooltip($"{id}.tooltip");
    }
    
    public static bool TranslatedInputInt(string id, ref int v) {
        var str = v.ToStringInvariant();
        
        if (InputInt(id.Translate(), ref str, Tooltip.CreateTranslatedOrNull($"{id}.tooltip"))) {
            v = int.TryParse(str, CultureInfo.InvariantCulture, out var i) ? i : v;
            return true;
        }

        return false;
    }
    
    public static bool TranslatedInputFloat(string id, ref float v, Tooltip tooltip = default) {
        var str = v.ToStringInvariant();
        if (tooltip.IsNull) {
            tooltip = Tooltip.CreateTranslatedOrNull($"{id}.tooltip");
        }
        
        if (InputFloat(id.Translate(), ref str, tooltip)) {
            v = float.TryParse(str, CultureInfo.InvariantCulture, out var i) ? i : v;
            return true;
        }

        return false;
    }
    
    public static bool TranslatedInputFloat(string id, ref float v, float step) {
        return ImGui.InputFloat(id.Translate(), ref v, step).WithTranslatedTooltip($"{id}.tooltip");
    }
    
    public static bool TranslatedInputFloat(string id, ref float v, float step, string format) {
        return ImGui.InputFloat(id.Translate(), ref v, step, step, format).WithTranslatedTooltip($"{id}.tooltip");
    }
    
    public static bool TranslatedInputFloat2(string id, ref NumVector2 v) {
        var tooltip = Tooltip.CreateTranslatedOrNull($"{id}.tooltip");
        var ret = false;
        var fullWidth = ImGui.CalcItemWidth();

        ImGui.SetNextItemWidth(fullWidth / 2f);
        ret |= TranslatedInputFloat($"##x{id}", ref v.X, tooltip);

        ImGui.SameLine(0, ImGui.GetStyle().FramePadding.X);
        ImGui.SetNextItemWidth(fullWidth / 2f);
        ret |= TranslatedInputFloat(id, ref v.Y, tooltip);

        return ret;
    }

    public static bool TranslatedDragFloat2(string id, ref NumVector2 v, float vSpeed, float vMin, float vMax) {
        return ImGui.DragFloat2(id.Translate(), ref v, vSpeed, vMin, vMax).WithTranslatedTooltip($"{id}.tooltip");
    }

    public static void TranslatedText(string id) {
        ImGui.TextUnformatted(id.Translate());
        true.WithTranslatedTooltip($"{id}.tooltip");
    }
    
    public static void TranslatedText(string id, NumVector4 color) {
        ImGui.TextColored(color, id.Translate());
        true.WithTranslatedTooltip($"{id}.tooltip");
    }

    public static void TranslatedTextWrapped(string id) {
        ImGui.TextWrapped(id.Translate());
        true.WithTranslatedTooltip($"{id}.tooltip");
    }
    
    public static void TranslatedTextWrapped(string id, params ReadOnlySpan<object> args) {
        ImGui.TextWrapped(id.TranslateFormatted(args));
        true.WithTranslatedTooltip($"{id}.tooltip".TranslateFormatted(args));
    }

    public static bool TranslatedMenuItem(ReadOnlySpan<char> key, ImGuiIcons? icon = null) {
        if (icon is { }) {
            return ImGui.MenuItem(Interpolator.Utf8($"{(char)icon.Value} {key.TranslateOrNull() ?? key.ToString()}"))
                  .WithTranslatedTooltip($"{key}.tooltip");
        }
        
        return ImGui.MenuItem(key.TranslateOrNull() ?? key.ToString()).WithTranslatedTooltip($"{key}.tooltip");
    }
    
    public static bool TranslatedMenuItem(ReadOnlySpan<char> key, ReadOnlySpan<char> prefix) {
        return ImGui.MenuItem(key.TranslateOrNull(prefix) ?? key.ToString()).WithTranslatedTooltip($"{prefix}.{key}.tooltip");
    }
    
    public static bool TranslatedMenuItemHotkey(ReadOnlySpan<char> key, ReadOnlySpan<char> hotkey, ImGuiIcons? icon = null) {
        if (icon is { }) {
            return ImGui.MenuItem(Interpolator.Utf8($"{(char)icon.Value} {key.TranslateOrNull() ?? key.ToString()}"), PerFrameInterpolator.Utf8(hotkey))
                .WithTranslatedTooltip($"{key}.tooltip");
        }
        
        return ImGui.MenuItem(key.TranslateOrNull() ?? key.ToString(), Interpolator.Utf8(hotkey)).WithTranslatedTooltip($"{key}.tooltip");
    }

    public static void TranslatedTableSetupColumn(string key) {
        ImGui.TableSetupColumn(key.Translate());
    }
    #endregion

    public static void TextUnformatted(Interpolator.HandlerU8 text) {
        text.AppendLiteral("\0"u8);
        ImGui.TextUnformatted(text.Result);
    }
    
    public static void TextDisabled(Interpolator.HandlerU8 text) {
        text.AppendLiteral("\0"u8);
        ImGui.BeginDisabled();
        ImGui.TextUnformatted(text.Result);
        ImGui.EndDisabled();
    }

    public static void TextColored(IThemeColor color, ReadOnlySpan<byte> text) {
        PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor(1);
    }
    
    public static void TextColored(IThemeColor color, string text) {
        PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor(1);
    }

    public static void PushStyleColor(ImGuiCol col, IThemeColor color) {
        ImGui.PushStyleColor(col, color.ToNumVec4(Themes.Current));
    }

    public static unsafe int? IndexDragDrop(string payloadName, ref int index) {
        int? dropped = null;
        fixed(int* indexPtr = &index)
            if (ImGui.BeginDragDropSource(ImGuiDragDropFlags.SourceNoDisableHover | ImGuiDragDropFlags.SourceNoPreviewTooltip)) {
                ImGui.SetDragDropPayload(payloadName, indexPtr, sizeof(int));
                ImGui.EndDragDropSource();
            }

        if (ImGui.BeginDragDropTarget())
        {
            var payload = ImGui.AcceptDragDropPayload(payloadName, ImGuiDragDropFlags.AcceptBeforeDelivery);
            if (payload.Handle != null) {
                dropped = *(int*) payload.Data;
            }
            ImGui.EndDragDropTarget();
        }

        return dropped;
    }

    public static void Link(string text) {
        var em = new TextEmphasis { Link = text, Underline = true };
        var ctx = em.PushToImgui();
        ImGui.TextUnformatted(text);
        em.PopFromImgui(ctx);
        ImGui.NewLine();
    }
    
    public static void RenderFileStructure(FileStructureInfo file) {
        var isDir = file.ChildFiles is not null;
        ImGui.PushID("PREVIEW");
        var opened = ImGui.TreeNodeEx($"{file.Name}##PREVIEW",
            isDir ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.Bullet);
        if (file.Contents is {} txt && ImGui.IsItemHovered())
            ImGui.SetItemTooltip(txt.TrimBeyondLength(200));
        
        if (opened) {
            if (file.ChildFiles is { } childFiles) {
                foreach (var f in childFiles) {
                    RenderFileStructure(f);
                }
            }
            
            ImGui.TreePop();
        }
        ImGui.PopID();
    }

    public static void Icon(ImGuiIcons icon) {
        var iconChar = (char) icon;
        ImGui.TextUnformatted(Interpolator.TempU8($"{iconChar}"));
        ImGui.SameLine();
    }
    
    public static void Icon(ImGuiIcons icon, Color color) {
        var iconChar = (char) icon;
        ImGui.TextColored(color.ToNumVec4(), Interpolator.TempU8($"{iconChar}"));
        ImGui.SameLine();
    }

    public static bool IconButton(ImGuiIcons icon, string text) {
        var iconChar = (char) icon;
        return ImGui.Button(Interpolator.TempU8($"{iconChar} {text}"));
    }
    
    public static bool IconButtonTranslated(ImGuiIcons icon, string langId) {
        var iconChar = (char) icon;
        return ImGui.Button(Interpolator.TempU8($"{iconChar} {langId.Translate()}")).WithTranslatedTooltip($"{langId}.tooltip");
    }

    public static bool SelectableIcon(ImGuiIcons icon) {
        var txt = Interpolator.TempU8($"{(char) icon}");
        return ImGui.Selectable(txt, false, new NumVector2(ImGui.CalcTextSize(txt).X, 0f));
    }
    
    public static bool BeginMenuIcon(ImGuiIcons icon, IThemeColor color) {
        ImGui.PushStyleColor(ImGuiCol.Text, color.ToNumVec4(Themes.Current));
        var txt = Interpolator.TempU8($"{(char) icon}");
        var ret = ImGui.BeginMenu(txt);
        ImGui.PopStyleColor();
        return ret;
    }
    
    public static bool SelectableIcon(ImGuiIcons icon, ReadOnlySpan<byte> text) {
        var txt = Interpolator.TempU8($"{(char) icon}{text}");
        return ImGui.Selectable(txt, false, new NumVector2(ImGui.CalcTextSize(txt).X, 0f));
    }
    
    public static bool SelectableIcon(ImGuiIcons icon, string text) {
        var txt = Interpolator.TempU8($"{(char) icon}{text}");
        return ImGui.Selectable(txt, false, new NumVector2(ImGui.CalcTextSize(txt).X, 0f));
    }

    public static bool SelectableIcon(ImGuiIcons icon, IThemeColor color) {
        ImGui.PushStyleColor(ImGuiCol.Text, color.ToNumVec4(Themes.Current));
        var ret = SelectableIcon(icon);
        ImGui.PopStyleColor();
        return ret;
    }
    
    public static bool SelectableIcon(ImGuiIcons icon, ReadOnlySpan<byte> text, IThemeColor color) {
        ImGui.PushStyleColor(ImGuiCol.Text, color.ToNumVec4(Themes.Current));
        var ret = SelectableIcon(icon, text);
        ImGui.PopStyleColor();
        return ret;
    }
    
    public static bool SelectableIcon(ImGuiIcons icon, string text, IThemeColor color) {
        ImGui.PushStyleColor(ImGuiCol.Text, color.ToNumVec4(Themes.Current));
        var ret = SelectableIcon(icon, text);
        ImGui.PopStyleColor();
        return ret;
    }

    public static void FavoriteIcon() => Icon(ImGuiIcons.Star, Color.Gold);

    public static void ReadOnlyInputTextMultiline(string label, string text, NumVector2 size, ImGuiInputTextFlags flags = ImGuiInputTextFlags.None) {
        ImGui.InputTextMultiline(label, ref text, (uint)(text.Length + 1) * 4, size, flags | ImGuiInputTextFlags.ReadOnly);
    }
    
    // ImGui::TextWrapped will wrap at the starting position
    // so to work around this we render using our own wrapping for the first line
    // furthermore, we need to pop/push the Emphasis to render underline/strikethrough text correctly
    // based on https://gist.github.com/dougbinks/65d125e0c11fba81c5e78c546dcfe7af
    public static void RenderTextWrapped(ReadOnlySpan<char> text, float wrapStart) {
        if (text is "") {
            ImGui.NewLine();
            return;
        }

        RenderTextWrapped(Interpolator.TempU8(text), wrapStart);
    }
    
    public static unsafe void RenderTextWrapped(ReadOnlySpan<byte> utf8, float wrapStart) {
        if (utf8.IsEmpty) {
            ImGui.NewLine();
            return;
        }
        
        var pFont = ImGui.GetFont();
        float scale = ImGui.GetStyle().FontSizeBase;
        float widthLeft = ImGui.GetContentRegionAvail().X;
        
        fixed (byte* utf8Ptr = &utf8[0]) {
            var textEnd = &utf8Ptr[utf8.Length];
            var endPrevLine = pFont.CalcWordWrapPosition(scale, utf8Ptr, textEnd, widthLeft);

            if (endPrevLine == textEnd) {
                ImGui.TextUnformatted(utf8);
                return;
            }
            ImGui.TextUnformatted(utf8Ptr, endPrevLine);
            
            while (endPrevLine < textEnd)
            {
                widthLeft = ImGui.GetContentRegionAvail().X;
                
                var text = endPrevLine;
                if( *text == ' ' ) { ++text; } // skip a space at start of line
                endPrevLine = pFont.CalcWordWrapPosition(scale, text, textEnd, widthLeft);
                
                var popped = PopEmphasis();
                if (popped is { }) {
                    ImGui.NewLine();
                    ImGui.SetCursorPosX(wrapStart);
                    PushEmphasis(popped.Value);
                }
                
                ImGui.SetCursorPosX(wrapStart);
                ImGui.TextUnformatted(text, endPrevLine);
            }
            PopEmphasis();
        }
    }

    /// <summary>
    /// String interpolator that gets reset before each imgui frame.
    /// </summary>
    public static Interpolator PerFrameInterpolator { get; } = new() {
        ManualClear = true,
    };
    
    /// <summary>
    /// String interpolator which gets cleared immediately, used for marshaling utf-16 to utf-8 directly before calling into ImGui methods.
    /// </summary>
    public static Interpolator Interpolator { get; } = new Interpolator();
    
    // Mostly taken from https://github.com/woofdoggo/Starforge/blob/main/Starforge/Core/Interop/ImGuiRenderer.cs
    public unsafe class ImGuiRenderer : IImGuiResourceManager {
        private readonly RasterizerState _rasterizerState;
        private GraphicsDevice GraphicsDevice => RysyState.GraphicsDevice;
        private BasicEffect _effect;

        private byte[] _vertexData;
        private VertexBuffer _vertexBuffer;
        private int _vertexBufferSize;

        private byte[] _indexData;
        private IndexBuffer _indexBuffer;
        private int _indexBufferSize;

        private readonly Dictionary<IntPtr, Texture2D> _textures;
        private int _textureId = 1;

        private int _scrollWheelValue;

        private long _frameStartTimestamp;

        private sealed record ImGuiXnaKeyBind(ImGuiKey Key, Keys Xna, Keys? AltKey = null);
        
        private static readonly List<ImGuiXnaKeyBind> ImGuiKeys = new()
        {
            new(ImGuiKey.Tab, Keys.Tab),
            new(ImGuiKey.LeftArrow, Keys.Left),
            new(ImGuiKey.RightArrow, Keys.Right),
            new(ImGuiKey.UpArrow, Keys.Up),
            new(ImGuiKey.DownArrow, Keys.Down),
            new(ImGuiKey.PageUp, Keys.PageUp),
            new(ImGuiKey.PageDown, Keys.PageDown),
            new(ImGuiKey.Home, Keys.Home),
            new(ImGuiKey.End, Keys.End),
            new(ImGuiKey.Insert, Keys.Insert),
            new(ImGuiKey.Delete, Keys.Delete),
            new(ImGuiKey.Backspace, Keys.Back),
            new(ImGuiKey.Space, Keys.Space),
            new(ImGuiKey.Enter, Keys.Enter),
            new(ImGuiKey.Escape, Keys.Escape),
            new(ImGuiKey.KeypadEnter, Keys.Enter),
            new(ImGuiKey.A, Keys.A),
            new(ImGuiKey.C, Keys.C),
            new(ImGuiKey.V, Keys.V),
            new(ImGuiKey.X, Keys.X),
            new(ImGuiKey.Y, Keys.Y),
            new(ImGuiKey.Z, Keys.Z),
            
            new(ImGuiKey.ModCtrl, Keys.LeftControl, Keys.RightControl),
            new(ImGuiKey.ModShift, Keys.LeftShift, Keys.RightShift),
            new(ImGuiKey.ModAlt, Keys.LeftAlt, Keys.RightAlt),
        };

        public ImGuiRenderer() {
            // ImGui.NET doesn't expose the dock builder API, but we can just ship the ini file...
            var imguiIniLocation = $"{RysyPlatform.Current.GetSaveLocation()}/imgui.ini";
            
            if (!File.Exists(imguiIniLocation)) {
                RysyPlatform.Current.GetRysyFilesystem().TryOpenFile("default_imgui.ini", s => {
                   using var fs = File.Open(imguiIniLocation, FileMode.Create);
                   s.CopyTo(fs);
                });
            }

            ImGuiMemoryTracker.Load();
            var ctx = ImGui.CreateContext();
            ctx.IO.IniFilename = (byte*)Marshal.StringToCoTaskMemUTF8(imguiIniLocation);
            ImGui.SetCurrentContext(ctx);

            EnableDocking();

            //ImGui.GetIO().ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;

            ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.HasMouseCursors;
            ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.RendererHasTextures;
            ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
            ImGui.GetIO().ConfigErrorRecoveryEnableAssert = false;

            _textures = new Dictionary<IntPtr, Texture2D>();

            _rasterizerState = new RasterizerState() {
                CullMode = CullMode.None,
                DepthBias = 0,
                FillMode = FillMode.Solid,
                MultiSampleAntiAlias = false,
                ScissorTestEnable = true,
                SlopeScaleDepthBias = 0
            };

            SetupInput();
        }

        private static void EnableDocking() {
            var io = ImGui.GetIO();

            io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;
            
            io.ConfigDockingAlwaysTabBar = true;
            io.ConfigDockingTransparentPayload = true;
        }

        public IntPtr BindTexture(Texture2D tex) {
            IntPtr id = new IntPtr(_textureId++);
            _textures.Add(id, tex);
            return id;
        }

        public IntPtr RebindTexture(Texture2D tex, nint id) {
            _textures[id] = tex;
            return id;
        }

        public void UnbindTexture(IntPtr texPtr) {
            _textures.Remove(texPtr);
        }

        public void BeforeLayout(float elapsedSeconds) {
            _frameStartTimestamp = Stopwatch.GetTimestamp();
            PerFrameInterpolator.Clear();
            
            ImGui.GetIO().DeltaTime = elapsedSeconds.AtLeast(1f / 60f);
            if (RysyState.Game.IsActive)
                UpdateInput();
            ImGui.NewFrame();

            // allow docking windows to the sides of the window
            CentralDockingSpaceId = ImGui.DockSpaceOverViewport(0, ImGui.GetMainViewport(),
                ImGuiDockNodeFlags.PassthruCentralNode | ImGuiDockNodeFlags.NoDockingOverCentralNode);
        }

        public void AfterLayout() {
            ImGui.Render();
            unsafe {
                RenderDrawData(ImGui.GetDrawData());
            }

            #if !Celeste
            switch (ImGui.GetMouseCursor()) {
                case ImGuiMouseCursor.None:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.Arrow);
                    break;
                case ImGuiMouseCursor.Arrow:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.Arrow);
                    break;
                case ImGuiMouseCursor.TextInput:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.IBeam);
                    break;
                case ImGuiMouseCursor.ResizeAll:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.SizeAll);
                    break;
                case ImGuiMouseCursor.ResizeNs:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.SizeNs);
                    break;
                case ImGuiMouseCursor.ResizeEw:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.SizeWe);
                    break;
                case ImGuiMouseCursor.ResizeNesw:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.SizeNesw);
                    break;
                case ImGuiMouseCursor.ResizeNwse:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.SizeNwse);
                    break;
                case ImGuiMouseCursor.Hand:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.Hand);
                    break;
                case ImGuiMouseCursor.NotAllowed:
                    FnaMonogameCompat.SetMouseCursor(MouseCursor.No);
                    break;
                case ImGuiMouseCursor.Count:
                    break;
            }
            #endif
            
            // Dispose all XnaWidgets not used for a second relative to this frame's start.
            DisposeWidgetsUnusedSince(_frameStartTimestamp - Stopwatch.Frequency);
        }

        protected unsafe void SetupInput() {
            ImGuiIOPtr io = ImGui.GetIO();
            
            // Make sure the DisplaySize is non-zero immediately,
            // to avoid a crash when unfocusing the window immediately after it gets created.
            io.DisplaySize = new(800f, 600f);
#if FNA
            TextInputEXT.TextInput += OnTextInput;
            TextInputEXT.StartTextInput();
            
            // Setup clipboard callbacks
            // Not needed for windows, but is needed for other OSes
            [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
            static void SetClipboard(nint userdata, byte* txt) {
                _ = Sdl3Ext.SDL_SetClipboardText(txt);
            }
            
            delegate* <byte*> get = &Sdl3Ext.SDL_GetClipboardText;
            delegate* unmanaged[Cdecl]<nint, byte*, void> set = &SetClipboard;
            var platformIo = ImGui.GetPlatformIO();
            platformIo.PlatformGetClipboardTextFn = get;
            platformIo.PlatformSetClipboardTextFn = set;
#else
            RysyEngine.Instance.Window.TextInput += (object? sender, TextInputEventArgs e) => OnTextInput(e.Character);
#endif
            io.Fonts.AddFontDefault();
        }

        private void OnTextInput(char c) {
            const char volumeUp = (char) 128;
            const char volumeDown = (char) 129;

            if (c is '\t' or volumeUp or volumeDown)
                return;

            ImGui.GetIO().AddInputCharacter(c);
        }

        protected Effect UpdateEffect(Texture2D texture) {
            _effect ??= new BasicEffect(GraphicsDevice);
            ImGuiIOPtr io = ImGui.GetIO();

            _effect.World = Matrix.Identity;
            _effect.View = Matrix.Identity;
            _effect.Projection = Matrix.CreateOrthographicOffCenter(0f, io.DisplaySize.X, io.DisplaySize.Y, 0f, -1f, 1f);
            _effect.TextureEnabled = true;
            _effect.Texture = texture;
            _effect.VertexColorEnabled = true;

            return _effect;
        }

        protected void UpdateInput() {
            ImGuiIOPtr io = ImGui.GetIO();

            var displaySize = new NumVector2(GraphicsDevice.PresentationParameters.BackBufferWidth,
                GraphicsDevice.PresentationParameters.BackBufferHeight);
            if (displaySize.X >= 0 && displaySize.Y >= 0) {
                io.DisplaySize = displaySize;
            }
            io.DisplayFramebufferScale = new NumVector2(1f, 1f);
            
            // Make sure the window is focused before responding to input.
            if (!RysyState.Game?.IsActive ?? true)
                return;

            MouseState m = Mouse.GetState();
            KeyboardState kbd = Keyboard.GetState();

            foreach (var (imGuiKey, xnaKey, altKeyMaybe) in ImGuiKeys)
            {
                if (kbd.IsKeyDown(xnaKey) || (altKeyMaybe is {} altKey && kbd.IsKeyDown(altKey))) {
                    if (!ImGui.IsKeyDown(imGuiKey)) {
                        io.AddKeyEvent(imGuiKey, true);
                    }
                } else {
                    if (ImGui.IsKeyDown(imGuiKey)) {
                        io.AddKeyEvent(imGuiKey, false);
                    }
                }
            }
            
            io.MousePos = new System.Numerics.Vector2(m.X, m.Y);

            io.MouseDown[0] = m.LeftButton == ButtonState.Pressed;
            io.MouseDown[1] = m.RightButton == ButtonState.Pressed;
            io.MouseDown[2] = m.MiddleButton == ButtonState.Pressed;

            int scrollDelta = m.ScrollWheelValue - _scrollWheelValue;
            io.MouseWheel = scrollDelta > 0 ? 1 : scrollDelta < 0 ? -1 : 0;
            _scrollWheelValue = m.ScrollWheelValue;
        }

        private void RenderDrawData(ImDrawDataPtr ptr) {
            Viewport lastViewport = GraphicsDevice.Viewport;
            Rectangle lastScissor = GraphicsDevice.ScissorRectangle;
            
            ptr.ScaleClipRects(ImGui.GetIO().DisplayFramebufferScale);
            GraphicsDevice.Viewport = new Viewport(0, 0, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
            UpdateBuffers(ptr);
            RenderCommandLists(ptr);

            // Restore graphics state
            GraphicsDevice.Viewport = lastViewport;
            GraphicsDevice.ScissorRectangle = lastScissor;
        }

        private unsafe void UpdateBuffers(ImDrawDataPtr ptr) {
            if (ptr.TotalVtxCount == 0)
                return;

            // Make vertex/index buffers larger if needed
            if (ptr.TotalVtxCount > _vertexBufferSize) {
                if (_vertexBuffer != null)
                    _vertexBuffer.Dispose();

                _vertexBufferSize = (int) (ptr.TotalVtxCount * 1.5f);
                _vertexBuffer = new VertexBuffer(GraphicsDevice, DrawVertDeclaration.Declaration, _vertexBufferSize, BufferUsage.None);
                _vertexData = new byte[_vertexBufferSize * DrawVertDeclaration.Size];
            }

            if (ptr.TotalIdxCount > _indexBufferSize) {
                if (_indexBuffer != null)
                    _indexBuffer.Dispose();

                _indexBufferSize = (int) (ptr.TotalIdxCount * 1.5f);
                _indexBuffer = new IndexBuffer(GraphicsDevice, IndexElementSize.SixteenBits, _indexBufferSize, BufferUsage.None);
                _indexData = new byte[_indexBufferSize * sizeof(ushort)];
            }

            // Copy draw data to managed byte arrays
            int vtxOffset = 0;
            int idxOffset = 0;

            for (int i = 0; i < ptr.CmdListsCount; i++) {
                ImDrawListPtr cmdList = ptr.CmdLists[i];
                fixed (void* vtxDstPtr = &_vertexData[vtxOffset * DrawVertDeclaration.Size]) {
                    fixed (void* idxDstPtr = &_indexData[idxOffset * sizeof(ushort)]) {
                        Buffer.MemoryCopy((void*) cmdList.VtxBuffer.Data, vtxDstPtr, _vertexData.Length, cmdList.VtxBuffer.Size * DrawVertDeclaration.Size);
                        Buffer.MemoryCopy((void*) cmdList.IdxBuffer.Data, idxDstPtr, _indexData.Length, cmdList.IdxBuffer.Size * sizeof(ushort));
                    }
                }

                vtxOffset += cmdList.VtxBuffer.Size;
                idxOffset += cmdList.IdxBuffer.Size;
            }

            // Copy byte arrays to GPU
            _vertexBuffer.SetData(_vertexData, 0, ptr.TotalVtxCount * DrawVertDeclaration.Size);
            _indexBuffer.SetData(_indexData, 0, ptr.TotalIdxCount * sizeof(ushort));
        }

        private unsafe void UpdateTexture(ImTextureDataPtr tex) {
            // https://github.com/ocornut/imgui/blob/master/docs/BACKENDS.md#rendering-adding-support-for-imguibackendflags_rendererhastextures-192
            var gd = GraphicsDevice;
            
            if (tex.Status == ImTextureStatus.WantCreate)
            {
                // Create texture based on tex->Width, tex->Height.
                // - Most backends only support tex->Format == ImTextureFormat_RGBA32.
                // - Backends for particularly memory constrainted platforms may support tex->Format == ImTextureFormat_Alpha8.

                // Upload all texture pixels
                // - Read from our CPU-side copy of the texture and copy to your graphics API.
                // - Use tex->Width, tex->Height, tex->GetPixels(), tex->GetPixelsAt(), tex->GetPitch() as needed.

                // Store your data, and acknowledge creation.
                var tex2d = new Texture2D(gd, tex.Width, tex.Height, false, tex.Format switch {
                    ImTextureFormat.Rgba32 => SurfaceFormat.Color,
                    ImTextureFormat.Alpha8 => SurfaceFormat.Alpha8,
                    _ => throw new ArgumentOutOfRangeException(tex.Format.ToString())
                });
                tex2d.SetDataPointerEXT(0, null, (nint)tex.GetPixels(), tex.BytesPerPixel * tex.Width * tex.Height);
                
                var newId = BindTexture(tex2d);
                tex.SetTexID(new ImTextureID(newId)); // Specify backend-specific ImTextureID identifier which will be stored in ImDrawCmd.
                tex.SetStatus(ImTextureStatus.Ok);
                //tex.BackendUserData = xxxx; // Store more backend data if needed (most backend allocate a small texture to store data in there)
            }
            if (tex.Status == ImTextureStatus.WantUpdates)
            {
                // Upload a rectangle of pixels to the existing texture
                // - We only ever write to textures regions which have never been used before!
                // - Use tex->TexID or tex->BackendUserData to retrieve your stored data.
                // - Use tex->UpdateRect.x/y, tex->UpdateRect.w/h to obtain the block position and size.
                //   - Use tex->Updates[] to obtain individual sub-regions within tex->UpdateRect. Not recommended.
                // - Read from our CPU-side copy of the texture and copy to your graphics API.
                // - Use tex->Width, tex->Height, tex->GetPixels(), tex->GetPixelsAt(), tex->GetPitch() as needed.
                if (!_textures.TryGetValue(tex.GetTexID(), out Texture2D? texture)) {
                    throw new Exception($"Texture {tex.GetTexID()} not found");
                }

                texture.SetDataPointerEXT(0, null, (nint)tex.GetPixels(), tex.BytesPerPixel * tex.Width * tex.Height);
                // Acknowledge update
                tex.SetStatus(ImTextureStatus.Ok);
            }
            if (tex.Status == ImTextureStatus.WantDestroy && tex.UnusedFrames > 0)
            {
                // If you use staged rendering and have in-flight renders, changed tex->UnusedFrames > 0 check to higher count as needed e.g. > 2

                // Destroy texture
                // - Use tex->TexID or tex->BackendUserData to retrieve your stored data.
                // - Destroy texture in your graphics API.

                if (!_textures.TryGetValue(tex.GetTexID(), out Texture2D? texture)) {
                    throw new Exception($"Texture {tex.GetTexID()} not found");
                }
                UnbindTexture(tex.GetTexID());
                texture.Dispose();
                
                // Acknowledge destruction
                tex.SetTexID(ImTextureID.Null);
                tex.SetStatus(ImTextureStatus.Destroyed);
            }
        }

        private unsafe void RenderCommandLists(ImDrawDataPtr ptr) {
            int vtxOffset = 0;
            int idxOffset = 0;
            
            GraphicsDevice.SetVertexBuffer(_vertexBuffer);
            GraphicsDevice.Indices = _indexBuffer;
            GraphicsDevice.BlendFactor = Color.White;
            GraphicsDevice.BlendState = BlendState.NonPremultiplied;
            GraphicsDevice.RasterizerState = _rasterizerState;
            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            
            if (ptr.Textures.Data != null)
                for (int i = 0; i < ptr.Textures.Size; i++) {
                    var tex = ptr.Textures[i];                    
                    if (tex.Status != ImTextureStatus.Ok)
                        UpdateTexture(tex);
                }
            
            for (int i = 0; i < ptr.CmdListsCount; i++) {
                ImDrawListPtr cmdList = ptr.CmdLists[i];

                for (int cmdi = 0; cmdi < cmdList.CmdBuffer.Size; cmdi++) {
                    var cmd = cmdList.CmdBuffer[cmdi];
                    if (!_textures.TryGetValue(cmd.GetTexID(), out Texture2D? texture)) {
                        throw new InvalidOperationException($"Could not find ImGUI texture with ID {cmd.GetTexID().Handle}");
                    }
                    
                    GraphicsDevice.ScissorRectangle = new Rectangle(
                        (int) cmd.ClipRect.X,
                        (int) cmd.ClipRect.Y,
                        (int) (cmd.ClipRect.Z - cmd.ClipRect.X),
                        (int) (cmd.ClipRect.W - cmd.ClipRect.Y)
                    );

                    Effect e = UpdateEffect(texture);
                    for (int passIndex = 0; passIndex < e.CurrentTechnique.Passes.Count; passIndex++) {
                        EffectPass pass = e.CurrentTechnique.Passes[passIndex];
                        pass.Apply();
                        GraphicsDevice.DrawIndexedPrimitives(
                            primitiveType: PrimitiveType.TriangleList,
                            baseVertex: vtxOffset,
                            startIndex: idxOffset,
                            primitiveCount: (int) cmd.ElemCount / 3
#if FNA
                            ,minVertexIndex: 0,
                            numVertices: (int) cmd.ElemCount
#endif
                        );
                    }

                    idxOffset += (int) cmd.ElemCount;
                }

                vtxOffset += cmdList.VtxBuffer.Size;
            }
        }
    }

    public static class DrawVertDeclaration {
        public static unsafe readonly int Size = sizeof(ImDrawVert);
        public static readonly VertexDeclaration Declaration = new VertexDeclaration(
            Size,
            new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0), // Position
            new VertexElement(8, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0), // UV
            new VertexElement(16, VertexElementFormat.Color, VertexElementUsage.Color, 0)
        );
    }
}
