using Hexa.NET.ImGui;
using JetBrains.Annotations;
using Rysy.Extensions;
using Rysy.Graphics;
using Rysy.Gui;
using Rysy.Helpers;
using Rysy.History;
using Rysy.Layers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Rysy.Tools;

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
public abstract class Tool {
    public const int PreviewSize = 32;
    
    public bool UsePersistence { get; set; }

    public IHistoryHandler History { get; internal set; }

    public HotkeyHandler HotkeyHandler { get; internal set; }

    public Input Input { get; internal set; }
    
    public ToolHandler ToolHandler { get; internal set; }

    public EditorState EditorState => ToolHandler.EditorState;
    
    public IRysyLogger Logger { get; internal set; }

    /// <summary>
    /// A component registry, components added to which will get automatically removed when this tool gets removed.
    /// </summary>
    public IComponentRegistry ScopedComponentRegistry { get; internal set; }

    public abstract string Name { get; }

    public string LocalizedName => Name.TranslateOrHumanize("rysy.tools");

    /// <summary>
    /// The group used for storing persistence for this tool. Several tools can share the same group, which will make them share the current layer, search, material, etc.
    /// </summary>
    public abstract string PersistenceGroup { get; }

    /// <summary>
    /// A list of possible layers this tool could use, used in the UI for generating the layer list.
    /// </summary>
    public abstract IReadOnlyList<IEditorLayer> ValidLayers { get; }

    /// <summary>
    /// A list of possible modes this tool could use, used in the UI for generating the mode list.
    /// </summary>
    public virtual List<ToolMode> ValidModes => ToolMode.DefaultList;

    /// <summary>
    /// Gets or sets the currently used layer.
    /// </summary>
    public ToolMode Mode {
        get {
            if (UsePersistence) {
                var name = Persistence.Instance.Get($"{PersistenceGroup}.Mode", ValidModes.FirstOrDefault()?.Name ?? "");

                if (ValidModes.FirstOrDefault(m => m.Name == name) is {} mode)
                    return field = mode;
            }

            return field ??= ValidModes.FirstOrDefault() 
                             ?? throw new NotImplementedException($"No valid modes for tool {GetType().Name}");
        }
        set {
            field = value;
            if (UsePersistence) {
                Persistence.Instance.Set($"{PersistenceGroup}.Mode", value.Name);
            }
            
            CancelInteraction();
            OnLayerChanged();
        }
    }

    private string? _layerPersistenceKey;
    
    /// <summary>
    /// Gets or sets the currently used layer.
    /// </summary>
    public IEditorLayer Layer {
        get {
            if (UsePersistence) {
                _layerPersistenceKey ??= $"{PersistenceGroup}.Layer";
                var name = Persistence.Instance.Get(_layerPersistenceKey, (string?)null);
                var layers = ValidLayers;
                if (EditorLayers.EditorLayerFromName(name, layers) is { } knownLayer)
                    return field = knownLayer;
                
                //name = layers.FirstOrDefault()?.Name ?? "";
                //Persistence.Instance.Set(_layerPersistenceKey, name);
            }

            return field ??= ValidLayers.FirstOrDefault() ?? EditorLayers.Missing;
        }
        set {
            if (field == value)
                return;
            field = value;
            if (UsePersistence) {
                Persistence.Instance.Set($"{PersistenceGroup}.Layer", value.Name);
            }
            
            CancelInteraction();
            OnLayerChanged();
        }
    }

    protected virtual void OnLayerChanged() {

    }

    private string SearchPersistenceKey => $"{PersistenceGroup}.{Layer.Name}.Search";
    /// <summary>
    /// Gets or sets the current search filter.
    /// </summary>
    public string Search {
        get => UsePersistence ? Persistence.Instance.Get(SearchPersistenceKey, "") : field;
        set {
            if (UsePersistence) {
                Persistence.Instance.Set(SearchPersistenceKey, value);
            } else {
                field = value;
            }
        }
    } = "";

    private object? _material;
    private string PersistenceMaterialKey => GetPersistenceMaterialKeyForLayer(Layer.Name);
    
    public string GetPersistenceMaterialKeyForLayer(string layer) => $"{PersistenceGroup}.{layer}.Material";

    public virtual object? MaterialToPersistenceObj(object? material) => material;

    public virtual object? PersistenceObjToMaterial(object? material) {
        if (material is JsonElement json &&
            json.ValueKind switch
            {
                JsonValueKind.Object => json.GetRawText(),
                JsonValueKind.String => json.GetString(),
                _ => null
            } is { } s)
            material = DeserializeMaterial(Layer, s);
        return material;
    }

    /// <summary>
    /// Gets or sets the currently selected material.
    /// </summary>
    public object? Material {
        get {
            if (_material is { } mat) {
                return mat is false ? null : mat;
            }

            if (UsePersistence && Persistence.Instance?.Get<object>(PersistenceMaterialKey, null!) is { } persisted) {
                _material = PersistenceObjToMaterial(persisted);
                return _material;
            }

            _material = false;
            return null;
        }
        set {
            if (UsePersistence)
                Persistence.Instance?.Set(PersistenceMaterialKey, MaterialToPersistenceObj(value));
            _material = value ?? false;
            CancelInteraction();
        }
    }

    public HashSet<string>? Favorites {
        get => UsePersistence ? field ??= Persistence.Instance.Get($"{PersistenceGroup}.{Layer.Name}.Favorites", (HashSet<string>) null!) : field;
        set {
            if (UsePersistence) {
                Persistence.Instance.Set($"{PersistenceGroup}.{Layer.Name}.Favorites", value);
            }
            field = value;
        }
    }

    public int GridSize {
        get {
            if (Layer.ForcedGridSize is { } forcedGridSize)
                return forcedGridSize;
            if (Settings.Instance is { } settings)
                return settings.GridSize;
            return 8;
        }
    }

    /// <summary>
    /// Adds a new favorite for this group and layer. Use this instead of mutating <see cref="Favorites"/>.
    /// </summary>
    public void ToggleFavorite(Searchable name) {
        var favorites = Favorites;
        if (favorites is null) {
            Favorites = favorites = new();
        }

        if (!favorites.Add(name.Text)) {
            favorites.Remove(name.Text);
        }

        if (UsePersistence) {
            // call the setter which sets up persistence
            Favorites = favorites;
            Persistence.Save(Persistence.Instance);
        }
        
        _cachedSearch = null;
    }

    public abstract void Update(Camera camera, Room? room);

    /// <summary>
    /// Renders this tool. Before calling, the sprite batch should be set using currentRoom.StartBatch(camera)
    /// </summary>
    /// <param name="camera"></param>
    /// <param name="room"></param>
    public abstract void Render(Camera camera, Room room);

    /// <summary>
    /// Renders the overlay for this tool. The spritebatch has no transformation matrix, used to draw directly to the screen.
    /// </summary>
    public abstract void RenderOverlay();

    /// <summary>
    /// Called once, when the tool is first created.
    /// </summary>
    public virtual void Init() {

    }

    /// <summary>
    /// Called once, when the tool is unloaded for any reason.
    /// </summary>
    public virtual void Unload() {

    }

    /// <summary>
    /// Called whenever the tool should cancel an interaction (like rectangle drawing, selections, etc),
    /// for example when switching rooms or undoing
    /// </summary>
    public virtual void CancelInteraction() {
        if (UsePersistence)
            _material = null;
    }

    /// <summary>
    /// Initializes hotkeys for this tool
    /// </summary>
    public virtual void InitHotkeys(HotkeyHandler handler) {
        handler.AddHotkeyFromSettings("tool.nextPlacement", "shift+scrolldown", () => CyclePlacement(1));
        handler.AddHotkeyFromSettings("tool.prevPlacement", "shift+scrollup", () => CyclePlacement(-1));
    }

    private void CyclePlacement(int by) {
        var search = GetCachedSearch();

        var currMaterial = Material;
        
        if (currMaterial is null) {
            if (search.Count > 0 && search[0].Count > 0)
                Material = search[0][0].material;
            return;
        }
        
        for (int i = 0; i < search.Count; i++) {
            var group = search[i];

            for (int j = 0; j < group.Count; j++) {
                var item = group[j];
                
                if (currMaterial.Equals(item.material) || (currMaterial is Placement pl && item.material is Placement other && pl.Name == other.Name && pl.Sid == other.Sid)) {
                    // Next in this group
                    if (j + by >= 0 && j + by < group.Count) {
                        Material = group[j + by].material;
                        return;
                    }
                    
                    // Next in list
                    if (i + by >= 0 && i + by < search.Count && search[i + by].Count > 0) {
                        Material = search[i + by][0].material;
                        return;
                    }
                    
                    if (by > 0) {
                        // Wrap around to start of list
                        var targetI = by - 1;
                        if (search.Count > targetI && search[targetI].Count > 0)
                            Material = search[targetI][0].material;
                    } else {
                        // Wrap around to end of list
                        if (search.Count > 0 && search[0].Count > 0)
                            Material = search[^1][^1].material;
                    }
                    
                    return;
                }
            }
        }
        
        if (search.Count > 0 && search[0].Count > 0)
            Material = search[0][0].material;
    }

    public virtual Cache<IReadOnlyList<object>> GetMaterials(IEditorLayer layer)
        => layer.Materials.Chain(IReadOnlyList<object> (x) => x);

    public virtual Searchable GetMaterialSearchable(IEditorLayer layer, object material) {
        var searchable = layer.GetMaterialSearchable(material);
        searchable.IsFavourite = Favorites?.Contains(searchable.Text) ?? false;
        return searchable;
    }

    public abstract string? SerializeMaterial(IEditorLayer layer, object? material);

    public abstract object? DeserializeMaterial(IEditorLayer layer, string serializableMaterial);

    public virtual ITooltip? GetMaterialTooltip(IEditorLayer layer, object material) {
        return layer.GetMaterialTooltip(material);
    }

    public (Color outline, Color fill) GetSelectionColor(Rectangle rect) 
        => GetSelectionColorCore(rect.Size().ToVector2().Length());
    
    private (Color outline, Color fill) GetSelectionColorCore(float len) {
        var outline = ColorHelper.HsvToColor(len.Div(2f).AtMost(70f), 1f, 1f);
        return (outline, outline * 0.3f);
    }
    
    public void DrawSelectionRect(Camera camera, Rectangle rect) {
        var c = GetSelectionColor(rect);
        ISprite.OutlinedRect(rect, c.fill, c.outline, outlineWidth: (int) (1f / camera.Scale).AtLeast(1)).Render();
    }

    protected bool IsEqual(IEditorLayer layer, object? currentMaterial, string name) {
        return currentMaterial is { } && GetMaterialSearchable(layer, currentMaterial).Text == name;
    }
    
    public Point GetMouseRoomPos(Camera camera, Room? room, Point? pos = default) {
        if (Layer == EditorLayers.Room || room is null)
            return camera.ScreenToReal(pos ?? Input.Mouse.Pos);
        
        return room.WorldToRoomPos(camera, pos ?? Input.Mouse.Pos);
    }

    public unsafe void RenderGui(Vector2 size, string id = "##ToolMaterialBox") {
        if (!ImGui.BeginChild($"##c_{id}", size.ToNumerics(), ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollWithMouse)) {
            ImGui.EndChild();
            return;
        }

        
        ImGui.PushStyleColor(ImGuiCol.FrameBg, *ImGui.GetStyleColorVec4(ImGuiCol.WindowBg));

        ImGui.BeginChild(id, GetMaterialListBoxSize(size));
        
        ImGui.PopStyleColor();
        RenderMaterialList(size, out var searchBar);

        ImGui.EndChild();

        if (searchBar)
            RenderSearchBar();

        ImGui.EndChild();
    }

    public virtual float MaterialListElementHeight() => ImGui.GetTextLineHeightWithSpacing();

    public virtual int MaterialListColumnCount() => UsePersistence ? Persistence.Instance.Get($"{PersistenceGroup}.{Layer.Name}.ColumnCount", 1) : 1;

    public virtual string GetGroupKeyForMaterial(object material) => material switch {
        Placement p => p.Group,
        _ => material.ToStringInvariant()
    };


    private Dictionary<string, string> GroupKeyToMainPlacementName => field ??= UsePersistence 
        ? Persistence.Instance.Get<Dictionary<string, string>>($"{PersistenceGroup}.MainPlacementsForGroups", [])
        : [];

    private void UpdateMainPlacementForGroup(string key, Searchable newName) {
        GroupKeyToMainPlacementName[key] = newName.Text;

        if (UsePersistence) {
            Persistence.Instance.Set($"{PersistenceGroup}.MainPlacementsForGroups", GroupKeyToMainPlacementName);
        }
    }
    
    private (object material, Searchable searchable) GetMainPlacementForGroupKey(string key, 
        List<(object material, Searchable searchable)> group) {
        if (!GroupKeyToMainPlacementName.TryGetValue(key, out var targetName)) 
            return group[0];

        foreach (var pair in group) {
            if (pair.searchable.Text == targetName && pair.material is { }) {
                return pair;
            }
        }

        return group[0];
    }
    
    public virtual void RenderMaterialList(Vector2 size, out bool showSearchBar) {
        showSearchBar = true;

        var currentLayer = Layer ??= ValidLayers.FirstOrDefault()!;
        var cachedSearch = GetCachedSearch();
        var rendered = 0;

        var columns = MaterialListColumnCount();

        var elementHeight = MaterialListElementHeight() / columns;
        var elementsVisible = size.Y / elementHeight;
        if (elementsVisible % columns > 0)
            elementsVisible++;
        var skip = (ImGui.GetScrollY() / elementHeight) - 1;

        var totalCount = cachedSearch.Count + (cachedSearch.Count % columns > 0 ? columns + 1 : 0) + 1;
        ImGui.BeginChild(Interpolator.TempU8($"##{GetType().Name}_{Layer.Name}"), 
            new(0, Math.Max(GetMaterialListBoxSize(size).Y - ImGui.GetFrameHeightWithSpacing(), totalCount * elementHeight)), 
            ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollWithMouse);
        // make sure columns stay consistent
        skip -= skip % columns;
        skip = Math.Min(skip, cachedSearch.Count - elementsVisible);
        if (skip > 0) {
            ImGui.BeginChild("mat-list", new NumVector2(0, skip * elementHeight));
            ImGui.EndChild();
        }

        if (columns > 1)
            ImGui.Columns(columns);

        var id = 0;
        foreach (var group in cachedSearch) {
            if (rendered < elementsVisible && skip <= 0) {
                rendered++;

                var groupKey = GetGroupKeyForMaterial(group[0].material);
                var first = GetMainPlacementForGroupKey(groupKey, group);
                ImGui.PushID(id++);
                
                // draw dropdown for alternate placements
                if (group.Count > 1) {
                    var style = ImGui.GetStyle();
                    var columnWidth = ImGui.GetContentRegionAvail().X;
                    var lasty = style.FramePadding.Y;

                    var elHeight = MaterialListElementHeight();

                    //ImGui.BeginChild($"##{first.searchable.TextWithMods}", new NumVector2(columnWidth - Settings.Instance.FontSize - style.FramePadding.Y * 2, elHeight));
                    RenderMaterialListElement(currentLayer, first.material, first.searchable);
                    //ImGui.EndChild();
                    
                    style.FramePadding.Y = (elHeight - ImGui.GetTextLineHeightWithSpacing()) / 2;
                    ImGui.SameLine();
                    ImGui.SetCursorPosX(ImGui.GetColumnOffset() + columnWidth - Settings.Instance.FontSize - style.FramePadding.Y * 2);
                    var comboOpened = ImGui.BeginCombo(Interpolator.TempU8($"##combo-{first.searchable.TextWithMods}"), "", ImGuiComboFlags.NoPreview);
                    style.FramePadding.Y = lasty;
                    
                    if (comboOpened) {
                        foreach (var (mat, searchable) in group) {
                            if (RenderMaterialListElement(currentLayer, mat, searchable)) {
                                UpdateMainPlacementForGroup(groupKey, searchable);
                            }
                        }
                        
                        ImGui.EndCombo();
                    }
                } else {
                    RenderMaterialListElement(currentLayer, first.material, first.searchable);
                }
                
                ImGui.PopID();
                
                if (columns > 1)
                    ImGui.NextColumn();
            }

            skip--;
        }
        if (columns > 1)
            ImGui.Columns();
        ImGui.EndChild();
    }

    private List<List<(object material, Searchable displayName)>> GetCachedSearch()
    {
        var currentLayer = Layer ??= ValidLayers.FirstOrDefault()!;

        if (currentLayer != _cachedLayer) {
            _cachedSearch = null;
            _cachedLayer = currentLayer;
        }

        if (_cachedSearch is not null)
            return _cachedSearch.Value;
        
        //using var _ = new ScopedStopwatch($"Getting search for {currentLayer.Name}");
        _cachedSearch =
            GetMaterials(currentLayer).Chain(mats => 
                mats.Select(mat => (mat, GetMaterialSearchable(currentLayer, mat)))
                    .SearchFilter(kv => kv.Item2, Search)
                    .GroupBy(pair => GetGroupKeyForMaterial(pair.mat))
                    .Select(gr => gr.ToList())
                    .ToList());

        return _cachedSearch.Value;
    }

    public virtual bool AllowSwappingRooms => true;

    private IEditorLayer? _cachedLayer;
    private Cache<List<List<(object material, Searchable displayName)>>>? _cachedSearch;

    public virtual void ClearMaterialListCache() {
        _cachedSearch = null;
        _cachedLayer = null;

        Material = null;
    }

    internal Vector2? BeginMaterialListWindow(bool firstGui) {
        if (firstGui) {
            var menubarHeight = ImGuiManager.MenubarHeight;
            var viewport = RysyState.GraphicsDevice.Viewport;
            var size = new NumVector2(ToolHandler.DefaultMaterialListWidth, viewport.Height - menubarHeight);
            ImGui.SetNextWindowPos(new NumVector2(viewport.Width - size.X, menubarHeight), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(size, ImGuiCond.FirstUseEver);
        }

        ImGuiManager.PushWindowStyle();
        ImGui.Begin("Material", ImGuiManager.WindowFlagsResizable | ImGuiWindowFlags.NoScrollWithMouse);
        ImGuiManager.PopWindowStyle();

        return ImGui.GetContentRegionAvail().ToXna();
    }

    protected NumVector2 GetMaterialListBoxSize(Vector2 windowSize) 
        => new(windowSize.X, windowSize.Y -  ImGui.GetFrameHeightWithSpacing());

    protected void RenderSearchBar() {
        var search = Search;
        // pass the persistence key as the ID to imgui, because otherwise if you had the search bar selected while switching layers/tools,
        // your search would persist to the different layer/tool
        if (ImGuiManager.SearchInput(ref search, SearchPersistenceKey)) {
            Search = search;
            _cachedSearch = null;
        }
    }

    /// <summary>
    /// Creates a widget that renders a preview for the given material
    /// </summary>
    internal virtual XnaWidgetDef? GetMaterialPreview(IEditorLayer layer, object material) {
        return null;
    }

    /// <summary>
    /// Converts the previously created widget into one that can be used for rendering inside of the tooltip.
    /// This edited widget should be larger.
    /// </summary>
    protected virtual XnaWidgetDef CreateTooltipPreview(XnaWidgetDef materialPreview, object material) {
        var cam = new Camera() {
            Scale = 2f,
        };
        cam.Move(new(-16, -16));

        var upsizedDef = materialPreview with {
            W = 256,
            H = 128,
            Camera = cam,
        };
        return upsizedDef;
    }

    /// <summary>
    /// Renders additional ImGui elements below the tooltip for the given material
    /// </summary>
    protected virtual void RenderMaterialTooltipExtraInfo(IEditorLayer layer, object material, Searchable searchable) {
        searchable.RenderImGuiInfo(EditorState);
    }

    internal void RenderMaterialTooltip(IEditorLayer layer, object material, Searchable searchable) {
        var displayName = searchable.TextWithMods;
        var prevStyles = ImGuiManager.PopAllStyles();

        XnaWidgetDef? tooltipPreview = GetMaterialPreview(layer, material) is {} p2 ? CreateTooltipPreview(p2, material) : null;
        tooltipPreview = tooltipPreview is { } p3 ? p3 with { Id = p3.Id + "upsized_preview" } : null;

        var w = (tooltipPreview?.W ?? 256) + ImGui.GetStyle().FramePadding.X * 4;
        ImGui.SetNextWindowSize(new(w.AtLeast(256), 0));
        ImGui.BeginTooltip();

        ImGui.TextWrapped(displayName);
        ImGui.Separator();

        if (GetMaterialTooltip(layer, material) is { } tooltip)
            tooltip.RenderImGuiWrapped();

        if (tooltipPreview is { }) {
            ImGuiManager.XnaWidget(tooltipPreview.Value);
        }

        RenderMaterialTooltipExtraInfo(layer, material, searchable);

        ImGui.EndTooltip();
        ImGuiManager.PushAllStyles(prevStyles);
    }

    /// <summary>
    /// Renders the gui for a given material inside the material list.
    /// Returns whether the element got clicked this frame.
    /// </summary>
    protected virtual bool RenderMaterialListElement(IEditorLayer layer, object material, Searchable searchable) {
        bool ret = false;
        var currentMaterial = Material;
        var showPlacementIcons = Settings.Instance.ShowPlacementIcons;

        var size = new NumVector2(0, 0);
        var cursorStart = ImGui.GetCursorPos();
        
        if (ImGui.GetColumnIndex() == 0) {
            //cursorStart.X = ImGui.GetColumnOffset();
            //ImGui.SetCursorPos(cursorStart);
        }

        var previewOrNull = showPlacementIcons ? GetMaterialPreview(Layer, material) : null;

        if (previewOrNull is { } preview) {
            size.Y = preview.H;
        }

        var displayName = searchable.TextWithMods;
        if (ImGui.Selectable(Interpolator.TempU8($"##{displayName}"), material.Equals(currentMaterial), 
                ImGuiSelectableFlags.AllowOverlap, size)) {
            Material = material;
            ToolHandler.PushRecentMaterial(material);
            ret = true;
        }
        if (ImGui.IsItemHovered()) {
            if (ImGui.IsItemActive() && Input.Mouse.LeftDoubleClicked()) {
                ToggleFavorite(searchable);
                Input.Mouse.ConsumeLeft();
            }
            
            RenderMaterialTooltip(layer, material, searchable);
        }

        ImGui.SetCursorPos(cursorStart);
        if (previewOrNull is { } p && showPlacementIcons) {
            ImGuiManager.XnaWidget(p);
            ImGui.SameLine();
        }

        
        // center the text
        cursorStart.Y = ImGui.GetCursorPos().Y;
        if (showPlacementIcons)
            cursorStart.Y += (previewOrNull?.H / 2 - ImGui.GetFontSize() / 2f) ?? 0;
        ImGui.SetCursorPosY(cursorStart.Y);
        searchable.RenderImGuiText(EditorState.Map?.Mod);

        return ret;
    }

    protected internal virtual void OnThemeChanged(Theme theme) {
        
    }
}
