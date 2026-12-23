using Hexa.NET.ImGui;
using Rysy.Gui;
using Rysy.Selections;
using Rysy.Shared.Collections;

namespace Rysy.Graphics;

/// <summary>
/// Allows rendering PICO-8 text, centered into a rectangle.
/// </summary>
public record struct PicoTextRectSprite : ISprite {
    public int? Depth { get; set; }
    public Color Color { get; set; } = Color.White;
    public Color OutlineColor { get; set; } = default;
    
    public ISprite WithMultipliedAlpha(float alpha) {
        return this with {
            Color = Color * alpha,
            OutlineColor = OutlineColor * alpha,
        };
    }

    public bool IsLoaded => true;

    public string Text;
    public string SupplementaryText;
    public Rectangle Pos;
    public float Scale = 1f;

    public PicoTextRectSprite(string text) {
        Text = text;
    }
    
    public PicoTextRectSprite(string text, Rectangle bounds) {
        Text = text;
        Pos = bounds;
    }

    public void Render() {
        PicoFont.Print(Text, Pos, Color, OutlineColor, Scale, SupplementaryText);
    }

    public void Render(SpriteRenderCtx ctx) {
        if (ctx.Camera is { } cam) {
            if (!cam.IsRectVisible(Pos.MovedBy(ctx.CameraOffset)))
                return;
        }

        if (ctx.ImDrawListPtr.IsNull || !Settings.Instance.HiResTriggerText) {
            Render();
            return;
        }
            
        RenderHighRes(ctx);
    }

    private unsafe void RenderHighRes(SpriteRenderCtx ctx) {
        var cam = ctx.Camera ?? new Camera();
        
        var drawList = ctx.ImDrawListPtr;
        var pos = Pos.MovedBy(ctx.CameraOffset);
            
        var font = ImGui.GetFont();
        var baseFontSize = ImGui.GetFontSize();
        var fontSize = float.Round(baseFontSize * Scale * 4f * cam.Scale / 6f);
        var scale = fontSize / baseFontSize;
        
        if (!float.IsFinite(fontSize) || fontSize <= 1)
            return;
        
        var cursorOffset = drawList == ImGui.GetBackgroundDrawList() ? default : ImGui.GetCursorScreenPos();

        if (pos.Width == 0 && pos.Height == 0) {
            drawList.AddText(
                font.Handle,
                fontSize,
                cam.RealToScreen(pos.Center.ToNVector2()).ToNumerics() + cursorOffset,
                Color.PackedValue,
                Text
            );
            return;
        }

        var safePos = pos;
        safePos.Inflate(-1, -1);
        
        var topLeft = cam.RealToScreen(
            new Vector2(safePos.Left, safePos.Top)
        ).ToNumerics();

        var bottomRight = cam.RealToScreen(
            new Vector2(safePos.Right, safePos.Bottom)
        ).ToNumerics();

        var screenSize = bottomRight - topLeft;
        var wrapWidth = screenSize.X;

        using var lines = WrapText(Text, wrapWidth, font, fontSize);

        var lineHeight = ImGui.GetTextLineHeight() * scale;
        var totalHeight = lines.Count * lineHeight;
        
        bool renderSupplementaryText = !string.IsNullOrEmpty(SupplementaryText)
                                       && ImGuiManager.Themes?.Current?.SupplementaryTextAlpha > 0
                                       && Settings.Instance.SupplementaryTextRendering != Settings.SupplementaryTextRenderModes.NoRender;
        float supplementarySizeX = 0;
        
        var y = topLeft.Y + (screenSize.Y - totalHeight) / 2f;

        if (renderSupplementaryText) {
            supplementarySizeX = ImGui.CalcTextSizeA(
                font,
                fontSize,
                float.MaxValue,
                0f,
                SupplementaryText).X;

            if (supplementarySizeX > screenSize.X)
                renderSupplementaryText = false;
            else if (Settings.Instance?.SupplementaryTextRendering == Settings.SupplementaryTextRenderModes.AlignAll)
                y = topLeft.Y + (screenSize.Y - totalHeight - lineHeight) / 2f;
            else {
                // 2 * scale seems to be a good margin for centering the text if need be
                float supplementaryBottom = y + totalHeight + lineHeight + 2 * scale;
                if (supplementaryBottom > bottomRight.Y) {
                    float overflow = supplementaryBottom - bottomRight.Y;
                    if (y - overflow < topLeft.Y) renderSupplementaryText = false;
                    else y -= overflow;
                }
            }
        }
        
        drawList.PushClipRect(topLeft + cursorOffset, bottomRight + cursorOffset, true);

        foreach (var line in lines)
        {
            var lineWidth = ImGui.CalcTextSizeA(
                font,
                fontSize,
                float.MaxValue,
                0f,
                line
            ).X;
            var x = topLeft.X + (screenSize.X - lineWidth) / 2f;
                
            if (OutlineColor != default) {
                float outlineScale = scale / 2f;
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x, y - outlineScale) + cursorOffset,
                    OutlineColor.PackedValue,
                    line
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x, y + outlineScale) + cursorOffset,
                    OutlineColor.PackedValue,
                    line
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x - outlineScale, y) + cursorOffset,
                    OutlineColor.PackedValue,
                    line
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x + outlineScale, y) + cursorOffset,
                    OutlineColor.PackedValue,
                    line
                );
            }
                
            drawList.AddText(
                font.Handle,
                fontSize,
                new NumVector2(x, y) + cursorOffset,
                Color.PackedValue,
                line
            );
                
            y += lineHeight;
        }

        if (renderSupplementaryText) {
            float x = topLeft.X + (screenSize.X - supplementarySizeX) / 2f;
            float alpha = ImGuiManager.Themes?.Current?.SupplementaryTextAlpha ?? 0.8f;
            
            if (OutlineColor != default) {
                // bring the main text 50% closer to 1 in alpha, because low opacity text looks bad on top of an outline
                alpha += (1f - alpha) * 0.5f;
                float outlineScale = scale / 2f;
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x + outlineScale, y) + cursorOffset,
                    OutlineColor.PackedValue,
                    SupplementaryText
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x - outlineScale, y) + cursorOffset,
                    OutlineColor.PackedValue,
                    SupplementaryText
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x, y + outlineScale) + cursorOffset,
                    OutlineColor.PackedValue,
                    SupplementaryText
                );
                drawList.AddText(
                    font.Handle,
                    fontSize,
                    new NumVector2(x, y - outlineScale) + cursorOffset,
                    OutlineColor.PackedValue,
                    SupplementaryText
                );
            }

            drawList.AddText(
                font.Handle,
                fontSize,
                new NumVector2(topLeft.X + (screenSize.X - supplementarySizeX) / 2f, y) + cursorOffset,
                new Color(Color.R * alpha / 255f, Color.G * alpha / 255f, Color.B * alpha / 255f).PackedValue,
                SupplementaryText
            );
        }

        drawList.PopClipRect();
    }

    private static PooledList<string> WrapText(string text, float maxWidth, ImFontPtr font, float fontSize)
    {
        var lines = new PooledList<string>();

        foreach (var paragraph in text.EnumerateLines())
        {
            if (paragraph.IsEmpty)
            {
                lines.Add("");
                continue;
            }

            var currentLine = "";

            foreach (var word in paragraph.EnumerateSplits(' '))
            {
                if (word.IsEmpty)
                    continue;

                var candidate = string.IsNullOrEmpty(currentLine)
                    ? word.ToString()
                    : $"{currentLine} {word}";

                var candidateWidth = ImGui.CalcTextSizeA(
                    font,
                    fontSize,
                    float.MaxValue,
                    0f,
                    candidate
                ).X;
                
                if (candidateWidth <= maxWidth)
                {
                    currentLine = candidate;
                    continue;
                }

                if (!string.IsNullOrEmpty(currentLine))
                    lines.Add(currentLine);

                currentLine = word.ToString();
            }

            if (!string.IsNullOrEmpty(currentLine))
                lines.Add(currentLine);
        }

        return lines;
    }
    
    public ISelectionCollider GetCollider() => ISelectionCollider.FromRect(Pos);
}
