using KeraLua;
using Rysy.Graphics;
using Rysy.Mods;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class LoadedStateLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_loaded_state_getSelectedRoom"u8, &GetSelectedRoom);

        lua.Register("_RYSY_loaded_state_getMap"u8, &GetMap);

        lua.Register("_RYSY_loaded_state_getRoomByName"u8, &GetRoomByName);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetSelectedRoom(Lua lua) {
        lua.Push((object?) EditorState.Current?.CurrentRoom ?? false);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetMap(Lua lua) {
        lua.Push(EditorState.Current?.Map);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetRoomByName(Lua lua) {
        var name = lua.FastToString(1);
        var map = EditorState.Current?.Map;

        if (map?.TryGetRoomByName(name) is { } room) {
            lua.Push(room);
            lua.PushInteger(map.Rooms.IndexOf(room) + 1);
        } else {
            lua.PushNil();
            lua.PushNil();
        }
        return 2;
    }
}
