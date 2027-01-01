using KeraLua;
using Rysy.Mods;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class ModsLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_INTERNAL_requireFromPlugin"u8, &RequireFromPlugin);

        lua.Register("_RYSY_INTERNAL_hotReloadPlugin"u8, &HotReloadPlugin);

        // _RYSY_MODS_find(string modname) -> ModWrapper - finds a mod by everest yaml name
        lua.Register("_RYSY_MODS_find"u8, &Find);

        lua.Register("_RYSY_MODS_getModNameFromPath"u8, &GetModNameFromPath);

        lua.Register("_RYSY_INTERNAL_getModSetting"u8, &GetModSetting);

        lua.Register("_RYSY_INTERNAL_setModSetting"u8, &SetModSetting);

        //(sid, value) -> void
        lua.Register("_RYSY_INTERNAL_addPlacement"u8, &AddPlacement);

        lua.Register("_RYSY_utils_readAll"u8, &ReadAll);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RequireFromPlugin(Lua lua) {
        var lib = lua.FastToString(1, callMetamethod: false);
        var modName = lua.FastToString(2, callMetamethod: false);
        var shouldRegisterWatcher = lua.ToBoolean(3);
        lua.Pop(3);

        //Console.WriteLine($"requireFromPlugin {lib}, {modName}");

        if (ModRegistry.GetModByName(modName) is not { } mod) {
            Logger.Write("Lua.mods.requireFromPlugin", LogLevel.Warning, $"Attempted to load library '{lib}' from missing mod {modName}");
            lua.PushNil();
            return 1;
        }

        var path = $"Loenn/{lib.Replace('.', '/')}.lua";

        if (mod.Filesystem.TryReadAllText(path) is not { } libString) {
            Logger.Write("Lua.mods.requireFromPlugin", LogLevel.Warning, $"Library '{lib}' [{modName}] not found!");
            lua.PushNil();
            return 1;
        }

        // Notify lua when the library updates, so that it can hot-reload it.
        if (shouldRegisterWatcher) {
            mod.Filesystem.RegisterFilewatch(path, new WatchedAsset {
                OnChanged = (p) => {
                    lua.SetCurrentModName(mod);
                    lua.GetGlobal("_RYSY_clear_requireFromPlugin_cache");
                    lua.PushString(lib);
                    lua.PushString(modName);
                    lua.PCallThrowIfError(2, 0);

                    EditorState.Current?.Map?.ClearRenderCacheAggressively();
                }
            });
        }

        lua.PushString(libString);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int HotReloadPlugin(Lua lua) {
        var lib = lua.FastToString(1, callMetamethod: false);
        var modName = lua.FastToString(2, callMetamethod: false);
        var type = lua.FastToString(3, callMetamethod: false);
        var dependency = lua.FastToString(4, callMetamethod: false);
        lua.Pop(4);

        if (ModRegistry.GetModByName(modName) is not { } mod) {
            lua.Error($"Mod {modName} not loaded!");
            return 0;
        }

        Logger.Write("PlaceableRegistry.Lua", LogLevel.Info, $"Hot reloading {lib} as it depends on {dependency}");
        PlaceableRegistry.LoadSingleLuaFile(mod, lib);

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Find(Lua lua) {
        var modName = lua.FastToString(1, callMetamethod: false);

        var mod = ModRegistry.GetModByName(modName);

        if (mod is null) {
            lua.PushNil();
            return 1;
        }

        lua.PushWrapper(mod.EverestYaml.Find(y => y.Name == modName)!);
        lua.PushWrapper(new ListWrapper<EverestModuleMetadata>(mod.EverestYaml));
        return 2;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetModNameFromPath(Lua lua) {
        var path = lua.FastToString(1, callMetamethod: false);

        ModMeta? mod = null;

        if (path.StartsWith('$')) {
            var firstSlash = path.IndexOf('/', StringComparison.Ordinal);
            if (firstSlash == -1)
                firstSlash = path.Length;
            var name = path[1..firstSlash];
            mod = ModRegistry.GetModByName(name);
        } else if (path.StartsWith("@ModsCommon@/", StringComparison.Ordinal)) {
            var vPath = path["@ModsCommon@/".Length..];
            mod = ModRegistry.Filesystem.FindFirstModContaining(vPath);
        } else {
            mod = ModRegistry.Filesystem.FindFirstModContaining(path);
        }

        if (mod is null) {
            lua.PushNil();
            return 1;
        }

        lua.PushString(mod.Name);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetModSetting(Lua lua) {
        var modName = lua.FastToString(1);
        var settingName = lua.FastToString(2);

        var mod = ModRegistry.GetModByName(modName);

        if (mod is not { Settings: { } settings }) {
            lua.PushNil();
            return 1;
        }

        if (settings.OtherValues.TryGetValue(settingName, out var value)) {
            lua.Push(value);
            return 1;
        }

        var bindings = LonnBindingHelper.GetAllBindings(settings.GetType());
        if (bindings.TryGetValue(settingName, out var prop)) {
            lua.Push(prop.GetValue(settings));
            return 1;
        }

        lua.PushNil();
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int SetModSetting(Lua lua) {
        var modName = lua.FastToString(1);
        var settingName = lua.FastToString(2);
        var value = lua.ToCSharp(3);

        var mod = ModRegistry.GetModByName(modName);

        if (mod is not { Settings: { } settings }) {
            return 0;
        }

        var bindings = LonnBindingHelper.GetAllBindings(settings.GetType());
        if (bindings.TryGetValue(settingName, out var prop)) {
            try {
                prop.SetValue(settings, value);
                settings.Save();
                return 0;
            } catch (Exception e) {
                lua.PushString(e.ToString());
                return 1;
            }
        }

        // todo: handle tables being passed here - they need to get a metatable (or we handle that in lua...)
        settings.OtherValues[settingName] = value;
        settings.Save();

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AddPlacement(Lua lua) {
        var sid = lua.FastToString(1);
        var placement = new LonnPlacement(lua, 2);
        var trigger = false;

        if (PlaceableRegistry.GetTypeForSid(sid, RegisteredPlaceableType.Entity) is { } t) {
            trigger = t.IsSubclassOf(typeof(Trigger));
        }

        if (PlaceableRegistry.GetInfo(sid, RegisteredPlaceableType.Entity, true) is RegisteredLonnPlaceable info)
            PlaceableRegistry.RegisterLuaPlacements(info, trigger, [placement]);

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadAll(Lua lua) {
        var path = lua.FastToString(1);
        var mode = lua.FastToString(2);
        var @internal = lua.ToBoolean(3);

        if (ModRegistry.Filesystem.TryReadAllText(path) is { } text) {
            lua.PushString(text);
            return 1;
        }

        lua.PushNil();
        return 1;
    }
}