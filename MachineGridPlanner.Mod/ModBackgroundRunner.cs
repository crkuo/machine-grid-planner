using System;
using System.Threading;
using MachineGridPlanner.Core.Search;

namespace MachineGridPlanner.Mod
{
    // The search's threads, from the game: ModHelper.RunInBackground, which the game cancels when it stops the mod
    public sealed class ModBackgroundRunner : IBackgroundRunner
    {
        private readonly string modId;

        public ModBackgroundRunner(string modId) => this.modId = modId;

        public bool Run(Action<CancellationToken> work, Action? onFinished) => ModHelper.RunInBackground(modId, work, onFinished);
    }
}
