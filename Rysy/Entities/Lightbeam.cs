using Rysy.Extensions;
using Rysy.Graphics;
using Rysy.Helpers;
using Rysy.Selections;

namespace Rysy.Entities;

[CustomEntity("lightbeam")]
public sealed class Lightbeam : Entity, IPlaceable {
    public override int Depth => 0;

    public override bool ResizableX => true;
    public override bool ResizableY => true;

    private VirtTexture texture => Gfx.Atlas["util/lightbeam"];
    private Color color => new(0.8f, 1f, 1f, 1f);

    private ISprite GetBeamTexture(float offset, float width, float length, float alpha) {
        var angle = Float("rotation").ToRad();
        var pos = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (offset + width/2);
        return ISprite.FromTexture(Pos + pos, texture) with {
            Rotation = angle + MathHelper.PiOver2,
            Color = color * alpha,
            Scale = new(length / texture.Width, width),
            Origin = default,
        };
    }
    
    public override IEnumerable<ISprite> GetSprites() {
        yield return GetBeamTexture(0f, Width, Height - 4, 0.4f);

        var rand = new Random((int)Pos.SeededRandom());
        
        for (var i = 0; i < Width; i += 4) {
            var offset = float.Round((-0.5f + rand.NextSingle() * 1f) * Width);
            var width = float.Round(1f + rand.NextSingle() * 7f);
            var length = Height - float.Round(4f + rand.NextSingle() * 8f);
            var alpha = 0.3f + rand.NextSingle() * 0.6f;

            yield return GetBeamTexture(offset, width, length, alpha);
        }
    }

    public override ISelectionCollider GetMainSelection() => ISelectionCollider.FromSprite((Sprite)GetSprites().First());

    public static FieldList GetFields() => new(new {
        flag = "",
        rotation = 0.0f
    });

    public static PlacementList GetPlacements() => new("lightbeam");

    public override Entity? RotatePreciseBy(float angleRad, Vector2 origin) => CloneWith(pl => pl["rotation"] = Float("rotation") + angleRad.RadToDegrees());
}