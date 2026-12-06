using Hexa.NET.ImGui;
using Rysy.Graphics;
using Rysy.Gui;
using Rysy.Gui.Windows;
using Rysy.Helpers;
using Rysy.History;
using Rysy.Layers;
using Rysy.Scenes;
using Rysy.Selections;

namespace Rysy.Tools;

public class SelectionTool : Tool, ISelectionHotkeyTool {
    public const string CreatePrefabKeybindName = "selection.createPrefab";
    
    public override string Name => "selection";
    
    public override string PersistenceGroup => "placement";
    
    public override string? DefaultSwapToHotkey => "D3";

    private enum States {
        Idle,
        MoveOrResizeGesture,
        RotationGesture,
    }

    private States _state = States.Idle;

    private SelectRectangleGesture _selectionGestureHandler;

    private Point? _moveGestureStart, _moveGestureLastMousePos;
    private Vector2 _moveGestureFinalDelta;
    private NineSliceLocation _moveGestureGrabbedLocation;
    private bool _moveGestureHasMovedAtAll;
    private bool _cloneSelectionsBeforeMoving;

    private List<Selection>? _currentSelections;
    private readonly List<Selection> _selectionsToHighlight = new();

    private void SetSelections(IEnumerable<Selection>? newSelections) {
        if (_currentSelections is { }) {
            foreach (var selection in _currentSelections) {
                selection.Handler.OnDeselected();
            }
        }

        /*
        var finalSelections = newSelections?
            .DistinctBy(x => x.Handler.Parent)
            .OrderBy(x => x.Handler.Layer.Name)
            .ThenBy(x => x.Handler.GetIndexOfParentInItsList())
            .ToList() ?? [];
        */
        List<Selection> finalSelections = [];
        foreach (var selectionGroup in (newSelections ?? [])
                 .DistinctBy(x => x.Handler.Parent)
                 .GroupBy(x => (x.Handler.GetParentStorageCollection(), x.Handler.Layer))
                 .OrderBy(x => x.Key.Layer.Name)
                 ) {
            var collection = selectionGroup.Key.Item1;
            Dictionary<object, int> indexes = [];
            var i = 0;
            foreach (var o in collection) {
                indexes[o] = i++;
            }
            
            finalSelections.AddRange(selectionGroup.OrderBy(x => indexes.GetValueOrDefault(x.Handler.Parent, -1)));
        }
        
        // clear the old list so that the list captured into the history action lambda no longer contains references to the selections, allowing them to get GC'd.
        // Make sure to do this only after materializing the newSelections enumerable, as it might refer to `_currentSelections`!
        _currentSelections?.Clear();
        _currentSelections = finalSelections;

        foreach (var selection in _currentSelections) {
            selection.Handler.OnSelected();
        }
        
        OnSelectionsChanged();
    }

    private static int ClickInPlaceIdx;
    
    private Point? _rotationGestureStart;
    private float? _rotationGestureLastAngle;

    private PrefabHelper PrefabHelper => field ??= ToolHandler.ComponentRegistry.AddIfMissing<PrefabHelper>();

    public new ISelectionEditorLayer? Layer {
        get => base.Layer as ISelectionEditorLayer;
        set => base.Layer = value ?? throw new ArgumentNullException(nameof(value));
    }

    public SelectionTool() {
    }

    public override void Init() {
        base.Init();

        ScopedComponentRegistry.Add(_selectionGestureHandler = new SelectRectangleGesture(Input));
    }

    public override void InitHotkeys(HotkeyHandler handler) {
        base.InitHotkeys(handler);

        handler.AddHotkeyFromSettings("selection.moveLeft", "left", CreateMoveHandler(new(-1, 0), precise: false), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveRight", "right", CreateMoveHandler(new(1, 0), precise: false), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveUp", "up", CreateMoveHandler(new(0, -1), precise: false), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveDown", "down", CreateMoveHandler(new(0, 1), precise: false), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveLeftPixel", "ctrl+left", CreateMoveHandler(new(-1, 0), precise: true), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveRightPixel", "ctrl+right", CreateMoveHandler(new(1, 0), precise: true), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveUpPixel", "ctrl+up", CreateMoveHandler(new(0, -1), precise: true), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.moveDownPixel", "ctrl+down", CreateMoveHandler(new(0, 1), precise: true), HotkeyModes.OnHoldSmoothInterval);

        handler.AddHotkeyFromSettings("selection.upsizeLeft", "a", CreateUpsizeHandler(new(1, 0), new(-1, 0)), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.upsizeRight", "d", CreateUpsizeHandler(new(1, 0), new()), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.upsizeTop", "w", CreateUpsizeHandler(new(0, 1), new(0, -1)), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.upsizeBottom", "s", CreateUpsizeHandler(new(0, 1), new()), HotkeyModes.OnHoldSmoothInterval);

        handler.AddHotkeyFromSettings("selection.downsizeLeft", "shift+d", CreateUpsizeHandler(new(-1, 0), new(1, 0)), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.downsizeRight", "shift+a", CreateUpsizeHandler(new(-1, 0), new()), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.downsizeTop", "shift+s", CreateUpsizeHandler(new(0, -1), new(0, 1)), HotkeyModes.OnHoldSmoothInterval);
        handler.AddHotkeyFromSettings("selection.downsizeBottom", "shift+w", CreateUpsizeHandler(new(0, -1), new()), HotkeyModes.OnHoldSmoothInterval);
        
        handler.AddHotkeyFromSettings("selection.selectAll", "ctrl+a", SelectAll);
        handler.AddHotkeyFromSettings("selection.selectAllSimilar", "ctrl+shift+a", SelectAllSimilar);
        
        this.AddSelectionHotkeys(handler);

        handler.AddHotkeyFromSettings("delete", "delete", DeleteSelections);

        handler.AddHotkeyFromSettings("copy", "ctrl+c", CopySelections);
        handler.AddHotkeyFromSettings("paste", "ctrl+v", PasteSelections);
        handler.AddHotkeyFromSettings("cut", "ctrl+x", CutSelections);
        
        handler.AddHotkeyFromSettings(CreatePrefabKeybindName, "alt+c", CreatePrefab);

        History.OnApply += ClearColliderCachesInSelections;
    }

    private void SelectAll() {
        if (EditorState.CurrentRoom is { } room && EditorState.Map is { } map) {
            SetSelections(Layer?.GetSelectionsInRect(map, room, null));
        }
    }
    
    private void SelectAllSimilar() {
        if (_currentSelections is not { Count: > 0})
            return;
        
        if (EditorState.CurrentRoom is { } room) {
            var newSelections = room.GetSelectionsForSimilar(_currentSelections[0].Handler);
            SetSelections(newSelections);
        }
    }

    private void CreatePrefab() {
        if (_currentSelections is not { } selections)
            return;

        if (CopypasteHelper.CopySelections(selections) is not { } copied)
            return;

        if (!PrefabHelper.SelectionsLegal(ValidLayers, copied))
            return;

        var name = "";
        var nameField = Fields.String("")
            .WithNameTranslated("rysy.createPrefab.name")
            .WithTooltipTranslated("rysy.createPrefab.name.tooltip")
            .WithValidator((ctx, newName) => {
                if (string.IsNullOrWhiteSpace(name))
                    return ValidationResult.CantBeNull;
                if (PrefabHelper.CurrentPrefabs.ContainsKey(name))
                    return ValidationResult.PrefabNameNotUnique;
                
                return ValidationResult.Ok;
            });
        var tags = "";
        var tagsField = Fields.List("", Fields.String(""))
            .WithNameTranslated("rysy.createPrefab.tags")
            .WithTooltipTranslated("rysy.createPrefab.tags.tooltip")
            .WithMinElements(0);
        RysyEngine.Scene.AddWindow(new ScriptedWindow("rysy.createPrefab".Translate(), (w) => {
            name = nameField.RenderGuiWithValidation(name, out ValidationResult nameValidationResult)?.ToString() ?? name;
            tags = tagsField.RenderGui(tags)?.ToString() ?? tags;

            ImGui.BeginDisabled(!nameValidationResult.IsOk);
            if (ImGui.Button("Create")) {
                PrefabHelper.RegisterPrefab(new Searchable(name, [], tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()), copied);
                w.RemoveSelf();
            }
            ImGui.EndDisabled();
        }, size: new(300, ImGui.GetTextLineHeightWithSpacing() * 5f + ImGui.GetFrameHeightWithSpacing())));
    }

    private void CutSelections() {
        if (_currentSelections is not { } selections) {
            return;
        }

        CopySelections();
        DeleteSelections();
    }

    private void PasteSelections() {
        if (EditorState.CurrentRoom is null)
            return;

        var selections = CopypasteHelper.PasteSelectionsFromClipboard(ValidLayers, EditorState, History, EditorState.Map, EditorState.CurrentRoom, GetMouseRoomPos(EditorState.Camera, EditorState.CurrentRoom).ToVector2(), out bool pastedRooms, GridSize);
        if (pastedRooms) {
            Layer = EditorLayers.Room;
        }

        if (selections != null) {
            SetSelections(selections);
        }

        Input.Keyboard.ConsumeKeyClick(Microsoft.Xna.Framework.Input.Keys.LeftControl);
        Input.Keyboard.ConsumeKeyClick(Microsoft.Xna.Framework.Input.Keys.RightControl);
    }

    private void CopySelections() {
        CopypasteHelper.CopySelectionsToClipboard(ValidLayers, _currentSelections);
    }

    private Action CreateUpsizeHandler(Point resize, Vector2 move) => () => {
        if (_currentSelections is { } selections) {
            FinalizeStates();
            ResizeSelectionsBy(resize.Mult(GridSize), move * GridSize, selections);
        }
    };

    private Action CreateMoveHandler(Vector2 offset, bool precise) => () => {
        if (_currentSelections is { } selections) {
            FinalizeStates();
            MoveSelectionsBy(null, precise ? offset : offset * GridSize, selections, NineSliceLocation.Middle, simulate: false);
        }
    };

    void ISelectionHotkeyTool.AddNode(Vector2? at) {
        if (_currentSelections is not { } selections) {
            return;
        }

        List<IHistoryAction> actions = [];
        List<Selection> newSelections = [];
        List<Selection> unselected = [];

        foreach (var s in selections) {
            if (unselected.All(x => x.Handler != s.Handler) && s.Handler.TryAddNode(at) is { } res) {
                actions.Add(res.Item1);
                newSelections.Add(new() { Handler = res.Item2 });
                unselected.Add(s);
                unselected.AddRange(selections.Where(x => 
                    s.Handler switch{ NodeSelectionHandler n => n.Entity, var xx => xx.Parent } == 
                    x.Handler switch{ NodeSelectionHandler n => n.Entity, var xx => xx.Parent }));
            }
        }

        if (actions.Count > 0) {
            ClearColliderCachesInSelections();
            History.ApplyNewAction(actions.MergeActions());

            SetSelections([..selections.Except(unselected).Concat(newSelections)]);
        }
    }

    void ISelectionHotkeyTool.SwapDecalLayer() {
        if (_currentSelections is not { } selections) {
            return;
        }
        
        FinalizeStates();
        
        var action = selections
            .Select(s => s.Handler is EntitySelectionHandler { Entity: Decal } handler ? new SwapDecalLayerAction(handler.Entity) : null)
            .MergeActions();
        
        if (action.Actions.Count != 0)
            ClearColliderCachesInSelections();

        History.ApplyNewAction(action);
    }

    void ISelectionHotkeyTool.Flip(bool vertical, bool isArea) {
        if (_currentSelections is not { } selections || EditorState.Map is not { } map) {
            return;
        }

        FinalizeStates();

        MergedAction finalAction;

        var flipActions = selections.SelectWhereNotNull(s =>
            s.Handler is ISelectionFlipHandler flip
                ? vertical ? flip.TryFlipVertical() : flip.TryFlipHorizontal()
                : null).ToList();
        
        if (!isArea) {
            finalAction = flipActions.MergeActions();
        } else {
            // Make sure to get the selection area before flipping any entities...
            var area = RectangleExt.Merge(selections.Select(s =>
                s.Handler.Parent is Entity e ? new Rectangle(e.X, e.Y, e.Width, e.Height) : s.Handler.Rect));

            // But perform final position calculations using the flipped sizes.
            flipActions.ForEach(x => x.Apply(map));
            var moveActions = selections.SelectWhereNotNull(s => {
                var rect = s.Handler.Parent is Entity e ? new Rectangle(e.X, e.Y, e.Width, e.Height) : s.Handler.Rect;
                return s.Handler.MoveBy(
                    vertical
                        ? new Vector2(0f, 2 * area.Y + area.Height - rect.Height - rect.Y * 2)
                        : new Vector2(2 * area.X + area.Width - rect.Width - rect.X * 2, 0f)
                );
            }).ToList();

            flipActions.ForEach(x => x.Undo(map));

            finalAction = flipActions.Concat(moveActions).MergeActions();
        }

        if (finalAction.Actions.Count != 0)
            ClearColliderCachesInSelections();

        History.ApplyNewAction(finalAction);
    }

    void ISelectionHotkeyTool.Rotate(RotationDirection dir) {
        if (_currentSelections is not { } selections) {
            return;
        }

        FinalizeStates();
        var action = selections.Select(s => s.Handler is ISelectionFlipHandler flip ? flip.TryRotate(dir) : null).MergeActions();
        if (action.Actions.Count != 0)
            ClearColliderCachesInSelections();

        History.ApplyNewAction(action);
    }

    private void MoveSelectionsBy(Room? room, Vector2 offset, List<Selection> selections, NineSliceLocation grabbed, bool simulate) {
        History.UndoSimulations();
        var action = GetMoveSelectionsByAction(room, offset, selections, grabbed);

        if (simulate) {
            History.ApplyNewSimulation(action);
        } else {
            History.ApplyNewAction(action);
        }
        
        ClearColliderCachesInSelections();
    }

    private void ResizeSelectionsBy(Point resize, Vector2 move, List<Selection> selections) {
        var actions = selections.Select(s => s.Handler.TryResize(resize));
        if (move != default) {
            actions = actions.Concat(selections.Select(s => s.Handler.MoveBy(move)));
        }

        var merged = actions.MergeActions();

        if (merged.Actions.Count != 0) {
            ClearColliderCachesInSelections();
        }

        History.ApplyNewAction(merged);
    }

    private IHistoryAction GetMoveSelectionsByAction(Room? room, Vector2 offset, List<Selection> selections,
        NineSliceLocation grabbed) {

        if (_cloneSelectionsBeforeMoving) {
            return selections.Select(s => s.Handler.AltDrag(room ?? EditorState.CurrentRoom!, offset)).MergeActions();
        }
        
        return selections.Select(s => GetMoveAction(s.Handler, offset, grabbed)).MergeActions();
    }

    private IHistoryAction? GetMoveAction(ISelectionHandler handler, Vector2 offset, NineSliceLocation grabbed) {
        return handler.GetMoveOrResizeAction(offset, grabbed);
    }

    public void DeleteSelections() {
        if (_currentSelections is { } selections) {
            var action = selections.Select(s => s.Handler.DeleteSelf()).MergeActions();
            Deselect();
            ClearColliderCachesInSelections();

            History.ApplyNewAction(action);
        }
    }

    private void ClearColliderCachesInSelections() => _currentSelections?.ForEach(s => s.Handler.ClearCollideCache());

    public void Deselect() {
        SetSelections(null);
    }

    public void Deselect(ISelectionHandler handler) {
        if (_currentSelections is null)
            return;

        SetSelections(_currentSelections.Where(s => s.Handler != handler));
    }

    public override IReadOnlyList<IEditorLayer> ValidLayers /*{ get; } = [
        EditorLayers.Entities, EditorLayers.Triggers,
        EditorLayers.FgDecals, EditorLayers.BgDecals,
        EditorLayers.Fg, EditorLayers.Bg,
        EditorLayers.Room,
        EditorLayers.All, EditorLayers.CustomLayer
    ];*/ => ToolHandler.ComponentRegistry.GetAll<ISelectionEditorLayer>();


    public override Cache<IReadOnlyList<object>> GetMaterials(IEditorLayer layer) => Cache<IReadOnlyList<object>>.CreateUnchanging([]);

    public override string? SerializeMaterial(IEditorLayer layer, object? material) {
        return null;
    }

    public override object? DeserializeMaterial(IEditorLayer layer, string serializableMaterial) {
        return null;
    }

    public override void Render(Camera camera, Room room) {
        if (Layer is RoomLayer)
            return;

        DoRender(camera, room);

        SelectionContextWindowRegistry.Render(this, room);
    }

    public override void RenderOverlay() {
        if (Layer != EditorLayers.Room)
            return;

        Gfx.EndBatch();
        Gfx.BeginBatch(EditorState.Camera!);

        var room = EditorState.CurrentRoom;
        if (Layer is RoomLayer)
            room ??= EditorState.Map?.Rooms.FirstOrDefault();
        
        DoRender(EditorState.Camera, room);
    }

    private int GetSideGrabLeniency(Camera camera) => (int) (1f / camera.Scale * 6f).AtLeast(1);

    /// <summary>
    /// Adjusts the grabbed location so that we don't try to resize a selection in a unsupported direction.
    /// </summary>
    private static NineSliceLocation AdjustGrabLocBasedOnResizable(NineSliceLocation grabbed, ISelectionHandler handler) {
        if (grabbed == NineSliceLocation.Middle)
            return grabbed;

        var resizableX = handler.ResizableX;
        var resizableY = handler.ResizableY;

        if (grabbed is NineSliceLocation.TopLeft) {
            if (!resizableX)
                grabbed = NineSliceLocation.TopMiddle;
            else if (!resizableY)
                grabbed = NineSliceLocation.Left;
        }
        if (grabbed is NineSliceLocation.TopRight) {
            if (!resizableX)
                grabbed = NineSliceLocation.TopMiddle;
            else if (!resizableY)
                grabbed = NineSliceLocation.Right;
        }

        if (grabbed is NineSliceLocation.BottomLeft) {
            if (!resizableX)
                grabbed = NineSliceLocation.BottomMiddle;
            else if (!resizableY)
                grabbed = NineSliceLocation.Left;
        }
        if (grabbed is NineSliceLocation.BottomRight) {
            if (!resizableX)
                grabbed = NineSliceLocation.BottomMiddle;
            else if (!resizableY)
                grabbed = NineSliceLocation.Right;
        }

        if (grabbed is NineSliceLocation.BottomLeft or NineSliceLocation.BottomRight && !resizableX) {
            grabbed = NineSliceLocation.BottomMiddle;
        }

        if (grabbed is NineSliceLocation.Left or NineSliceLocation.Right && !resizableX) {
            return NineSliceLocation.Middle;
        }

        if (grabbed is NineSliceLocation.TopMiddle or NineSliceLocation.BottomMiddle && !resizableY) {
            return NineSliceLocation.Middle;
        }

        return grabbed;
    }

    private Selection? GetSelectionToBeSelectedOnClick(List<Selection> selections) {
        if (selections.Count <= 0) {
            ClickInPlaceIdx = 0;
            return null;
        }
        
        int startIdx = ClickInPlaceIdx % selections.Count;
        selections = selections.Skip(startIdx).Concat(selections.Take(startIdx)).ToList();

        var exceptCurrent = selections.Except(_currentSelections ?? []).ToList();
        if (exceptCurrent.Count > 0) {
            selections = exceptCurrent;
        }
        
        var exceptTiles = selections.Where(s => s.Handler is not TileSelectionHandler).ToList();
        if (exceptTiles.Count > 0) 
            selections = exceptTiles;
        
        return selections[0];
    }

    private bool _hadSelectionsUnderCursorLastFrame;

    private void DoRender(Camera camera, Room? room) {
        if (EditorState.Map is not { } map)
            return;
        if (_currentSelections is not { Count: > 0 }) {
            // If we're in room selection mode, always select the current room if there are no other selections
            // We do this here instead of Update, as Update is not called when hovering over imgui elements
            if (Layer is RoomLayer && EditorState.CurrentRoom is { } currentRoom) {
                AddSelection(new(currentRoom.GetSelectionHandler()));
            }
        }

        var mousePos = GetMouseRoomPos(camera, room);
        var imguiWantsMouse = ImGuiManager.WantCaptureMouse || ImGui.IsAnyItemHovered();

        var selectionsUnderCursor = 
            Layer?.GetSelectionsInRect(map, room, _selectionGestureHandler.CurrentRectangle ?? new(mousePos.X, mousePos.Y, 1, 1)
                /*,EditorLayers.ToolLayerToEnum(Layer, _customLayer)*/) ?? [];

        selectionsUnderCursor = GetSortedSelections(selectionsUnderCursor.Where(s => s.Handler is not TileSelectionHandler));

        _hadSelectionsUnderCursorLastFrame = selectionsUnderCursor.Count > 0;

        // If you alt-click and start dragging an unselected entity, you immediately select that entity and start alt-dragging it.
        var canStartQuickAltDrag = Input.Mouse.Left.Clicked() && Input.Keyboard.Alt();
        
        Selection? selectionToBeSelectedOnClick = (!_selectionGestureHandler.Started || canStartQuickAltDrag) && _state == States.Idle
                ? GetSelectionToBeSelectedOnClick(selectionsUnderCursor)
                : null;
        
        if (_currentSelections is { } selections) {
            foreach (var selection in selections) {
                if (!imguiWantsMouse && (_state != States.Idle || selection.Check(mousePos.X, mousePos.Y))) {
                    _hadSelectionsUnderCursorLastFrame = true;
                    if (selectionToBeSelectedOnClick is {})
                        selection.Render(Color.Red);
                    else
                        _selectionsToHighlight.Add(selection);

                    switch (_state)
                    {
                        case States.Idle:
                        {
                            var r = selection.Handler.Rect;
                            var cursorType =
                                AdjustGrabLocBasedOnResizable(r.GetLocationInRect(mousePos, GetSideGrabLeniency(camera)) ?? NineSliceLocation.Middle, selection.Handler)
                                    .ToMouseCursor();
                            ImGui.SetMouseCursor(cursorType);
                            break;
                        }
                        case States.MoveOrResizeGesture:
                        {
                            ImGui.SetMouseCursor(_moveGestureGrabbedLocation.ToMouseCursor());
                            break;
                        }
                    }
                } else {
                    selection.Render(Color.Red);
                }
            }
        }
        
        if (_state == States.Idle && !imguiWantsMouse) {
            HandleHoveredSelections(this, room, selectionsUnderCursor, _currentSelections, Input, middleClick: true);

            if (selectionToBeSelectedOnClick is {} s) {
                if (canStartQuickAltDrag) {
                    // Shortcut: Start alt-dragging the selection below the cursor immediately.
                    SetSelections([ s ]);
                    SwitchToMoveOrResizeGestureState(camera, room, s);
                    _cloneSelectionsBeforeMoving = true;
                    _selectionGestureHandler.CancelGesture();
                }
                            
                var isToBeSelectedAlreadySelected = _currentSelections?.Contains(s) ?? false;
                var color = isToBeSelectedAlreadySelected ? Color.Gold : Color.Pink;
                s.Render(color);
                if (s.Handler is EntitySelectionHandler { Entity: Trigger trigger } && room is not null) {
                    var ctx = SpriteRenderCtx.Default().DrawImGuiToBackground() with { Camera = camera, CameraOffset = room.Pos };
                    trigger.GetTextSprite(color, Color.Black).Render(ctx);
                }
            } else {
                foreach (var s2 in selectionsUnderCursor) {
                    s2.Render(Color.Pink);
                }
            }
        }

        if (_selectionsToHighlight is { Count: > 0 }) {
            foreach (var selection in _selectionsToHighlight) {
                selection.Render(Color.Gold);
            }
            
            _selectionsToHighlight.Clear();
        }

        if (_rotationGestureStart is { } rotStart) {
            var ctx = SpriteRenderCtx.Default();
            ISprite.Circle(rotStart.ToVector2(), 8, Color.Gray, 32, thickness: 0.5f).Render(ctx);
            ISprite.Circle(rotStart.ToVector2(), 1, Color.Gold, 8).Render(ctx);
            (ISprite.Line(rotStart.ToVector2(), mousePos.ToVector2(), Color.Gold) with {
                Thickness = 0.25f,
            }).Render(ctx);
        }
        
        if (_selectionGestureHandler.CurrentRectangle is { } rect) {
            DrawSelectionRect(camera, rect);
        }
    }

    internal static void HandleHoveredSelections(Tool tool, Room? room, List<Selection>? selectionsUnderCursor,
        IEnumerable<Selection>? selected = null, Input? input = null, bool middleClick = false) {
        input ??= Input.Global;
        
        var canRightClick = input.Mouse.RightClickedInPlace();

        if (!canRightClick && !middleClick)
            return;

        if (selectionsUnderCursor is not { Count: > 0 }) {
            return;
        }

        var firstSelection = selectionsUnderCursor[0];
        if (firstSelection.Handler is TileSelectionHandler) {
            canRightClick = false;
        }

        if (canRightClick && selected is { }) {
            // if we're hovering over an active selection, right clicking will select that instead,
            // let's not right click a unselected item in this case
            foreach (var curr in selected) {
                if (selectionsUnderCursor.Any(x => x.Handler == curr.Handler)) {
                    canRightClick = false;
                    break;
                }
            }
        }

        // allow right clicking a un-selected item
        if (canRightClick) {
            firstSelection.Handler.OnRightClicked(tool.EditorState, [firstSelection]);
        }

        if (input.Mouse.Middle.Clicked() && tool.ToolHandler.GetTool<PlacementTool>() is {} placementTool) {
            var targetLayer = firstSelection.Handler.Layer;
            if (placementTool.ValidLayers.Contains(targetLayer)) {
                input.Mouse.ConsumeMiddle();
                tool.ToolHandler.SetTool<PlacementTool>();
                placementTool.Layer = targetLayer;
                placementTool.OnMiddleClick();
            }
        }
    }

    private Rectangle CreateMousePosRect(Camera camera, Room room, out Point mouseRoomPos) {
        mouseRoomPos = GetMouseRoomPos(camera, room);
        return new Rectangle(mouseRoomPos.X, mouseRoomPos.Y, 1, 1);
    }

    private void FinalizeStates() {
        History.UndoSimulations();

        if (_state == States.MoveOrResizeGesture) {
            FinalizeMove(EditorState.Camera, EditorState.CurrentRoom);
        }
    }

    private void SwitchToMoveOrResizeGestureState(Camera camera, Room? room, Selection primarySelection) {
        var mouseRoomPos = GetMouseRoomPos(camera, room);
        
        _moveGestureStart = mouseRoomPos;
        _state = States.MoveOrResizeGesture;
        _moveGestureGrabbedLocation = primarySelection.Handler.Rect.GetLocationInRect(mouseRoomPos, GetSideGrabLeniency(camera)) ?? NineSliceLocation.Middle;
        _moveGestureGrabbedLocation = AdjustGrabLocBasedOnResizable(_moveGestureGrabbedLocation, primarySelection.Handler);
        _moveGestureHasMovedAtAll = false;
        _cloneSelectionsBeforeMoving = false;
    }

    public override void Update(Camera camera, Room? room) {
        if (Layer is RoomLayer)
            room ??= EditorState.Map?.Rooms.FirstOrDefault();
        
        if (_currentSelections is { } selections) {
            var mouseRoomPos = GetMouseRoomPos(camera, room);
            var mouseRect = new Rectangle(mouseRoomPos.X, mouseRoomPos.Y, 1, 1);
            if (Input.Mouse.Left.Clicked()) {
                foreach (var selection in selections) {
                    if (selection.Check(mouseRect)) {
                        SwitchToMoveOrResizeGestureState(camera, room, selection);
                        break;
                    }
                }
            }

            if (Input.Mouse.RightClickedInPlace()) {
                foreach (var selection in selections) {
                    if (selection.Check(mouseRect)) {
                        selection.Handler.OnRightClicked(EditorState, selections);
                        break;
                    }
                }
            }
        }

        switch (_state) {
            case States.Idle:
                UpdateDragGesture(camera, room);
                break;
            case States.MoveOrResizeGesture:
                UpdateMoveGesture(camera, room);
                break;
            case States.RotationGesture:
                UpdateRotationGesture(camera, room);
                break;
            default:
                break;
        }
    }

    public override void CancelInteraction() {
        base.CancelInteraction();

        EndMoveGesture(false, null, null);
        _selectionGestureHandler.CancelGesture();
        Deselect();
    }

    public override bool AllowSwappingRooms => Layer != EditorLayers.Room && !_hadSelectionsUnderCursorLastFrame;

    private IHistoryAction? GetPreciseRotationAction(float realAngle) {
        if (_currentSelections is null)
            return null;

        var actions = new List<IHistoryAction>();
        foreach (var s in _currentSelections) {
            if (s.Handler is ISelectionPreciseRotationHandler rotationHandler) {
                if (rotationHandler.TryPreciseRotate(realAngle, _rotationGestureStart!.Value.ToVector2()) is { } act) {
                    actions.Add(act);
                }
                s.Handler.ClearCollideCache();
            }
        }

        return actions.MergeActions();
    }

    private void EndRotationGesture(Camera camera, Room room, float angle) {
        if (_currentSelections is null) {
            return;
        }
        
        History.UndoSimulations();
        
        if (Input.Mouse.LeftDoubleClicked() && angle == 0f) {
            Point mousePos = GetMouseRoomPos(camera, room);
            SelectWithin(room, new Rectangle(mousePos.X, mousePos.Y, 1, 1));
        } else {
            if (angle != 0f)
                History.ApplyNewAction(GetPreciseRotationAction(angle));
            ClearColliderCachesInSelections();
        }
        
        _rotationGestureStart = null;
    }

    private void UpdateRotationGesture(Camera camera, Room? room) {
        if (room is null)
            return;
        
        if (_currentSelections is null) {
            _state = States.Idle;
            EndRotationGesture(camera, room, 0f);
            return;
        }

        if (_rotationGestureStart is null) {
            CreateMousePosRect(camera, room, out var start);
            _rotationGestureStart = start;
            _rotationGestureLastAngle = null;
        }

        CreateMousePosRect(camera, room, out var currentPos);
        var angle = VectorExt.Angle(_rotationGestureStart.Value.ToVector2(), currentPos.ToVector2());
        var realAngle = angle;
        if (_rotationGestureLastAngle is null) {
            _rotationGestureLastAngle = angle;
            angle = 0f;
        } else {
            (angle, _rotationGestureLastAngle) = (angle - _rotationGestureLastAngle.Value, angle);
        }

        if (!Input.Keyboard.Shift() || _currentSelections is null) {
            EndRotationGesture(camera, room, angle);
            _state = States.MoveOrResizeGesture;
            return;
        }

        switch (Input.Mouse.Left) {
            case MouseInputState.Held: {
                History.UndoSimulations();
                History.ApplyNewSimulation(GetPreciseRotationAction(realAngle));

                break;
            }
            case MouseInputState.Released: {
                EndRotationGesture(camera, room, realAngle);
                _state = States.Idle;

                break;
            }
        }
    }

    private void FinalizeMove(Camera camera, Room? room) {
        if (_currentSelections is { } selections && _moveGestureStart is { } start) {
            Point mousePos = GetMouseRoomPos(camera, room);
            Vector2 delta = _moveGestureFinalDelta;

            if (delta.LengthSquared() <= 0) {
                // If you just clicked in place, then act as if you wanted to simply change your selection, instead of moving
                SelectWithin(room, new Rectangle(mousePos.X, mousePos.Y, 1, 1));
            } else {
                MoveSelectionsBy(room, delta, selections, _moveGestureGrabbedLocation, simulate: false);
            }

            _moveGestureStart = mousePos;
            _moveGestureFinalDelta = default;
            _cloneSelectionsBeforeMoving = false;
            _moveGestureHasMovedAtAll = false;
        }
    }
    
    private void EndMoveGesture(bool simulate, Camera? camera, Room? room) {
        if (_state != States.MoveOrResizeGesture)
            return;

        History.UndoSimulations();

        if (simulate && room is {} && camera is {}) {
            FinalizeMove(camera, room);
        }
        
        _moveGestureStart = null;
        _moveGestureLastMousePos = null;
        _moveGestureFinalDelta = Vector2.Zero;
        _state = States.Idle;
        _moveGestureGrabbedLocation = NineSliceLocation.Middle;
    }

    private void UpdateMoveGesture(Camera camera, Room? room) {
        var left = Input.Mouse.Left;

        if (Input.Keyboard.Shift()) {
            EndMoveGesture(false, camera, room);
            _state = States.RotationGesture;
            return;
        }

        switch (left) {
            case MouseInputState.Released: {
                EndMoveGesture(true, camera, room);
                break;
            }
            case MouseInputState.Held: {
                if (_currentSelections is { } selections && _moveGestureStart is { } start) {
                    var mousePos = GetMouseRoomPos(camera, room);
                    _moveGestureLastMousePos ??= mousePos;

                    Vector2 delta = CalculateMovementDelta(_moveGestureLastMousePos!.Value, mousePos);

                    if (delta.LengthSquared() != 0) {
                        // Alt-drag: Copy selections before moving.
                        // We check for this only when the selection gets moved for the first time in a gesture.
                        if (!_moveGestureHasMovedAtAll && Input.Keyboard.Alt()) {
                            _cloneSelectionsBeforeMoving = true;
                        }
                        
                        _moveGestureHasMovedAtAll = true;
                        _moveGestureLastMousePos += delta.ToPoint();
                        _moveGestureFinalDelta += delta;
                        MoveSelectionsBy(room, _moveGestureFinalDelta, selections, _moveGestureGrabbedLocation, simulate: true);
                    }
                }
                break;
            }
            case MouseInputState.Clicked:
                break;
            default:
                break;
        }
    }

    private Vector2 CalculateMovementDelta(Point start, Point mousePos) {
        var delta = (mousePos - start).ToVector2();
        delta = SnapToGridIfNeeded(delta);

        return delta;
    }

    private Vector2 SnapToGridIfNeeded(Vector2 pos) {
        if (!Input.Keyboard.Ctrl() || !(Layer?.SupportsPreciseMoveMode ?? false)) {
            var gridSize = GridSize;
            pos = pos.GridPosRound(gridSize).ToVector2() * gridSize;
        }

        return pos;
    }

    private void UpdateDragGesture(Camera camera, Room? room) {
        if (_selectionGestureHandler.Update((p) => GetMouseRoomPos(camera, room, p)) is { } rect) {
            SelectWithin(room, rect);
        }
    }
    
    private List<Selection> GetSortedSelections(IEnumerable<Selection> selections)
        => selections
            //.OrderBy(s => s.Handler.Parent is IDepth d ? d.Depth : int.MinValue)
            .OrderBy(s => s.Handler.Rect.Area())
            .ToList();

    private void SelectWithin(Room? room, Rectangle rect) {
        if (EditorState.Map is null)
            return;

        var selections = Layer?.GetSelectionsInRect(EditorState.Map, room, rect) ?? [];
        selections = GetSortedSelections(selections);
        
        List<Selection>? finalSelections = null;

        if (rect.Width <= 1 && rect.Height <= 1 && selections.Count > 0) {
            // you just clicked in place, select only 1 selection
            if (selections.Count > 1) {
                if (selections.Where(s => s.Handler is not TileSelectionHandler).ToList()
                    is { Count: > 0 } exceptTiles)
                    selections = exceptTiles;
                var toSelect = GetSelectionToBeSelectedOnClick(selections)!.Value;
                ClickInPlaceIdx = (selections.FindIndex(s =>
                    s.Equals(toSelect)) + 1) % selections.Count;

                finalSelections = [ toSelect ];
            } else if (_currentSelections?.Count > 0 && Input.Mouse.LeftDoubleClicked()) {
                // if you double clicked in place, select all similar entities/decals
                var handler = selections[0].Handler;
                finalSelections = Input.Keyboard.Shift() 
                    ? room!.GetSelectionsForSimilar(handler)!
                    : room!.GetSelectionsForSameType(handler)!;
                ClickInPlaceIdx = 0;
            }

        }

        if (finalSelections == null) {
            finalSelections = selections;
            ClickInPlaceIdx = 0;
        }

        if (Input.Keyboard.Shift() && _currentSelections is { }) {
            // Add new selections
            foreach (var h in _currentSelections.SelectWhereNotNull(s => s.Handler as TileSelectionHandler))
                h.MergeWith(rect, exclude: false);

            SetSelections(_currentSelections.Concat(finalSelections));
        } else if (Input.Keyboard.Ctrl() && _currentSelections is { }) {
            // Remove existing selections
            var newSelections = _currentSelections.Except(finalSelections, new HandlerParentEqualityComparer());

            // tile selections are unique - they need to remain in the selection list, and we need to call MergeWith
            foreach (var tileSelection in _currentSelections.Where(s => s.Handler is TileSelectionHandler)) {
                if (tileSelection is { Handler: TileSelectionHandler tileHandler }) {
                    tileHandler.MergeWith(rect, exclude: true);

                    newSelections = newSelections.Append(tileSelection);
                }
            }

            SetSelections(newSelections);
        } else {
            SetSelections(finalSelections);
        }
    }

    private void OnSelectionsChanged() {
        if (_currentSelections is [{ Handler: RoomSelectionHandler roomSelection }]) {
            // you only selected 1 room, let's swap to that room as well
            EditorState.CurrentRoom = roomSelection.Room;
        }
    }

    public void AddSelection(Selection selection) {
        SetSelections(_currentSelections?.Append(selection) ?? [ selection ]);
    }

    private struct HandlerParentEqualityComparer : IEqualityComparer<Selection> {
        public bool Equals(Selection x, Selection y) {
            return x.Handler.Parent == y.Handler.Parent;
        }

        public int GetHashCode(Selection obj) {
            return obj.Handler.Parent.GetHashCode();
        }
    }

    public override void RenderMaterialList(Vector2 size, out bool showSearchBar) {
        showSearchBar = false;

        Layer?.RenderCustomMaterialListStart();

        ImGui.TextUnformatted("Selections");
        if (_currentSelections is [_, ..] && ImGuiManager.TranslatedButton("rysy.createPrefab")) {
            CreatePrefab();
        }

        if (!ImGui.BeginTable("Selections", 3, ImGuiManager.TableFlags)) {
            return;
        }

        var textBaseWidth = ImGui.CalcTextSize("m").X;

        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthFixed, textBaseWidth * 30f);
        ImGui.TableSetupColumn("Deselect", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Edit", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableHeadersRow();

        if (_currentSelections is { })
            foreach (var selection in _currentSelections) {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();

                switch (selection.Handler) {
                    case EntitySelectionHandler entity:
                        ImGui.TextUnformatted(entity.Entity.Name);
                        break;
                    case NodeSelectionHandler node:
                        ImGui.TextUnformatted(Interpolator.TempU8($"{node.Entity.Name}[{node.NodeIdx}]"));
                        break;
                    case RoomSelectionHandler room:
                        ImGui.TextUnformatted(room.Room.Name);
                        break;
                    case TileSelectionHandler tiles:
                        ImGui.TextUnformatted(tiles.Layer.LocalizedName);
                        break;
                }
                HighlightIfHovered(_selectionsToHighlight, selection);
                ImGui.TableNextColumn();

                ImGuiManager.PushNullStyle();
                if (RysyEngine.Scene is EditorScene && ImGui.Selectable(Interpolator.TempU8($"Deselect##{selection.GetHashCode()}"))) {
                    DeselectOnEndOfFrame(selection);
                }
                HighlightIfHovered(_selectionsToHighlight, selection);
                ImGui.TableNextColumn();

                if (RysyEngine.Scene is EditorScene && ImGui.Selectable(Interpolator.TempU8($"Edit##{selection.GetHashCode()}"))) {
                    RightClickOnEndOfFrame(selection);
                }
                HighlightIfHovered(_selectionsToHighlight, selection);

                ImGuiManager.PopNullStyle();

                static void HighlightIfHovered(List<Selection> into, Selection selection) {
                    if (ImGui.IsItemHovered()) {
                        into.Add(selection);
                    }
                }
            }

        ImGui.EndTable();
    }

    private void DeselectOnEndOfFrame(Selection selection) {
        RysyState.OnEndOfThisFrame += () => Deselect(selection.Handler);
    }

    private void RightClickOnEndOfFrame(Selection selection) {
        RysyState.OnEndOfThisFrame += () => selection.Handler.OnRightClicked(EditorState, [selection]);
    }
}
