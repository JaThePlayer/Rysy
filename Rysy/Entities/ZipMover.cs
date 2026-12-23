using Rysy.Extensions;
using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("zipMover")]
public class ZipMover : Entity, ISolid, IPlaceable {
    public enum Themes {
        Normal, Moon
    }

    public override int Depth => Depths.Solids;

    public override Range NodeLimits => 1..1;

    private bool Moon => Enum("theme", Themes.Normal) == Themes.Moon;

    public virtual string BaseDirectory => Moon ? "objects/zipmover/moon" : "objects/zipmover";
    public virtual Color FillColor => Color.Black;
    public virtual Color OutlineColor => Moon ? Color.Transparent : Color.Black;

    public virtual string CogPath(string baseDirectory) => $"{baseDirectory}/cog";
    public virtual string LightPath(string baseDirectory) => $"{baseDirectory}/light01";
    public virtual string BlockPath(string baseDirectory) => $"{baseDirectory}/block";
    public virtual string InnerCogPath(string baseDirectory) => $"{baseDirectory}/innercog";
    public virtual int InnerCogFrames => Moon ? 7 : 12;

    private float mod(float x, float m) {
        return (x % m + m) % m;
    }
    
    public override IEnumerable<ISprite> GetSprites() {
        var w = Width;
        var h = Height;
        var baseDir = BaseDirectory;
        
        yield return ISprite.Rect(Pos - Vector2.One, w + 2, h + 2, OutlineColor);
        
        yield return ISprite.Rect(Pos + Vector2.One, w - 1, h - 1, FillColor);

        var rot = 0f;
        for (var y = 4; y <= Height - 4; y += 8) {
            for (var x = 4; x <= Width - 4; x += 8) {
                var frame = (int)(mod(rot / (float.Pi / 2), 1f) * InnerCogFrames);
                
                var clipTopLeft = Vector2.Max(new Vector2(8, 8) - new Vector2(x, y), Vector2.Zero);
                var clipBottomRight = Vector2.Max(new Vector2(x, y) - new Vector2(Width - 8, Height - 8), Vector2.Zero);
                var subtex = new Rectangle(
                    (int)clipTopLeft.X, (int)clipTopLeft.Y,
                    12 - (int)clipTopLeft.X - (int)clipBottomRight.X, 12 - (int)clipTopLeft.Y - (int)clipBottomRight.Y
                );

                yield return (ISprite.FromTexture(Pos + new Vector2(x, y) - Vector2.One * 6 + clipTopLeft, $"{InnerCogPath(baseDir)}{frame:D2}") with {
                    Color = Color.White * ((x + y) % 16 < 8 ? .5f : 1f),
                }).CreateSubtexture(subtex);
                
                rot += float.Pi / 3;
            }
        }

        yield return ISprite.NineSliceFromTexture(Rectangle, BlockPath(baseDir));

        yield return ISprite.FromTexture(Pos + new Vector2(w / 2, 0), LightPath(baseDir)) with {
            Origin = new(.5f, 0f)
        };
    }

    public override Point MinimumSize => new(8, 8);

    public override Point RecommendedMinimumSize => new(16, 16);

    public static FieldList GetFields() => new(new {
        theme = Themes.Normal
    });

    public static PlacementList GetPlacements() => IterationHelper.EachName<Themes>()
        .Select(theme => new Placement(theme.ToLowerInvariant(), new {
            theme = theme
        }))
        .ToPlacementList();
}
