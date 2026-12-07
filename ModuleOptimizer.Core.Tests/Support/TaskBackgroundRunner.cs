using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using ModuleOptimizer.Core.Search;

namespace ModuleOptimizer.Core.Tests.Support
{
    /* The game's ModHelper.RunInBackground stood in by Task.Run (only in the test project: the mod itself may not start threads). Work
     * that is done, and anything sent to the main thread, waits in a queue until the test, playing the main thread, calls Pump
     */
    public sealed class TaskBackgroundRunner : IBackgroundRunner
    {
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
        private readonly CancellationTokenSource disabled = new CancellationTokenSource();
        private int running;

        public int Running => Volatile.Read(ref running);
        public int MainThreadId { get; } = Environment.CurrentManagedThreadId;
        public int PostedToMainThread { get; private set; }

        public void Run(Action<CancellationToken> work, Action onFinished)
        {
            Interlocked.Increment(ref running);
            Task.Run(() =>
            {
                try { work(disabled.Token); }
                finally
                {
                    Interlocked.Decrement(ref running);
                    mainThread.Enqueue(onFinished);
                }
            });
        }

        public void OnMainThread(Action action) => mainThread.Enqueue(action);

        // What the game does when the mod is turned off: every token is cancelled
        public void DisableMod() => disabled.Cancel();

        public void Pump()
        {
            if (Environment.CurrentManagedThreadId != MainThreadId) throw new InvalidOperationException("Pump runs on the main thread");
            while (mainThread.TryDequeue(out var action))
            {
                PostedToMainThread++;
                action();
            }
        }
    }
}
