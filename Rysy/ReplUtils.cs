using Rysy.Graphics;
using Rysy.Mods;
using Rysy.Platforms;

namespace Rysy;

public static class ReplUtils {
    /*
csharprepl setup:
csharprepl -r "Rysy.dll" -r "YamlDotNet.dll" -r "ImGui.NET.dll" -r "MonoGame.Framework.dll" -u "Rysy" -u "Rysy.Helpers" -u "Rysy.Mods" -u "Rysy.Extensions"

Logger.MinimumLevel = LogLevel.Error;
System.Runtime.InteropServices.NativeLibrary.Load("runtimes/win-x64/native/lua54.dll");
await ReplUtils.LoadHeadless(cSharpPlugins: true, luaPlugins: true);
     */
    
    /// <summary>
    /// Loads everything needed for a headless run of Rysy.
    /// </summary>
    public static async Task LoadHeadless(IComponentRegistry componentRegistry, bool cSharpPlugins, bool luaPlugins) {
        new RysyState().Initialize(null!, null!, componentRegistry);
        RysyPlatform.Current.Init();
        Settings.Load(uiEnabled: false);
        componentRegistry.Add(Settings.Instance);
        Profile.Instance = Profile.Load();
        componentRegistry.Add(Profile.Instance);
        Persistence.Instance = Persistence.Load();
        componentRegistry.Add(Persistence.Instance);

        if (Profile.Instance.CelesteDirectory is null or "") {
            Console.WriteLine("Celeste directory is missing, Rysy cannot run");
            return;
        }

        await ModRegistry.LoadAllAsync(Profile.Instance.ModsDirectory, componentRegistry, null, cSharpPlugins);
        await PlaceableRegistry.RegisterAsync(task: null, loadLuaPlugins: luaPlugins);
        Gfx.HeadlessSetup();
    }
}