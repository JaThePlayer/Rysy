using Rysy.Components;
using Rysy.Gui;
using Rysy.Signals;

namespace Rysy.Graphics;

public class Camera : ISignalListener<ViewportChanged> {
    public static Camera Dummy { get; } = new();

    private XnaVector2 _pos;
    public XnaVector2 Pos => _pos;

    public float Scale {
        get;
        set {
            field = value;
            RecalculateMatrix();
        }
    } = 1f;

    private Viewport _viewport = RysyState.GraphicsDevice?.Viewport ?? new Viewport();
    public Viewport Viewport {
        get => _viewport;
        set {
            _viewport = value;
            RecalculateMatrix();
        }
    }

    public Camera() {
        RecalculateMatrix();
    }

    private bool _listeningToViewportChanges;

    public Camera ListenToViewportChanges() {
        _listeningToViewportChanges = true;
        return this;
    }

    public Camera(Viewport viewport) {
        _viewport = viewport;

        RecalculateMatrix();
    }

    /// <summary>
    /// The inverse of <see cref="Matrix"/>
    /// </summary>
    public Matrix Inverse => Matrix.Invert(Matrix);

    private Matrix _matrix;
    public Matrix Matrix => _matrix;
          

    private void RecalculateMatrix() {
        _matrix = Matrix.CreateTranslation(-MathF.Floor(Pos.X), -MathF.Floor(Pos.Y), 0f)
        * Matrix.CreateScale(Scale);
    }
    /// <summary>
    /// Moves the camera the specified amount.
    /// </summary>
    public void Move(XnaVector2 amount) {
        _pos += amount;

        RecalculateMatrix();
    }

    /// <summary>
    /// Moves the camera to the specified position.
    /// </summary>
    public void Goto(XnaVector2 position) {
        _pos = position;

        RecalculateMatrix();
    }

    /// <summary>
    /// Centers the camera on the specified REAL position.
    /// </summary>
    /// <param name="position">The position to center on.</param>
    public void CenterOnRealPos(XnaVector2 position) {
        var centerScreen = ImGuiManager.GetCentralNodeBounds().Center.ToVector2();
        // var centerScreen = new Vector2(Viewport.Width / 2, Viewport.Height / 2);
        var centerWorld = centerScreen / Scale;
        _pos = (position - centerWorld).Floored();

        RecalculateMatrix();
    }

    public void CenterOnScreenPos(XnaVector2 position) {
        CenterOnRealPos(ScreenToReal(position));
    }

    public void CenterOnMousePos(Input? input = null) {
        input ??= Input.Global;

        CenterOnScreenPos(input.Mouse.Pos.ToVector2());
    }

    /// <summary>
    /// Zooms the camera in.
    /// </summary>
    public void ZoomIn(Input? input = null) {
        var newScale = Scale switch { 
            4f => 6f,
            var other => (other * 2f).AtMost(512f)
        };

        if (newScale > 1f)
            newScale = newScale.Floor();

        DoZoom(newScale, input);
    }

    public void Zoom(float newZoom) {
        var rp = ScreenToReal(Viewport.Bounds.Size().ToVector2() / 2f);
        Scale = newZoom;
        var rp2 = ScreenToReal(Viewport.Bounds.Size().ToVector2() / 2f);

        _pos += rp - rp2;

        RecalculateMatrix();
    }

    private void DoZoom(float newZoom, Input? input = null) {
        input ??= Input.Global;

        var rp = ScreenToReal(input.Mouse.Pos.ToVector2());
        Scale = newZoom;
        var rp2 = ScreenToReal(input.Mouse.Pos.ToVector2());

        _pos += rp - rp2;

        RecalculateMatrix();
    }

    /// <summary>
    /// Zooms the camera out.
    /// </summary>
    public void ZoomOut(Input? input = null) {
        var newScale = Scale switch {
            8f => 6f,
            6f => 4f,
            var other => (other / 2f).AtLeast(1f / 4098f)
        };

        DoZoom(newScale, input);
    }

    /// <summary>
    /// Converts a real (level/map) position to a position on the screen.
    /// </summary>
    /// <param name="pos">The position to convert.</param>
    /// <returns>The converted position.</returns>
    public XnaVector2 RealToScreen(XnaVector2 pos) => XnaVector2.Transform(pos, Matrix);

    /// <summary>
    /// Converts a screen position to a real (level/map) position.
    /// </summary>
    public XnaVector2 ScreenToReal(XnaVector2 pos) => XnaVector2.Transform(pos, Inverse);
    public Point ScreenToReal(Point pos) => XnaVector2.Transform(pos.ToVector2(), Inverse).ToPoint();
    public Rectangle ScreenToReal(Rectangle rect) {
        var (x, y) = RealToScreen(rect.Location.ToVector2());
        var w = rect.Width * Scale;
        var h = rect.Height * Scale;

        return new((int) x, (int) y, (int) w, (int) h);
    }

    /// <summary>
    /// Checks whether the given rectangle is visible inside of the camera at a given camera position
    /// </summary>
    public bool IsRectVisible(Rectangle rect) {
        var (x, y) = RealToScreen(rect.Location.ToVector2());
        var w = rect.Width * Scale;
        var h = rect.Height * Scale;

        return Viewport.Bounds.Intersects(new Rectangle((int) x, (int) y, (int) w, (int) h));
    }

    /// <summary>
    /// Checks whether the given rectangle is fully visible inside of the camera at a given camera position
    /// </summary>
    public bool IsRectContained(Rectangle rect) {
        var (x, y) = RealToScreen(rect.Location.ToVector2());
        var w = rect.Width * Scale;
        var h = rect.Height * Scale;

        return Viewport.Bounds.Contains(new Rectangle((int) x, (int) y, (int) w, (int) h));
    }

    /// <summary>
    /// Checks whether the given rectangle is visible inside of the camera at a given camera position
    /// </summary>
    public bool IsPointVisible(XnaVector2 point) {
        var (x, y) = RealToScreen(point);

        return Viewport.Bounds.Contains(new Vector2(x,y));
    }

    /// <summary>
    /// Checks whether the given rectangle is visible inside of the camera at a given camera position
    /// </summary>
    public bool IsRectVisible(Vector2 pos, int width, int height) {
        var (x, y) = RealToScreen(pos);
        var w = width * Scale;
        var h = height * Scale;

        return Viewport.Bounds.Intersects(new Rectangle((int) x, (int) y, (int) w, (int) h));
    }

    public void HandleMouseMovement(Input input) {
        // Right click drag - move camera
        if (input.Mouse.Right.Held() && input.Mouse.PositionDelta != default) {
            Move(-input.Mouse.PositionDelta.ToNVector2() / Scale);
        }

        // Handle touchpad panning
        if (input.Mouse.TouchpadPan != default) {
            var pan = input.Mouse.TouchpadPan;
            pan.X = -pan.X;
            Move(-(pan * 32f * Settings.Instance.TouchpadPanSpeed / 100f) / Scale);
        }
    }

    public void CreateCameraHotkeys(HotkeyHandler hotkeys) {
        // Windows converts a pinch gesture to ctrl+scrollwheel, make sure this is supported.
        hotkeys.AddHotkeyFromSettings("zoomIn", "scrollup|ctrl+scrollup", () => ZoomIn(hotkeys.Input));
        hotkeys.AddHotkeyFromSettings("zoomOut", "scrolldown|ctrl+scrolldown", () => ZoomOut(hotkeys.Input));
        hotkeys.AddHotkeyFromSettings("zoomRealScale", "", () => Zoom(6f));
    }

    public void OnSignal(ViewportChanged signal) {
        if (_listeningToViewportChanges) {
            _viewport = signal.Viewport;
            RecalculateMatrix();
        }
    }

    public Camera Clone() {
        return new Camera(Viewport) {
            Scale = Scale,
            _pos = Pos,
        };
    }
}