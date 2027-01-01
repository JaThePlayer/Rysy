using Rysy.Mods;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rysy.Platforms;

public abstract class RysyPlatform {
    private static RysyPlatform? _current;
    
    public static RysyPlatform Current => _current ??=
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? new Windows() :
        RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? new Linux() :
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? new MacOs() :
        throw new NotImplementedException($"Unsupported platform: {RuntimeInformation.RuntimeIdentifier}");

    public virtual bool SupportFileWatchers => true;
    
    public virtual bool SupportImGui => true;
    
    /// <summary>
    /// Forcibly overrides the current platform. Should be called before Rysy initializes!
    /// </summary>
    /// <param name="newPlatform"></param>
    public static void OverridePlatform(RysyPlatform newPlatform) {
        _current = newPlatform;
    }

    protected IModFilesystem? CachedRysyFilesystem;
    protected Dictionary<string, IWriteableModFilesystem> CachedRysyAppDataFilesystems = [];
    
    public virtual IModFilesystem GetRysyFilesystem() {
#if DEBUG
        return CachedRysyFilesystem ??= new ReadonlyModFilesystem(Directory.Exists("../../../Assets")
        ? new FolderModFilesystem(Path.GetFullPath("../../../Assets"))
        : new FolderModFilesystem("Assets"));

#else
        return CachedRysyFilesystem ??= new ReadonlyModFilesystem(new FolderModFilesystem("Assets"));
#endif
    }

    public virtual IModFilesystem? GetSystemFontsFilesystem() => null;

    public virtual IReadOnlyDictionary<string, string> GetFontFilenameToDisplayName()
        => new Dictionary<string, string>();
    
    public virtual bool IsSystemFontValid(string fontPath) => true;

    public virtual IReadOnlyList<string> GetAllExistingProfileNames() {
        var settingsFs = SettingsHelper.GetFilesystem(perProfile: false);
        var knownProfiles = settingsFs.FindDirectories("Profiles").Select(p => p.TrimPrefix("Profiles/")).ToList();

        return knownProfiles;
    }
    
    public virtual IWriteableModFilesystem GetRysyAppDataFilesystem(string? profile) {
        if (CachedRysyAppDataFilesystems.TryGetValue(profile ?? "$none$", out var cached))
            return cached;
        
        var dir = GetSaveLocation();
        if (profile is { }) {
            dir = Path.Combine(dir, "Profiles", profile);
        }

        var fs = new FolderModFilesystem(dir);
        CachedRysyAppDataFilesystems[profile ?? "$none$"] = fs;
        
        return fs;
    }

    public virtual (string Name, Profile Profile)? ForcedProfile() => null;

    public bool HasForcedProfile => ForcedProfile() is { };
    
    private static readonly string SaveLocation = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Rysy"
    ).Unbackslash();

    /// <summary>
    /// Gets the location in which Rysy should save its settings
    /// </summary>
    public virtual string GetSaveLocation() => RysyState.CmdArguments.Portable ? "portableData" : SaveLocation;

    /// <summary>
    /// Initializes some things needed to properly run Rysy on this platform.
    /// </summary>
    public virtual void Init() {
        Logger.Write("Platform", LogLevel.Info, $"Initializing platform: {GetType().Name}");
    }

    public virtual void ResizeWindow(int x, int y, int w, int h) {
        var gdm = RysyState.GraphicsDeviceManager;

        gdm.PreferredBackBufferWidth = w;
        gdm.PreferredBackBufferHeight = h;
        gdm.IsFullScreen = false;
        gdm.ApplyChanges();


        var monitorSize = gdm.GraphicsDevice.DisplayMode;
        // just in case persistence got a messed up value, snap these back in range
        if (!x.IsInRange(0, monitorSize.Width - w - 32))
            x = 0;

        // todo: get rid of that hardcoded 32, though that's not easy cross-platform...
        //int taskbarHeight = 30 + 1;
        //var minY = RysyEngine.Instance.Window.IsBorderlessShared() ? 0 : taskbarHeight;
        //if (!y.IsInRange(minY, monitorSize.Height - h - taskbarHeight))
        //    y = taskbarHeight;
        RysyState.Window.SetPosition(new(x, y));
        gdm.ApplyChanges();
    }

    public virtual void ExitProcess() {
        if (RysyEngine.Instance is {} inst)
            inst.Exit();
        else
            Environment.Exit(-1);
    }

    public virtual bool CanOpenLogDirectory => true;
    
    public virtual void OpenLogDirectory() {
        var fs = GetRysyAppDataFilesystem(profile: null);

        if (!Directory.Exists(fs.Root)) {
            return;
        }

        try {
            var path = fs.Root.CorrectSlashes().AddPostfixIfNeeded(Path.DirectorySeparatorChar.ToString());
            Process.Start(new ProcessStartInfo(path) {
                UseShellExecute = true,
                Verb = "open"
            });
        } catch (Exception ex) {
            Logger.Error("RysyPlatform", ex, "Failed to open log directory");
        }
    }
    
    public virtual bool CanOpenCeleste => true;
    
    public virtual void OpenCeleste() {
        var celestePath = Path.Combine(Profile.Instance.CelesteDirectory, "Celeste.exe").CorrectSlashes();

        if (!File.Exists(celestePath)) {
            return;
        }

        try {
            Process.Start(new ProcessStartInfo(celestePath) {
                UseShellExecute = true,
            });
        } catch (Exception ex) {
            Logger.Error("RysyPlatform", ex, "Failed to open Celeste");
        }
    }

    public virtual void FocusCelesteWindow() {
        
    }

    public virtual bool CanOpenFileInExternalProgram => true;

    public virtual void OpenFileInExternalProgram(string filename) {
        if (!File.Exists(filename)) {
            return;
        }

        try {
            Process.Start(new ProcessStartInfo(filename) {
                UseShellExecute = true,
            });
        } catch (Exception ex) {
            Logger.Error("RysyPlatform", ex, $"Failed to open '{filename}' in an external program.");
        }
    }
}
