using KeraLua;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class EntitiesLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_ENTITIES_getAllRegisteredNames"u8, &GetAllRegisteredNames);

        //(rectangles, checkX, checkY, checkWidth, checkHeight) -> bool
        lua.Register("_RYSY_CONNECTED_ENTITIES_hasAdjacent"u8, &HasAdjacent);

        // _RYSY_INTERNAL_getWaterfallHeight(room, x, y) -> number
        // calculates the target height of a waterfall, written in c# for performance.
        lua.Register("_RYSY_INTERNAL_getWaterfallHeight"u8, &GetWaterfallHeight);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetAllRegisteredNames(Lua lua) {
        var entities = PlaceableRegistry.Entities.Value;

        lua.CreateTable(entities.Count, 0);
        var tablePos = lua.GetTop();
        long i = 0;
        foreach (var (sid, _) in entities) {
            lua.PushInteger(i);
            lua.PushString(sid);
            lua.SetTable(tablePos);

            i++;
        }

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int HasAdjacent(Lua lua) {
        List<Rectangle> rectangles;
        if (lua.GetTable(1, "_rysy_rect"u8) != LuaType.Nil) {
            rectangles = lua.UnboxWrapper<ListWrapper<Rectangle>>(lua.GetTop()).Inner;
            lua.Pop(1);
        } else {
            lua.Pop(1);

            rectangles = new List<Rectangle>();
            lua.IPairs((lua, index, loc) => {
                rectangles.Add(lua.ToRectangle(loc));
            }, tableStackLoc: 1);

            lua.PushString("_rysy_rect"u8);
            lua.PushWrapper(new ListWrapper<Rectangle>(rectangles));
            lua.SetTable(1);
        }

        var checkX = (int) lua.ToFloat(2);
        var checkY = (int) lua.ToFloat(3);
        var checkWidth = (int) lua.ToFloat(4);
        var checkHeight = (int) lua.ToFloat(5);
        var checkRect = new Rectangle(checkX, checkY, checkWidth, checkHeight);

        foreach (var r in CollectionsMarshal.AsSpan(rectangles)) {
            if (r.Intersects(checkRect)) {
                lua.PushBoolean(true);
                return 1;
            }
        }

        lua.PushBoolean(false);

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetWaterfallHeight(Lua lua) {
        var room = lua.UnboxRoomWrapper(1);
        var x = lua.ToNumber(2);
        var y = lua.ToNumber(3);
        lua.PushNumber(Entities.Waterfall.GetHeight(room, new((float) x, (float) y)));
        return 1;
    }
}
