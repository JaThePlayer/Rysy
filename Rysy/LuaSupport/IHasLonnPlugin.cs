using Rysy.Helpers;

namespace Rysy.LuaSupport;

public interface IHasLonnPlugin {
    ListenableDictionaryRef<string, RegisteredLonnPlaceable> LonnPluginRef { get; internal set; }
}

