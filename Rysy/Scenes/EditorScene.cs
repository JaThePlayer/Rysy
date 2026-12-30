using Hexa.NET.ImGui;
using Microsoft.Xna.Framework.Input;
using Rysy.Components;
using Rysy.Graphics;
using Rysy.Gui;
using Rysy.Gui.Windows;
using Rysy.Helpers;
using Rysy.Helpers.Repl;
using Rysy.History;
using Rysy.Loading;
using Rysy.MapAnalyzers;
using Rysy.Mods;
using Rysy.Signals;
using Rysy.Stylegrounds;
using Rysy.Tools;

namespace Rysy.Scenes;

public sealed class EditorScene : Scene, ISignalListener<MapSwapped>, ISignalListener<ThemeChanged> {
    public ToolHandler ToolHandler;

    public EditorState EditorState { get; set; } = new();

    public IHistoryHandler HistoryHandler => EditorState.History;

    public Map? Map {
        get => EditorState.Map;
        set => EditorState.Map = value;
    }

    private void OnMapChanged(Map? oldMap, Map? map) {
        Remove(oldMap);
        Add(map);

        SwapMapPreserveState(map);

        if (map?.Rooms.Count > 0) {
            CurrentRoom = map.Rooms.First();
            CenterCameraOnRoom(CurrentRoom);
        }

        if (map is { })
            Persistence.Instance.PushRecentMap(map);

        Emit(new RunAtEndOfThisFrame(() => GcHelper.VeryAggressiveGc(luaGc: true)));
    }

    private void OnThemeChanged(Theme theme) {
        Map?.ClearRenderCacheAggressively();
    }

    private void SwapMapPreserveState(Map? map) {
        EditorState.Map = map;

        // history has to be cleared, as it might contain references to specific entity instances
        HistoryHandler.Clear();

        HistoryHandler.Map = map ?? Map.DummyMap;
    }

    public Room? CurrentRoom {
        get => EditorState.CurrentRoom;
        set => EditorState.CurrentRoom = value;
    }

    public Camera Camera => EditorState.Camera;

    public EditorScene() {
    }

    public EditorScene(Map map) : this() {
        Map = map;
    }

    public EditorScene(string mapFilepath, bool fromPersistence = false, bool fromBackup = false, string? overrideFilepath = null) : this() {
        LoadMapFromBin(mapFilepath, fromPersistence, fromBackup, overrideFilepath);
    }

    public Task LoadFromPersistence() {
        if (RysyState.CmdArguments.LoadIntoMap is { } path) {
            RysyState.CmdArguments.LoadIntoMap = null;
            return LoadMapFromBinCore(path);
        }
        
        if (!string.IsNullOrWhiteSpace(Persistence.Instance?.LastEditedMap))
            return LoadMapFromBinCore(Persistence.Instance.LastEditedMap, fromPersistence: true);
        
        Map = null;
        return Task.CompletedTask;
    }

    public override void SetupHotkeys() {
        base.SetupHotkeys();

        Hotkeys.AddHotkeyFromSettings("openMap", "ctrl+o", Open);
        Hotkeys.AddHotkeyFromSettings("newMap", "ctrl+shift+n", () => LoadNewMap());

        HotkeysIgnoreImGui.AddHistoryHotkeys(Undo, Redo, () => Save());

        Hotkeys.AddHotkeyFromSettings("newRoom", "ctrl+n", AddNewRoom);

        // The Room Selection mode can do this much better already, no reason to waste binds on this
        //Hotkeys.AddHotkeyFromSettings("moveRoomDown", "alt+down", () => MoveCurrentRoom(0, 1), HotkeyModes.OnHoldSmoothInterval);
        //Hotkeys.AddHotkeyFromSettings("moveRoomUp", "alt+up", () => MoveCurrentRoom(0, -1), HotkeyModes.OnHoldSmoothInterval);
        //Hotkeys.AddHotkeyFromSettings("moveRoomLeft", "alt+left", () => MoveCurrentRoom(-1, 0), HotkeyModes.OnHoldSmoothInterval);
        //Hotkeys.AddHotkeyFromSettings("moveRoomRight", "alt+right", () => MoveCurrentRoom(1, 0), HotkeyModes.OnHoldSmoothInterval);

        //Hotkeys.AddHotkeyFromSettings("layerUp", "pageup", () => ChangeEditorLayer(1), HotkeyModes.OnHoldSmoothInterval);
        //Hotkeys.AddHotkeyFromSettings("layerDown", "pagedown", () => ChangeEditorLayer(-1), HotkeyModes.OnHoldSmoothInterval);

        ToolHandler.InitHotkeys(Hotkeys);
        Camera.CreateCameraHotkeys(Hotkeys);

        _ = new QuickActionHandler(Hotkeys, ToolHandler);

        Hotkeys.AddHotkeyFromSettings("commandPalette", "ctrl+shift+p", () => AddWindowIfNeeded<CommandPaletteWindow>());
    }

    public void ClearMapRenderCache() {
        Map?.ClearRenderCache();
    }

    public void ChangeEditorLayer(int by) {
        if (Map is null)
            return;
        
        //var index = Map.IndexOfEditorGroup(Persistence.Instance.EditorGroup ?? EditorGroup.Default.Name);
        //todo: implement editor group hotkeys

        ClearMapRenderCache();
    }

    protected internal override void OnFileDrop(string filePath) {
        base.OnFileDrop(filePath);

        if (File.Exists(filePath) && Path.GetExtension(filePath) == ".bin") {
            LoadMapFromBin(filePath);
        }
    }

    internal void LoadMapFromBin(string file, bool fromPersistence = false, bool fromBackup = false, string? overrideFilepath = null) {
        if (!File.Exists(file)) {
            return;
        }
        
        RysyState.OnEndOfThisFrame += () => Task.Run(async () => {
            if (RysyEngine.Scene is not LoadingScene) {
                var oldScene = RysyEngine.Scene;
                
                RysyEngine.Scene = new LoadingScene(new([
                    new SimpleLoadTask($"Loading map {file.Censor()}", async (t) => {
                        await LoadMapFromBinCore(file, fromPersistence, fromBackup, overrideFilepath);
                        return LoadTaskResult.Success();
                    })
                ]), onCompleted: () => {
                    RysyEngine.Scene = oldScene;
                });
                
                return;
            }
            
            await LoadMapFromBinCore(file, fromPersistence, fromBackup, overrideFilepath);
        });
    }

    internal async Task LoadMapFromBinCore(string file, bool fromPersistence = false, bool fromBackup = false, string? overrideFilepath = null) {
        try {
            // Just to make this run async, so we can see the loading screen.
            await Task.Delay(1);

            //throw new Exception();

            var mapBin = BinaryPacker.FromBinary(file);

            var map = Map.FromBinaryPackage(mapBin);
            if (overrideFilepath is { }) {
                map.Filepath = overrideFilepath;
            }
            
            Map = map;
        } catch (Exception e) {
            Logger.Error(e, "Failed to load map");

            if (fromPersistence) {
                AddWindow(new PersistenceMapLoadErrorWindow(e, "fromPersistence"));
            } else if (fromBackup) {
                AddWindow(new PersistenceMapLoadErrorWindow(e, "fromBackup"));
            } else {
                AddWindow(new CrashWindow("rysy.mapLoadError.other".TranslateFormatted(file.Censor()), e, (w) => {
                    if (ImGui.Button("rysy.ok".Translate())) {
                        w.RemoveSelf();
                    }
                }));
            }
        }
    }

    public void LoadNewMap(string? packageName = null) {
        if (packageName is null) {
            AddNewMapWindow();
            return;
        }

        Map = Map.NewMap(packageName);
    }

    private void AddNewMapWindow() {
        var wData = "";
        var window = new ScriptedWindow("New map", (w) => {
            ImGui.TextWrapped("Please enter the Package Name for your map.");
            ImGui.TextWrapped("This name is only used internally, and is not visible in-game.");
            ImGui.InputText("Package Name", ref wData, 512);
        }, 
        bottomBarFunc: (w) => {
            ImGui.BeginDisabled(string.IsNullOrWhiteSpace(wData));
            if (ImGui.Button("Create Map")) {
                LoadNewMap(wData);
                w.RemoveSelf();
            }
            ImGui.EndDisabled();
        },
        size: new(350, ImGui.GetTextLineHeightWithSpacing() * 10));

        AddWindow(window);
    }

    public void Save(bool saveAs = false) {
        if (Map is not { })
            return;

        if (saveAs || string.IsNullOrWhiteSpace(Map.Filepath) || !File.Exists(Map.Filepath)) {
            if (!FileDialogHelper.TrySave("bin", out var filepath)) {
                return;
            }

            Map.Filepath = filepath;
            Persistence.Instance.PushRecentMap(Map);
        }

        BackupHandler.Backup(Map);

        var analyzerCtx = MapAnalyzerRegistry.Global.Analyze(Map);

        if (analyzerCtx.Results.Any(r => r.Level == LogLevel.Error)) {
           NotificationsWindow.AddNotification(new MapAnalyzerErrorsNotification());
        }
        
        ForceSave();
    }

    private void ForceSave() {
        using var watch = new ScopedStopwatch("Saving");
        var pack = Map!.IntoBinary();
        BinaryPacker.SaveToFile(pack, pack.Filename!);
        ModRegistry.NotifyFileCreatedAtRealPath(pack.Filename);
        Map.Filepath = pack.Filename;
        
        NotificationsWindow.AddNotification(new MapSavedNotification());
        Emit(new MapSaved(Map));
    }

    public void Open() {
        if (FileDialogHelper.TryOpen("bin", out var path)) {
            LoadMapFromBin(path);
        }
    }

    public void AddNewRoom() {
        if (Map is not { })
            return;

        var current = CurrentRoom;
        var room = new Room(Map, current?.Width ?? 40 * 8, current?.Height ?? 23 * 8);
        if (current is { }) {
            room.X = current.X;
            room.Y = current.Y;
            room.Name = current.Name;
        }

        room.Entities.Add(PlaceableRegistry.Create(new("player") {
            Attributes = new() {
                ["x"] = 20 * 8,
                ["y"] = 12 * 8,
            },
        }, room, false));
        AddWindow(new RoomEditWindow(EditorState, room, newRoom: true));
    }

    public void MoveCurrentRoom(int tilesX, int tilesY) {
        if (CurrentRoom is { } room)
            HistoryHandler.ApplyNewAction(new RoomMoveAction(room, tilesX, tilesY));
    }

    public void Undo() => HistoryHandler.Undo();
    public void Redo() => HistoryHandler.Redo();


    public void QuickReload() {
        if (Map is not { } map) {
            return;
        }

        var selectedRoomName = CurrentRoom?.Name;

        Map = Map.FromBinaryPackage(map.IntoBinary());

        if (selectedRoomName is { }) {
            CurrentRoom = Map.TryGetRoomByName(selectedRoomName)!;
            CenterCameraOnRoom(CurrentRoom!);
        }
    }

    public override void Update() {
        base.Update();

        if (RysyState.ImGuiAvailable) {
            ImGuiIOPtr io = ImGui.GetIO();
            // Intentionally don't check for capturing keyboard, works weirdly with search bar, and can result in seemingly eaten inputs.
            if (io.WantCaptureMouse /*|| io.WantCaptureKeyboard*/) {
                return;
            }
        }
        
        AddWindowIfNeeded<EditorGroupWindow>();

        if (Map is { }) {
            Camera.HandleMouseMovement(Input.Global);

            HandleRoomSwapInputs(Input.Global);

            ToolHandler.Update(Camera, CurrentRoom);
        }
    }

    private void HandleRoomSwapInputs(Input input) {
        if (Map is { } && ToolHandler.CurrentTool.AllowSwappingRooms && input.Mouse.Left.Clicked()) {
            var mousePos = input.Mouse.Pos.ToVector2();
            foreach (var room in Map.Rooms) {
                if (room == CurrentRoom)
                    continue;

                var pos = room.WorldToRoomPos(Camera, mousePos);
                if (room.IsInBounds(pos)) {
                    CurrentRoom = room;

                    input.Mouse.ConsumeLeft();
                    break;
                }
            }
        }
    }

    public override void Render() {
        var windowSize = RysyState.Window.ClientBounds.Size();
        if (Map is not { }) {
            var height = 4 * 6;
            var center = windowSize.Y / 2;

            Gfx.BeginBatch();
            PicoFont.Print("No map loaded.", new Rectangle(0, center - 32, windowSize.X, height), Color.LightSkyBlue, scale: 4f);
            PicoFont.Print("Please drop a .bin", new Rectangle(0, center, windowSize.X, height), Color.White, scale: 4f);
            PicoFont.Print("file onto this window", new Rectangle(0, center + 32, windowSize.X, height), Color.White, scale: 4f);
            Gfx.EndBatch();
            return;
        }
        
        using var buffer = RenderTargetPool.Get(windowSize.X, windowSize.Y);
        var gd = Gfx.Batch.GraphicsDevice;
        gd.SetRenderTarget(buffer.Target);
        gd.Clear(Map.Style.BackgroundColor);
        
        var renderStylegrounds = Settings.Instance?.StylegroundPreview ?? false;
        if ((Settings.Instance?.OnlyRenderStylesAtRealScale ?? false) && Camera.Scale != 6f) {
            renderStylegrounds = false;
        }
        var fgInFront = Settings.Instance?.RenderFgStylegroundsInFront ?? false;

        if (renderStylegrounds && CurrentRoom is { }) {
            var layers = fgInFront ? StylegroundRenderer.Layers.Bg : StylegroundRenderer.Layers.BgAndFg;
            StylegroundRenderer.Render(CurrentRoom, Map.Style, Camera, layers, GetAll<IStyleMaskManager>());
        }

        var spriteProviders = GetAll<IRoomSpriteProvider>();
        
        foreach (var room in Map.Rooms) {
            if (room != CurrentRoom)
                room.Render(Camera, Room.RenderConfig.Unselected, Colorgrade.None, spriteProviders);
        }

        if (CurrentRoom is { }) {
            CurrentRoom.Render(Camera, Room.RenderConfig.Selected, Colorgrade.None, spriteProviders);

            if (renderStylegrounds && fgInFront)
                StylegroundRenderer.Render(CurrentRoom, Map.Style, Camera, StylegroundRenderer.Layers.Fg, GetAll<IStyleMaskManager>());
        }
        
        gd.SetRenderTarget(null);
        Gfx.BeginBatch(new SpriteBatchState(Effect: EditorState.CurrentColograde.Set()));
        Gfx.Batch.Draw(buffer.Target, Vector2.Zero, Color.White);
        Gfx.EndBatch();
        
        Gfx.BeginBatch(Camera);
        foreach (var room in Map.Rooms) {
            // draw the colored border around the room
            room.GetBorderSprite(Camera.Scale).Render();
        }
        foreach (var filler in Map.Fillers) {
            ISprite.OutlinedRect(filler.Bounds, Color.Aquamarine * 0.2f, Color.Aquamarine, outlineWidth: (int) (1f / Camera.Scale).AtLeast(1)).Render();
        }
        Gfx.EndBatch();

        base.Render();
        
        ToolHandler.Render(Camera, CurrentRoom);

        var input = Input.Global;

        if (input.Keyboard.Ctrl()) {
            // Reload everything
            if (input.Keyboard.IsKeyClicked(Keys.F5)) {
                RysyEngine.QueueReload();
            }
        } else {
            // clear render cache
            if (input.Keyboard.IsKeyClicked(Keys.F4)) {
                foreach (var room in Map.Rooms)
                    room.ClearRenderCache();
            }

            // Reload textures
            if (input.Keyboard.IsKeyClicked(Keys.F5)) {
                Gfx.Atlas.DisposeTextures();
                foreach (var room in Map.Rooms)
                    room.ClearRenderCache();
                GC.Collect(3);
            }

            // Re-register entities
            if (input.Keyboard.IsKeyClicked(Keys.F6)) {
                PlaceableRegistry.RegisterAsync().AsTask().Wait();
                CurrentRoom?.ClearRenderCache();
                GC.Collect(3);
            }
        }
    }

    public override void RenderImGui() {
        base.RenderImGui();
        ToolHandler?.RenderGui();
    }

    public void CenterCameraOnRoom(Room room) {
        Camera.CenterOnRealPos(room.Bounds.Center.ToVector2());
    }

    public override void OnEnd() {
        ToolHandler.Unload();
        Remove(ToolHandler);

        base.OnEnd();
    }

    public override void OnBegin() {
        if (Settings.Instance.NotificationWindowOpen)
            AddWindowIfNeeded<NotificationsWindow>();
        
        Add(EditorState);
        Add(HistoryHandler);
        Add(new Menubar());
        Add(Camera);
        var unsavedChangesManager = new UnsavedChangesManager(HistoryHandler, saveMap: () => Save());
        Add(unsavedChangesManager);
        Add(new NotificationsIndicator());
        Add(new PlaytestButton(unsavedChangesManager));
        
        ToolHandler = new ToolHandler(EditorState, HistoryHandler, Input.Global, Components).UsePersistence(true);
        Add(ToolHandler);
        Add(new WindowPersister<RoomList>(() => new RoomList(Input.Global), "rysy.windows.rooms", Settings.Instance, defaultState: true));
        
        Add(new WindowPersister<ReplWindow>(() => new ReplWindow("rysy.windows.csharprepl", 
            new CSharpRepl(CSharpRepl.DefaultBootCode, Components.GetLogger<CSharpRepl>())), "rysy.windows.csharprepl", Settings.Instance, false));
        ToolHandler.AddWindows(Settings.Instance);

        // Make sure the MapSwapped signal gets emitted, EditorState didn't get to do so because the map was set before it got added to a component registry.
        Emit(new MapSwapped(EditorState, null, EditorState.Map));
        base.OnBegin();
    }

    public void OnSignal(MapSwapped signal) {
        if (signal.State == EditorState)
            OnMapChanged(signal.OldMap, signal.NewMap);
    }

    public void OnSignal(ThemeChanged signal) {
        OnThemeChanged(signal.NewTheme);
    }
}
