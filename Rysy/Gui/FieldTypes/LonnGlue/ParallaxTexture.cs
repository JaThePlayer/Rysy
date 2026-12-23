using Rysy.Helpers;
using Rysy.Stylegrounds;

namespace Rysy.Gui.FieldTypes.LonnGlue;

/// <summary>
/// Only exists for parallax.lua to provide a dynamic dropdown.
/// </summary>
internal sealed record ParallaxTextureFieldGlue : ILonnField {
    public static string Name => "__rysy_parallaxTexture";

    public static Field Create(object? def, IUntypedData fieldInfoEntry) {
        return Parallax.GetParallaxAtlasPathField();
    }
}
