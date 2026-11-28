using Hexa.NET.ImGui;

namespace Rysy.Graphics;

/// <summary>
/// Stores the context for <see cref="ISprite"/> rendering
/// </summary>
public record SpriteRenderCtx(Camera? Camera, Vector2 CameraOffset, Room? Room, bool Animate) {
    private static SpriteRenderCtx? _animated;
    private static SpriteRenderCtx? _unanimated;

    public static SpriteRenderCtx Default(bool? animated = null) {
        animated ??= Settings.Instance?.Animate ?? false;

        return animated switch {
            true => _animated ??= new(null, default, null, true),
            false => _unanimated ??= new(null, default, null, false)
        };
    }

    public float Time => Animate ? RysyEngine.Scene.TimeActive : 0f;

    public SpriteRenderCtx DrawImGuiToBackground() {
        ImDrawListPtr = ImGui.GetBackgroundDrawList();
        return this;
    }
    
    public SpriteRenderCtx DrawImGuiToForeground() {
        ImDrawListPtr = ImGui.GetForegroundDrawList();
        return this;
    }
    
    public SpriteRenderCtx DrawImGuiToCurrentWindow() {
        ImDrawListPtr = ImGui.GetWindowDrawList();
        return this;
    }
    
    public ImDrawListPtr ImDrawListPtr { get; set; } = ImDrawListPtr.Null;
}