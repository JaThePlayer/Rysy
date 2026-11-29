using Rysy.Graphics;
using Rysy.Gui.Windows;
using Rysy.History;
using Rysy.Scripting;
using Hexa.NET.ImGui;
using Rysy.Components;
using Rysy.Gui;
using Rysy.Helpers;
using Rysy.Layers;
using System.Text.Json;

namespace Rysy.Tools;

public class ScriptTool : Tool, ISignalListener<ScriptReloaded> {
    public static EditorLayer CurrentRoomLayer { get; } = new FakeLayer("Current Room");
    public static EditorLayer AllRoomsLayer { get; } = new FakeLayer("All Rooms");
    
    public ScriptRegistry Registry => field ??= ToolHandler.ComponentRegistry.AddIfMissing<ScriptRegistry>();

    public override string Name => "script";

    public override string PersistenceGroup => "Scripts";

    public override List<EditorLayer> ValidLayers => [CurrentRoomLayer, AllRoomsLayer];

    public override object? MaterialToPersistenceObj(object? material) {
        if (material is Script scr) {
            return scr.Name;
        }

        return material;
    }

    public override object? PersistenceObjToMaterial(object? material) {
        if (material is string str) {
            return Registry.Scripts.FirstOrDefault(s => s.Name == str);
        }
        
        if (material is JsonElement json &&
            json.ValueKind switch
            {
                JsonValueKind.Object => json.GetRawText(),
                JsonValueKind.String => json.GetString(),
                _ => null
            } is { } s)
            return DeserializeMaterial(Layer, s);

        return null;
    }

    public override Cache<IReadOnlyList<object>> GetMaterials(IEditorLayer layer) 
        => Registry.Scripts.CreateCache(IReadOnlyList<object> (s) => s);

    public override string? SerializeMaterial(IEditorLayer layer, object? material) => material switch {
        Script scr => scr.Name,
        string str => str,
        _ => null,
    };

    public override object? DeserializeMaterial(IEditorLayer layer, string serializableMaterial) {
        return Registry.Scripts.FirstOrDefault(s => s.Name == serializableMaterial);
    }

    public override ITooltip? GetMaterialTooltip(IEditorLayer layer, object material) {
        if (material is Script s) {
            return new Tooltip(s.Tooltip);
        }

        return null;
    }

    public override void Render(Camera camera, Room room) {
    }

    public override void RenderOverlay() {
    }

    private void RunScript(Script script, Dictionary<string, object>? fieldValues, Vector2 roomPos) {
        var args = new ScriptArgs();

        args.Args = new DictionaryUntypedData(fieldValues ?? new());
        args.RoomPos = roomPos;

        var layer = Layer;
        IReadOnlyList<Room>? rooms;
        if (layer.Name == CurrentRoomLayer.Name)
            rooms = EditorState.CurrentRoom is { } ? new List<Room>() { EditorState.CurrentRoom } : null;
        else if (layer.Name == AllRoomsLayer.Name) {
            rooms = EditorState.Map?.Rooms;
        } else {
            throw new NotImplementedException(layer.Name);
        }

        if (rooms is null) {
            return;
        }

        if (script.CallRun) {
            var actions = new List<IHistoryAction>();

            args.Rooms = rooms;

            if (!CallPrerun(script, args, out var prerunAction))
                return; // if prerun crashed, don't call Run, just in case

            if (prerunAction is { }) {
                actions.Add(prerunAction);
            }

            // if we're calling Run, we need to clone rooms, so that we can create a history action
            var clonedRooms = rooms.Select(r => r.Clone()).ToList();
            args = args with {
                Rooms = clonedRooms,
            };

            for (int i = 0; i < rooms.Count; i++) {
                var room = rooms[i];
                var clone = clonedRooms[i];

                try {
                    if (script.Run(clone, args))
                        actions.Add(new SwapRoomAction(room, clone));
                } catch (Exception e) {
                    Logger.Error(e, $"Failed running script's Run method in room {room.Name}");
                    CreateCrashWindow(e);
                }
            }

            History.ApplyNewAction(actions.MergeActions());
        } else {
            // no need to clone the rooms, prerun should handle ctrl+z on its own.
            args.Rooms = rooms;
            CallPrerun(script, args, out var action);
            if (action is { }) {
                History.ApplyNewAction(action);
            }
        }
    }

    private bool CallPrerun(Script script, ScriptArgs args, out IHistoryAction? returnedAction) {
        returnedAction = null;

        try {
            if (script.Prerun(args) is { } action) {
                returnedAction = action;
            }
            return true;
        } catch (Exception e) {
            Logger.Error(e, $"Failed running script's Prerun method");
            CreateCrashWindow(e);
            return false;
        }
    }

    private static void CreateCrashWindow(Exception e) {
        RysyEngine.Scene.AddWindow(new CrashWindow("Failed to run script", e, (w) => {
            if (ImGui.Button("OK")) {
                w.RemoveSelf();
            }
        }));
    }

    public override void Update(Camera camera, Room? room) {
        if (room is null)
            return;
        
        if (Material is not Script script)
            return;

        if (Input.Mouse.Left.Clicked()) {
            var fields = script.Parameters;
            var roomPos = room.WorldToRoomPos(camera, Input.Mouse.Pos.ToVector2()).Snap(8);

            if (fields is { }) {
                var form = new FormWindow(fields, "rysy.scripts.scriptParameters".TranslateFormatted(script.Name));
                form.SaveChangesButtonName = "rysy.scripts.runScript";
                form.SaveChangesButtonIcon = ImGuiIcons.Play;

                form.OnChanged = (edited) => {
                    RunScript(script, form.GetAllValues(), roomPos);
                };

                RysyEngine.Scene.AddWindow(form);
            } else {
                RunScript(script, fieldValues: null, roomPos);
            }
        }
    }

    public void OnSignal(ScriptReloaded signal) {
        ClearMaterialListCache();
    }
}
