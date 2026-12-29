using KeraLua;
using Rysy.Graphics;
using Rysy.Mods;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class LangLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_lang_get"u8, &Get);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Get(Lua lua) {
        var name = lua.FastToString(1);

        lua.PushString(name.Translate());
        return 1;
    }
}
