using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("fireBarrier")]
public sealed class FireBarrier : Entity, IPlaceable {
    public override int Depth => -8500;
    
    public override bool ResizableX => true;
    public override bool ResizableY => true;

    public Color SurfaceColor => "ff8933".FromRgb();
    //public Color EdgeColor => "f25e29".FromRgb();
    public Color CenterColor => "d01c01".FromRgb();

    public string ParticleSprite => "particles/bubble";

    public override IEnumerable<ISprite> GetSprites() {
        yield return ISprite.OutlinedRect(Pos, Width, Height, CenterColor, SurfaceColor);
        
        var rand = new Random((int)Pos.SeededRandom());
        var particleCount = (int)(Width * Height * 0.005f);

        for (var i = 0; i < particleCount; i++) {
            var pos = Vector2.One * 4 + new Vector2(rand.NextSingle() * (Width - 8), rand.NextSingle() * (Height - 8));
            var alpha = 0.4f + rand.NextSingle() * 0.4f;
            
            yield return (ISprite.FromTexture(Pos + pos, ParticleSprite) with {
                Color = SurfaceColor * alpha,
            }).Centered();
        }
    }

    public static FieldList GetFields() => new();

    public static PlacementList GetPlacements() => new("fire_barrier");
}
