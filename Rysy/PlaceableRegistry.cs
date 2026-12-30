using Rysy.Entities;
using Rysy.Helpers;
using Rysy.Layers;
using Rysy.Loading;
using Rysy.LuaSupport;
using Rysy.Mods;
using Rysy.Scenes;
using Rysy.Stylegrounds;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy;

public class RegisteredPlaceable {
    internal RegisteredPlaceable(string sid, RegisteredPlaceableType type) {
        Sid = sid;
        Type = type;
    }

    public string Sid { get; }

    public RegisteredPlaceableType Type { get; }

    public ModMeta? Mod { get; internal set; }

    public List<ModMeta> AssociatedMods { get; internal set; } = [];

    public List<string> AssociatedModNames => field ??= AssociatedMods.Select(m => m.Name).ToList();

    public IReadOnlyList<string> Tags => field ??= Placements.SelectMany(p => p.GetTags()).Distinct().ToList();

    public Type? CSharpType { get; internal set; }

    public Func<object, FieldList>? Fields { get; internal set; }

    public Placement? MainPlacement {
        get;
        internal set {
            field = value;
            CachedMainPlacementValues = null;
        }
    }

    public List<Placement> Placements { get; } = [];

    internal Dictionary<string, object>? CachedMainPlacementValues { get; set; }

    public static RegisteredPlaceable UnknownEntity(string sid, RegisteredPlaceableType type) => new(sid, type) {
        CSharpType = type == RegisteredPlaceableType.Trigger ? typeof(Trigger) : typeof(UnknownEntity)
    };
}

public sealed class RegisteredLonnPlaceable(string sid, RegisteredPlaceableType type) : RegisteredPlaceable(sid, type) {
    public LonnEntityPlugin? LonnEntityPlugin { get; internal set; }

    public LonnStylePlugin? LonnStylePlugin { get; internal set; }
}

[Flags]
public enum RegisteredPlaceableType {
    Entity = 1,
    Trigger = 2,
    Style = 4,
    DecalRegistryProperty = 8,
    Decal = 16,
}

public static class PlaceableRegistry {
    static PlaceableRegistry() {
        RegisterHardcoded();
    }

    public static Cache<IReadOnlyDictionary<string, RegisteredPlaceable>> Entities
        => field ??= CacheFromAll(RegisteredEntities, RegisteredLonnEntities);

    public static Cache<IReadOnlyList<Placement>> EntityPlacements
        => field ??= CachePlacementsFromAll(RegisteredEntities, RegisteredLonnEntities, RegisteredPlaceableType.Entity);

    public static Cache<IReadOnlyList<Placement>> TriggerPlacements
        => field ??= CachePlacementsFromAll(RegisteredEntities, RegisteredLonnEntities, RegisteredPlaceableType.Trigger);

    public static Cache<IReadOnlyDictionary<string, RegisteredPlaceable>> Styles
        => field ??= CacheFromAll(RegisteredStyles, RegisteredLonnStyles);

    private static readonly Lazy<Cache<IReadOnlyList<Placement>>> StylegroundPlacementsCache = new(
        () => CachePlacementsFromAll(RegisteredStyles!, RegisteredLonnStyles!, RegisteredPlaceableType.Style),
        LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Cache<IReadOnlyList<Placement>>> BgStylegroundPlacementsCache = new(
        () => StylegroundPlacementsCache.Value.Chain(IReadOnlyList<Placement> (x) =>
            x.Where(pl => Style.FromPlacement(pl).CanBeInBackground).ToList()),
        LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Cache<IReadOnlyList<Placement>>> FgStylegroundPlacementsCache = new(
        () => StylegroundPlacementsCache.Value.Chain(IReadOnlyList<Placement> (x) =>
            x.Where(pl => Style.FromPlacement(pl).CanBeInForeground).ToList()),
        LazyThreadSafetyMode.ExecutionAndPublication);

    public static IReadOnlyList<Placement> StylegroundPlacements => StylegroundPlacementsCache.Value.Value;
    public static IReadOnlyList<Placement> BgStylegroundPlacements => BgStylegroundPlacementsCache.Value.Value;
    public static IReadOnlyList<Placement> FgStylegroundPlacements => FgStylegroundPlacementsCache.Value.Value;

    public static IEnumerable<Placement> DecalRegistryPropertyPlacements
        => RegisteredDecalRegistryProperties
            .Where(kv => kv.Value.Type == RegisteredPlaceableType.DecalRegistryProperty)
            .SelectMany(kv => kv.Value.Placements);

    public static ListenableDictionary<string, RegisteredPlaceable> RegisteredEntities { get; } = new(StringComparer.Ordinal);
    public static ListenableDictionary<string, RegisteredLonnPlaceable> RegisteredLonnEntities { get; } = new(StringComparer.Ordinal);

    public static ListenableDictionary<string, RegisteredPlaceable> RegisteredStyles { get; } = new(StringComparer.Ordinal);
    public static ListenableDictionary<string, RegisteredLonnPlaceable> RegisteredLonnStyles { get; } = new(StringComparer.Ordinal);

    public static ListenableDictionary<string, RegisteredPlaceable> RegisteredDecalRegistryProperties { get; } = new(StringComparer.Ordinal);

    public static ListenableDictionary<string, LonnFieldType> RegisteredLonnFieldTypes { get; } = new(StringComparer.Ordinal);

    private static readonly ConditionalWeakTable<ModMeta, IDisposable> LuaPluginWatchers = [];

    // prefer non-lonn definitions over lonn definitions
    private static Cache<IReadOnlyDictionary<string, RegisteredPlaceable>> CacheFromAll(
        ListenableDictionary<string, RegisteredPlaceable> nonLonn,
        ListenableDictionary<string, RegisteredLonnPlaceable> lonn)
        => Cache<IReadOnlyDictionary<string, RegisteredPlaceable>>.CombineFrom(
            nonLonn.CreateCache(d => {
                lock (RegistryLock)
                    return d.Select(kv => new KeyValuePair<string, RegisteredPlaceable>(kv.Key, kv.Value)).ToList();
            }),
            lonn.CreateCache(d => {
                lock (RegistryLock)
                    return d.Select(kv => new KeyValuePair<string, RegisteredPlaceable>(kv.Key, kv.Value)).ToList();
            }),
            IReadOnlyDictionary<string, RegisteredPlaceable> (placements, placementsLonn)
                => placements.Concat(placementsLonn).DistinctBy(kv => kv.Key).ToDictionary().AsReadOnly());

    private static Cache<IReadOnlyDictionary<string, (RegisteredPlaceable? cSharp, RegisteredLonnPlaceable? lonn)>> CachePairsFromAll(
        ListenableDictionary<string, RegisteredPlaceable> nonLonn,
        ListenableDictionary<string, RegisteredLonnPlaceable> lonn)
        => Cache<IReadOnlyDictionary<string, (RegisteredPlaceable? cSharp, RegisteredLonnPlaceable? lonn)>>.CombineFrom(
            nonLonn.CreateCache(d => {
                lock (RegistryLock)
                    return d.ToDictionary();
            }),
            lonn.CreateCache(d => {
                lock (RegistryLock)
                    return d.ToDictionary();
            }),
            IReadOnlyDictionary<string, (RegisteredPlaceable ? cSharp, RegisteredLonnPlaceable? lonn)> (placements, placementsLonn)
                => placements.Select(x => x.Key).Concat(placementsLonn.Select(x => x.Key))
                    .Distinct()
                    .ToDictionary(x => x, x => (placements.TryGetValue(x, out var cs) ? cs : null, placementsLonn.TryGetValue(x, out var lonn) ? lonn : null)));

    private static Cache<IReadOnlyList<Placement>> CachePlacementsFromAll(
        ListenableDictionary<string, RegisteredPlaceable> nonLonn,
        ListenableDictionary<string, RegisteredLonnPlaceable> lonn,
        RegisteredPlaceableType type)
        => CachePairsFromAll(nonLonn, lonn).Chain(IReadOnlyList<Placement> (d)
            => d.Where(kv => (kv.Value.cSharp ?? kv.Value.lonn)!.Type == type)
              // If the C# plugin doesn't define any placements, use the lonn plugin's placements instead if they exist.
              .SelectMany(kv => kv.Value.cSharp is { Placements: not [] } ? kv.Value.cSharp.Placements : kv.Value.lonn?.Placements ?? [])
              .ToList());

    private static ListenableDictionary<string, RegisteredPlaceable> GetRegistryFor(RegisteredPlaceableType type) {
        return type switch {
            RegisteredPlaceableType.Style => RegisteredStyles,
            RegisteredPlaceableType.DecalRegistryProperty => RegisteredDecalRegistryProperties,
            _ => RegisteredEntities,
        };
    }

    private static ListenableDictionary<string, RegisteredLonnPlaceable> GetLonnRegistryFor(RegisteredPlaceableType type) {
        return type switch {
            RegisteredPlaceableType.Style => RegisteredLonnStyles,
            RegisteredPlaceableType.DecalRegistryProperty => throw new InvalidOperationException(),
            _ => RegisteredLonnEntities,
        };
    }

    private static readonly Lock RegistryLock = new();

    internal static LuaCtx LuaCtx { get; private set; }
    public const string FgDecalSid = "fgDecal";
    public const string BgDecalSid = "bgDecal";

    public static RegisteredPlaceable? GetInfo(string sid, RegisteredPlaceableType type, bool? lonn) {
        return lonn switch {
            false => GetRegistryFor(type).TryGetValue(sid, out var ret) ? ret : null,
            true => GetLonnRegistryFor(type).TryGetValue(sid, out var retLonn) ? retLonn : null,
            // look for non-lonn first
            null => GetRegistryFor(type).TryGetValue(sid, out var ret2) ? ret2
                : (GetLonnRegistryFor(type).TryGetValue(sid, out var retLonn2) ? retLonn2 : null)
        };
    }

    public static RegisteredPlaceable? GetInfo(Entity e, bool? lonn) => GetInfo(e.Name,
        e is Trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity,
        lonn);
    
    public static RegisteredPlaceable? GetInfo(Style e, bool? lonn) => GetInfo(e.Name, RegisteredPlaceableType.Style, lonn);
    
    public static RegisteredPlaceable? GetFirstInfo(string sid, RegisteredPlaceableType type, Func<RegisteredPlaceable, bool> predicate) {
        if (GetInfo(sid, type, lonn: false) is {} cSharpInfo && predicate(cSharpInfo))
            return cSharpInfo;
        if (GetInfo(sid, type, lonn: true) is {} lonnInfo && predicate(lonnInfo))
            return lonnInfo;

        return null;
    }

    public static RegisteredPlaceable? GetFirstInfo(Entity e, Func<RegisteredPlaceable, bool> predicate) {
        if (GetInfo(e, lonn: false) is {} cSharpInfo && predicate(cSharpInfo))
            return cSharpInfo;
        if (GetInfo(e, lonn: true) is {} lonnInfo && predicate(lonnInfo))
            return lonnInfo;

        return null;
    }

    public static RegisteredPlaceable? GetFirstInfo(Style e, Func<RegisteredPlaceable, bool> predicate) {
        if (GetInfo(e, lonn: false) is {} cSharpInfo && predicate(cSharpInfo))
            return cSharpInfo;
        if (GetInfo(e, lonn: true) is {} lonnInfo && predicate(lonnInfo))
            return lonnInfo;

        return null;
    }

    private static RegisteredPlaceable GetOrCreateInfo(string sid, RegisteredPlaceableType expectedType, bool lonn) {
        if (lonn) {
            var reg = GetLonnRegistryFor(expectedType);
            RegisteredLonnPlaceable newEntity;
            lock (RegistryLock) {
                if (reg.TryGetValue(sid, out var existing))
                    return existing;

                newEntity = new RegisteredLonnPlaceable(sid, expectedType);
                reg[sid] = newEntity;
            }

            return newEntity;
        } else {
            var reg = GetRegistryFor(expectedType);
            RegisteredPlaceable newEntity;
            lock (RegistryLock) {
                if (reg.TryGetValue(sid, out var existing))
                    return existing;

                newEntity = new RegisteredPlaceable(sid, expectedType);
                reg[sid] = newEntity;
            }

            return newEntity;
        }
    }

    public static Placement? GetMainPlacement(string sid, RegisteredPlaceableType type) {
        return GetInfo(sid, type, null)?.MainPlacement;
    }

    public static IReadOnlyDictionary<string, object> GetMainPlacementValues(string sid, RegisteredPlaceableType type) {
        var info = GetInfo(sid, type, null);
        if (info is null)
            return new Dictionary<string, object>();

        if (info.CachedMainPlacementValues is { } cached) {
            return cached;
        }

        var e = CreateFromMainPlacement(sid, default, Room.DummyRoom);
        var values = new Dictionary<string, object>(e.EntityData);
        info.CachedMainPlacementValues = values;

        return values;
    }

    public static FieldList GetFields(Entity entity) {
        var type = entity is Trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity;
        var info = GetFirstInfo(entity.Name, type, info => info.Fields is not null);

        return info?.Fields?.Invoke(entity) ?? new();
    }

    public static FieldList GetFields(string sid, RegisteredPlaceableType type) {
        var info = GetFirstInfo(sid, type, info => info.Fields is not null);
        if (info is null)
            return new();

        var obj = type is RegisteredPlaceableType.Trigger or RegisteredPlaceableType.Entity
            ? CreateCore(sid, default, 0, new(sid, info.MainPlacement?.ValueOverrides ?? []), Room.DummyRoom, type == RegisteredPlaceableType.Trigger, false)
            : null;

        return obj is {} ? GetFields(obj) : info.Fields?.Invoke(obj!) ?? new();
    }

    public static Type? GetTypeForSid(string sid, RegisteredPlaceableType type) {
        return GetInfo(sid, type, null)?.CSharpType;
    }

    public static ModMeta? GetDefiningMod(string sid, RegisteredPlaceableType type) {
        return GetInfo(sid, type, null)?.Mod;
    }

    public static IReadOnlyList<string> GetAssociatedMods(Entity entity) {
        List<string>? ret;
        try {
            ret = entity.AssociatedMods;
        } catch (Exception e) {
            if (Entity.LogErrors)
                Logger.Write("EntityRegistry", LogLevel.Error, $"Erroring AssociatedMods for {entity.Name} {entity.Pack().Attributes.ToJson()}: {e}");
            ret = null;
        }

        if (ret is not null)
            return ret;
        
        if (GetFirstInfo(entity, info => info.AssociatedMods.Count > 0) is {} firstInfoWithAssociatedMods)
            return firstInfoWithAssociatedMods.AssociatedModNames;

        return GetInfo(entity, lonn: null)?.AssociatedModNames ?? [DependencyChecker.UnknownModName];
    }

    public static IReadOnlyList<string> GetAssociatedMods(Style style) {
        IReadOnlyList<string>? ret;
        try {
            ret = style.AssociatedMods;
        } catch (Exception e) {
            if (Entity.LogErrors)
                Logger.Write("EntityRegistry", LogLevel.Error, $"Erroring AssociatedMods for {style.Name} {style.Pack().Attributes.ToJson()}: {e}");
            ret = null;
        }

        if (ret is not null)
            return ret;
        
        if (GetFirstInfo(style, info => info.AssociatedMods.Count > 0) is {} firstInfoWithAssociatedMods)
            return firstInfoWithAssociatedMods.AssociatedModNames;

        return GetInfo(style, lonn: null)?.AssociatedModNames ?? [DependencyChecker.UnknownModName];
    }

    record LuaPluginParseTask(ModMeta Mod, string Path, string Code, RegisteredPlaceableType Type);
    record LuaPluginLoadTask(ModMeta Mod, string Path, string Code, RegisteredPlaceableType Type, LuaExt.NativeMemorySpan NativeMemCodeDump);

    public static async ValueTask RegisterAsync(bool loadLuaPlugins = true, bool loadCSharpPlugins = true, SimpleLoadTask? task = null) {
        // Multithreaded plugin loading:
        // - One thread loads plugins from disk and queues them into parseTasks.
        // - One thread uses its own lua context with its own Selene to parse lua code into chunks and dumps them into native memory.
        // - One thread uses the actual lua context used by the rest of the app to actually execute the plugins and register them.
        
        Lua parsingThreadLua = default;
        if (loadLuaPlugins) {
            var parsingThreadLuaCreationTask = Task.Run(() => {
                using var _ = new ScopedStopwatch($"Creating parsing thread lua context");
                parsingThreadLua = Lua.CreateNew(openLibs: true);
                LuaCtx.LoadSeleneInto(parsingThreadLua);
            });
            
            using (_ = new ScopedStopwatch($"Creating lua context"))
                LuaCtx ??= LuaCtx.CreateNew();
            await parsingThreadLuaCreationTask;
            LuaCtx.Lua.PCallStringThrowIfError("""
            _RYSY_entities = {}
            _RYSY_styles = {}
            require("mods").__RYSY_INTERNAL_clearRequireFromPluginCache()
            """);
        }

        LuaPluginWatchers.DisposeAllAndClear();
        RegisteredEntities.Clear();
        RegisteredLonnEntities.Clear();
        RegisteredStyles.Clear();
        RegisteredLonnStyles.Clear();
        RegisteredDecalRegistryProperties.Clear();
        RegisteredLonnFieldTypes.Clear();

        RegisterHardcoded();

        const string baseText = "Registering entities:";
        task?.SetMessage(baseText);
        using var watch = new ScopedStopwatch("[PlaceableRegistry] Registering entities");

        List<Task> loadingTasks = [];

        if (loadCSharpPlugins)
            loadingTasks.Add(Task.Run(() => {
                using (_ = new ScopedStopwatch("[PlaceableRegistry.C#] Plugin Scanning"))
                    ModRegistry.RegisterModAssemblyScanner(ModScanner);
            }));

        if (loadLuaPlugins) {
            ConcurrentQueue<LuaPluginParseTask> parseTasks = [];
            ConcurrentQueue<LuaPluginLoadTask> tasks = [];

            var scanningTask = Task.Run(() => {
                using var _ = new ScopedStopwatch($"[PlaceableRegistry.Lua] Scanning thread");

                foreach (var (_, mod) in ModRegistry.Mods) {
                    task?.SetMessage(1, $"Scanning: {mod.DisplayName}");
                    EnqueueLuaPluginsFromMod(mod, parseTasks);
                }
                task?.SetMessage(1, "Scanning: Done");
            });

            var parsingTask = Task.Run(() => parsingThread(parsingThreadLua, 2));

            var executingTask = Task.Run(async () => {
                using var _ = new ScopedStopwatch($"[PlaceableRegistry.Lua] Executing thread");

                while (!scanningTask.IsCompleted || !parsingTask.IsCompleted || !tasks.IsEmpty)
                {
                    if (tasks.TryDequeue(out var nextTask)) {
                        task?.SetMessage(3, $"Executing: {nextTask.Path} [{nextTask.Mod.DisplayName}] (Queue: {tasks.Count})");
                        HandleLuaLoadTask(nextTask);
                    } else {
                        task?.SetMessage(3, "Executing: Waiting...");
                        await Task.Delay(1);
                    }
                }
                task?.SetMessage(3, "Executing: Done");
            });

            loadingTasks.Add(scanningTask);
            loadingTasks.Add(parsingTask);
            loadingTasks.Add(executingTask);

            async Task parsingThread(Lua parsingThreadLua, int msgId) {
                using var _ = new ScopedStopwatch($"[PlaceableRegistry.Lua] Parsing thread");

                while (!scanningTask.IsCompleted || !parseTasks.IsEmpty)
                {
                    if (parseTasks.TryDequeue(out var nextTask)) {
                        task?.SetMessage(msgId, $"Parsing: {nextTask.Path} [{nextTask.Mod.DisplayName}] (Queue: {parseTasks.Count})");
                        var chunkName = GetChunkName(nextTask.Mod, nextTask.Path);
                        try {
                            parsingThreadLua.LoadStringWithSelene(nextTask.Code, chunkName);
                        } catch (Exception ex) {
                            Logger.Write("EntityRegistry.Lua", LogLevel.Error, $"Failed to parse lua plugin {chunkName} [{nextTask.Mod.DisplayName}]: {ex}");
                            continue;
                        }

                        var dump = parsingThreadLua.DumpIntoNativeMemory();
                        parsingThreadLua.Pop(1);

                        tasks.Enqueue(new LuaPluginLoadTask(nextTask.Mod, nextTask.Path, nextTask.Code, nextTask.Type, dump));
                    } else {
                        task?.SetMessage(msgId, "Parsing: Waiting...");
                        await Task.Delay(1);
                    }
                }
                task?.SetMessage(msgId, "Parsing: Done");
            }
        }

        await Task.WhenAll(loadingTasks);
    }

    private static void ModScanner(ModMeta mod, Assembly? oldAsm) {
        if (oldAsm is { }) {
            foreach (var (t, rt) in GetEntityTypesFromAsm(oldAsm)) {
                foreach (var sid in GetSiDsForType(t)) {
                    lock (RegistryLock) {
                        var info = GetInfo(sid, rt, lonn: false);
                        if (info is null)
                            continue;

                        if (info.CSharpType != t) {
                            continue;
                        }

                        GetRegistryFor(info.Type).Remove(sid);
                    }
                }
            }
        }

        if (mod.PluginAssembly is { } asm) {
            RegisterFrom(asm, mod);
        }

        // perform a quick reload to make entities use their new C# type.
        if (RysyEngine.Scene is EditorScene editor) {
            editor.QuickReload();
        }
    }

    private static string GetChunkName(ModMeta mod, string pluginPath)
        => $"${mod.DisplayName}$.{pluginPath.TrimPrefix("Loenn/").TrimPostfix(".lua").Replace('/', '.')}";

    private static void EnqueueLuaPluginsFromMod(ModMeta mod, ConcurrentQueue<LuaPluginParseTask> toAddTo) {
        var anyFound = false;
        foreach (var pluginPath in mod.Filesystem.FindFilesInDirectoryRecursive("Loenn", "lua").ToListIfNotList()) {
            anyFound = true;
            if (GetPlaceableTypeFromLuaPluginPath(pluginPath) is not {} placeableType)
                continue;

            mod.Filesystem.TryOpenFile(pluginPath, stream => {
                var plugin = stream.ReadAllText();

                toAddTo.Enqueue(new LuaPluginParseTask(mod, pluginPath, plugin, placeableType));
            });
        }

        if (anyFound) {
            var watch = mod.Filesystem.RegisterFilewatch("Loenn/", new WatchedAsset() {
                OnChanged = HandleReload(mod),
                OnCreated = HandleReload(mod),
            });

            LuaPluginWatchers.SetAndDisposeOld(mod, watch);
        }

        static Action<string> HandleReload(ModMeta mod) {
            return (path) => {
                if (!path.EndsWith(".lua", StringComparison.Ordinal) || GetPlaceableTypeFromLuaPluginPath(path) is not { } type)
                    return;

                Logger.Write("PlaceableRegistry.Lua", LogLevel.Info, $"Hot reloading {path} from {mod.DisplayName}");
                LoadSingleLuaFile(mod, path);
            };
        }
    }

    internal static void LoadSingleLuaFile(ModMeta mod, string path) {
        if (!path.EndsWith(".lua", StringComparison.Ordinal) || GetPlaceableTypeFromLuaPluginPath(path) is not {} type)
            return;
                    
        mod.Filesystem.TryOpenFile(path, stream => {
            var plugin = stream.ReadAllText();

            HandleLuaLoadTask(new LuaPluginLoadTask(mod, path, plugin, type, default));
        });
    }

    private static RegisteredPlaceableType? GetPlaceableTypeFromLuaPluginPath(string pluginPath) {
        if (pluginPath.StartsWith("Loenn/entities", StringComparison.Ordinal))
            return RegisteredPlaceableType.Entity;
        else if (pluginPath.StartsWith("Loenn/triggers", StringComparison.Ordinal))
            return RegisteredPlaceableType.Trigger;
        else if (pluginPath.StartsWith("Loenn/effects", StringComparison.Ordinal))
            return RegisteredPlaceableType.Style;
        else
            return null;
    }

    private static void HandleLuaLoadTask(LuaPluginLoadTask nextTask) {
        switch (nextTask.Type)
        {
            case RegisteredPlaceableType.Entity:
                WithLuaHotReloadInfo(nextTask.Path, "entity", () => {
                    RegisterFromLua(nextTask.Code, GetChunkName(nextTask.Mod, nextTask.Path), false, nextTask.NativeMemCodeDump, nextTask.Mod);
                });
                break;
            case RegisteredPlaceableType.Trigger:
                WithLuaHotReloadInfo(nextTask.Path, "trigger", () => {
                    RegisterFromLua(nextTask.Code, GetChunkName(nextTask.Mod, nextTask.Path), true, nextTask.NativeMemCodeDump, nextTask.Mod);
                });
                break;
            case RegisteredPlaceableType.Style:
                WithLuaHotReloadInfo(nextTask.Path, "style", () => {
                    RegisterStyleFromLua(nextTask.Code, GetChunkName(nextTask.Mod, nextTask.Path), nextTask.NativeMemCodeDump, nextTask.Mod);
                });
                break;
        }
    }

    private static void RegisterFieldFromLua(string lua, string chunkName, ModMeta? mod = null) {
        try {
            LuaCtx.Lua.SetCurrentModName(mod);
            LuaCtx.Lua.PCallStringThrowIfError(lua, chunkName, results: 1);

            var field = new LonnFieldType(LuaCtx);

            RegisteredLonnFieldTypes[field.Name] = field;
        } catch (Exception ex) {
            Logger.Write("EntityRegistry.Lua", LogLevel.Error, $"Failed to register lua field {chunkName} [{mod?.DisplayName}]: {ex}");
            return;
        }
    }

    private static void RegisterStyleFromLua(string lua, string chunkName, LuaExt.NativeMemorySpan nativeMemCodeDump, ModMeta? mod) {
        try {
            LuaCtx.Lua.SetCurrentModName(mod);
            unsafe {
                if (nativeMemCodeDump.Ptr != null) {
                    try {
                        LuaImports.luaL_loadbufferx(LuaCtx.Lua, nativeMemCodeDump.Ptr, nativeMemCodeDump.Size, chunkName, null);
                        LuaCtx.Lua.PCallThrowIfError(0, results: 1);
                    } finally {
                        NativeMemory.Free(nativeMemCodeDump.Ptr);
                    }
                } else {
                    LuaCtx.Lua.PCallStringThrowIfError(lua, chunkName, results: 1);
                }
            }

            var plugins = LonnStylePlugin.FromCtx(LuaCtx);

            foreach (var plugin in plugins) {
                lock (RegistryLock) {
                    var info = (RegisteredLonnPlaceable) GetOrCreateInfo(plugin.Name, RegisteredPlaceableType.Style, true);

                    if (!HandleAssociatedMods(info, [], mod)) {
                        continue;
                    }

                    info.CSharpType = typeof(LonnStyle);
                    info.LonnStylePlugin = plugin;
                    info.Mod = mod;
                    if (plugin.FieldList is { })
                        info.Fields = x => plugin.FieldList(x is Style s ? s : Style.FromName("parallax"));
                    if (plugin.Placements.FirstOrDefault() is { } firstPlacement) {
                        info.MainPlacement = firstPlacement;
                    }

                    foreach (var pl in plugin.Placements) {
                        pl.Sid ??= plugin.Name;
                        pl.RegisteredPlaceableType = RegisteredPlaceableType.Style;

                        info.Placements.Add(pl);
                    }

                    RegisterStyle(info);
                }
            }
        } catch (Exception ex) {
            Logger.Write("EntityRegistry.Lua", LogLevel.Error, $"Failed to register lua style {chunkName} [{mod?.DisplayName}]: {ex}");
            return;
        }
    }

    internal static void WithLuaHotReloadInfo(string pluginPath, string type, Action callback) {
        var lua = LuaCtx.Lua;
        // Set up some lua globals to support hot reload
        lua.PushString(pluginPath);
        lua.SetGlobal("_RYSY_OnHotReload_name");
        lua.PushString(type);
        lua.SetGlobal("_RYSY_OnHotReload_type");

        callback();

        lua.PushNil();
        lua.SetGlobal("_RYSY_OnHotReload_name");
        lua.PushNil();
        lua.SetGlobal("_RYSY_OnHotReload_type");
    }

    private static void RegisterEntity(RegisteredPlaceable e) {
        lock (RegistryLock) {
            if (e is RegisteredLonnPlaceable eLonn) {
                RegisteredLonnEntities[e.Sid] = eLonn;
            } else {
                RegisteredEntities[e.Sid] = e;
            }
        }
    }

    private static void RegisterStyle(RegisteredPlaceable e) {
        lock (RegistryLock) {
            if (e is RegisteredLonnPlaceable eLonn) {
                RegisteredLonnStyles[e.Sid] = eLonn;
            } else {
                RegisteredStyles[e.Sid] = e;
            }
        }
    }

    private static void RegisterHardcoded() {
        var decalFields = Decal.GetFields();
        RegisterEntity(CreateDecalInfo(FgDecalSid));
        RegisterEntity(CreateDecalInfo(BgDecalSid));

        RegisteredPlaceable CreateDecalInfo(string sid) => new(sid, RegisteredPlaceableType.Decal) {
            CSharpType = typeof(Decal),
            Fields = _ => decalFields,
        };
    }

    private static void RegisterFromLua(string lua, string chunkName, bool trigger, LuaExt.NativeMemorySpan nativeMemCodeDump, ModMeta? mod) {
        try {
            LuaCtx.Lua.SetCurrentModName(mod);
            unsafe {
                if (nativeMemCodeDump.Ptr != null) {
                    try {
                        LuaImports.luaL_loadbufferx(LuaCtx.Lua, nativeMemCodeDump.Ptr, nativeMemCodeDump.Size, chunkName, "b");
                        LuaCtx.Lua.PCallThrowIfError(0, results: 1);
                    } finally {
                        NativeMemory.Free(nativeMemCodeDump.Ptr);
                    }
                } else {
                    LuaCtx.Lua.PCallStringThrowIfError(lua, chunkName, results: 1);
                }
            }
            List<LonnEntityPlugin>? plugins = null;

            try {
                plugins = LonnEntityPlugin.FromCtx(LuaCtx);
            } finally {
                LuaCtx.Lua.Pop(1);
            }

            foreach (var pl in plugins) {
                pl.ParentMod = mod;
                lock (RegistryLock) {
                    var info = (RegisteredLonnPlaceable) GetOrCreateInfo(pl.Name, trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity, lonn: true);

                    if (!HandleAssociatedMods(info, Array.Empty<string>(), mod)) {
                        continue;
                    }

                    info.CSharpType = trigger ? typeof(LonnTrigger) : typeof(LonnEntity);
                    info.LonnEntityPlugin = pl;
                    if (mod is { IsVanilla: false })
                        info.Mod = mod;

                    RegisterLuaPlacements(info, trigger, pl.Placements);

                    if (pl.FieldList is { } fields) {
                        info.Fields = fields;
                    }

                    RegisterEntity(info);
                }

                if (RysyEngine.Scene is EditorScene editor) {
                    editor.ClearMapRenderCache();
                }
            }
        } catch (Exception ex) {
            Logger.Write("EntityRegistry.Lua", LogLevel.Error, $"Failed to register lua entity {chunkName} [{mod?.DisplayName}]: {ex}");
            return;
        }
    }

    internal static void RegisterLuaPlacements(RegisteredLonnPlaceable into, bool trigger, List<LonnPlacement> placements) {
        var placementsRegistry = trigger ? TriggerPlacements : EntityPlacements;

        lock (placementsRegistry) {
            if (into.MainPlacement is { FromLonn: true })
                into.MainPlacement = null;
            foreach (var placement in into.Placements.Where(p => p.FromLonn).ToList()) {
                into.Placements.Remove(placement);
            }

            foreach (var lonnPlacement in placements) {
                var csPlacement = new Placement(lonnPlacement.Name) {
                    ValueOverrides = lonnPlacement.Data,
                    Sid = into.Sid,
                    PlacementHandler = trigger ? EntityPlacementHandler.Trigger : EntityPlacementHandler.Entity,
                    RegisteredPlaceableType = trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity,
                    AlternativeNames = lonnPlacement.AlternativeNames,
                    FromLonn = true,
                    Group = lonnPlacement.Group
                };

                into.MainPlacement ??= csPlacement;

                if (lonnPlacement.AssociatedMods is { } associatedMods)
                    csPlacement = csPlacement.WithAssociatedMods(associatedMods);

                into.Placements.Add(csPlacement);
            }
        }
    }

    private static IEnumerable<(Type, RegisteredPlaceableType)> GetEntityTypesFromAsm(Assembly asm)
        => asm.GetTypes()
            .Where(t => !t.IsAbstract
                && (t.IsSubclassOf(typeof(Entity))
                    || t.IsSubclassOf(typeof(Style))
                    || t.IsSubclassOf(typeof(DecalRegistryProperty)))
                && t != typeof(UnknownEntity)
                && t != typeof(Trigger))
            .Select(t => (t, CSharpToRegisteredType(t)));

    private static List<string> GetSiDsForType(Type type)
        => type.GetCustomAttributes<CustomEntityAttribute>().Select(attr => attr.Name).ToList();

    private static bool HandleAssociatedMods(RegisteredPlaceable into, string[] associated, ModMeta? mod) {
        if (associated.Length == 0 && mod is { }) {
            if (mod.IsVanilla) {
                into.AssociatedMods = [];
                return true;
            }

            associated = [mod.Name];
        }

        var sid = into.Sid;

        var missingAssociatedMods = associated.Where(s => ModRegistry.GetModByName(s) is null).ToList();
        if (missingAssociatedMods.Count > 0) {
            Logger.Write("EntityRegistry", LogLevel.Info, $"Not loading entity {sid}, as the following associated mods are not loaded: {string.Join(',', missingAssociatedMods)}");
            return false;
        }

        string? associatedModWithRysyPlugins = associated.FirstOrDefault(x => ModRegistry.GetModByName(x) is { IsVanilla: false, PluginAssembly: { } });
        if (mod is { IsVanilla: true } && associatedModWithRysyPlugins is { }) {
            Logger.Write("EntityRegistry", LogLevel.Info, $"Not loading entity {sid} from Rysy, as {associatedModWithRysyPlugins} contains Rysy plugins already.");
            return false;
        }

        into.AssociatedMods = associated.Select(s => ModRegistry.GetModByName(s)!).ToList();

        return true;
    }

    private static void RegisterType([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type t,
        RegisteredPlaceableType rt, CustomEntityAttribute attr, ModMeta? mod = null) {
        var sid = attr.Name;

        var info = GetOrCreateInfo(sid, rt, lonn: false);
        info.CSharpType = t;

        if (!HandleAssociatedMods(info, attr.AssociatedMods, mod))
            return;

        if (mod is { IsVanilla: false }) {
            info.Mod = mod;
        }

        var getPlacementsForSidMethod = t.GetMethod("GetPlacements", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
        try {
            if (getPlacementsForSidMethod is { }) {
                var placements = (IEnumerable<Placement>?) getPlacementsForSidMethod.Invoke(null, [sid]);

                if (placements is { })
                    AddCSharpPlacements(t, [sid], placements);
            }
        } catch (Exception e) {
            Logger.Error(e, $"Failed to get placements for entity {sid}");
        }

        var getFieldsMethod = t.GetMethod("GetFields", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
        if (getFieldsMethod is { }) {
            var dele = getFieldsMethod.CreateDelegate<Func<FieldList>>();
            info.Fields = _ => dele();
        }

        var getFieldsForSidMethod =
            t.GetMethod("GetFields", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
        if (getFieldsForSidMethod is { }) {
            var dele = getFieldsForSidMethod.CreateDelegate<Func<string, FieldList>>();
            info.Fields = _ => dele(sid);
        }
    }

    private static void RegisterFrom(Assembly asm, ModMeta? mod = null) {
        foreach (var (t, rt) in GetEntityTypesFromAsm(asm)) {
            var attrs = t.GetCustomAttributes<CustomEntityAttribute>()
                .Where(attr => HandleAssociatedMods(GetOrCreateInfo(attr.Name, rt, lonn: false), attr.AssociatedMods, mod))
                .ToList();

            if (attrs.Count == 0)
                continue;

            foreach (var attr in attrs) {
                RegisterType(t, rt, attr, mod);
            }

            var getPlacementsMethod =
                t.GetMethod("GetPlacements", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            try {
                if (getPlacementsMethod is { }) {
                    var placements = (IEnumerable<Placement>?) getPlacementsMethod.Invoke(null, null);

                    if (placements is { })
                        AddCSharpPlacements(t, attrs.Select(a => a.Name).ToList(), placements);
                }
            } catch (Exception e) {
                Logger.Error(e, $"Failed to get placements for entity {t.FullName}");
            }
        }
    }

    private static RegisteredPlaceableType CSharpToRegisteredType(Type t) =>
        t.IsSubclassOf(typeof(Style)) ? RegisteredPlaceableType.Style :
        t.IsSubclassOf(typeof(Trigger)) ? RegisteredPlaceableType.Trigger :
        t.IsSubclassOf(typeof(DecalRegistryProperty)) ? RegisteredPlaceableType.DecalRegistryProperty :
        RegisteredPlaceableType.Entity;

    private static void AddCSharpPlacements(Type? t, List<string> sids, IEnumerable<Placement> placements) {
        if (t is null)
            return;

        var rt = CSharpToRegisteredType(t);

        var plcementList = placements.ToListIfNotList();


        foreach (var placement in plcementList) {
            placement.Sid ??= sids.FirstOrDefault() ?? throw new Exception($"Entity {t} has multiple {typeof(CustomEntityAttribute)} attributes, but its placement {placement.Name} doesn't have the SID field set");
            placement.PlacementHandler = rt == RegisteredPlaceableType.Trigger ? EntityPlacementHandler.Trigger : EntityPlacementHandler.Entity;
            placement.RegisteredPlaceableType = rt;

            var info = GetOrCreateInfo(placement.Sid, rt, lonn: false);
            info.MainPlacement ??= placement;

            // If a C# placement does not define any data for a placement, it inherits it from fieldInformation automatically.
            foreach (var (name, field) in GetFields(placement.Sid, rt))
            {
                if (!placement.ValueOverrides.ContainsKey(name) && field.GetDefault() is {} def) {
                    placement.ValueOverrides[name] = def;
                }
            }

            info.Placements.Add(placement);
        }
    }

    public static Dictionary<string, object> GetDataFromPlacement(Placement from) {
        var sid = from.Sid ?? throw new NullReferenceException($"Placement.SID is null");
        Dictionary<string, object> data = new(from.ValueOverrides, StringComparer.Ordinal);

        data = data.Where(kv => kv.Value is { }).ToDictionary(StringComparer.Ordinal);

        return data;
    }

    public static Entity Create(Placement from, Vector2 pos, Room room, bool assignId, bool isTrigger) {
        ArgumentNullException.ThrowIfNull(from);

        var sid = from.Sid ?? throw new ArgumentException($"Placement.SID is null");
        var data = GetDataFromPlacement(from);

        var entity = CreateCore(sid, pos, assignId ? null : -1, new(sid, data, from.Nodes), room, isTrigger,
            fromBinary: false);

        from.Finalizer?.Invoke(entity);

        var initialNodes = entity.InitialNodeCount;
        if (initialNodes > 0 && entity.Nodes is { Count: 0 }) {
            var nodes = entity.EntityData.Nodes;
            for (int i = 0; i < initialNodes; i++) {
                nodes.Add(new(0, 0));
            }

            entity.InitializeNodePositions();
        }

        return entity;
    }

    public static Entity Create(BinaryPacker.Element from, Room room, bool trigger, bool fromBinary = true) {
        ArgumentNullException.ThrowIfNull(from);

        var sid = from.Name ?? throw new ArgumentException($"Entity SID is null in entity element???");

        return CreateCore(sid, new(from.Int("x"), from.Int("y")), from.Int("id"), new(sid, from), room, trigger,
            fromBinary);
    }

    public static Entity CreateFromMainPlacement(string sid, Vector2 pos, Room room, Dictionary<string, object>? overrides = null, bool isTrigger = false) {
        var main = GetMainPlacement(sid, isTrigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity);

        if (main is { }) {
            var entity = Create(main, pos, room, true, main.IsTrigger());
            if (overrides is { }) {
                foreach (var (key, value) in overrides) {
                    entity.EntityData[key] = value;
                }
            }

            return entity;
        }

        return CreateCore(sid, pos, null, new(sid, overrides ?? new()), room, isTrigger, fromBinary: false);
    }

    private static Entity CreateCore(string sid, Vector2 pos, int? id, EntityData entityData, Room room, bool trigger, bool fromBinary) {
        Entity e;

        var info = GetInfo(sid, trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity, null);
        if (info?.CSharpType is null) {
            if (Settings.Instance?.LogMissingEntities ?? false)
                Logger.Write("EntityRegistry.Create", LogLevel.Warning, $"Unknown entity: {sid}");
            info = RegisteredPlaceable.UnknownEntity(sid, trigger ? RegisteredPlaceableType.Trigger : RegisteredPlaceableType.Entity);
            if (info.CSharpType is null)
                throw new UnreachableException($"{nameof(UnknownEntity)} returned null CSharpType");
        }

        e = Activator.CreateInstance(info.CSharpType) switch {
            Entity ent => ent,
            var other => throw new InvalidCastException($"Cannot convert {other} to {typeof(Entity)}")
        };

        e.EntityData = entityData;
        e.Id = id ?? room.NextEntityId();
        e.Room = room;

        if (e is IHasLonnPlugin hasLonnPlugin) {
            hasLonnPlugin.LonnPluginRef = RegisteredLonnEntities.GetReference(sid);
        }

        e.Pos = pos;

        var min = e.RecommendedMinimumSize;

        if (e.ResizableX && e.Width < min.X && !entityData.Has("width")) {
            e.Width = min.X;
        }

        if (e.ResizableY && e.Height < min.Y && !entityData.Has("height")) {
            e.Height = min.Y;
        }

        if (e is Decal d) {
            d.Fg = sid == FgDecalSid;

            d.OnCreated();
        }

        if (entityData.Attr(Entity.EditorGroupEntityDataKey, "") is not { } gr || gr.IsNullOrWhitespace()) {
            if (fromBinary) {
                e.EntityData[Entity.EditorGroupEntityDataKey] = EditorGroup.Default.Name;
            } else {
                if (e.Room.Map?.EditorGroups is { } currentGroups) {
                    e.EntityData[Entity.EditorGroupEntityDataKey] = currentGroups.CloneWithOnlyEnabled().ToString();
                }
            }
        }

        e.OnChanged(new EntityDataChangeCtx { AllChanged = true });
        entityData.OnChanged += e.OnChanged;

        return e;
    }
}
