using Rysy.Helpers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class MiscLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_INTERNAL_addCelesteEnumValue"u8, &AddCelesteEnumValue);

        lua.Register("_RYSY_INTERNAL_makeWrapperShallowCopy"u8, &MakeWrapperShallowCopy);

        // _RYSY_log(status, message) -> nothing - implements logging.log
        lua.Register("_RYSY_log"u8, &Log);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AddCelesteEnumValue(Lua lua) {
        var enumName = lua.FastToString(1);
        var key = lua.FastToString(2);
        var value = lua.ToCSharp(3);

        CelesteEnums.SetFromLua(enumName, key, value);

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int MakeWrapperShallowCopy(Lua lua) {
        var wrapper = lua.UnboxWrapper(1);

        lua.PushWrapper(new ShallowCopyWrapper(wrapper));
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Log(Lua lua) {
        var status = lua.FastToString(1);
        var message = lua.FastToString(2);

        var logLevel = status switch {
            "DEBUG" => LogLevel.Debug,
            "INFO" => LogLevel.Info,
            "WARNING" => LogLevel.Warning,
            "ERROR" => LogLevel.Error,
            _ => LogLevel.Debug,
        };

        /*
        lua.GetInfo("Sn", 2);
        var debugInfoLoc = lua.GetTop();

        var lineNumber = lua.PeekTableIntValue(debugInfoLoc, "linedefined") ?? -1;
        var source = lua.PeekTableStringValue(debugInfoLoc, "short_src") ?? "";
        var funcName = lua.PeekTableStringValue(debugInfoLoc, "name") ?? "";

        lua.Pop(1);

        Logger.Write("Lua", logLevel, message, callerMethod: funcName, callerFile: source, lineNumber: lineNumber);*/

        Logger.Write("Lua", logLevel, message);

        return 0;
    }
}
