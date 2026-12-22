using Rysy.Helpers;

namespace Rysy.Triggers; 

[CustomEntity("spawnFacingTrigger")]
public sealed class SpawnFacing : Trigger, IPlaceable {
    public static FieldList GetFields() => new(new {
        facing = CelesteEnums.SpawnFacings.Right
    });

    public static PlacementList GetPlacements() => new("spawn_facing");

    public override string SupplementaryText => EntityData.Enum("facing", CelesteEnums.SpawnFacings.Right)
        .TranslateOrHumanize("triggers.spawnFacingTrigger.supplementaryText");
}