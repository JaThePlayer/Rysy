using Rysy.LuaSupport.RegisteredFunctions;
using Rysy.Mods;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport;

public class LuaCtx {
    public Lua Lua { get; private set; } = Lua.CreateNew(openLibs: true, LuaMalloc);
    
    public static bool SeleneLoaded { get; private set; }

    public static void LoadSeleneInto(Lua lua) {
        SeleneLoader.Register(lua);
    }

    public static LuaCtx CreateNew() {
        LuaCtx luaCtx = new();
        var lua = luaCtx.Lua;

        SeleneLoaded = false;

        LoadSeleneInto(lua);
        SeleneLoaded = true;

        lua.PCallStringThrowIfError($$"""
        RYSY = {} -- Set up a global RYSY variable, so that plugins know they're running in Rysy if needed.

        _MAP_VIEWER = {
            name = "rysy",
            version = "{{RysyEngine.Version}}"
        }

        _RYSY_unimplemented = function()
            local info = debug.getinfo(2)
            local caller = info.name
            local src = info.short_src

            local traceback = debug.traceback(string.format("The method '%s->%s' is not implemented in Rysy", src, caller), 3)

            error(traceback)
        end
        """, "setup_globals");

        lua.PCallStringThrowIfError("""
        -- Required to make LuaRef work, allows holding strong references to lua objects from C#.
        local refs = {}
        
        function __rysy_mkr(f)
            local i = 0
            while refs[i] do
                i = i + 1
            end
            
            refs[i] = f
            _G["__rysy_ref" .. i] = f
            
            return i
        end
        
        function __rysy_gcr(id)
            refs[id] = nil
            _G["__rysy_ref" .. id] = nil
        end
        """u8, "setup_lua_ref_glue");
        
        lua.PCallStringThrowIfError("""
        local orig_ipairs = ipairs
        
        function ipairs(t)
            local mt = getmetatable(t)
            if mt then
                if mt.__ipairs then
                    return mt.__ipairs(t)
                end
            end
            return orig_ipairs(t)
        end
        """, "fix_luajit_ipairs");

        Utf8Lib.Register(lua);

        if (ModRegistry.RysyMod.Filesystem.TryReadAllText("lua/funpack.lua") is {} funpack)
            lua.PCallStringThrowIfError(funpack, "funpack");

        DrawableLoader.Register(lua);
        ModsLoader.Register(lua);
        FakeTilesLoader.Register(lua);
        TriggersLoader.Register(lua);
        LoadedStateLoader.Register(lua);    
        LangLoader.Register(lua);
        EntitiesLoader.Register(lua);
        CelesteRenderLoader.Register(lua);
        MiscLoader.Register(lua);
        
        lua.PCallStringThrowIfError("""
            local orig_table_shallowcopy = table.shallowcopy
            table.shallowcopy = function(tbl, ...)
                local mt = getmetatable(tbl)
                if mt and rawget(mt, "_RWR") then
                    return _RYSY_INTERNAL_makeWrapperShallowCopy(tbl)
                end
                
                return orig_table_shallowcopy(tbl, ...)
            end
            """u8, "fix_shallow_copy");

        var orig = lua.AtPanic(AtLuaPanic);

        return luaCtx;
    }
    
    public static ulong LuaHeapSize { get; private set; }

    private static nint LuaMalloc(nint ud, nint ptr, ulong osize, ulong nsize) {
        /*
         * ptr, a pointer to the block being allocated/reallocated/freed;
         * osize, the original size of the block;
         * nsize, the new size of the block.
         * ptr is NULL if and only if osize is zero.
         * When nsize is zero, the allocator must return NULL;
         * if osize is not zero, it should free the block pointed to by ptr.
         * --- When nsize is not zero, the allocator returns NULL if and only if it cannot fill the request.
         * When nsize is not zero and osize is zero, the allocator should behave like malloc.
         * When nsize and osize are not zero, the allocator behaves like realloc.
         * Lua assumes that the allocator never fails when osize >= nsize. 
         */
        unsafe {
            LuaHeapSize += nsize - osize;
            
            if (nsize == 0) {
                if (ptr != 0)
                    NativeMemory.Free((void*)ptr);
                return 0;
            }
        
            return (nint)NativeMemory.Realloc((void*)ptr, (nuint)nsize);
        }
    }

    private static int AtLuaPanic(Lua s) {
        throw new LuaException(s);
    }
}
