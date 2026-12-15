using KeraLua;
using Rysy.Graphics;
using Rysy.Helpers;
using Rysy.Selections;
using System.Text.Json.Serialization;

namespace Rysy.LuaSupport;

public class LonnEntity : Entity, IHasLonnPlugin {
    private ListenableDictionaryRef<string, RegisteredLonnPlaceable> _lonnPluginRef;
    
    ListenableDictionaryRef<string, RegisteredLonnPlaceable> IHasLonnPlugin.LonnPluginRef { 
        get => _lonnPluginRef;
        set => _lonnPluginRef = value;
    }

    internal List<ISprite>? CachedSprites;
    internal Dictionary<Node, (List<ISprite> Sprites, bool IsFromMainEntity)>? CachedNodeSprites;
    private (ISelectionCollider?, ISelectionCollider?[])? _cachedSelections;
    private bool? _canMakeFastTemplate;
    
    private void ClearInternalCache() {
        CachedSprites = null;
        CachedNodeSprites?.Clear();
        CachedNodeSprites = null;
        _cachedSelections = null;
        _canMakeFastTemplate = null;
    }
    
    [JsonIgnore]
    public LonnEntityPlugin? Plugin {
        get {
            var exists = _lonnPluginRef.TryGetValue(out var info, out var changed);

            if (changed) {
                ClearInternalCache();
                ClearRoomRenderCache();
            }
            
            return exists ? info!.LonnEntityPlugin : null;
        }
    }

    [JsonIgnore]
    public override int Depth => Plugin?.GetDepth(Room, this) ?? 0;

    public override IEnumerable<ISprite> GetNodePathSprites() {
        var pl = Plugin;
        if (pl is null)
            return base.GetNodePathSprites();
        
        return pl.GetNodePathSprites(this);
    }

    private (List<ISprite> Sprites, bool IsFromMainEntity) GetNodeSpritesImpl(int nodeIndex) {
        if (Plugin is null)
            return (base.GetNodeSprites(nodeIndex).ToList(), false);
        
        var node = Nodes[nodeIndex];
        var i = nodeIndex + 1;
        
        CachedNodeSprites ??= new();

        if (CachedNodeSprites.TryGetValue(node, out var cached)) {
            return cached;
        }

        using var roomWrapper = Room.RentTrackingLuaWrapper();

        List<ISprite> sprites;
        var pl = Plugin;
        var lua = pl.LuaCtx.Lua;
        var isFromMainEntity = false;

        using (pl.PushToStack()) {
            if (pl.HasGetNodeSprite) {
                lua.GetTable(Plugin.StackLoc, "nodeSprite"u8);

                sprites = lua.PCallFunction(roomWrapper, this, node, i, SpritesFromLonn) ?? [];
            } else if (pl.GetNodeTexture?.Invoke(roomWrapper, this, node, i) is { } texturePath) {
                var offset = pl.NodeOffset?.Invoke(roomWrapper, this, node, i);
                sprites = [
                    ISprite.FromTexture(node.Pos + (offset ?? Vector2.Zero), texturePath) with {
                        Origin = offset is { } ? Vector2.Zero : pl.NodeJustification(roomWrapper, this, node, i), 
                        Color = pl.NodeColor(roomWrapper, this, node, i), 
                        Scale = pl.NodeScale(roomWrapper, this, node, i), 
                        Rotation = pl.NodeRotation(roomWrapper, this, node, i),
                    }
                ];
            } else if (pl.NodeRectangle?.Invoke(roomWrapper, this, node, i) is { } nodeRect) {
                var borderColor = pl.BothNodeColors
                    ? pl.NodeBorderColor(roomWrapper, this, node, i)
                    : pl.NodeColor(roomWrapper, this, node, i);
                var fillColor = pl.BothNodeColors
                    ? pl.NodeFillColor(roomWrapper, this, node, i)
                    : pl.NodeColor(roomWrapper, this, node, i);

                sprites = [ISprite.OutlinedRect(nodeRect, fillColor, borderColor)];
            } else {
                isFromMainEntity = true;
                var oldPos = Pos;
                SilentSetPos(node);

                try {
                    sprites = GetSpritesUncached(roomWrapper).Select(s => s.WithMultipliedAlpha(NodeSpriteAlpha)).ToList();
                } finally {
                    SilentSetPos(oldPos);
                }
            }
        }

        if (Plugin.NodeDepth?.Invoke(roomWrapper, this, node, i) is { } nodeDepth) {
            foreach (var s in sprites) {
                s.Depth ??= nodeDepth;
            }
        }

        if (!roomWrapper.Used)
            CachedNodeSprites[Nodes[nodeIndex]] = (sprites, isFromMainEntity);
        
        return (sprites, isFromMainEntity);
    }

    public override IEnumerable<ISprite> GetNodeSprites(int nodeIndex) {
        return GetNodeSpritesImpl(nodeIndex).Sprites;
    }

    public override IEnumerable<ISprite> GetAllNodeSprites() {
        if (Plugin is null)
            return [];

        string visibility;
        using (Plugin.PushToStack())
            visibility = Plugin.GetNodeVisibility(this);

        var visible = visibility switch {
            "always" => true,
            "selected" => true, //pl.HasGetNodeSprite ? Selected : true,
            var other => false,
        };

        if (!visible) {
            return [];
        }

        return base.GetAllNodeSprites();
    }

    public override IEnumerable<ISprite> GetSprites() {
        if (CachedSprites is { } cached)
            return cached;

        using var roomWrapper = Room.RentTrackingLuaWrapper();
        var sprites = GetSpritesUncached(roomWrapper);
        if (!roomWrapper.Used)
            CachedSprites = sprites;

        return sprites;
    }

    private List<ISprite> GetSpritesUncached(RoomTrackingLuaWrapper roomWrapper) {
        if (Plugin is null)
            return [];

        using (Plugin.PushToStack())
            return _GetSprites(roomWrapper);
    }
    
    private (ISelectionCollider? Main, ISelectionCollider?[] Nodes)? GetSelectionHandlersFromSelectionFunc() {
        if (Plugin is null || !Plugin.HasSelectionFunction) {
            return default;
        }

        if (_cachedSelections is { }) {
            return _cachedSelections;
        }

        using (Plugin.PushToStack()) {
            var lua = Plugin.LuaCtx.Lua;
            var type = lua.GetTable(Plugin.StackLoc, "selection"u8);

            if (type != LuaType.Function) {
                lua.Pop(1);
                _cachedSelections = default;
            } else {
                _cachedSelections = lua.PCallFunction(Room, this, (lua, top) => {
                    var main = lua.ToRectangle(top - 1);
                    var nodes = new ISelectionCollider?[Nodes.Count];
                
                    if (lua.Type(top) == LuaType.Table) {
                        lua.IPairs((lua, index, valueLocation) => {
                            if (index - 1 < nodes.Length) {
                                nodes[index - 1] = ISelectionCollider.FromRect(lua.ToRectangle(valueLocation));
                            }
                        }, top);
                    }

                    lua.Pop(1);
                
                    return (ISelectionCollider.FromRect(main), nodes);
                }, results: 2);
            }
        }

        return _cachedSelections;
    }

    public override ISelectionCollider GetMainSelection() {
        try {
            if (Plugin is null)
                return base.GetMainSelection();
            
            //selection(room, entity):rectangle, table of rectangles
            if (GetSelectionHandlersFromSelectionFunc() is { Main: { } main }) {
                return main;
            }

            if (Plugin?.GetRectangle is { } rectFunc) {
                var rectangle = rectFunc(Room, this);
                return ISelectionCollider.FromRect(rectangle);
            }
        } catch(Exception ex) {
            Logger.Error(ex, $"Failed to get selection for: {ToJson()}");
        }


        return base.GetMainSelection();
    }
    
    public override ISelectionCollider GetNodeSelection(int nodeIndex) {
        try {
            if (Plugin is null)
                return base.GetNodeSelection(nodeIndex);
            
            // 1. Call entity.selection if exists
            if (GetSelectionHandlersFromSelectionFunc() is {} selections) {
                return selections.Nodes[nodeIndex] ?? ISelectionCollider.FromRect(0, 0, 0, 0);
            }

            var node = Nodes[nodeIndex];

            // 2. Use nodeRectangle if entity.rectangle exists or it has both width and height.
            if (Plugin.GetRectangle is { } || (Width != 0 && Height != 0)) {
                if (Plugin.NodeRectangle?.Invoke(Room, this, node, nodeIndex + 1) is { } nodeRect) {
                    return ISelectionCollider.FromRect(nodeRect);
                }
            }

            // 3. Fall back to sprites
            if (GetNodeSpritesImpl(nodeIndex) is { Sprites: [var firstSprite, ..], IsFromMainEntity: var isFromMainEntity }) {
                // If the sprites came from the main entity and not a node-based function, we instead try to get the rectangle from the main entity and offset it:
                if (isFromMainEntity) {
                    if (Plugin.GetRectangle is { }) {
                        var nodeRectangle = Plugin.GetRectangle(Room, this);
                        nodeRectangle.X += (int)(node.X - X);
                        nodeRectangle.Y += (int)(node.Y - Y);

                        return ISelectionCollider.FromRect(nodeRectangle);
                    }

                    if (Width != 0 && Height != 0) {
                        return ISelectionCollider.FromRect(node.X, node.Y, Width, Height);
                    }
                }

                return firstSprite.GetCollider();
            }

            // 4. If no sprites exist, return missing selection
            return ISelectionCollider.FromRect(0, 0, 0, 0);
        } catch (Exception ex) {
            Logger.Error(ex, $"Failed to get node {nodeIndex} selection for: {ToJson()}");
        }

        return base.GetNodeSelection(nodeIndex);
    }

    public override Range NodeLimits
    {
        get {
            try {
                return Plugin?.GetNodeLimits(Room, this) ?? base.NodeLimits;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get nodeLimits for: {ToJson()}");
                return base.NodeLimits;
            }
        }
    }

    public override int InitialNodeCount
    {
        get {
            try {
                return Plugin?.NodeInitialCount?.Invoke(Room, this) ?? base.InitialNodeCount;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get nodeInitialCount for: {ToJson()}");
                return base.InitialNodeCount;
            }
        }
    }

    public override Point MinimumSize {
        get {
            try {
                return Plugin?.GetMinimumSize?.Invoke(Room, this) ?? base.MinimumSize;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get minimumSize for: {ToJson()}");
                return base.MinimumSize;
            }
        }
    }
    
    public override Point RecommendedMinimumSize {
        get {
            try {
                return Plugin?.GetWarnBelowSize?.Invoke(Room, this) ?? base.RecommendedMinimumSize;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get warnBelowSize for: {ToJson()}");
                return base.RecommendedMinimumSize;
            }
        }
    }
    
    public override Point MaximumSize {
        get {
            try {
                return Plugin?.GetMaximumSize?.Invoke(Room, this) ?? base.MaximumSize;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get maximumSize for: {ToJson()}");
                return base.MaximumSize;
            }
        }
    }
    
    public override Point RecommendedMaximumSize {
        get {
            try {
                return Plugin?.GetWarnAboveSize?.Invoke(Room, this) ?? base.RecommendedMaximumSize;
            } catch (Exception ex) {
                Logger.Error(ex, $"Failed to get warnAboveSize for: {ToJson()}");
                return base.RecommendedMaximumSize;
            }
        }
    }

    public override void OnChanged(EntityDataChangeCtx changed) {
        base.OnChanged(changed);
        
        ClearInternalCache();
    }

    public override Entity? TryFlipVertical() {
        return FlipImpl(false, true);
    }

    public override Entity? TryFlipHorizontal() {
        return FlipImpl(true, false);
    }

    public override Entity? TryRotate(RotationDirection dir) {
        if (Plugin?.Rotate is null) {
            return base.TryRotate(dir);
        }

        var selfWrapper = new CloneEntityWrapper(this);

        return Plugin.Rotate(Room, selfWrapper, (int)dir)
            ? selfWrapper.CreateMutatedCloneIfChanged()
            : null;
    }

    public override Entity? MoveBy(Vector2 offset, int nodeIndex, out bool shouldDoNormalMove) {
        shouldDoNormalMove = true;
        if (Plugin is null)
            return null;
        
        if (Plugin?.Move is {} move) {
            shouldDoNormalMove = false;
            var selfWrapper = new CloneEntityWrapper(this);

            move(Room, selfWrapper, nodeIndex + 1, offset.X, offset.Y);

            return selfWrapper.CreateMutatedCloneIfChanged();
        }

        return null;
    }

    private Entity? FlipImpl(bool horizontal, bool vertical) {
        if (Plugin?.Flip is null) {
            return horizontal ? base.TryFlipHorizontal() : base.TryFlipVertical();
        }

        var selfWrapper = new CloneEntityWrapper(this);

        return Plugin.Flip(Room, selfWrapper, horizontal, vertical) 
            ? selfWrapper.CreateMutatedCloneIfChanged() 
            : null;
    }

    public override List<string>? AssociatedMods => Plugin?.GetAssociatedMods?.Invoke(this) ?? base.AssociatedMods;

    public override void ClearInnerCaches() {
        base.ClearInnerCaches();

        ClearInternalCache();
    }
    
    internal bool CanMakeLonnDrawableTemplate() {
        if (_canMakeFastTemplate is { } v)
            return v;

        if (EntityData.Has("jx") || EntityData.Has("jy")
        || EntityData.Has("justificationX") || EntityData.Has("justificationY")
        || EntityData.Has("sx") || EntityData.Has("sy")
        || EntityData.Has("scaleX") || EntityData.Has("scaleY")
        || EntityData.Has("r") || EntityData.Has("rotation")) {
            _canMakeFastTemplate = false;
        } else {
            _canMakeFastTemplate = true;
        }

        return _canMakeFastTemplate.Value;
    }
    
    #region Sprites
    private List<ISprite> SpritesFromLonn(Lua lua, int top) {
        var list = new List<ISprite>();

        if (lua.Type(top) != LuaType.Table)
            return list;

        switch (lua.PeekTableType(top, "_type"u8)) {
            case LuaType.String:
                var prevTop = lua.GetTop();
                // name is provided, so there's 1 sprite
                LonnDrawables.AppendSprite(lua, top, this, list);
                //lua.Pop(1);
                if (lua.GetTop() != prevTop) {
                    Logger.Write("[LuaSupport]", LogLevel.Warning, $"Calling sprite function on {Name} changed Lua stack");
                    lua.PrintStack();
                }
                break;
            default:
                lua.IPairs((lua, i, loc) => {
                    LonnDrawables.AppendSprite(lua, loc, this, list);
                });
                break;
        }

        return list;
    }

    private List<ISprite> _GetSprites(RoomTrackingLuaWrapper roomWrapper) {
        if (Plugin is null)
            return [];
        
        if (Plugin.HasGetSprite) {
            var lua = Plugin.LuaCtx.Lua;

            var type = lua.GetTable(Plugin.StackLoc, "sprite"u8);

            if (type != LuaType.Function) {
                lua.Pop(1);
                return [];
            }

            var sprites = lua.PCallFunction(roomWrapper, this, SpritesFromLonn);

            return sprites!;
        }

        if (Plugin.GetTexture is { } getTexture && getTexture(roomWrapper, this) is { } texturePath) {
            var offset = Plugin.GetOffset?.Invoke(roomWrapper, this);
            return [
                ISprite.FromTexture(Pos - (offset ?? Vector2.Zero), texturePath) with {
                    Origin = Plugin.GetJustification(roomWrapper, this),
                    Color = Plugin.GetColor(roomWrapper, this),
                    Scale = Plugin.GetScale(roomWrapper, this),
                    Rotation = Plugin.GetRotation(roomWrapper, this),
                }
            ];
        } else {
            Rectangle rectangle;
            if (Plugin.GetRectangle is { } rectFunc) {
                rectangle = rectFunc(roomWrapper, this);
            } else {
                rectangle = Rectangle;
            }

            return [
                ISprite.OutlinedRect(rectangle, Plugin.GetFillColor(roomWrapper, this),
                    Plugin.GetBorderColor(roomWrapper, this))
            ];
        }
    }

    #endregion
}
