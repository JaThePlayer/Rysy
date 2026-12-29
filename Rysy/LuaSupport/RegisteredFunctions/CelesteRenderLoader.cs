using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class CelesteRenderLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_celeste_render_getTileset"u8, &GetTileset);

        lua.Register("_RYSY_celeste_render_getAllTilesetIds"u8, &GetAllTilesetIds);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetTileset(Lua lua) {
        var layer = lua.FastToString(1);
        var id = lua.FastToString(2);

        var autotiler = layer switch {
            "fg" => EditorState.Current?.Map?.FgAutotiler,
            _ => EditorState.Current?.Map?.BgAutotiler
        };

        if (autotiler is null || id is not [var tilesetId, ..] || autotiler.GetTilesetData(tilesetId) is not { } tileset) {
            lua.PushNil();
            return 1;
        }

        lua.PushWrapper(tileset);
        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetAllTilesetIds(Lua lua) {
        var layer = lua.FastToString(1);

        var autotiler = layer switch {
            "fg" => EditorState.Current?.Map?.FgAutotiler,
            _ => EditorState.Current?.Map?.BgAutotiler
        };//

        if (autotiler is null) {
            lua.CreateTable(0, 0);
            return 1;
        }

        lua.CreateTable(autotiler.Tilesets.Count, 0);
        var t = lua.GetTop();
        var i = 0;
        foreach (var (id, _) in autotiler.Tilesets) {
            lua.PushInteger(i + 1);
            lua.PushString(id.ToString());
            lua.SetTable(t);
            i++;
        }

        return 1;
    }
}
