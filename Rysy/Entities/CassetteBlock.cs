using Rysy.Extensions;
using Rysy.Graphics;
using Rysy.Helpers;
using System;

namespace Rysy.Entities;

[CustomEntity("cassetteBlock")]
public class CassetteBlock : Entity, ISolid, IPlaceable {
    public override int Depth => Depths.Solids;

    public virtual string Sprite => "objects/cassetteblock/solid";

    public int Index => Int("index", 0);

    private Color Color => (Int("index", 0) switch {
        1 => "f049be",
        2 => "fcdc3a",
        3 => "38e04e",
        _ => "49aaf0",
    }).FromRgb();
    public virtual Color ShadeColor => new Color(102, 125, 165);

    private Sprite GetSprite(Vector2 pos, NineSliceLocation loc) {
        var (sx, sy) = loc switch {
            NineSliceLocation.TopLeft => (0, 0),
            NineSliceLocation.TopMiddle => (8, 0),
            NineSliceLocation.TopRight => (16, 0),
            NineSliceLocation.Left => (0, 8),
            NineSliceLocation.Middle => (8, 8),
            NineSliceLocation.Right => (16, 8),
            NineSliceLocation.BottomLeft => (0, 16),
            NineSliceLocation.BottomMiddle => (8, 16),
            NineSliceLocation.BottomRight => (16, 16),

            NineSliceLocation.InnerCornerUpRight => (24, 0),
            NineSliceLocation.InnerCornerUpLeft => (24, 8),
            NineSliceLocation.InnerCornerDownRight => (24, 16),
            NineSliceLocation.InnerCornerDownLeft => (24, 24),
            _ => throw new NotImplementedException(),
        };

        return ISprite.FromTexture(pos, Sprite).CreateSubtexture(sx, sy, 8, 8) with {
            Color = Color,
        };
    }

    public override IEnumerable<ISprite> GetSprites() {
        var index = Index;
        return [
            ISprite.Rect(Pos + Vector2.UnitY * Height, Width, 2, Color.Multiply(ShadeColor)) with {
                Depth = 8990
            },
            ..ConnectedEntityHelper.GetSprites(this, Room.Entities
                .OfType<CassetteBlock>()
                .Where(e => e.Index == index), GetSprite, handleInnerCorners: true)
        ];
    }

    public override bool ResizableX => true;
    public override bool ResizableY => true;
    
    public override Point RecommendedMinimumSize => new(16, 16);

    public static FieldList GetFields() => new(new {
        index = Fields.Dropdown(0, Indexes),
        tempo = 1.0,
    });

    public static PlacementList GetPlacements() => Enumerable.Range(0, 4)
        .Select(i => new Placement($"cassette_block_{i}", new {
            index = i
        }))
        .ToPlacementList();

    private static readonly TranslatedDictionary<int> Indexes = new("rysy.cassetteBlockIndex") {
        0, 1, 2, 3
    };
}
