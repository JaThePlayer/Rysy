using Microsoft.CodeAnalysis;
using Rysy;
using Rysy.Components;
using Rysy.Helpers;
using Rysy.Platforms;

IRysyLoggerFactory loggerFactory = new LoggerFactory();
var globalComponents = new ComponentRegistry();
globalComponents.Add(new RysyState());
globalComponents.Add(RysyPlatform.Current);
globalComponents.Add(loggerFactory);
globalComponents.Add(RysyState.CmdArguments = new CommandlineArguments(args, loggerFactory.CreateLogger<CommandlineArguments>()));
globalComponents.Add(new SmartFpsHandler());
globalComponents.Add(new HttpClient());

if (RysyState.CmdArguments.HelpDisplayed)
    return;

if (RysyState.CmdArguments.GcStress)
    globalComponents.Add(new GcStressSimulator(loggerFactory.CreateLogger<GcStressSimulator>()));

Environment.CurrentDirectory = Path.GetDirectoryName(typeof(RysyEngine).Assembly.Location) ?? Environment.CurrentDirectory;

if (RysyState.CmdArguments.Headless) {
    await ReplUtils.LoadHeadless(globalComponents, cSharpPlugins: true, luaPlugins: true);

    if (RysyState.CmdArguments.HeadlessScriptFile is { } file) {
        var contents = await File.ReadAllTextAsync(file);
        CodeCompilationHelper.CompileFiles(Path.GetFileName(file), [(contents, file)], null, addGlobalUsings: true, out var asm, out var emitResult,
            OutputKind.ConsoleApplication);
    
        if (emitResult is { Success: false }) {
            Logger.Write("CommandlineScript", LogLevel.Error, $"Failed to compile cmd script:\n{emitResult.Diagnostics.FormatDiagnostics()}");
            return;
        }

        if (asm is { }) {
            try {
                asm.EntryPoint?.Invoke(null, [ Array.Empty<string>() ]);
            } catch (Exception ex) {
                Logger.Write("CommandlineScript", LogLevel.Error, $"Failed to run cmd script:\n{ex}");
            }
        }
    }
    
    return;
}

SDLMemoryTracker.Load();

using var engine = new RysyEngine(globalComponents);
globalComponents.Add(engine);
engine.Run();
