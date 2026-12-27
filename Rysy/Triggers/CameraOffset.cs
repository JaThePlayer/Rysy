using Rysy.Helpers;

namespace Rysy.Triggers;

[CustomEntity("cameraOffsetTrigger")]
public sealed class CameraOffset : Trigger, IPlaceable {
    public override string Category => TriggerCategories.Camera;

    public static FieldList GetFields() => new(new {
        cameraX = 0.0,
        cameraY = 0.0,
        xOnly = false,
        yOnly = false
    });

    public static PlacementList GetPlacements() => new("camera_offset");

    public override string SupplementaryText => $"{EntityData.Float("cameraX"):0.###}, {EntityData.Float("cameraY"):0.###}";
}