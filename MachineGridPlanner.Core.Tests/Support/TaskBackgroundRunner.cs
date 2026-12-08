using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using MachineGridPlanner.Core.Search;

namespace MachineGridPlanner.Core.Tests.Support
{
    /* The game's ModHelper.RunInBackground stood in by Task.Run (only in the test project: the mod itself may not start threads), down to
     * its quirks (docs/game-api.md): work that throws is logged and dropped, and onFinished only follows work that ended normally and
     * was not cancelled. An onFinished waits in a queue until the test, playing the main thread, calls Pump
     */
    public sealed class TaskBackgroundRunner : IBackgroundRunner
    {
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
        private readonly CancellationTokenSource disabled = new CancellationTokenSource();
        private int running;

        public int Running => Volatile.Read(ref running);
        public int MainThreadId { get; } = Environment.CurrentManagedThreadId;
        public int PostedToMainThread { get; private set; }
        // What the game would have written to its log
        public ConcurrentQueue<Exception> Logged { get; } = new ConcurrentQueue<Exception>();

        public bool Run(Action<CancellationToken> work, Action? onFinished)
        {
            // The game refuses work for a mod that is not running
            if (disabled.IsCancellationRequested) return false;
            Interlocked.Increment(ref running);
            Task.Run(() =>
            {
                try
                {
                    work(disabled.Token);
                    if (onFinished != null && !disabled.IsCancellationRequested) mainThread.Enqueue(onFinished);
                }
                catch (OperationCanceledException) { }
                catch (Exception e) { Logged.Enqueue(e); }
                finally { Interlocked.Decrement(ref running); }
            });
            return true;
        }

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
