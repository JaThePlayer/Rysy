using KeraLua;

namespace Rysy.Helpers;

public static class GcHelper {
    /// <summary>
    /// Causes a *very* aggresive GC run, which optimises memory as much as possible.
    /// </summary>
    /// <param name="luaGc">Whether to also run the Lua garbage collector, only call this on the main thread if this is used!</param>
    public static void VeryAggressiveGc(bool luaGc) {
        for (int i = 0; i < 2; i++) {
            if (luaGc)
                PlaceableRegistry.LuaCtx?.Lua.GarbageCollector(LuaGC.Collect, 2);
            
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);

            GC.WaitForPendingFinalizers();
        }
    }
}
