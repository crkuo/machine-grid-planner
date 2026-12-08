using System;
using System.Threading;

namespace MachineGridPlanner.Core.Search
{
    /* Where the search's threads come from. The mod may not start threads itself (the game refuses it since 2026-12-10): in the game this
     * is ModHelper.RunInBackground, which the game stops when it turns the mod off; in the tests, Task.Run
     */
    public interface IBackgroundRunner
    {
        /* Runs `work` off the main thread; false, and nothing runs, when the game is not running the mod. The token is cancelled when the
         * game stops the mod. As in the game, `onFinished` runs on the main thread only after work that ended normally and was not
         * cancelled: work that throws is logged by the game and gets no onFinished
         */
        bool Run(Action<CancellationToken> work, Action? onFinished);
    }
}
