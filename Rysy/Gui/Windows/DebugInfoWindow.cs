using Hexa.NET.ImGui;
using Markdig.Syntax;
using Rysy.Components;
using Rysy.Helpers;
using Rysy.History;
using Rysy.LuaSupport;
using Rysy.Scenes;
using Rysy.Stylegrounds;
using System.Diagnostics;

namespace Rysy.Gui.Windows;

public class DebugInfoWindow : Window {

    public DebugInfoWindow() : base("Debug", new(480, 480)) {
    }

    private static string HistoryFromText = "";

    private void RenderInternHelperInfo<T>() where T : struct, IEquatable<T> {
        ImGui.TextUnformatted($"- {typeof(T)}: {InternHelper<T>.CachedCount}, accessed: {InternHelper<T>.AccessCount}.");
    }
    
    protected override void Render() {
        ImGui.TextUnformatted($"FPS: {RysyState.CurrentFps}");

        if (ImGui.CollapsingHeader("Memory"u8)) {
            ImGuiManager.TextUnformatted($"Working set: {Process.GetCurrentProcess().WorkingSet64.ToFilesize()}");
            var memoryInfo = GC.GetGCMemoryInfo();
            ImGuiManager.TextUnformatted($"GC Time: {memoryInfo.PauseTimePercentage}%");
            ImGuiManager.TextUnformatted($".NET Heap Size: {memoryInfo.HeapSizeBytes.ToFilesize()}");
            ImGuiManager.TextUnformatted($"ImGui Heap Size: {ImGuiMemoryTracker.HeapSizeBytes.ToFilesize()}");
            if (SDLMemoryTracker.Loaded)
                ImGuiManager.TextUnformatted($"SDL Heap Size: {SDLMemoryTracker.HeapSizeBytes.ToFilesize()}");
            ImGuiManager.TextUnformatted($"Lua Heap Size: {LuaCtx.LuaHeapSize.ToFilesize()}");
            
            ImGui.SeparatorText("InternHelper"u8);
            RenderInternHelperInfo<int>();
            RenderInternHelperInfo<float>();

            ImGui.SeparatorText("Languages"u8);
            foreach (var (name, lang) in LangRegistry.Languages)
            {
                ImGuiManager.TextUnformatted($"{name}: {lang.Translations.Count} entries, ~{(
                    24 * lang.Translations.Count * 2 + // size of object headers + lengths for string objects
                    sizeof(char) * lang.Translations.Sum(x => x.Key.Length + x.Value.Length)).ToFilesize()}" // size of strings
                );
            }
        }

#if !FNA
        if (ImGui.CollapsingHeader("Metrics")) {
            var metrics = RysyEngine.GDM.GraphicsDevice.Metrics;
            ImGui.TextUnformatted(metrics.ToJson());
        }
#endif

        HistoryTab();

        if (ImGui.CollapsingHeader("GC")) {
            ImGui.TextUnformatted($"Pinned: {GC.GetGCMemoryInfo().PinnedObjectsCount}");
        }

        if (ImGui.CollapsingHeader("Markdown Test")) {
            var str = """
                # Header
                ***Hello***, this is **bold**!!
                And ~~strikethrough, too~~
                <"hello">
                **~~Bold and strikethrough~~, a bit more**

                ## Table
                | Tables | Exist  | Now       |
                |--------|--------|-----------|
                | Isn't  | that   | *cool*    |
                | ***Yea*** | **it** | is~~n't~~ |
                | ![Image Link](tilesets/subfolder/betterTemplate)  |[Github](https://github.com/JaThePlayer/Rysy)| https://github.com/JaThePlayer/Rysy |
                
                # Entity.sprite(room, entity)
                
                This function is used when you want your entity rendering to be more complicated than just a rectangle or single sprite.
                
                ## DrawableSprite
                
                To draw celeste sprites in the `sprite` function, you can use the `drawableSprite` struct.
                First, import it at the top of your plugin file:
                `local drawableSprite = require("structs.drawable_sprite")`
                
                Now, you can use it in the `sprite` function:
                ```
                function YOUR_ENTITY.sprite(room, entity)
                    -- creates a sprite instance. First arg is the texture path, second is a table containing the position, color, etc.
                    -- In most cases, you just want to pass the `entity` to make the sprite appear the entity's position.
                    local computerSprite = drawableSprite.fromTexture("objects/kevinspc/pc", entity)
                    -- you can also edit the sprite after creating it
                    -- equivalent to `Celeste.Sprite.JustifyOrigin(x, y)` in C#:
                    -- By default, justification is 0.5, 0.5 (centered)
                    computerSprite:setJustification(0.5, 1.0)
                
                    -- you can also create multiple sprites in the same function:
                    local spectogramSprite = drawableSprite.fromTexture("objects/kevinspc/spectogram", entity)
                    spectogramSprite:setJustification(0.0, 0.0)
                    -- This moves the sprite:
                    spectogramSprite:addPosition(-16, -39)
                    -- This is equivalent to MTexture.CreateSubtexture - allows you to render only parts of the sprite.
                    spectogramSprite:useRelativeQuad(0, 0, 32, 18)
                
                    -- You need to return all the sprites you created, or else they won't be rendered.
                    -- If you have more than 1 sprite, you need to create a table containing the sprites, like this:
                    return {
                        computerSprite,
                        spectogramSprite
                    }
                end
                ```
                """;
            if (_doc is null || _docStr != str) {
                var doc = Markdig.Markdown.Parse(str, ImGuiMarkdown.MarkdownPipeline);
                //foreach (var item in doc) {
                //    Print(item, "");
                //}
                _doc = doc;
                _docStr = str;
            }
            ImGuiMarkdown.RenderMarkdown(_doc);

            void Print(MarkdownObject item, string indent) {
                Console.WriteLine((indent, item.GetType(), item.ToString()));
                //if (item is Block or ParagraphBlock) {
                    foreach (var obj in item.Descendants()) {
                        Print(obj, indent + "  ");
                    }
                //}
            }
        }

        if (RysyEngine.Scene is EditorScene editor) {
            if (ImGui.CollapsingHeader("Lua Stats:")) {
                ImGui.TextUnformatted(Interpolator.TempU8($"Wrappers alive: {LuaExt.NeoWrapperCount}, slots available: {LuaExt.NeoWrappers.Count}"));
                if (ImGui.Button("Print wrappers to console")) {
                    lock (LuaExt.NeoWrappers) {
                        Console.WriteLine("Lua wrappers alive:");
                        foreach (var (addr, wrapper) in LuaExt.NeoWrappers.Index()) {
                            if (wrapper != null)
                                Console.WriteLine($"{addr}: {wrapper}");
                            else
                                Console.WriteLine($"{addr}: <FREE>");
                        }
                    }
                    
                }
            }

            if (ImGui.CollapsingHeader("Camera Info:")) {
                var cam = editor.Camera;

                ImGui.TextUnformatted($"Pos: {cam.Pos}");
                ImGui.TextUnformatted($"Scale: {cam.Scale}");
                ImGui.TextUnformatted($"Room: {EditorState.Current?.CurrentRoom?.Pos ?? default}");
                ImGui.TextUnformatted($"Viewport: {cam.Viewport.Bounds.Size()}");
                ImGui.TextUnformatted($"{Parallax.CalcCamPos(cam)}");

                var s = cam.Scale;
                if (ImGui.InputFloat("Scale", ref s)) {
                    cam.Scale = s;
                }

                var p = cam.Pos.ToNumerics();
                if (ImGui.InputFloat2("Pos", ref p)) {
                    cam.Move(p.ToXna() - cam.Pos);
                }
            }

            const int times = 100;
            var room = EditorState.Current?.CurrentRoom;
            if (room is { } && ImGui.Button("Benchmark current room")) {
                Benchmark(room, false, times);
            }
            
            if (room is { } && ImGui.Button("Benchmark current room (Aggressively Clear Caches)")) {
                Benchmark(room, true, times);
            }
            
            if (room is { } && ImGui.Button("Benchmark current room's entities")) {
                BenchmarkEntities(room, false, times);
            }
            
            if (room is { } && ImGui.Button("Benchmark current room's entities (Aggressively Clear Caches)")) {
                BenchmarkEntities(room, true, times);
            }
            
            if (room is { } && ImGui.Button("Benchmark entire map (Aggressively Clear Caches)")) {
                var watch = Stopwatch.GetTimestamp();
                foreach (var innerRoom in room.Map.Rooms) {
                    Benchmark(innerRoom, true, 1);
                }
                var elapsed = Stopwatch.GetElapsedTime(watch);
                
                Logger.Info($"Benchmark: {room.Map.Package ?? room.Map.Filepath}: {elapsed}");
            }
        }
        
        ImGui.Checkbox("Imgui Demo", ref _imguiDemo);
        if (_imguiDemo)
            ImGui.ShowDemoWindow();

        if (Scene.Get<Themes>() is { } themes) {
            if (ImGui.Button("Save style to clipboard")) {
                Input.Clipboard.Set(Theme.CreateFromCurrent(themes.Current).ToJson());
            }
        
            if (ImGui.Button("Apply v2 style from clipboard")) {
                themes.LoadThemeFromJson(Input.Clipboard.Get());
            }
        }
    }

    private void Benchmark(Room room, bool aggressive, int times) {
        var providers = Scene.GetAll<IRoomSpriteProvider>();
        PlaceableRegistry.LuaCtx.Lua.PCallStringThrowIfError("require(\"jit.p\").start(\"20Fpli0.1m0.1\", \"luajit-output.txt\")"u8);
        var watch = Stopwatch.GetTimestamp();
        for (int i = 0; i < times; i++) {
            if (aggressive)
                room.ClearRenderCacheAggressively();
            else
                room.ClearRenderCache();
            
            room.CacheSpritesIfNeeded(providers);
        }

        var elapsed = Stopwatch.GetElapsedTime(watch);
        Logger.Info($"Benchmark: {room.Name}: {(elapsed / times).TotalMilliseconds}ms");
        PlaceableRegistry.LuaCtx.Lua.PCallStringThrowIfError("require(\"jit.p\").stop()"u8);
    }

    private void BenchmarkEntities(Room room, bool aggressive, int howManyTimes) {
        var entities = room.Entities;
        var times = entities.Select(e => e.Name).SafeToDictionary(t => (t, TimeSpan.Zero));
        
        foreach (var e in entities) {
            var start = Stopwatch.GetTimestamp();
            
            if (aggressive) {
                for (int i = 0; i < howManyTimes; i++) {
                    e.GetSprites().Enumerate();
                    e.ClearInnerCaches();
                }
            } else {
                for (int i = 0; i < howManyTimes; i++) {
                    e.GetSprites().Enumerate();
                }
            }
            
            var elapsed = Stopwatch.GetElapsedTime(start);
            times[e.Name] += elapsed;
        }

        var summary = string.Join('\n', times
            .OrderByDescending(t => t.Value)
            .Select(t => $"{t.Key}: {(t.Value / howManyTimes).TotalMilliseconds}ms"));
        Logger.Info($"Benchmark: {room.Name}:\n{summary}");
    }

    private bool _imguiDemo;

    private string _docStr;
    private Markdig.Syntax.MarkdownDocument _doc;

    private static void HistoryTab() {
        if (RysyEngine.Scene is EditorScene editor && editor.HistoryHandler is HistoryHandler handler && ImGui.CollapsingHeader("History")) {
            ImGui.TextUnformatted($"Count: {handler.Actions.Count}");
            if (ImGui.BeginListBox("##")) {
                ImGui.TextWrapped(string.Join('\n', handler.Actions.Select(act => act.ToString())));
                //ImGui.TextWrapped(handler.Serialize());
                ImGui.EndListBox();
            }

            if (ImGui.InputText("From Text", ref HistoryFromText, 10_000, ImGuiInputTextFlags.EnterReturnsTrue)) {
                foreach (var item in HistoryHandler.Deserialize(HistoryFromText)) {
                    handler.ApplyNewAction(item);
                }
            }
        }
    }
}
