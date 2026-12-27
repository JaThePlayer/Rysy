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
    public int DepthBack => Depths.SolidsBelow;

    public override Range NodeLimits => 1..1;

    private bool Moon => Enum("theme", Themes.Normal) == Themes.Moon;

    public virtual string BaseDirectory => Moon ? "objects/zipmover/moon" : "objects/zipmover";
    public virtual Color FillColor => Color.Black;
    public virtual Color OutlineColor => Moon ? Color.Transparent : Color.Black;
    public virtual Color RopeColor => "663931".FromRgb();
    public virtual Color RopeLightColor => "9b6157".FromRgb();

    public virtual string CogPath(string baseDirectory) => $"{baseDirectory}/cog";
    public virtual string LightPath(string baseDirectory, bool node = false) => $"{baseDirectory}/light{(node ? "03" : "01")}";
    public virtual string BlockPath(string baseDirectory) => $"{baseDirectory}/block";
    public virtual string InnerCogPath(string baseDirectory) => $"{baseDirectory}/innercog";

    private float mod(float x, float m) {
        return (x % m + m) % m;
    }

    protected IEnumerable<ISprite> GetBlockSprites(bool node = false) {
        var pos = node ? Nodes[0].Pos : Pos;
        
        var w = Width;
        var h = Height;
        var baseDir = BaseDirectory;
        
        yield return ISprite.Rect(pos - Vector2.One, w + 2, h + 2, OutlineColor) with { Depth = DepthBack };
        
        yield return ISprite.Rect(pos + Vector2.One, w - 2, h - 2, FillColor);

        var rot = 0f;
        var innerCogSprites = Gfx.Atlas.GetSubtextures(InnerCogPath(baseDir));
        for (var y = 4; y <= h - 4; y += 8) {
            for (var x = 4; x <= w - 4; x += 8) {
                var frame = (int)(mod(rot / MathHelper.PiOver2, 1f) * innerCogSprites.Count);
                
                var clipTopLeft = Vector2.Max(new Vector2(8, 8) - new Vector2(x, y), Vector2.Zero);
                var clipBottomRight = Vector2.Max(new Vector2(x, y) - new Vector2(w - 8, h - 8), Vector2.Zero);
                var subtex = new Rectangle(
                    (int)clipTopLeft.X, (int)clipTopLeft.Y,
                    12 - (int)clipTopLeft.X - (int)clipBottomRight.X, 12 - (int)clipTopLeft.Y - (int)clipBottomRight.Y
                );

                yield return (ISprite.FromTexture(pos + new Vector2(x, y) - Vector2.One * 6 + clipTopLeft, innerCogSprites[frame]) with {
                    Color = Color.White * ((x + y) % 16 < 8 ? .5f : 1f),
                }).CreateSubtexture(subtex);
                
                rot += float.Pi / 3;
            }
        }

        yield return ISprite.NineSliceFromTexture(Rectangle.MovedTo(pos), BlockPath(baseDir));

        yield return ISprite.FromTexture(pos + new Vector2(w / 2, 0), LightPath(baseDir, node)) with {
            Origin = new(.5f, 0f)
        };
    }

    protected IEnumerable<ISprite> GetRopeSprites(Vector2 off, Color? color = null) {
        if (Nodes.Count < 1) yield break;

        var pos = Center;
        var nodePos = Nodes[0].Pos + new Vector2(Width, Height) / 2;
        var forward = (nodePos - pos).Normalized();
        var left = new Vector2(-forward.Y, forward.X);
        var right = new Vector2(forward.Y, -forward.X);

        yield return ISprite.Line(pos + off + left * 3f, nodePos + off + left * 3f, color ?? RopeColor);
        yield return ISprite.Line(pos + off + right * 4f, nodePos + off + right * 4f, color ?? RopeColor);

        for (var dist = 4f; dist < (nodePos - pos).Length(); dist += 4f) {
            var to = pos + off + left * 4f + forward * dist;
            var from = nodePos + off + right * 4f + -forward * dist;
            yield return ISprite.Line(to, to + forward * 2f, color ?? RopeLightColor);
            yield return ISprite.Line(from, from + -forward * 2f, color ?? RopeLightColor);
        }
    }

    protected IEnumerable<ISprite> GetCogSprites(Vector2 pos) {
        yield return ISprite.FromTexture(pos, CogPath(BaseDirectory)).Centered().MovedBy(0, 1f) with { Color = Color.Black };
        yield return ISprite.FromTexture(pos, CogPath(BaseDirectory)).Centered();
    }
    
    public override IEnumerable<ISprite> GetSprites() {
        return GetBlockSprites();
    }
    
    public override IEnumerable<ISprite> GetNodeSprites(int nodeIndex) {
        foreach (var sprite in GetCogSprites(Nodes[nodeIndex] + new Vector2(Width, Height)/2).SetDepth(DepthBack))
            yield return sprite;
        foreach (var sprite in GetBlockSprites(true))
            yield return sprite.WithMultipliedAlpha(NodeSpriteAlpha);
    }
    
    public override IEnumerable<ISprite> GetNodePathSprites() {
        foreach (var sprite in GetRopeSprites(Vector2.UnitY, Color.Black).SetDepth(DepthBack))
            yield return sprite;
        foreach (var sprite in GetRopeSprites(Vector2.Zero).SetDepth(DepthBack))
            yield return sprite;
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
