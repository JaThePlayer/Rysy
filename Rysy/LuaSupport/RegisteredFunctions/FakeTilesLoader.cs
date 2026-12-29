using KeraLua;
using Rysy.Graphics;
using Rysy.Helpers;
using Rysy.Layers;
using Rysy.Mods;
using Rysy.Tools;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class FakeTilesLoader {
    public static unsafe void Register(Lua lua) {
        lua.Register("_RYSY_fake_tiles_get"u8, &Get);

        //_RYSY_fakeTilesTileMaterialForLayer(string layer) -> string
        lua.Register("_RYSY_fakeTilesTileMaterialForLayer"u8, &TileMaterialForLayer);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Get(Lua lua) {
        var layer = lua.FastToString(1);
        lua.PushWrapper(new LuaTilesetsDictionaryWrapper(layer == "tilesFg" ? TileLayer.Fg : TileLayer.Bg));

        return 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int TileMaterialForLayer(Lua lua) {
        var layer = lua.FastToString(1);

        var rysyLayerName = layer switch {
            "tilesFg" => EditorLayers.Fg.Name,
            "tilesBg" => EditorLayers.Bg.Name,
            _ => null,
        };

        if (rysyLayerName is null
            || RysyState.Scene.Get<ToolHandler>() is not { } toolHandler
            || toolHandler.GetTool<TileTool>() is not { } tileTool
            || Persistence.Instance?.Get(tileTool.GetPersistenceMaterialKeyForLayer(rysyLayerName), (object) null!)?.ToString() is not { } mat) {
            lua.PushNil();
            return 1;
        }

        lua.PushString(mat);
        return 1;
    }
}
