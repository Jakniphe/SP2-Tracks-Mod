using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace Tracks
{
    // A piece of work that another processor core may do in the meantime. If none has begun by the time the result is needed, it is done there and then.
    internal sealed class Aside
    {
        private const int Idle = 0, Waiting = 1, Taken = 2;

        private static readonly WaitCallback Help = state => ((Aside)state).Take();
        private readonly Action work;
        private readonly ManualResetEventSlim done = new ManualResetEventSlim(true);
        private int stage;
        private Exception failed;

        public Aside(Action work) { this.work = work; }

        public void Begin(bool share)
        {
            Finish();
            done.Reset();
            Volatile.Write(ref stage, Waiting);
            if (share) ThreadPool.UnsafeQueueUserWorkItem(Help, this);
        }

        private void Take()
        {
            if (Interlocked.CompareExchange(ref stage, Taken, Waiting) != Waiting) return;
            try { work(); }
            catch (Exception e) { failed = e; }
            Volatile.Write(ref stage, Idle);
            done.Set();
        }

        public void Finish()
        {
            Take();
            done.Wait();
            Exception e = failed;
            failed = null;
            if (e != null) ExceptionDispatchInfo.Capture(e).Throw();
        }
    }
}
