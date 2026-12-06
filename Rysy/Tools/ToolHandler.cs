using Hexa.NET.ImGui;
using Rysy.Components;
using Rysy.Graphics;
using Rysy.Gui;
using Rysy.Gui.Windows;
using Rysy.Helpers;
using Rysy.History;
using Rysy.Layers;
using Rysy.Signals;
using System.Diagnostics;

namespace Rysy.Tools;

public class ToolHandler : ISignalListener<ThemeChanged>, ISignalListener<HistoryActionUndone>, IItemProvider<ICommandPaletteCommand>,
                           ISignalListener<PrefabsChanged> {
    public const float DefaultMaterialListWidth = 360f;

    public IHistoryHandler History { get; }

    public readonly Input Input;
    public IComponentRegistry ComponentRegistry { get; }
    private readonly IRysyLoggerFactory _loggerFactory;

    private Action? _onUnload;

    public readonly ToolRegistry Registry;

    private readonly Lock _toolLock = new();
    
    private List<Tool> _tools;

    public EditorState EditorState { get; }
    
    public IReadOnlyList<Tool> Tools => _tools;

    public QuickActionRegistry QuickActionRegistry { get; }

    public Tool CurrentTool {
        get {
            if (field == null) {
                field = _tools.FirstOrDefault(tool => tool.Name == Settings.Instance.DefaultTool)
                        ?? _tools.FirstOrDefault(tool => tool.Name == "selection")
                        ?? _tools.FirstOrDefault()
                        ?? throw new UnreachableException("No tools registered?");
            }
            return field;
        }
        set {
            if (field != value) {
                CancelInteraction();
                field = value;
                _commandPaletteCache.Token.Invalidate();
            }
        }
    }

    private Tool Create(Type type, IHistoryHandler history, Input input) {
        var t = (Tool) Activator.CreateInstance(type)!;

        t.ToolHandler = this;
        t.Logger = _loggerFactory.CreateLogger(type);
        t.ScopedComponentRegistry = new ComponentRegistryScope(ComponentRegistry);
        t.History = history;
        t.Input = input;
        t.Init();

        t.HotkeyHandler = new(input, HotkeyHandler.ImGuiModes.Never);
        t.InitHotkeys(t.HotkeyHandler);

        return t;
    }

    private static readonly string[] HardcodedOrder = [ "brush", "rectangle", "placement", "selection", "script" ];

    public ToolHandler(EditorState editorState, IHistoryHandler history, Input input, IComponentRegistry componentRegistry, ToolRegistry? registry = null) {
        _commandPaletteCache = new(new CacheToken(), CommandGenerator);
        EditorState = editorState;
        History = history;
        Input = input;
        ComponentRegistry = new ComponentRegistryScope(componentRegistry);
        _loggerFactory = componentRegistry.GetRequired<IRysyLoggerFactory>();
        Registry = registry ?? ToolRegistry.Global;

        CreateTools();
        Registry.Tools.OnChanged += RegistryToolListChanged;
        EditorState.OnCurrentRoomChanged += CancelInteraction;

        QuickActionRegistry = new QuickActionRegistry(this);
        
    }

    private void OnThemeChanged(Theme theme) {
        foreach (var tool in Tools) {
            tool.OnThemeChanged(theme);
        }
    }

    public void Unload() {
        UnloadAllTools();
        (ComponentRegistry as IDisposable)?.Dispose();
        Registry.Tools.OnChanged -= RegistryToolListChanged;
        EditorState.OnCurrentRoomChanged -= CancelInteraction;
        _onUnload?.Invoke();
        _onUnload = null;
    }

    void ISignalListener<ThemeChanged>.OnSignal(ThemeChanged signal) {
        OnThemeChanged(signal.NewTheme);
    }

    void ISignalListener<HistoryActionUndone>.OnSignal(HistoryActionUndone signal) {
        CancelInteraction();
    }

    public void OnSignal(PrefabsChanged signal) {
        _commandPaletteCache.Token.InvalidateThenReset();
    }

    ~ToolHandler() {
        UnloadAllTools();
    }

    private void RegistryToolListChanged(ListenableListChanged<Type> changed) {
        CreateTools();
    }
    
    private void CreateTools() {
        UnloadAllTools();

        var newTools = new List<Tool>();
        foreach (var toolType in Registry.Tools) {
            newTools.Add(Create(toolType, History, Input));
        }
        
        newTools = newTools
            .OrderBy(t => HardcodedOrder.AsSpan().IndexOf(t.Name))
            .ThenBy(t => t.Name)
            .ToList();

        lock (_toolLock) {
            _tools = newTools;
        }

        if (CurrentTool is { Name: {} prevName }) {
            SetToolByName(prevName);
        }
        
        _commandPaletteCache.Token.InvalidateThenReset();
    }

    private void UnloadAllTools() {
        lock (_toolLock) {
            if (_tools is { }) {
                foreach (var t in _tools) {
                    t.Unload();
                    (t.ScopedComponentRegistry as IDisposable)?.Dispose();
                }
                _tools.Clear();
            }
        }
    }

    public ToolHandler UsePersistence(bool value) {
        foreach (var tool in Tools) {
            tool.UsePersistence = value;
        }

        return this;
    }

    public void CancelInteraction() {
        CurrentTool?.CancelInteraction();
    }

    public T? GetTool<T>() where T : Tool {
        return (T?)_tools.FirstOrDefault(t => t is T);
    }

    public Tool? GetToolByName(string name) {
        return _tools.FirstOrDefault(t => t.Name == name);
    }

    public T? SetTool<T>() where T : Tool {
        var tool = GetTool<T>();

        if (tool is { })
            CurrentTool = tool;

        return tool;
    }

    public Tool? SetToolByName(string name) {
        var tool = GetToolByName(name);

        if (tool is { })
            CurrentTool = tool;

        return tool;
    }

    public void InitHotkeys(HotkeyHandler handler) {
        foreach (var tool in Tools) {
            tool.HotkeyHandler = new(Input, handler.ImGuiMode);
            tool.InitHotkeys(tool.HotkeyHandler);
        }

        handler.AddHotkeyFromSettings("tools.tileTool", "D1", () => SwapToToolID(0));
        handler.AddHotkeyFromSettings("tools.placementTool", "D2", () => SwapToToolID(1));
        handler.AddHotkeyFromSettings("tools.selectionTool", "D3", () => SwapToToolID(2));
        handler.AddHotkeyFromSettings("tools.scriptTool", "D4", () => SwapToToolID(3));
        
        handler.AddHotkeyFromSettings("tools.nextTool", "", () => SwapToNextTool(1), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("tools.prevTool", "", () => SwapToNextTool(-1), HotkeyModes.OnHoldSmoothInterval);
        
        handler.AddHotkeyFromSettings("tools.nextMode", "shift+ctrl+scrolldown", () => SwapToNextMode(1), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("tools.prevMode", "shift+ctrl+scrollup", () => SwapToNextMode(-1), HotkeyModes.OnHoldSmoothInterval);
        
        handler.AddHotkeyFromSettings("tools.nextLayer", "alt+scrolldown", () => SwapToNextLayer(1), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("tools.prevLayer", "alt+scrollup", () => SwapToNextLayer(-1), HotkeyModes.OnHoldSmoothInterval);
        
        handler.AddHotkeyFromSettings("tools.incrementThickness", "m|ctrl+alt+scrollup", TileShapeMode.ChangeThicknessBy(1), HotkeyModes.OnHoldSmoothInterval, HotkeyHandler.ImGuiModes.Never);
        handler.AddHotkeyFromSettings("tools.decrementThickness", "n|ctrl+alt+scrolldown", TileShapeMode.ChangeThicknessBy(-1), HotkeyModes.OnHoldSmoothInterval, HotkeyHandler.ImGuiModes.Never);
    }

    public void AddWindows(Settings settings) {
        ComponentRegistry.Add(new WindowPersister<RecentListWindow>(
            () => new RecentListWindow(this, QuickActionRegistry, Input), RecentListWindow.LangKey, settings, defaultState: true));
    }

    private void SwapToToolID(int id) {
        CurrentTool = _tools[id];
    }
    
    private void SwapToNextTool(int idOffset) {
        var i = _tools.IndexOf(CurrentTool);
        CurrentTool = _tools[(i + idOffset).MathMod(_tools.Count)];
    }

    private void SwapToNextMode(int idOffset) {
        if (CurrentTool is not { } tool)
            return;

        var modes = tool.ValidModes;
        var i = modes.IndexOf(tool.Mode);
        if (i == -1)
            return;

        tool.Mode = modes[(i + idOffset).MathMod(modes.Count)];
    }
    
    private void SwapToNextLayer(int idOffset) {
        if (CurrentTool is not { } tool)
            return;

        var layers = tool.ValidLayers;
        var layer = tool.Layer;
        for (int i = 0; i < layers.Count; i++) {
            if (layers[i] == layer) {
                tool.Layer = layers[(i + idOffset).MathMod(layers.Count)];
                return;
            }
        }
    }

    public void Update(Camera camera, Room? currentRoom) {
        CurrentTool.HotkeyHandler.Update();
        CurrentTool.Update(camera, currentRoom);
    }

    public void Render(Camera camera, Room? currentRoom) {
        if (currentRoom is { }) {
            currentRoom.StartBatch(camera, Colorgrade.None);
            CurrentTool.Render(camera, currentRoom);
            Gfx.EndBatch();
        }
        
        Gfx.BeginBatch();
        CurrentTool.RenderOverlay();
        Gfx.EndBatch();
    }

    private bool _firstGui = true;

    internal string MaterialListWindowName => "Material";
    internal string RecentWindowName => "rysy.recent_list".Translate();
    
    public void RenderGui() {
        /*
        var dockspaceId = ImGui.GetID("##dockspace");
        
        bool shouldSetDockspaces = false;

        if (ImGuiP.DockBuilderGetNode(dockspaceId).IsNull) {
            shouldSetDockspaces = true;
            ImGuiP.DockBuilderRemoveNode(dockspaceId);
            ImGuiP.DockBuilderAddNode(dockspaceId, ImGuiDockNodeFlags.None);

            uint materialId, recentId;
            materialId = ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Right, 0.5f, null, &recentId);
            
            //ImGuiP.DockBuilderDockWindow(MaterialListWindowName, materialId);
            ImGuiP.DockBuilderDockWindow(RecentWindowName, recentId);
            ImGuiP.DockBuilderFinish(dockspaceId);
        }
       // ImGui.DockSpaceOverViewport(dockspaceId, ImGui.GetMainViewport(), ImGuiDockNodeFlags.None);
        */
        
        RenderToolList(_firstGui, out float toolHeight);
        RenderLayerList(_firstGui, toolHeight);
        RenderModeList();

        if (CurrentTool.BeginMaterialListWindow(_firstGui) is { } size) {
            CurrentTool.RenderGui(size);
        }
        ImGui.End();
            
        _firstGui = false;
    }

    private NumVector2 GetToolListBoxSize(int elementCount) {
        var windowSize = ImGui.GetContentRegionAvail();

        return windowSize with {
            Y = (ImGui.GetTextLineHeightWithSpacing() * elementCount + ImGui.GetStyle().FramePadding.Y).AtMost(windowSize.Y)
        };
    }

    private void RenderModeList() {
        var tool = CurrentTool;
        var currentMode = tool.Mode;
        
        ImGuiManager.PushWindowStyle();
        ImGui.Begin("Mode", ImGuiManager.WindowFlagsResizable);
        ImGuiManager.PopWindowStyle();

        if (ImGui.BeginListBox("##ToolModeBox", GetToolListBoxSize(tool.ValidModes.Count))) {
            foreach (var item in tool.ValidModes) {
                if (ImGui.Selectable(item.LocalizedName, currentMode == item)) {
                    tool.Mode = item;
                }
            }
            ImGui.EndListBox();
        }
        
        ImGui.End();
    }
    
    private void RenderLayerList(bool firstGui, float toolListHeight) {
        var tool = CurrentTool;
        var currentLayer = tool.Layer;

        if (firstGui) {
            /*
            var menubarHeight = ImGuiManager.MenubarHeight;
            var viewport = RysyEngine.Instance.GraphicsDevice.Viewport;
            var size = new NumVector2(ImGuiManager.CalcListSize(Tools.SelectMany(t => t.ValidLayers).Select(t => t.Name)).X, ImGui.GetTextLineHeightWithSpacing() * Tools.Max(t => t.ValidLayers.Count) + ImGui.GetFrameHeightWithSpacing() * 2);
            ImGui.SetNextWindowPos(new NumVector2(viewport.Width - size.X - DefaultMaterialListWidth, menubarHeight + toolListHeight));
            ImGui.SetNextWindowSize(size);*/
        }

        ImGuiManager.PushWindowStyle();
        ImGui.Begin("Layer", ImGuiManager.WindowFlagsResizable);
        ImGuiManager.PopWindowStyle();

        if (ImGui.BeginListBox("##ToolLayerBox", GetToolListBoxSize(tool.ValidLayers.Count))) {
            foreach (var item in tool.ValidLayers) {
                if (ImGui.Selectable(item.LocalizedName, currentLayer.Name == item.Name)) {
                    tool.Layer = item;
                }
            }
            ImGui.EndListBox();
        }

        ImGui.End();
    }

    private void RenderToolList(bool firstGui, out float height) {
        height = 0f;
        if (firstGui) {
            var menubarHeight = ImGuiManager.MenubarHeight;
            var viewport = RysyState.GraphicsDevice.Viewport;
            var size = new NumVector2(120f, ImGui.GetTextLineHeightWithSpacing() * Tools.Count + ImGui.GetFrameHeightWithSpacing() * 2);
            ImGui.SetNextWindowPos(new NumVector2(viewport.Width - size.X - DefaultMaterialListWidth, menubarHeight));
            ImGui.SetNextWindowSize(size);
            height = size.Y;
        }

        ImGuiManager.PushWindowStyle();
        ImGui.Begin("Tool", ImGuiManager.WindowFlagsResizable);
        ImGuiManager.PopWindowStyle();

        lock (_toolLock) {
            if (ImGui.BeginListBox("##ToolToolsBox", GetToolListBoxSize(Tools.Count))) {
                foreach (var item in Tools) {
                    if (ImGui.Selectable(item.LocalizedName, CurrentTool == item)) {
                        CurrentTool = item;
                    }
                }
                ImGui.EndListBox();
            }
        }

        ImGui.End();
    }

    public void PushRecentMaterial(object material) => QuickActionRegistry.PushRecentMaterial(material);

    private readonly Cache<IReadOnlyList<ICommandPaletteCommand>> _commandPaletteCache;

    Cache<IReadOnlyList<ICommandPaletteCommand>> IItemProvider<ICommandPaletteCommand>.ElementCache => _commandPaletteCache;

    private IReadOnlyList<ICommandPaletteCommand> CommandGenerator() {
        List<ICommandPaletteCommand> commands = [];
        
        commands.AddRange(Tools.Select(t => new ChangeToolCommand(t)));
        commands.AddRange(Tools
            .SelectMany(t => t.ValidLayers.Select(l => (t, l)))
            .SelectMany(tl => tl.t.GetMaterials(tl.l).Value.Select(m => (tl.t, tl.l, m)))
            .Select(tlm => new ChangeToolMaterialCommand(tlm.t, tlm.l, tlm.m))
        );
        
        return commands;
    }

    private sealed class ChangeToolCommand(Tool tool) : ICommandPaletteCommand {
        private static readonly IReadOnlyList<string> Tags = [ "tool" ];
        
        public Searchable Searchable => new Searchable("rysy.commands.changeTool".TranslateFormatted(tool.Name), [], Tags);
        
        public bool HasPreview => false;
        
        public XnaWidgetDef? CreatePreview() {
            return null;
        }

        public ITooltip Tooltip => Rysy.Gui.Tooltip.CreateTranslatedOrNull("rysy.commands.changeTool.tooltip");
        
        public void Run() {
            tool.ToolHandler.SetToolByName(tool.Name);
        }
    }
    
    private sealed class ChangeToolMaterialCommand(Tool tool, IEditorLayer layer, object material) : ICommandPaletteCommand {
        private static readonly IReadOnlyList<string> Tags = [ "material" ];

        private readonly Searchable MaterialSearchable = tool.GetMaterialSearchable(layer, material);
        
        public Searchable Searchable => new Searchable("rysy.commands.changeMaterial"
            .TranslateFormatted(tool.LocalizedName, layer.LocalizedName, MaterialSearchable.Text), MaterialSearchable.Mods, [layer.Name, .. Tags, .. MaterialSearchable.Tags]);
        
        public bool HasPreview => tool.GetMaterialPreview(layer, material) is not null;
        
        public XnaWidgetDef? CreatePreview() {
            return tool.GetMaterialPreview(layer, material);
        }

        public ITooltip Tooltip => Rysy.Gui.Tooltip.CreateTranslatedOrNull("rysy.commands.changeMaterial.tooltip");
        
        public void Run() {
            var t = tool.ToolHandler.SetToolByName(tool.Name) ?? tool;
            t.Layer = layer;
            t.Material = material;
        }
    }
}
