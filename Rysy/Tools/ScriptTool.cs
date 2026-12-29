using Rysy.Graphics;
using Rysy.Gui.Windows;
using Rysy.History;
using Rysy.Scripting;
using Hexa.NET.ImGui;
using Rysy.Components;
using Rysy.Gui;
using Rysy.Helpers;
using Rysy.Layers;
using Rysy.Selections;

namespace Rysy.Tools;

internal class ScriptToolEditorLayer(string name, Func<Map, IReadOnlyList<Room>> selector) : EditorLayer() {
    public Func<Map, IReadOnlyList<Room>> RoomSelector => selector;

    public override string Name => name;

    public override SelectionLayer SelectionLayer => SelectionLayer.None;

    public override IReadOnlyList<object> GetContents(Room room) {
        return [];
    }

    public override Searchable GetMaterialSearchable(object material) {
        if (material is Script s) {
            return new Searchable(s.Name);
        }

        return new Searchable(material.ToStringInvariant());
    }

    public override ITooltip? GetMaterialTooltip(object material) {
        if (material is Script s) {
            return new Tooltip(s.Tooltip);
        }

        return null;
    }
}

public class ScriptTool : Tool, ISignalListener<ScriptReloaded> {
    public static EditorLayer CurrentRoomLayer { get; }
        = new ScriptToolEditorLayer("Current Room", static _ => EditorState.Current?.CurrentRoom is { } room ? new List<Room>() { room } : []);

    public static EditorLayer AllRoomsLayer { get; } = new ScriptToolEditorLayer("All Rooms", map => map.Rooms);
    
    public ScriptRegistry Registry => field ??= ToolHandler.ComponentRegistry.AddIfMissing<ScriptRegistry>();

    public override string Name => "script";

    public override string PersistenceGroup => "Scripts";
    
    public override string? DefaultSwapToHotkey => "D4";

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

    public static void RunScriptShowWindowIfNeeded(Script script, Vector2 roomPos, IReadOnlyList<Room> rooms, IHistoryHandler history, IRysyLogger logger) {
        var fields = script.Parameters;

        if (fields is { }) {
            var form = new FormWindow(fields, "rysy.scripts.scriptParameters".TranslateFormatted(script.Name));
            form.SaveChangesButtonName = "rysy.scripts.runScript";
            form.SaveChangesButtonIcon = ImGuiIcons.Play;

            form.OnChanged = (edited) => {
                RunScript(script, form.GetAllValues(), roomPos, rooms, history, logger);
            };

            RysyEngine.Scene.AddWindow(form);
        } else {
            RunScript(script, fieldValues: null, roomPos, rooms, history, logger);
        }
    }

    public static void RunScript(Script script, Dictionary<string, object>? fieldValues, Vector2 roomPos, IReadOnlyList<Room> rooms, IHistoryHandler history, IRysyLogger logger) {
        if (rooms is null or []) {
            return;
        }

        var args = new ScriptArgs() {
            Args = new DictionaryUntypedData(fieldValues ?? new()),
            RoomPos = roomPos,
            Rooms = rooms,
        };

        if (script.CallRun) {
            var actions = new List<IHistoryAction>();

            if (!CallPrerun(script, args, out var prerunAction, logger))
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
                    logger.Error(e, $"Failed running script's Run method in room {room.Name}");
                    CreateCrashWindow(e);
                }
            }

            history.ApplyNewAction(actions.MergeActions());
        } else {
            // no need to clone the rooms, prerun should handle ctrl+z on its own.
            CallPrerun(script, args, out var action, logger);
            if (action is { }) {
                history.ApplyNewAction(action);
            }
        }
    }

    private static bool CallPrerun(Script script, ScriptArgs args, out IHistoryAction? returnedAction, IRysyLogger logger) {
        returnedAction = null;

        try {
            if (script.Prerun(args) is { } action) {
                returnedAction = action;
            }
            return true;
        } catch (Exception e) {
            logger.Error(e, $"Failed running script's Prerun method");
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

    private IReadOnlyList<Room> GetTargetRooms(IEditorLayer layer, Map? map) => layer switch {
        ScriptToolEditorLayer scriptToolEditorLayer => scriptToolEditorLayer.RoomSelector(map ?? Map.DummyMap),
        _ => [],
    };

    public override void Update(Camera camera, Room? room) {
        if (room is null)
            return;
        
        if (Material is not Script script)
            return;

        if (Input.Mouse.Left.Clicked()) {
            var roomPos = room.WorldToRoomPos(camera, Input.Mouse.Pos.ToVector2()).Snap(8);
            RunScriptShowWindowIfNeeded(script, roomPos, GetTargetRooms(Layer, EditorState.Current?.Map), History, Logger);
        }
    }

    public void OnSignal(ScriptReloaded signal) {
        ClearMaterialListCache();
    }
}
