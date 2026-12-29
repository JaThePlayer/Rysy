using Hexa.NET.ImGui;
using Rysy.Components;
using Rysy.Gui.FieldTypes;
using Rysy.Helpers;
using Rysy.History;
using Rysy.Signals;

namespace Rysy.Gui.Windows;

public sealed partial class RoomEditWindow : FormWindow, ISignalListener<HistoryChanged> {
    private readonly Room _room;
    private bool _newRoom;

    private ValidationResult IntersectingRoomPosValidator(FormContext ctx, object? val) {
        var x = ctx.Int("x");
        var y = ctx.Int("y");
        var width = ctx.Int("width");
        var height = ctx.Int("height");
        if (width <= 0 || height <= 0)
            return ValidationResult.Ok;
        
        var bounds = new Rectangle(x, y, width, height);
        
        if (_room.Map.Rooms.Any(r => r != _room && r.Bounds.Intersects(bounds))) {
            return ValidationResult.OverlappingRooms;
        }
        
        return ValidationResult.Ok;
    }
    
    private FieldList GeneralTabFields(RoomAttributes attrs) {
        var fields = new FieldList(new {
            name = Fields.String(attrs.Name).WithValidator(s => RoomNameValid(this, s)),
            color = Fields.Rgb(attrs.DebugColor).WithOptions(CelesteEnums.RoomColors.Zip(CelesteEnums.RoomColorNames).Select(x => (x.First, new Searchable(x.Second)))),
            //c = new RoomDebugColorField(attrs.C),
            
            x = Fields.Int(attrs.X).WithDisplayScale(8).WithValidator(IntersectingRoomPosValidator),
            y = Fields.Int(attrs.Y).WithDisplayScale(8).WithValidator(IntersectingRoomPosValidator),
            width = Fields.Int(attrs.Width).WithMin(8).WithDisplayScale(8).WithRecommendedMin(8*40),
            height = Fields.Int(attrs.Height).WithMin(8).WithDisplayScale(8).WithRecommendedMin(8*23).WithValidator(static (
                ctx, _) => {
                if (ctx.FormTarget is not Room { Attributes: { } attrs})
                    return ValidationResult.Ok;

                if (attrs is { Space: true, NoSpaceWrap: false, Height: < 8 * 26 }) {
                    return ValidationResult.RoomHeightWithScreenWrapTooSmall;
                }
                
                return ValidationResult.Ok;
            }),
            
            cameraOffsetX = attrs.CameraOffsetX,
            cameraOffsetY = attrs.CameraOffsetY,
            
            windPattern = attrs.WindPattern,
            dark = attrs.Dark,
            disableDownTransition = attrs.DisableDownTransition,
            underwater = attrs.Underwater,
            checkpoint = attrs.Checkpoint,
            space = attrs.Space,
            spaceSkipWrap = Fields.Bool(attrs.NoSpaceWrap).MakeDisabled(ctx => !ctx.Bool("space")),
            spaceSkipGravity = Fields.Bool(attrs.NoSpaceGravity).MakeDisabled(ctx => !ctx.Bool("space")),
            
            __musicSep = new PaddingField("Music"),

            music = Fields.Dropdown(attrs.Music, CelesteEnums.Music, editable: true),
            musicProgress = Fields.Int(attrs.MusicProgress).WithMin(-1),
            ambience = Fields.Dropdown(attrs.Ambience, CelesteEnums.Ambience, editable: true),
            ambienceProgress = Fields.Int(attrs.AmbienceProgress).WithMin(-1),
            alt_music = Fields.Dropdown(attrs.AltMusic, CelesteEnums.Music, editable: true),
            delayAltMusicFade = attrs.DelayAltMusicFade,
            musicLayer1 = attrs.MusicLayer1,
            musicLayer2 = attrs.MusicLayer2,
            musicLayer3 = attrs.MusicLayer3,
            musicLayer4 = attrs.MusicLayer4,
            whisper = attrs.Whisper,
        });
        
        var tooltipKeyPrefix = "room.description";
        var nameKeyPrefix = "room.attribute";
        fields.AddTranslations(tooltipKeyPrefix, nameKeyPrefix, tooltipKeyPrefix, nameKeyPrefix);

        return fields;
    }

    private static ValidationResult RoomNameValid(RoomEditWindow window, string? name) {
        if (string.IsNullOrWhiteSpace(name))
            return ValidationResult.CantBeNull;

        if (window._room.Map.Rooms.Any(r => r != window._room && r.Name == name)) {
            return ValidationResult.DuplicateRoomName;
        }
        
        return ValidationResult.Ok;
    }
    
    private static string GetTitle(Room room) => "rysy.windows.roomEditWindow.title".TranslateFormatted(room.Name);

    public RoomEditWindow(EditorState editorState, Room room, bool newRoom) : base(GetTitle(room)) {
        var attrs = room.Attributes.Copy();

        if (newRoom) {
            // Try to guess a new room name
            attrs.Name = room.Map.GuessNewRoomNameFromParent(room) ?? attrs.Name;
        }
        
        _room = room;
        _newRoom = newRoom;

        Target = _room;
        Init(GeneralTabFields(attrs));
        
        OnChanged += edited => {
            room.Attributes.Data.SetOverlay(null);
            _newRoom = false;
            
            foreach (var (k, v) in edited) {
                attrs.Data[k] = v;
            }
            
            editorState.History?.ApplyNewAction(new RoomAttributeChangeAction(room, attrs));
            if (newRoom) {
                editorState.CurrentRoom = room;
            }
        };

        OnLiveUpdate += edited => {
            room.Attributes.Data.SetOverlay(edited);
        };
    }

    protected internal override void Removed() {
        _room.Attributes.Data.SetOverlay(null);
        base.Removed();
    }

    private void ReevaluateEditedValues() {
        EditedValues.Clear();

        if (!_newRoom && !_room.Map.Rooms.Contains(_room))
            RemoveSelf();

        ReevaluateChanged(_room.Attributes.Data);
        Name = GetTitle(_room);
    }

    public void OnSignal(HistoryChanged signal) {
        ReevaluateEditedValues();
    }
}

internal sealed record RoomDebugColorField : Field {
    public RoomDebugColorField(int def) {
        _default = def;
    }
    
    private int _default;
    
    public override object GetDefault() => _default;

    public override void SetDefault(object newDefault) {
        _default = Convert.ToInt32(newDefault, CultureInfo.InvariantCulture);
    }

    protected override object? DoRenderGui(string fieldName, object value) {
        var c = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        object? ret = null;
        
        var colors = CelesteEnums.RoomColors;
        var colorNames = CelesteEnums.RoomColorNames;
        
        ImGui.ColorButton(colorNames[c], colors[c].ToNumVec4());
        ImGui.SameLine();
        if (ImGui.BeginCombo("Color", "", ImGuiComboFlags.NoPreview).WithTooltip(Tooltip)) {
            var oldStyles = ImGuiManager.PopAllStyles();
            
            for (int i = 0; i < colors.Length; i++) {
                if (ImGui.ColorButton(colorNames[i], colors[i].ToNumVec4())) {
                    c = i;
                    ret = c;
                }
                ImGui.SameLine();
            }
            ImGui.EndCombo();
            ImGuiManager.PushAllStyles(oldStyles);
        }

        return ret;
    }

    public override Field CreateClone() => this with { };
}
