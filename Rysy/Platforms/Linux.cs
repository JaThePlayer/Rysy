using Rysy.Mods;
using System.Diagnostics;

namespace Rysy.Platforms;

public class Linux : RysyPlatform {
    public override void Init() {
        base.Init();

        Logger.UseColorsInConsole = true;
    }

    private LayeredFilesystem? _fontFilesystem;
    
    private static List<string> GetScannedFontFolders() {
        var folders = new HashSet<string>();

        var startInfo = new ProcessStartInfo {
            FileName = "fc-list",
            Arguments = "--format=\"%{file}\\n\"",
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo);
        if (process == null) return [];

        while (process.StandardOutput.ReadLine() is { } line) {
            if (!string.IsNullOrWhiteSpace(line)) {
                string? dir = Path.GetDirectoryName(line.Trim());
                if (!string.IsNullOrEmpty(dir)) {
                    folders.Add(dir);
                }
            }
        }

        process.WaitForExit();
        return folders.OrderBy(f => f).ToList();
    }
    
    public override IModFilesystem? GetSystemFontsFilesystem() {
        if (_fontFilesystem is { })
            return _fontFilesystem;

        _fontFilesystem = new LayeredFilesystem();
        foreach (var path in GetScannedFontFolders()) {
            _fontFilesystem.AddFilesystem(new FolderModFilesystem(path), path);
        }
        
        return _fontFilesystem;
    }
}
