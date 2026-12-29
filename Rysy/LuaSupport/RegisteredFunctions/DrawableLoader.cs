using Rysy.Graphics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Rysy.LuaSupport.RegisteredFunctions;

internal static class DrawableLoader {
    public static unsafe void Register(Lua lua) {
        // _RYSY_DRAWABLE_getTextureSize(texturePath, atlaspath) -> number, number, number, number, number, number
        // gets the clip rectangle and draw offset for a texture, potentially causing preloading.
        lua.Register("_RYSY_DRAWABLE_getTextureSize"u8, &GetTextureSize);

        // _RYSY_DRAWABLE_getRectangle(drawableSprite) -> number, number, number, number
        // gets the render rectangle for a given sprite
        lua.Register("_RYSY_DRAWABLE_getRectangle"u8, &GetRectangle);

        // _RYSY_DRAWABLE_exists(string texturepath, string atlasName) -> bool - checks if a texture exists
        lua.Register("_RYSY_DRAWABLE_exists"u8, &Exists);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetTextureSize(Lua lua) {
        var path = lua.FastToString(1);
        var atlasName = lua.FastToString(2);

        var texture = Gfx.Atlas[path];
        var clipRect = texture.ClipRect;

        lua.PushNumber(clipRect.X);
        lua.PushNumber(clipRect.Y);
        lua.PushNumber(clipRect.Width);
        lua.PushNumber(clipRect.Height);
        lua.PushNumber(texture.DrawOffset.X);
        lua.PushNumber(texture.DrawOffset.Y);

        // x,y,w,h,offX,offY
        return 6;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GetRectangle(Lua lua) {
        var top = lua.GetTop();

        var sprite = LonnDrawables.LuaToSprite(lua, top);
        var rect = sprite.GetRenderRect() ?? new Rectangle(0, 0, 0, 0);

        lua.PushNumber(rect.X);
        lua.PushNumber(rect.Y);
        lua.PushNumber(rect.Width);
        lua.PushNumber(rect.Height);

        // x,y,w,h
        return 4;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int Exists(Lua lua) {
        var texture = lua.FastToString(1, callMetamethod: false);
        var atlas = lua.FastToString(2, callMetamethod: false);
            
        // TODO: handle different atlases

        lua.PushBoolean(Gfx.Atlas.TryGetWithoutTryingFrames(texture, out _));

        return 1;
    }
}