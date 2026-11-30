using Rysy.Components;
using Rysy.Graphics;
using Rysy.Graphics.TextureTypes;
using Rysy.Gui.Windows;
using Rysy.Helpers;
using Rysy.History;
using Rysy.LuaSupport;
using Rysy.Mods;
using Rysy.Selections;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Rysy;

public record class Placement : IUntypedData, ISimilar<Placement> {
    /// <summary>
    /// Creates a placement with value overrides using an anonymous object of the style of { fieldName = value, field2 = value2, ...}
    /// </summary>
    /// <param name="name">The name of this placement</param>
    /// <param name="overridesLonnDecl">The object to use to create overrides</param>
    public Placement(string name, object overridesLonnDecl) : this(name) {
        var props = overridesLonnDecl.GetType().GetProperties();

        foreach (var prop in props) {
            var value = prop.GetValue(overridesLonnDecl);

            if (value is { })
                this[prop.Name] = value;
        }
    }

    public Placement(string name) {
        Name = name;
    }

    public Placement() {
        Name = "";
    }
    
    public Placement(Searchable searchable) {
        Name = searchable.Text;
        _associatedTags = searchable.Tags;
        _associatedMods = searchable.Mods.ToList();
    }

    public string Name { get; set; }
    
    public Dictionary<string, object> ValueOverrides { get; set; } = new();

    public Vector2[]? Nodes { get; set; }

    public IReadOnlyList<string> AlternativeNames { get; init; } = [];

    public string? Sid { get; set; }

    public string? Tooltip { get; set; }

    [JsonIgnore]
    public Action<Entity>? Finalizer;

    public RegisteredPlaceableType RegisteredPlaceableType { get; set; }

    [JsonIgnore]
    [field: JsonIgnore]
    public IPlacementHandler PlacementHandler {
        get => field ??= GuessHandler()!;
        internal set;
    }

    private IPlacementHandler? GuessHandler() {
        if (Sid == null)
            return null;

        var trivial = Sid switch {
            PlaceableRegistry.BgDecalSid => EntityPlacementHandler.BgDecals,
            PlaceableRegistry.FgDecalSid => EntityPlacementHandler.FgDecals,
            _ => null,
        };

        if (trivial is { }) {
            return trivial;
        };

        var t = PlaceableRegistry.GetTypeForSid(Sid, RegisteredPlaceableType);

        if (t is not { }) {
            return null;
        }

        if (t.IsAssignableTo(typeof(Trigger))) {
            return EntityPlacementHandler.Trigger;
        }

        if (t.IsAssignableTo(typeof(Entity))) {
            return EntityPlacementHandler.Entity;
        }

        return null;
    }

    internal bool FromLonn;

    /// <summary>
    /// The group this placement belongs to, used to create a dropdown in tools.
    /// </summary>
    [AllowNull]
    public string Group {
        get => field ?? (Sid is not (PlaceableRegistry.FgDecalSid or PlaceableRegistry.BgDecalSid) ? Sid : null) ?? Name;
        set;
    }
    
    private IReadOnlyList<string>? _associatedMods;
    private IReadOnlyList<string>? _associatedTags;

    public Placement WithSid(string sid) {
        Sid = sid;

        return this;
    }

    public Placement WithTooltip(string tooltip) {
        Tooltip = tooltip;

        return this;
    }

    public Placement WithFinalizer(Action<Entity> act) {
        Finalizer += act;

        return this;
    }

    public Placement SwapWidthAndHeight() {
        (this["width"], this["height"]) = (this["height"], this["width"]);

        return this;
    }

    public Placement WithAssociatedMods(IEnumerable<string> mods) {
        _associatedMods = mods.ToList();

        return this;
    }

    /// <summary>
    /// Sets/gets a value from <see cref="ValueOverrides"/>. Enums get converted to strings via ToString.
    /// Setting a field to null removes that field instead.
    /// Trying to get a field that doesn't exist returns null.
    /// </summary>
    public object? this[string key] {
        get => ValueOverrides.TryGetValue(key, out var v) ? v : null;
        set {
            switch (value) {
                case Enum e:
                    ValueOverrides[key] = e.ToString();
                    break;
                case null:
                    ValueOverrides.Remove(key);
                    break;
                default:
                    ValueOverrides[key] = value;
                    break;
            }
        }
    }

    /// <summary>
    /// Adds additional value overrides from <paramref name="newOverrides"/> on top of the existing ones.
    /// Mutates and returns this instance.
    /// </summary>
    /// <returns>this</returns>
    public Placement WithOverrides(Dictionary<string, object> newOverrides) {
        ValueOverrides = new(ValueOverrides);
        foreach (var (k, v) in newOverrides) {
            ValueOverrides[k] = v;
        }

        return this;
    }

    /// <summary>
    /// Sets the size of the placement.
    /// </summary>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <returns>This</returns>
    public Placement SetSize(int width, int height) {
        ValueOverrides["width"] = width;
        ValueOverrides["height"] = height;

        return this;
    }

    public Placement CreateClone() {
        var pl = new Placement(this) {
            ValueOverrides = new(ValueOverrides),
            Nodes = Nodes?.ShallowClone()
        };

        return pl;
    }

    /// <summary>
    /// Tries to get the mod this placement comes from
    /// </summary>
    public ModMeta? GetDefiningMod() {
        if (PlacementHandler?.GetDefiningMod() is { } mod)
            return mod;
        
        if (IsDecal()) {
            var texture = Gfx.Atlas[Decal.GetTexturePathFromPlacement(this)];
            if (texture is ModTexture modTexture)
                return modTexture.Mod;
            return null;
        }

        if (Sid is { } sid) {
            return PlaceableRegistry.GetDefiningMod(sid, RegisteredPlaceableType);
        }

        return null;
    }

    private Entity? CreateFakeEntity() {
        if (!IsEntityOrTrigger() || EditorState.Current is not {} state)
            return null;
        
        var handler = PlacementHandler.CreateSelection(state, this, default, Room.DummyRoom);
        if (handler is EntitySelectionHandler entityHandler) {
            return entityHandler.Entity;
        }

        return null;
    }

    /// <summary>
    /// Fills all caches that need a fake entity to be created for them to be populated.
    /// </summary>
    private void FillCachesNeedingFakeEntity() {
        if (Sid is null)
            return;
        
        var info = PlaceableRegistry.GetInfo(Sid, RegisteredPlaceableType, null);
        var lonnInfo = info as RegisteredLonnPlaceable;
        if (info is null)
            return;

        // Creating a fake entity can be costly for lua entities,
        // leading to a lag spike upon first opening the placement list for entities/triggers.
        // To fix this, we'll try to retrieve the associated mods and tags without creating a fake entity.
        bool needed = false;
        var cSharpType = info.CSharpType;
        var isTrigger = cSharpType?.IsAssignableTo(typeof(Trigger)) ?? false;
        var isEntity = !isTrigger && (cSharpType?.IsAssignableTo(typeof(Entity)) ?? false);

        bool neededForTags = false;
        if (_associatedTags is null) {
            neededForTags = true;

            if (isEntity) {
                // Lua entities cannot define tags, they can only be defined by a C# plugin overriding Tags.
                if (!Entity.OverrideCheckerTags.IsMemberOverridenIn(cSharpType)) {
                    _associatedTags = [];
                    neededForTags = false;
                }
            } 
            else if (isTrigger) {
                // Lonn triggers can alter tags via category as well as overriding Tags.
                if (!Entity.OverrideCheckerTags.IsMemberOverridenIn(cSharpType)
                    && !Trigger.OverrideCheckerCategory.IsMemberOverridenIn(cSharpType)
                    && lonnInfo?.LonnEntityPlugin?.TriggerCategoryStrategy is not LonnEntityPlugin.LonnRetrievalStrategy.Function) {

                    if (lonnInfo?.LonnEntityPlugin?.TriggerCategoryConst is { } knownCategoryFromLonn) {
                        _associatedTags = Trigger.GetTagsForCategory(knownCategoryFromLonn);
                    } else {
                        _associatedTags = Trigger.GetTagsForCategory(TriggerCategories.Default);
                    }
                    
                    neededForTags = false;
                }
            }
            
            needed |= neededForTags;
        }

        bool neededForMods = false;
        if (_associatedMods is null) {
            neededForMods = true;
            
            if (isEntity || isTrigger) {
                if (!Entity.OverrideCheckerAssociatedMods.IsMemberOverridenIn(cSharpType)
                    && lonnInfo?.LonnEntityPlugin?.GetAssociatedModsStrategy is not LonnEntityPlugin.LonnRetrievalStrategy.Function) {
                    _associatedMods = lonnInfo?.LonnEntityPlugin?.AssociatedModsConst ?? info.AssociatedModNames;
                    neededForMods = false;
                }
            }

            needed |= neededForMods;
        }
        
        if (!needed) {
            return;
        }
        
        if (Settings.Instance.LogCreatingFakeEntitiesForPlacementData)
            Logger.Write("Placement", LogLevel.Debug, $"Creating fake entity for {Name} [{Sid}], needed for: Tags: {neededForTags}, Mods: {neededForMods}");
        
        Entity? fakeEntity;
        try {
            fakeEntity = CreateFakeEntity();
        } catch (Exception ex) {
            Logger.Error("Placement", ex, $"Failed to create fake entity for placement: {Name}");
            return;
        }

        if (fakeEntity is null)
            return;
        
        _associatedMods ??= PlaceableRegistry.GetAssociatedMods(fakeEntity);
        _associatedTags ??= fakeEntity.Tags ?? [];
    }

    /// <summary>
    /// Gets all mods that are associated with this placement. This list might not contain the mod returned by <see cref="GetDefiningMod"/>
    /// </summary>
    public IReadOnlyList<string> GetAssociatedMods() {
        if (_associatedMods is { } cached)
            return cached;

        if (!IsEntityOrTrigger()) {
            if (GetDefiningMod()?.Name is { } name)
                return _associatedMods = [name];
            return _associatedMods = [];
        }

        FillCachesNeedingFakeEntity();

        return _associatedMods ??= [];
    }
    
    /// <summary>
    /// Gets all tags that are associated with this placement.
    /// </summary>
    public IReadOnlyList<string> GetTags() {
        if (_associatedTags is { } cached)
            return cached;

        FillCachesNeedingFakeEntity();

        return _associatedTags ??= [];
    }

    /// <summary>
    /// Checks whether this placement will place a trigger or entity.
    /// </summary>
    public bool IsEntityOrTrigger() => PlacementHandler is EntityPlacementHandler { Layer: SelectionLayer.Triggers or SelectionLayer.Entities };

    /// <summary>
    /// Checks whether this placement will place a trigger.
    /// </summary>
    public bool IsTrigger() => PlacementHandler is EntityPlacementHandler { Layer: SelectionLayer.Triggers };

    /// <summary>
    /// Checks whether this placement will place a decal.
    /// </summary>
    public bool IsDecal() => PlacementHandler is EntityPlacementHandler { Layer: SelectionLayer.BgDecals or SelectionLayer.FgDecals };

    //public IHistoryAction Place(Vector2 pos, Room room) => PlacementHandler.Place(this, pos, room);

    public IEnumerable<ISprite> GetPreviewSprites(EditorState editorState, ISelectionHandler selection, Vector2 pos, Room room) 
        => PlacementHandler.GetPreviewSprites(editorState, selection, pos, room);
    
    public IEnumerable<ISprite> GetWidgetSprites(EditorState editorState, ISelectionHandler selection, Vector2 pos, Room room) 
        => PlacementHandler.GetWidgetSprites(editorState, selection, pos, room);

    public static Placement? TryCreateFromObject(object obj) => obj switch {
        IConvertibleToPlacement convertible => convertible.ToPlacement(),
        _ => null,
    };

    bool IUntypedData.TryGetValue(string key, [NotNullWhen(true)] out object? value) {
        return ValueOverrides.TryGetValue(key, out value);
    }

    public virtual bool Equals(Placement? other) {
        if (other is null)
            return false;
        
        return RegisteredPlaceableType == other.RegisteredPlaceableType
            && Name == other.Name
            && Sid == other.Sid
            && ValueOverrides.SequenceEqual(other.ValueOverrides);
    }
    
    public bool IsSimilarTo(Placement other) {
        if (ReferenceEquals(this, other))
            return true;
        if (RegisteredPlaceableType != other.RegisteredPlaceableType)
            return false;
        if (Sid != other.Sid)
            return false;
        
        if (CreateFakeEntity() is {} fakeA && other.CreateFakeEntity() is {} fakeB)
            return fakeA.IsSimilarTo(fakeB);
        
        foreach (var (k, v) in ValueOverrides.Concat(other.ValueOverrides)) {
            if (k is "x" or "y" or "width" or "height" or "id" or Entity.EditorGroupEntityDataKey)
                continue;

            if (!other.ValueOverrides.TryGetValue(k, out var otherVal) || !ISimilar.Check(otherVal, v))
                return false;

            if (!ValueOverrides.TryGetValue(k, out var val) || !ISimilar.Check(val, v))
                return false;
        }

        return true;
    }

    public override int GetHashCode() {
        throw new InvalidOperationException("Placements are not immutable and should not be used in hash-based collections.");
    }
}

public class PlacementList : List<Placement> {
    public PlacementList() { }

    public PlacementList(string defaultPlacementName) {
        Add(new(defaultPlacementName));
    }
    
    public PlacementList(string defaultPlacementName, object overridesLonnDecl) {
        Add(new(defaultPlacementName, overridesLonnDecl));
    }

    public PlacementList(IEnumerable<Placement> placements) : base(placements) {

    }

    public static PlacementList FromEnum<T>(Func<string, Placement> generator) where T : struct, Enum {
        var values = Enum.GetNames<T>();

        return new(values.Select(x => generator(x)));
    }
}

public interface IPlacementHandler {
    public bool ShowVanillaAsDefiningModInPlacementName() => true;
    
    public ModMeta? GetDefiningMod() => null;
    
    public Vector2? GetPreviewSpritesOffset(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room room) => null;
    
    public IEnumerable<ISprite> GetPreviewSprites(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room room);

    public virtual IEnumerable<ISprite> GetWidgetSprites(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room room)
        => GetPreviewSprites(editorState, handler, pos, room);
    
    //public ISelectionHandler GetHandler(Placement placement);

    public IHistoryAction Place(EditorState editorState, ISelectionHandler handler, Room room);
    public ISelectionHandler CreateSelection(EditorState editorState, Placement placement, Vector2 pos, Room room);
}

public record class EntityPlacementHandler(SelectionLayer Layer) : IPlacementHandler {
    public static readonly EntityPlacementHandler Entity = new(SelectionLayer.Entities);
    public static readonly EntityPlacementHandler Trigger = new(SelectionLayer.Triggers);
    public static readonly EntityPlacementHandler FgDecals = new(SelectionLayer.FgDecals);
    public static readonly EntityPlacementHandler BgDecals = new(SelectionLayer.BgDecals);

    private Entity CreateFromPlacement(Placement placement, Vector2 pos, Room room) {
        Entity? entity = null;
        switch (Layer) {
            case SelectionLayer.Entities:
                entity = PlaceableRegistry.Create(placement, pos, room, false, false);
                break;
            case SelectionLayer.FgDecals:
                entity = PlaceableRegistry.Create(placement, pos, room, false, false);
                entity.AsDecal()!.Fg = true;
                break;
            case SelectionLayer.BgDecals:
                entity = PlaceableRegistry.Create(placement, pos, room, false, false);
                break;
            case SelectionLayer.Triggers:
                entity = PlaceableRegistry.Create(placement, pos, room, false, true);
                break;
        }

        if (entity is { }) {
            ResetEntitySize(entity);

            return entity;
        }

        throw new Exception($"Can't create entity from layer: {Layer}");
    }

    private static void ResetEntitySize(Entity? entity) {
        if (entity is { }) {
            var min = entity.RecommendedMinimumSize;
            entity.Width = int.Max(entity.Width, min.X);
            entity.Height = int.Max(entity.Height, min.Y);
        }
    }

    public IEnumerable<ISprite> GetPreviewSprites(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room room) {
        if (handler is EntitySelectionHandler entityHandler) {
            var entity = entityHandler.Entity;

            if (entity.Pos != pos) {
                entity.Pos = pos;
                entity.InitializeNodePositions();
            }

            if (entity.Room != room) {
                entity.Room = room;
                entity.ClearInnerCaches();
            }

            // todo: hacky!!!
            var oldSelected = entity.Selected;
            entity.Selected = true;
            var sprites = entity.GetSpritesWithNodes().OrderByDescending(x => x.Depth).ToList();
            entity.Selected = oldSelected;

            return sprites;
        }
            

        return Array.Empty<ISprite>();
    }

    public IEnumerable<ISprite> GetWidgetSprites(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room room) {
        if (handler is EntitySelectionHandler entityHandler) {
            var entity = entityHandler.Entity;

            if (entity.Pos != pos) {
                entity.Pos = pos;
                entity.InitializeNodePositions();
            }

            entity.Selected = true;
            var sprites = entity.GetPreviewSprites()
                .OrderByDescending(x => x.Depth)
                .ToList();
            entity.Selected = false;

            return sprites;
        }
            

        return [];
    }
    
    public IHistoryAction Place(EditorState editorState, ISelectionHandler handler, Room room) {
        var act = handler.PlaceClone(room);
        handler.TryResize(new(int.MinValue, int.MinValue))?.Apply(room.Map);

        return act;
    }

    public ISelectionHandler CreateSelection(EditorState editorState, Placement placement, Vector2 pos, Room room) {
        var entity = CreateFromPlacement(placement, pos, room);

        return entity.CreateSelection().Handler;
    }
}

#pragma warning disable CA1725
public record class RoomPlacementHandler : IPlacementHandler {
    public bool ShowVanillaAsDefiningModInPlacementName() => false;
    
    public Vector2? GetPreviewSpritesOffset(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room? alwaysNull) {
        var room = ((RoomSelectionHandler) handler).Room;
        room.Pos = pos;

        return pos;
    }
    
    public IEnumerable<ISprite> GetPreviewSprites(EditorState editorState, ISelectionHandler handler, Vector2 pos, Room? alwaysNull) {
        var room = ((RoomSelectionHandler) handler).Room;
        room.Pos = pos;
        room.ClearEntityRenderCache();
        
        return room.GetInteriorSprites(RysyState.Instance.GlobalComponents.GetAll<IRoomSpriteProvider>())
            .Concat(room.GetBorderSprite(editorState.Camera.Scale) with {
                Depth = int.MinValue,
                Pos = new(0, 0, room.Width, room.Height)
            });
    }

    public IHistoryAction Place(EditorState editorState, ISelectionHandler handler, Room? alwaysNull) {
        var roomHandler = (RoomSelectionHandler) handler;
        
        var act = roomHandler.PlaceClone(newRoom => {
            editorState.CurrentRoom = newRoom;
            RysyState.Scene.AddWindow(new RoomEditWindow(editorState, newRoom, false));
        });
        handler.TryResize(new(int.MinValue, int.MinValue))?.Apply(editorState.Map!);
        if (roomHandler.Room.Entities["player"].Count > 0) {
            handler.TryResize(new(40 * 8 - 8, 23 * 8 - 8))?.Apply(editorState.Map!);
        }
        
        return act;
    }

    public ISelectionHandler CreateSelection(EditorState editorState, Placement placement, Vector2 pos, Room? alwaysNull) {
        var newRoom = new Room(editorState.Map!, placement.Int("width", 40 * 8), placement.Int("height", 23 * 8));
        newRoom.Pos = pos;

        if (placement.Bool("hasPlayer")) {
            newRoom.Entities.Add(PlaceableRegistry.CreateFromMainPlacement("player", new Vector2(2, 2) * 8f, newRoom, new()));
        }

        return new RoomSelectionHandler(newRoom);
    }
}
#pragma warning restore CA1725

public interface IConvertibleToPlacement {
    public Placement ToPlacement();
}

public interface IPlaceable {
    public static abstract FieldList GetFields();
    public static abstract PlacementList GetPlacements();
}

public interface IMultiSidPlaceable {
    public static abstract FieldList GetFields(string sid);
    public static abstract PlacementList GetPlacements(string sid);
}