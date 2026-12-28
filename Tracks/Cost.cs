using System.Diagnostics;
using System.Globalization;
using UnityEngine;

namespace Tracks
{
    // What the mod's own work takes on the processor, in the log every 20 seconds of flight.
    internal static class Cost
    {
        public static readonly Stopwatch Path = new Stopwatch(), Bend = new Stopwatch(), Place = new Stopwatch(), Step = new Stopwatch(), Wheels = new Stopwatch();
        private const float Every = 20f;            // s
        private const int MostLogged = 60;

        private static readonly Stopwatch[] all = { Path, Bend, Place, Step, Wheels };
        private static int frames, steps, logged, lastStep = -1;
        private static float since = -1f;

        // Every physics step in which a track works.
        public static void CountStep()
        {
            int step = Mathf.RoundToInt(Time.fixedTime / Time.fixedDeltaTime);
            if (step == lastStep) return;
            lastStep = step;
            steps++;
        }

        // Every drawn frame.
        public static void Frame()
        {
            frames++;
            float now = Time.unscaledTime;
            if (since < 0f || steps == 0) Restart(now);
            if (now - since < Every) return;
            if (logged < MostLogged)
            {
                logged++;
                TracksPlugin.Log.LogInfo("COST: frames take " + Text(1000.0 * (now - since) / frames) + " ms; the tracks' path " + Each(Path, frames) + ", bending over ground " + Each(Bend, frames) + ", placing links " + Each(Place, frames) +
                    " ms a frame; in each of " + Text((double)steps / frames) + " physics steps a frame the tracks " + Each(Step, steps) + " and the wheels on them " + Each(Wheels, steps) + " ms");
            }
            Restart(now);
        }

        private static string Each(Stopwatch watch, int count) { return Text(watch.Elapsed.TotalMilliseconds / Mathf.Max(1, count)); }

        private static string Text(double value) { return value.ToString("0.00", CultureInfo.InvariantCulture); }

        private static void Restart(float now)
        {
            since = now;
            frames = steps = 0;
            foreach (Stopwatch watch in all) watch.Reset();
        }
    }
}
