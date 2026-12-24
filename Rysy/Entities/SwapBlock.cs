using Rysy.Extensions;
using Rysy.Graphics;
using Rysy.Helpers;

namespace Rysy.Entities;

[CustomEntity("swapBlock")]
public class SwapBlock : Entity, ISolid, IPlaceable {
    public override int Depth => -9999;
    public int DepthBack => 8999;

    public override Range NodeLimits => 1..1;

    public Themes Theme => Enum("theme", Themes.Normal);

    
    public virtual string BaseDirectory => Theme == Themes.Moon ? "objects/swapblock/moon" : "objects/swapblock";
    public string BlockSprite(bool node) => $"{BaseDirectory}/block{(!node ? "Red" : "")}";
    public string CenterSprite(bool node) => $"{BaseDirectory}/midBlock{(!node ? "Red" : "")}00";

    public string PathSprite => $"{BaseDirectory}/target";
    public string? PathBackSprite(bool horiz) => Theme switch {
        Themes.Moon => null,
        _ => $"{BaseDirectory}/path{(horiz ? "H" : "V")}"
    };

    protected IEnumerable<ISprite> GetPathSprites() {
        var pos = Pos;
        var nodePos = Nodes[0].Pos;
        var (w, h) = (Width, Height);

        var pathPoint = new Point(
            (int) float.Min(pos.X, nodePos.X),
            (int) float.Min(pos.Y, nodePos.Y)
        );
        var pathRect = new Rectangle(
            pathPoint.X,
            pathPoint.Y,
            (int) float.Max(pos.X + w, nodePos.X + w) - pathPoint.X,
            (int) float.Max(pos.Y + h, nodePos.Y + h) - pathPoint.Y
        );

        var horiz = pos.X != nodePos.X;
        if (PathBackSprite(horiz) is { } texPath) {
            var tex = Gfx.Atlas[texPath];
            for (var x = pathRect.Left; x < pathRect.Right; x += tex.Width) {
                for (var y = pathRect.Top; y < pathRect.Bottom; y += tex.Height) {
                    yield return ISprite.FromTexture(new Vector2(x, y), tex)
                        .CreateSubtexture(0, 0, int.Min(tex.Width, pathRect.Right - x), int.Min(tex.Height, pathRect.Bottom - y));
                }
            }
        }

        yield return ISprite.NineSliceFromTexture(pathRect, PathSprite) with { Color = Color.White * 0.375f };
    }
    
    protected IEnumerable<ISprite> GetBlockSprites(bool node = false) {
        var (w, h) = (Width, Height);
        
        var pos = node ? Nodes[0].Pos : Pos;
        var center = pos + new Vector2(w, h) / 2;

        yield return ISprite.NineSliceFromTexture(Rectangle.MovedTo(pos), BlockSprite(node));
        yield return ISprite.FromTexture(center, CenterSprite(node)).Centered();
    }
    
    public override IEnumerable<ISprite> GetSprites() {
        foreach (var sprite in GetPathSprites().SetDepth(DepthBack))
            yield return sprite;
        foreach (var sprite in GetBlockSprites())
            yield return sprite;
    }
    
    public override IEnumerable<ISprite> GetNodeSprites(int nodeIndex) {
        foreach (var sprite in GetBlockSprites(true))
            yield return sprite.WithMultipliedAlpha(NodeSpriteAlpha);
    }

    public static FieldList GetFields() => new(new {
        theme = Themes.Normal
    });

    public static PlacementList GetPlacements() => IterationHelper.EachName<Themes>()
        .Select(t => new Placement(t.ToLowerInvariant(), new {
            theme = t,
        }))
        .ToPlacementList();

    public enum Themes {
        Normal,
        Moon
    }
}
