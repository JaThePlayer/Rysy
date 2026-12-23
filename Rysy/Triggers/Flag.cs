using Rysy.Helpers;
using static Rysy.Helpers.CelesteEnums;

namespace Rysy.Triggers;

[CustomEntity("everest/flagTrigger")]
public sealed class Flag : Trigger, IPlaceable {
    public static FieldList GetFields() => new(new {
        flag = "",
        state = true,
        mode = FlagTriggerModes.OnPlayerEnter,
        only_once = false,
        death_count = -1
    });

    public static PlacementList GetPlacements() => new("flag");

    public override string SupplementaryText {
        get {
            var _flag = EntityData.Attr("flag");
            return string.IsNullOrEmpty(_flag) ? ""
                       : $"{(EntityData.Bool("state") ? "" : "!")}{_flag}";
        }
    }
}