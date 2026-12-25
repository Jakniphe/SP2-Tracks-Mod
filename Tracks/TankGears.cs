using System;
using UnityEngine;

namespace Tracks
{
    public enum DrivingStyle { Pull, Balanced, Speed }

    // The sums of the Tank Transmission: which ratios it has and which gear it takes. No game objects here.
    // Ratios count the engine's turns for one turn of the sprocket; speeds are rad/s, forces N, torques N m.
    internal static class TankGears
    {
        public const float TopRevs = 0.95f;         // of the engine's highest, at top speed
        private const float SmallestStep = 1.15f, BiggestStep = 1.9f;   // from one gear to the next, on average
        private const float Standing = 0.5f;        // rad/s of the sprockets
        private const float Spare = 1.15f, Slowed = 0.92f;  // the pull the next gear up must have, compared with what the ground takes, and at this much of the speed: a shift costs some
        private const float DownTo = 0.9f;          // of the engine's highest, after shifting down
        private const float Overrun = 1.1f;         // of the engine's highest, where the craft drives the engine too fast
        private const float Off = 0.05f;            // of the throttle
        private const float Ahead = 1.2f, MostAhead = 1.12f;     // s that it looks ahead to skip gears that would soon be over, and how much faster it expects to be by then at most
        private const int MostUp = 2;               // gears at once, so that the engine keeps its revs
        private const float LeastThrottle = 0.5f;   // the pull of a higher gear counts at the throttle that is given, and at least at this much
        private const float Launch = 0.3f;          // the least pull to drive off with, compared with the weight, on top of what the ground takes

        // The pull in first gear at the engine's highest torque, compared with the craft's weight.
        private static float FirstPull(DrivingStyle style) { return style == DrivingStyle.Pull ? 0.65f : style == DrivingStyle.Speed ? 0.32f : 0.45f; }

        // Above 1 the lower gears are closer together, below 1 the higher ones.
        private static float Spacing(DrivingStyle style) { return style == DrivingStyle.Pull ? 1.15f : style == DrivingStyle.Speed ? 0.8f : 0.95f; }

        // From first gear to last. Speed is m/s, highest the engine's top speed, peak its highest torque and weight the craft's.
        public static float[] Ratios(float speed, int gears, DrivingStyle style, float highest, float peak, float weight, float radius)
        {
            float[] ratios = new float[Mathf.Max(1, gears)];
            float last = TopRevs * highest * radius / Mathf.Max(0.5f, speed);
            int steps = ratios.Length - 1;
            float first = Mathf.Clamp(FirstPull(style) * weight * radius / Mathf.Max(1f, peak), last * Mathf.Pow(SmallestStep, steps), last * Mathf.Pow(BiggestStep, steps));
            for (int i = 0; i <= steps; i++)
                ratios[i] = steps == 0 ? last : Mathf.Exp(Mathf.Lerp(Mathf.Log(first), Mathf.Log(last), Mathf.Pow((float)i / steps, Spacing(style))));
            return ratios;
        }

        // Between the two lowest gears.
        public static float Reverse(float[] ratios) { return ratios.Length < 2 ? ratios[0] : Mathf.Sqrt(ratios[0] * ratios[1]); }

        // m/s at which this gear has the engine at its top speed.
        public static float SpeedIn(float ratio, float highest, float radius) { return TopRevs * highest * radius / Mathf.Max(1e-3f, Mathf.Abs(ratio)); }

        // The revs between which the gearbox keeps the engine, of its highest.
        public struct Band
        {
            public float Low;       // a gear has to run at least this fast to be shifted into
            public float Drop;      // below this it shifts down
            public float Up;        // up to this it stays in its gear
            public float Gains;     // rad/s of the sprockets per second, now

            // Demand is how far the throttle is down. Lean is -1 for the most pull and 1 for the lowest revs.
            public static Band Automatic(DrivingStyle style, float demand, float lean)
            {
                float low = Mathf.Lerp(0.34f, 0.6f, demand) * (style == DrivingStyle.Pull ? 1.08f : style == DrivingStyle.Speed ? 0.92f : 1f) * (1f - 0.3f * Mathf.Clamp(lean, -1f, 1f));
                return new Band { Low = low, Drop = 0.78f * low, Up = Mathf.Min(0.93f, low * 1.5f) };
            }

            public static Band Custom(float up, float down, float lean)
            {
                float leaning = 1f - 0.3f * Mathf.Clamp(lean, -1f, 1f);
                up = Mathf.Min(TopRevs, up * leaning);
                down = Mathf.Min(up - 0.1f, down * leaning);
                return new Band { Low = 1.1f * down, Drop = down, Up = up };
            }
        }

        // The gear to drive off in: the highest that still pulls well. Weight is the craft's, as torque at the sprockets.
        private static int Start(float[] ratios, Func<float, float> pull, float needed, float weight)
        {
            int gear = 1;
            while (weight > 0f && gear < ratios.Length && pull(0.3f) * ratios[gear] > Launch * weight + 1.5f * needed) gear++;
            return gear;
        }

        // The gear to be in, 1 for first. Axle is the sprockets' speed, pull the engine's torque at a share of its highest revs, needed the torque at the sprockets that holds the speed on this ground.
        public static int Choose(float[] ratios, int gear, float axle, float highest, Func<float, float> pull, float needed, float demand, Band band, bool turning, float weight = 0f)
        {
            int last = ratios.Length;
            gear = Mathf.Clamp(gear, 1, last);
            if (axle < Standing) return Start(ratios, pull, needed, weight);
            float Revs(int g) { return axle * ratios[g - 1] / highest; }
            // While it gains speed, a gear may start a little low in the revs.
            float soon = Mathf.Clamp(1f + band.Gains * Ahead / axle, 1f, MostAhead);
            float Pull(int g, float slowed = 1f) { return pull(slowed * Revs(g)) * ratios[g - 1]; }

            float given = Mathf.Clamp(demand, LeastThrottle, 1f);
            // The engine's limit comes before everything else.
            int least = 1;
            while (least < last && Revs(least) > (least == gear ? TopRevs : DownTo)) least++;
            if (least > gear) return given * Pull(least, Slowed) >= Spare * needed || Revs(gear) > Overrun ? least : gear;

            int best = Mathf.Max(least, Mathf.Min(last, gear + MostUp));
            while (best > least && (Revs(best) * (best > gear ? soon : 1f) < band.Low || (best > gear ? given * Pull(best, Slowed) : Pull(best)) < Spare * needed)) best--;
            // Too steep for all of them: the one that pulls hardest.
            if (best == least && Pull(best) < Spare * needed)
                for (int g = least + 1; g <= last; g++) if (Pull(g) > Pull(best)) best = g;
            if (best > gear) return demand < Off || turning || Revs(gear) < band.Up ? gear : best;
            // The gear it drove off in is held until the revs come up.
            if (best < gear && gear <= Start(ratios, pull, needed, weight) && Pull(gear) >= needed) return gear;
            if (best < gear) return Revs(gear) < band.Drop || Pull(gear) < needed ? best : gear;
            return gear;
        }

        // Keeps it from going back and forth between two gears.
        public sealed class Shifter
        {
            private const float SameWay = 1f, OtherWay = 1.5f, OnHills = 3f, Downward = 0.5f;     // s after a shift, before the next one; the last two for going up again on a hill, and further down
            private const float Easier = 0.85f, Faster = 1.25f, Forgets = 8f;     // the ground, the speed or the time (s), before it tries a gear again that couldn't pull

            private float since = 10f, sinceFailed, failedOn, failedAt, wentUpAt;
            private int failed;
            private bool wentUp;

            // The gear to shift into, or the one it is in. Has is the pull of the gear it is in. Hurry is for turns at walking pace.
            public int Next(int gear, int best, float axle, float needed, float has, bool hurry, bool turning, float dt)
            {
                since += dt;
                sinceFailed += dt;
                if (failed > 0 && (sinceFailed > Forgets || needed < Easier * failedOn || axle > Faster * failedAt)) failed = 0;
                if (best > gear && failed > 0 && best >= failed) best = Mathf.Max(gear, failed - 1);
                if (best == gear || !hurry && since < (best < gear && !wentUp ? Downward : best > gear == wentUp ? SameWay : best > gear && failed > 0 ? OnHills : OtherWay)) return gear;
                wentUp = best > gear;
                // The higher gear was too much for this ground. A turn that slowed the tank says nothing about that.
                if (!wentUp && !hurry && !turning && has < Spare * needed) { sinceFailed = 0f; failed = gear; failedOn = needed; failedAt = Mathf.Max(axle, wentUpAt); }
                wentUpAt = wentUp ? axle : 0f;
                since = 0f;
                return best;
            }
        }

        // How far the ratio has moved from the old gear to the new one, for a share of the time the shift takes.
        public static float Eased(float from, float to, float share)
        {
            share = Mathf.Clamp01(share);
            share = share * share * (3f - 2f * share);
            return Mathf.Sign(to) * Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Abs(from)), Mathf.Log(Mathf.Abs(to)), share));
        }

        // Feel is 0 for smooth, 1 for firm.
        public static float ShiftTime(float feel) { return Mathf.Lerp(0.5f, 0.18f, feel); }

        // The engine's pull during a shift, of what it has.
        public static float ShiftPull(float feel, float share) { return share >= 1f ? 1f : 1f - Mathf.Lerp(0.15f, 0.85f, feel) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(share)); }
    }
}
