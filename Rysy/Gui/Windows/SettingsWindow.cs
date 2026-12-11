using Hexa.NET.ImGui;
using Rysy.Gui.FieldTypes;
using Rysy.Helpers;
using Rysy.Mods;
using Rysy.Platforms;
using Rysy.Scenes;
using Rysy.Tools;

namespace Rysy.Gui.Windows;
public sealed class SettingsWindow : Window {
    private const string RequiresReload = "Requires a reload. Changing this value might immediately reload Rysy.";

    private readonly SettingWindowData _data = new();

    private ModMeta? _selectedMod = null;

    private sealed class SettingWindowData {
        public bool ProfileSettingsChanged = false;
        public IReadOnlyList<string>? ProfileListDirectories = null;
        public string? ProfileCelesteDir;

        public IReadOnlyList<Themes.FoundTheme>? ThemeList = null;
        public string ThemeListSearch = "";
        public readonly ComboCache<Themes.FoundTheme> ThemeListCache = new();

        public Dictionary<string, string>? EditedHotkeys = null;
    }

    public static void Add(Scene scene) {
        var wind = new SettingsWindow("Settings", new(720, 480));
        scene.AddWindow(wind);
    }

    protected override void Render() {
        if (ImGui.BeginTabBar("Tabbar")) {
            ProfileBar();
            GeneralBar();
            ModBar();
            VisualBar();
            ThemeBar();
            HotkeyBar();
            PerformanceBar();
            DebugBar();

            ImGui.EndTabBar();
        }
    }

    private void PerformanceBar() {
        if (!ImGui.BeginTabItem("Performance"))
            return;

        var b = Settings.Instance.ClearRenderCacheForOffScreenRooms;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.perf.clearRenderCacheForOffScreenRooms", ref b)) {
            Settings.Instance.ClearRenderCacheForOffScreenRooms = b;
            Settings.Instance.Save();
        }

        ImGui.EndTabItem();
    }

    private void VisualBar() {
        if (!ImGui.BeginTabItem("Visual"))
            return;

        var fps = Settings.Instance.TargetFps;
        if (ImGui.InputInt("Target FPS", ref fps, 10, 30)
            .WithTooltip("The maximum FPS that Rysy will attempt to reach. Higher values increase CPU/GPU usage in exchange for smoother visuals.")) {
            Settings.Instance.TargetFps = fps.AtLeast(20);
            Settings.Instance.Save();
        }

        var b = Settings.Instance.VSync;
        if (ImGui.Checkbox("VSync", ref b).WithTooltip("Whether to use VSync or not")) {
            Settings.Instance.VSync = b;
            Settings.Instance.Save();
        }

        b = Settings.Instance.SmartFramerate;
        if (ImGui.Checkbox("Smart Framerate", ref b).WithTooltip("Reduces target FPS when you haven't moved the mouse or pressed any keys for 1 second, to reduce CPU/GPU usage.")) {
            Settings.Instance.SmartFramerate = b;
            Settings.Instance.Save();
        }

        b = Settings.Instance.ShowPlacementIcons;
        if (ImGui.Checkbox("Show Placement Icons", ref b).WithTooltip("Whether to show icons next to placements in the material list.")) {
            Settings.Instance.ShowPlacementIcons = b;
            Settings.Instance.Save();
        }

        var fullscreen = Settings.Instance.BorderlessFullscreen;
        if (ImGui.Checkbox("Borderless Fullscreen", ref fullscreen).WithTooltip("Toggles borderless fullscreen mode.")) {
            Settings.Instance.BorderlessFullscreen = fullscreen;
            Settings.Instance.Save();
        }

        ImGui.EndTabItem();
    }

    private void GeneralBar() {
        if (!ImGui.BeginTabItem("General"))
            return;

        var backups = Settings.Instance.MaxBackups;
        if (ImGuiManager.TranslatedInputInt("rysy.settings.general.maxBackups", ref backups)) {
            Settings.Instance.MaxBackups = backups.AtLeast(0);
            Settings.Instance.Save();
        }

        var alpha = Settings.Instance.HiddenLayerAlpha;
        if (ImGuiManager.TranslatedInputFloat("rysy.settings.general.hiddenLayerAlpha", ref alpha, step: 0.1f)) {
            Settings.Instance.HiddenLayerAlpha = alpha.SnapBetween(0f, 1f);
            Settings.Instance.Save();
        }

        var minifyClipboard = Settings.Instance.MinifyClipboard;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.general.minifyClipboard", ref minifyClipboard)) {
            Settings.Instance.MinifyClipboard = minifyClipboard;
            Settings.Instance.Save();
        }

        var trim = Settings.Instance.TrimEntities;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.general.trimEntities", ref trim)) {
            Settings.Instance.TrimEntities = trim;
            Settings.Instance.Save();
        }

        var wrap = Settings.Instance.MouseWrapping;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.general.mouseWrap", ref wrap)) {
            Settings.Instance.MouseWrapping = wrap;
            Settings.Instance.Save();
        }



        var panSpeed = Settings.Instance.TouchpadPanSpeed;
        if (ImGuiManager.TranslatedInputFloat("rysy.settings.general.touchpadPanSpeed", ref panSpeed, step: 25f, "%g%%")) {
            Settings.Instance.TouchpadPanSpeed = panSpeed.SnapBetween(25f, 300f);
            Settings.Instance.Save();
        }
        
        var toolList = RysyState.Scene.Get<ToolHandler>()?.Tools;
        if (toolList is { Count: > 0 }) {
            var defaultTool = toolList.FirstOrDefault(tool => tool.Name == Settings.Instance.DefaultTool,
                toolList.FirstOrDefault(tool => tool.Name == "selection", toolList[0]));
                
            if (ImGuiManager.Combo("rysy.settings.general.defaultTool".Translate(),
                    ref defaultTool,
                    toolList,
                    tool => tool.Searchable).WithTranslatedTooltip("rysy.settings.general.defaultTool.tooltip")) {
                Settings.Instance.DefaultTool = defaultTool.Name;
                Settings.Instance.Save();
            }
        }
        
        ImGui.SeparatorText("rysy.settings.general.forms".Translate());
        var positionInProperties = Settings.Instance.PositionInProperties;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.general.positionInProperties", ref positionInProperties)) {
            Settings.Instance.PositionInProperties = positionInProperties;
            Settings.Instance.Save();
        }
        var allowOverridingInvalidForms = Settings.Instance.AllowOverridingInvalidForms;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.general.allowOverridingInvalidForms", ref allowOverridingInvalidForms)) {
            Settings.Instance.AllowOverridingInvalidForms = allowOverridingInvalidForms;
            Settings.Instance.Save();
        }
        
        
        ImGui.EndTabItem();
    }

    private void HotkeyBar() {
        if (!ImGui.BeginTabItem("Hotkeys"))
            return;

        var invalid = false;

        ImGuiManager.WithBottomBar(
            renderMain: () => {
                foreach (var (name, origHotkey) in Settings.Instance.Hotkeys) {
                    var hotkey = origHotkey;
                    if (_data.EditedHotkeys is { } h && h.TryGetValue(name, out var changed)) {
                        hotkey = changed;
                        invalid |= ImGuiManager.PushInvalidStyleIf(!HotkeyHandler.IsValid(hotkey).IsOk);
                    }

                    if (ImGui.InputText(name.Humanize(), ref hotkey, 64)) {
                        var edited = _data.EditedHotkeys ??= new();

                        edited[name] = hotkey;
                    }
                    ImGuiManager.PopInvalidStyle();
                }
            },
            renderBottomBar: () => {
                ImGui.BeginDisabled(invalid || _data.EditedHotkeys is not { });

                if (ImGui.Button("Apply Changes") && _data.EditedHotkeys is { } hotkeys) {
                    foreach (var (name, newVal) in hotkeys) {
                        Settings.Instance.Hotkeys[name] = newVal;
                        Settings.Instance.Save();

                        RysyEngine.Scene.SetupHotkeys();
                    }
                    _data.EditedHotkeys = null;
                }
                ImGui.EndDisabled();
            }
        );

        ImGui.EndTabItem();
    }

    private Field? _fontDropdown;

    private void ThemeBar() {
        if (Scene.Get<Themes>() is not { } themes)
            return;
        
        var windowData = _data;

        if (!ImGui.BeginTabItem("Themes")) {
            return;
        }

        var themeName = Settings.Instance.Theme;

        windowData.ThemeList ??= Themes.FindThemes();

        Themes.FoundTheme theme
            = windowData.ThemeList.FirstOrDefault(x => x.Filename == themeName) ?? new Themes.FoundTheme(themeName, new Searchable(themeName, null));

        if (ImGuiManager.Combo("Theme", ref theme, windowData.ThemeList, x => x.Searchable,
                ref windowData.ThemeListSearch, default, windowData.ThemeListCache)) {
            Settings.Instance.Theme = theme.Filename;
            Settings.Instance.Save();
        }

        ImGui.Separator();
        
        var font = Settings.Instance.Fonts;
        if (_fontDropdown is null) {
            const string fontDir = "Rysy/fonts/";
            var fs = new LayeredFilesystem(ModRegistry.Filesystem);
            if (RysyPlatform.Current.GetSystemFontsFilesystem() is {} systemFonts)
                fs.AddFilesystem(new PrefixedModFilesystem(fontDir, systemFonts), "System");
            
            var fontPathToName = RysyPlatform.Current.GetFontFilenameToDisplayName();
            var inner = Fields.Path(font, "Rysy/fonts/", "ttf", fs, filter: x => 
                fs.FileExists(x.Path) && x.Captured != "fa-solid-900");
            inner.DisplayNameGetter = (path, s) 
                => path.Path.TranslateOrNull("rysy.fonts.name") ?? fontPathToName.GetValueOrDefault(path.Path)?.TrimPostfix("(TrueType)").Trim();

            _fontDropdown = Fields.List("", inner).Translated("rysy.settings.fonts.fonts");
        }
        
        if (_fontDropdown.RenderGui(font) is { } newFont) {
            Settings.Instance.Fonts = newFont.ToStringInvariant();
            Settings.Instance.Save();
        }

        var fontSize = Settings.Instance.FontSize;
        if (ImGui.InputInt("Font Size", ref fontSize)) {
            Settings.Instance.FontSize = fontSize;
            Settings.Instance.Save();
        }
        
        var triggerFontSize = Settings.Instance.TriggerFontScale;
        if (ImGui.InputFloat("Trigger Font Scale", ref triggerFontSize)) {
            if (triggerFontSize > 0f) {
                Settings.Instance.TriggerFontScale = triggerFontSize;
                Settings.Instance.Save();
            }
        }

        ReadOnlyList<string> supplementaryTextRenderModes = new(["alignall", "undermaintext", "norender"]);
        string supplementaryTextRenderMode = supplementaryTextRenderModes.FirstOrDefault(x => x == Settings.Instance.SupplementaryTextRendering, "alignall");
        if (ImGuiManager.Combo("rysy.settings.themes.supplementaryTextRendering".Translate(),
                ref supplementaryTextRenderMode, supplementaryTextRenderModes,
                r => new Searchable(r.TranslateOrHumanize("rysy.settings.themes.supplementaryTextRendering")))
            .WithTranslatedTooltip("rysy.settings.themes.supplementaryTextRendering.tooltip"))
        {
            Settings.Instance.SupplementaryTextRendering = supplementaryTextRenderMode;
            Settings.Instance.Save();
        }
        
        var hiResTriggerText = Settings.Instance.HiResTriggerText;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.themes.hiResTriggerText", ref hiResTriggerText)) {
            Settings.Instance.HiResTriggerText = hiResTriggerText;
            Settings.Instance.Save();
        }

        var useBold = Settings.Instance.UseBoldFontByDefault;
        if (ImGui.Checkbox("Use Bold font by default", ref useBold)) {
            Settings.Instance.UseBoldFontByDefault = useBold;
            Settings.Instance.Save();
        }

        ImGui.EndTabItem();
    }

    private string _modBarSearch = "";
    private void ModBar() {
        if (!ImGui.BeginTabItem("Mods")) {
            return;
        }

        var readBlacklist = Settings.Instance.ReadBlacklist;
        if (ImGui.Checkbox("Read blacklist", ref readBlacklist).WithTooltip("Whether Rysy should read the Everest blacklist file.")) {
            Settings.Instance.ReadBlacklist = readBlacklist;
            Settings.Instance.Save();
        }
        
        var countOptionalDependencies = Settings.Instance.CountOptionalDependenciesAsDependencies;
        if (ImGuiManager.TranslatedCheckbox("rysy.settings.mods.countOptionalDependencies", ref countOptionalDependencies)) {
            Settings.Instance.CountOptionalDependenciesAsDependencies = countOptionalDependencies;
            Settings.Instance.Save();
        }

        ImGui.Separator();
        ImGui.TextDisabled("Mod Settings");

        var modsWithSettings = ModRegistry.Mods.Values
            .Where(m => m.Settings?.HasAnyData() ?? false)
            .ToList();

        var mod = _selectedMod;
        if (mod is null && modsWithSettings.Count > 0) {
            mod = modsWithSettings.First();
        }

        if (ImGuiManager.Combo("Selected Mod", ref mod!, modsWithSettings, m => new Searchable(m?.DisplayName ?? ""), ref _modBarSearch)) {
            _selectedMod = mod;
        }

        if (mod is { }) {
            ImGui.TextUnformatted(mod.EverestYaml.First().ToString());

            if (ImGuiManager.TranslatedButton("rysy.settings.mods.editSettings")) {
                RysyEngine.Scene.AddWindow(new ModSettingsWindow(mod));
            }
        }

        ImGui.EndTabItem();
    }

    private void DebugBar() {
        if (ImGui.BeginTabItem("Debug")) {
            var m = Settings.Instance.LogMissingEntities;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.missingEntities", ref m)) {
                Settings.Instance.LogMissingEntities = m;
                Settings.Instance.Save();
            }

            m = Settings.Instance.LogMissingTextures;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.missingTextures", ref m)) {
                Settings.Instance.LogMissingTextures = m;
                Settings.Instance.Save();
            }

            m = Settings.Instance.LogTextureLoadTimes;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.textureLoadTimes", ref m)) {
                Settings.Instance.LogTextureLoadTimes = m;
                Settings.Instance.Save();
            }

            m = Settings.Instance.LogSpriteCachingTimes;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.spriteCacheTimes", ref m)) {
                Settings.Instance.LogSpriteCachingTimes = m;
                Settings.Instance.Save();
            }

            m = Settings.Instance.LogPreloadingTextures;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.logPreloadTimes", ref m)) {
                Settings.Instance.LogPreloadingTextures = m;
                Settings.Instance.Save();
            }
            
            m = Settings.Instance.LogMissingFieldTypes;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.logMissingFieldTypes", ref m)) {
                Settings.Instance.LogMissingFieldTypes = m;
                Settings.Instance.Save();
            }

            m = Settings.Instance.AllocateConsole;
            if (ImGuiManager.TranslatedCheckbox("rysy.settings.debug.allocateConsole", ref m)) {
                Settings.Instance.AllocateConsole = m;
                Settings.Instance.Save();
            }

            ImGui.EndTabItem();
        }
    }

    private void ProfileBar() {
        if (RysyPlatform.Current.HasForcedProfile || !ImGui.BeginTabItem("Profile")) {
            return;
        }

        var windowData = _data;
        var celesteDir = windowData.ProfileCelesteDir;
        ImGuiManager.WithBottomBar(
            () => {
                if (ImGui.BeginCombo("Current Profile", Settings.Instance.CurrentProfile)) {
                    #region Profile Picker

                    var names = windowData.ProfileListDirectories ??= RysyPlatform.Current.GetAllExistingProfileNames();
                    foreach (var name in names) {
                        if (ImGui.Selectable(name).WithTooltip(RequiresReload)) {
                            SetProfile(name, isNew: false);
                        }
                    }

                    if (ImGuiManager.TranslatedButton("rysy.new")) {
                        var picker = new PickCelesteInstallScene(Scene, null, canCancel: true);
                        RysyEngine.Scene = picker;
                    }
                    ImGui.EndCombo();
                    #endregion
                }

                ImGui.Separator();
                ImGui.TextUnformatted("Profile Settings");

                ImGui.Checkbox("Show paths", ref ShowPaths);

                windowData.ProfileCelesteDir ??= Profile.Instance.CelesteDirectory;
                celesteDir = windowData.ProfileCelesteDir;
                if (ImGui.InputText("Celeste Install", ref celesteDir, 512, ShowPaths ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.Password)) {
                    windowData.ProfileSettingsChanged = true;
                }
            },
            renderBottomBar: () => {
                ImGui.BeginDisabled(!windowData.ProfileSettingsChanged);
                if (ImGui.Button("Apply Changes")) {
                    Profile.Instance.CelesteDirectory = celesteDir!;
                    Profile.Instance.Save();

                    QueueReload();
                }
                ImGui.EndDisabled();
            }
            );
        

        ImGui.EndTabItem();
    }

    private static bool ShowPaths;

    public SettingsWindow(string name, NumVector2? size = null) : base(name, size) {
    }

    private static void SetProfile(string name, bool isNew) {
        Settings.ChangeProfile(name, isNew);
    }

    private static void QueueReload() {
        RysyEngine.QueueReload();
    }
}
