using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("iceBlock")]
public sealed class IceBlock : Entity, IPlaceable {
    public override int Depth => -8500;
    
    public override bool ResizableX => true;
    public override bool ResizableY => true;

    public Color SurfaceColor => "a6fff4".FromRgb();
    //public Color EdgeColor => "6cd6eb".FromRgb();
    public Color CenterColor => "4ca8d6".FromRgb();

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
    
    public static FieldList GetFields() => new(new {

    });

    public static PlacementList GetPlacements() => new("ice_block");
}