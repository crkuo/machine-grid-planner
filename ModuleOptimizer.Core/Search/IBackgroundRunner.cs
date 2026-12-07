using System;
using System.Threading;

namespace ModuleOptimizer.Core.Search
{
    /* Where the search's threads come from. The mod may not start threads itself (the game refuses it since 2026-12-10): in the game this
     * is ModHelper.RunInBackground and RunOnMainThread, which the game stops when it turns the mod off; in the tests, Task.Run
     */
    public interface IBackgroundRunner
    {
        // Runs `work` off the main thread; `onFinished` then runs on the main thread. The token is cancelled when the game stops the mod
        void Run(Action<CancellationToken> work, Action onFinished);

        void OnMainThread(Action action);
    }
}
