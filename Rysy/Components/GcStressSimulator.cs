using Rysy.Helpers;
using Rysy.Signals;

namespace Rysy.Components;

internal sealed class GcStressSimulator(IRysyLogger logger) : ISignalListener<SelfAdded>, ISignalListener<SelfRemoved> {
    private Task? _stressTask;
    private CancellationTokenSource? _cts;

    public void OnSignal(SelfAdded signal) {
        _cts = new CancellationTokenSource();
        _stressTask ??= Task.Run(async () => {
            logger.Info("Starting GC Stress");
            var rng = Random.Shared;
            while (!_cts.IsCancellationRequested)
            {
                GcHelper.VeryAggressiveGc(luaGc: false);

                await Task.Delay(rng.Next(0, 2));
            }
        }, _cts.Token);
    }

    public void OnSignal(SelfRemoved signal) {
        _cts?.Cancel();
        _cts = null;
    }

}