using KeraLua;
using Rysy.Mods;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class SeleneLoader {
    private static readonly string[] RequireSearchPaths = [
        "?.lua",
        "lonnShims/?.lua"
    ];

    public static unsafe void Register(Lua lua) {
        lua.Register("loadstring"u8, &LoadString);
        lua.Register("_RYSY_INTERNAL_findRequirePath"u8, &FindRequirePath);
        lua.Register("_RYSY_INTERNAL_require_file"u8, &RequireFile);

        // Rewrite 'require' so that it runs selene and runs through IModFilesystem
        lua.PCallStringThrowIfError("""
        local orig_require = require
        
        local builtins = {
            -- Extensions built into LuaJit
            ["bit"] = true,
            ["ffi"] = true,
            ["string.buffer"] = true,
            ["jit.profile"] = true,
            ["table.new"] = true,
        }
        
        function require(modname)
            if builtins[modname] then
                return orig_require(modname)
            end

            local alreadyLoaded = package.loaded[modname]

            if alreadyLoaded then
                return alreadyLoaded
            end

            local path, attemptedPaths = _RYSY_INTERNAL_findRequirePath(modname)
            if not path then
                error("module '" .. modname .. "' not found:\n" .. attemptedPaths)
            end

            local ret = _RYSY_INTERNAL_require_file(path, modname)
            package.loaded[modname] = ret

            return ret
        end
        """u8, "new_require");

        lua.PCallStringThrowIfError("""
        local orig_ipairs = ipairs
        local orig_pairs = pairs
        
        function ipairs(t)
            local mt = getmetatable(t)
            if mt then
                if mt.__ipairs then
                    return mt.__ipairs(t)
                end
            end
            return orig_ipairs(t)
        end
        
        function pairs(t)
            local mt = getmetatable(t)
            if mt then
                if mt.__pairs then
                    return mt.__pairs(t)
                end
            end
            return orig_pairs(t)
        end
        """u8, "fix_luajit_ipairs");

        // Load selene
        lua.PCallStringThrowIfError("""
            local selene = require("lua.selene")
            selene.load(nil, true)
            _G.selene = selene
        """u8, "selene_loader");
    }

    // loadstring, but calling selene
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int LoadString(Lua lua) {
        var moduleName = "?";

        if (lua.GetTop() >= 2) {
            moduleName = lua.FastToString(2);
            lua.Pop(1);
        }

        lua.GetGlobal("selene");
        var seleneLoc = lua.GetTop();
        lua.PushString("parse");
        lua.GetTable(seleneLoc);

        lua.PushCopy(1);
        var result = lua.PCall(1, 1, 0); // call selene.parse(arg)
        if (result != LuaStatus.OK) {
            var errMsgPos = lua.GetTop();
            lua.PushNil();
            lua.PushCopy(errMsgPos);
            lua.PrintStack(lua.GetTop() - 1);
            return 2;
        }

        var st = lua.LoadString(lua.FastToString(-1), LuaExt.GetChunkName(moduleName));
        if (st != LuaStatus.OK) {
            var errMsgPos = lua.GetTop();
            lua.PushNil();
            lua.PushCopy(errMsgPos);
            return 2;
        }

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int FindRequirePath(Lua lua) {
        var modName = lua.FastToString(-1).Replace('.', '/');
        var rysyFs = ModRegistry.RysyMod.Filesystem;

        foreach (var searchPath in RequireSearchPaths) {
            var path = CalcPath(searchPath);

            if (rysyFs.FileExists(path)) {
                lua.PushString(path);
                return 1;
            }
        }

        lua.PushNil();
        lua.PushString(string.Join('\n', RequireSearchPaths.Select(s => $"no file: {CalcPath(s)}")));

        return 2;

        string CalcPath(string searchPath) => searchPath.Replace("?", modName, StringComparison.Ordinal);
    }

    // loads lua from a direct filepath
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RequireFile(Lua lua) {
        var moduleName = lua.FastToString(-1);
        var path = lua.FastToString(-2);

        lua.Pop(2);
        if (ModRegistry.RysyMod.Filesystem.TryReadAllText(path) is { } txt) {
            lua.PCallStringThrowIfError(txt, moduleName, results: 1);
        } else {
            Logger.Write("Lua", LogLevel.Error, $"Failed to require file from Rysy: {path}");
            //throw new FileNotFoundException(path);
        }

        return 1;
    }
}