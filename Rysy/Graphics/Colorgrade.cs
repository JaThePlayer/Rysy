using Rysy.Mods;

namespace Rysy.Graphics;

public struct Colorgrade {
    public VirtTexture? Texture { get; init; }
    
    public bool IsNone { get; init; }
    
    public static Effect? Effect { get; private set; }

    public static Colorgrade None => new(Gfx.ColorgradeAtlas[$"none"]) {
        IsNone = true,
    };
    
    public Colorgrade(VirtTexture? texture) {
        Texture = texture;

        if (Effect is null) {
            var vanilla = ModRegistry.VanillaMod.Filesystem;
            var path = Path.Combine(vanilla.Root, "Effects", "ColorGrade");
            
            Effect = RysyEngine.Instance.Content.Load<Effect>(path);
        }
    }

    public static Colorgrade FromPath(string path) {
        return Gfx.ColorgradeAtlas.TryGet(path, out var tex) ? new Colorgrade(tex) : None;
    }

    public Effect? Set() {
        if (IsNone)
            return null;
        
        Set(this, this, 0f);

        return Effect;
    }
    
    public static void Set(Colorgrade fromTex, Colorgrade toTex, float p) {
        if (Effect is null)
            return;
        
        var from = fromTex.Texture?.Texture ?? None.Texture?.Texture;
        var to = toTex.Texture?.Texture ?? None.Texture?.Texture;
        
        if (from == null || to == null)
            return;

        var percent = float.Clamp(p, 0f, 1f);
        var graphics = Gfx.Batch.GraphicsDevice;
        
        if (from == to || percent <= 0f || percent >= 1f)
        {
            Effect.CurrentTechnique = Effect.Techniques["ColorGradeSingle"];
            graphics.Textures[1] = from;
            return;
        }

        Effect.CurrentTechnique = Effect.Techniques["ColorGrade"];
        Effect.Parameters["percent"].SetValue(percent);
        graphics.Textures[1] = from;
        graphics.Textures[2] = to;
    }
}