using Rysy.Mods;

namespace Rysy.Platforms;

public class Linux : RysyPlatform {
    public override void Init() {
        base.Init();

        Logger.UseColorsInConsole = true;
    }

    private LayeredFilesystem? _fontFilesystem;
    
    public override IModFilesystem? GetSystemFontsFilesystem() {
        if (_fontFilesystem is { })
            return _fontFilesystem;

        _fontFilesystem = new LayeredFilesystem();
        if (Path.Exists("/usr/share/fonts"))
            _fontFilesystem.AddFilesystem(new FolderModFilesystem("/usr/share/fonts"), "/usr/share/fonts");
        if (Path.Exists("/usr/local/share/fonts"))
            _fontFilesystem.AddFilesystem(new FolderModFilesystem("/usr/local/share/fonts"), "/usr/local/share/fonts");
        if (Path.Exists("/run/current-system/sw/share/X11/fonts"))
            _fontFilesystem.AddFilesystem(new FolderModFilesystem("/run/current-system/sw/share/X11/fonts"), "/run/current-system/sw/share/X11/fonts");
        if (Path.Exists("/home/oatmealine/.local/share/fonts"))
            _fontFilesystem.AddFilesystem(new FolderModFilesystem("/home/oatmealine/.local/share/fonts"), "/home/oatmealine/.local/share/fonts");
        
        return _fontFilesystem;
    }
}
