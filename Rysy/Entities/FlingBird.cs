using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("flingBird")]
public sealed class FlingBird : SpriteEntity, IPlaceable {
    public override string TexturePath => Bool("waiting") ? "characters/bird/HoverStressed04" : "characters/bird/Hover04";
    public override Vector2 Scale => Bool("waiting") ? new(1, 1) : new(-1, 1);
    public override Vector2 Origin => new(0.5f, 1f);
    public override Vector2 Offset => new(0, 6);

    public override int Depth => 0;

    public override Range NodeLimits => 0..;

    public static FieldList GetFields() => new(new {
        waiting = false
    });

    public static PlacementList GetPlacements() => new("fling_bird");
}
