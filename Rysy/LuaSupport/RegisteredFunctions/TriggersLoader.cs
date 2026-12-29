using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class TriggersLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_triggers_getDrawableDisplayTextForSid"u8, &GetDrawableDisplayTextForSid);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetDrawableDisplayTextForSid(Lua lua) {
        var sid = lua.FastToString(1);

        lua.PushString(Trigger.GetDefaultTextForSid(sid));
        return 1;
    }
}
