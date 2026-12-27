using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("dreamBlock")]
public class DreamBlock : Entity, ISolid, IPlaceable {
    public virtual Color FillColor => Color.Black;

    public virtual Color OutlineColor => Color.White;

    public override int Depth => Bool("below") ? 5000 : -11000;

    public override Range NodeLimits => 0..1;
    
    public virtual string BaseDirectory => "objects/dreamblock";

    public static FieldList GetFields() => new(new {
        fastMoving = false,
        below = false,
        oneUse = false,
    });

    private static Color GetColor(Random random, int layer) {
        switch (layer) {
            case 0:
                return random.ChooseFrom(["ffef11", "ff00d0", "08a310"]).FromRgb();
            case 1:
                return random.ChooseFrom(["5fcde4", "7fb25e", "E0564C"]).FromRgb();
            case 2:
                return random.ChooseFrom(["5b6ee1", "cc3b3b", "7daa64"]).FromRgb();
        }
        return Color.Black;
    }
    
    public override IEnumerable<ISprite> GetSprites() {
        yield return ISprite.Rect(Pos, Width, Height, FillColor);
        
        var rand = new Random((int)Pos.SeededRandom());
        var particleCount = (int) (Width / 8f * (Height / 8f) * 0.7f);

        for (var i = 0; i < particleCount; i++) {
            var pos = Vector2.One * 2 + new Vector2(rand.NextSingle() * (Width - 4), rand.NextSingle() * (Height - 4));
            var layer = rand.ChooseFrom([0, 1, 1, 2, 2, 2]);
            var timeOffset = rand.NextSingle();
            //var color = Color.LightGray * (0.5f + layer / 2f * 0.5f);
            var color = GetColor(rand, layer);

            var frame = 0;
            if (layer == 0) {
                frame = (int)(timeOffset * 4f);
                if (frame == 3) frame = 1;
            } else if (layer == 1) {
                frame = (int)(timeOffset * 2f);
            }
            
            var subtexture = new Rectangle(0 + 7 * frame, 0, 7, 7);
            
            yield return (ISprite.FromTexture(Pos + pos, $"{BaseDirectory}/particles") with {
                Color = color,
            }).Centered().CreateSubtexture(subtexture);
        }
        
        yield return ISprite.OutlinedRect(Pos, Width, Height, Color.Transparent, OutlineColor);
        yield return ISprite.OutlinedRect(Pos + Vector2.One, Width - 2, Height - 2, Color.Transparent, FillColor);

        yield return ISprite.Point(Pos + new Vector2(1, 1), OutlineColor);
        yield return ISprite.Point(Pos + new Vector2(Width - 2, 1), OutlineColor);
        yield return ISprite.Point(Pos + new Vector2(1, Height - 2), OutlineColor);
        yield return ISprite.Point(Pos + new Vector2(Width - 2, Height - 2), OutlineColor);
    }

    public static PlacementList GetPlacements() => [
        new Placement("dream_block") {
            AlternativeNames = [ "space_jam" ]
        }
    ];

    public override bool ResizableX => true;
    public override bool ResizableY => true;
}
