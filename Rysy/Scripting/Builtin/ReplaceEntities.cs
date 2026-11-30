using Rysy.Gui;
using Rysy.Gui.Windows;
using Rysy.History;

namespace Rysy.Scripting.Builtin;

public sealed class ReplaceEntities : Script {
    public override string Name => "Replace Entities";

    public override string? Tooltip => "Replaces entities of one type with another type, allowing you to configure attributes";

    public override FieldList? Parameters => new() {
        ["from"] = Fields.Sid("spinner", RegisteredPlaceableType.Entity),
        ["to"] = Fields.Sid("FrostHelper/IceSpinner", RegisteredPlaceableType.Entity),
    };

    public override IHistoryAction? Prerun(ScriptArgs args) {
        var origSid = args.Get<string>("from");
        var newSid = args.Get<string>("to");

        var mainPlacement = PlaceableRegistry.EntityPlacements.Value.FirstOrDefault(pl => pl.Sid == newSid);
        if (mainPlacement is null)
        {
            throw new Exception($"Can't run the script, as there are no placements for {newSid}");
        }

        var tempEntity = PlaceableRegistry.Create(mainPlacement, new(), room: args.Rooms[0], assignId: false, isTrigger: false);
        var (fields, existChecker) = EntityPropertyWindow.GetFields(tempEntity);

        fields.Remove("width");
        fields.Remove("height");
        fields.Remove("x");
        fields.Remove("y");

        var formWindow = new FormWindow(fields, "rysy.scripts.configureReplaceScript".TranslateFormatted(origSid, newSid));
        formWindow.SaveChangesButtonName = "rysy.scripts.runScript";
        formWindow.SaveChangesButtonIcon = ImGuiIcons.Play;

        formWindow.OnChanged = (edited) => {
            var placement = mainPlacement with {
                ValueOverrides = formWindow.GetAllValues(),
            };

            IHistoryAction? action = args.Rooms
                .SelectMany(r => r.Entities[origSid])
                .Select(e => new SwapEntityAction(e, e.CloneWith(pl => {
                    pl.Sid = newSid;
                    pl.ValueOverrides = placement.ValueOverrides;
                })))
                .MergeActions();

            // generally, your scripts should return a history action in Prerun instead of adding actions manually,
            // but in this case, our script actually finishes at an arbitrary time, so we have to do this ourselves
            var history = EditorState.Current?.History;
            history?.ApplyNewAction(action);
        };

        RysyEngine.Scene.AddWindow(formWindow);

        return null;
    }
}