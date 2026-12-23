using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("seekerBarrier")]
public class SeekerBarrier : Entity, IPlaceable {
    public Color FillColor => Color.White * 0.15f;
    public Color ParticleColor => Color.White * 0.5f;

    public override int Depth => 0;
    
    public override IEnumerable<ISprite> GetSprites() {
        yield return ISprite.Rect(Pos, Width, Height, FillColor);
        
        var rand = new Random((int)Pos.SeededRandom());
        var particleCount = (int) (Width * Height * 0.0625f);

        for (var i = 0; i < particleCount; i++) {
            var pos = new Vector2(rand.NextSingle() * (Width - 1), rand.NextSingle() * (Height - 1));
            yield return ISprite.Point(Pos + pos, ParticleColor);
        }
    }

    public static FieldList GetFields() => new(new {
        allowStaticMovers = true,
    });

    public static PlacementList GetPlacements() => new("seeker_barrier");
    
    public override bool ResizableX => true;
    public override bool ResizableY => true;
}
