using Rysy.Graphics;
using Rysy.Helpers;
using Rysy.Selections;

namespace Rysy.Entities;

[CustomEntity("spikesUp")]
[CustomEntity("spikesDown")]
[CustomEntity("spikesLeft")]
[CustomEntity("spikesRight")]
public sealed class Spikes : Entity, IMultiSidPlaceable {
    public override int Depth => -1;

    public static SpikeHelper.Direction Direction(string sid) => sid switch {
        "spikesDown" => SpikeHelper.Direction.Down,
        "spikesLeft" => SpikeHelper.Direction.Left,
        "spikesRight" => SpikeHelper.Direction.Right,
        _ => SpikeHelper.Direction.Up,
    };

    public override bool ResizableX => Direction(Name) is SpikeHelper.Direction.Up or SpikeHelper.Direction.Down;
    public override bool ResizableY => Direction(Name) is SpikeHelper.Direction.Left or SpikeHelper.Direction.Right;

    public override Entity? TryFlipHorizontal() => Direction(Name) switch {
        SpikeHelper.Direction.Left => CloneWith(pl => pl.Sid = "spikesRight"),
        SpikeHelper.Direction.Right => CloneWith(pl => pl.Sid = "spikesLeft"),
        _ => null,
    };

    public override Entity? TryFlipVertical() => Direction(Name) switch {
        SpikeHelper.Direction.Up => CloneWith(pl => pl.Sid = "spikesDown"),
        SpikeHelper.Direction.Down => CloneWith(pl => pl.Sid = "spikesUp"),
        _ => null,
    };

    public override Entity? TryRotate(RotationDirection dir) => CloneWith(pl => pl.WithSid(dir.AddRotationTo(Direction(Name)) switch {
        SpikeHelper.Direction.Up => "spikesUp",
        SpikeHelper.Direction.Down => "spikesDown",
        SpikeHelper.Direction.Left => "spikesLeft",
        SpikeHelper.Direction.Right => "spikesRight",
        _ => throw new NotImplementedException(),
    }).SwapWidthAndHeight());

    public override IEnumerable<ISprite> GetSprites()
        => SpikeHelper.GetSprites(this, Direction(Name), Attr("type", "default"));

    public override ISelectionCollider GetMainSelection()
        => SpikeHelper.GetSelection(this, Direction(Name));

    public static FieldList GetFields(string sid) => new(new {
        type = SpikeHelper.GetTypeField(),
        attachToSolid = true,
    });

    public static PlacementList GetPlacements(string sid) {
        var prefix = Direction(sid) switch {
            SpikeHelper.Direction.Up => "up",
            SpikeHelper.Direction.Down => "down",
            SpikeHelper.Direction.Left => "left",
            _ => "right",
        };

        var placements = SpikeHelper.CreatePlacements(t => $"{prefix}_{t}");
        return placements;

    }
}