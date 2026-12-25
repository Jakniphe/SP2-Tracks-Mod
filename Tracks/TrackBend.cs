using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // The face of a track's links that meets the ground, measured from the models: how far it reaches to the side, and how deep it is there and in the middle.
    // On many shoes the rim stands further out and higher than that. In metres from the pin line.
    internal sealed class ShoeShape
    {
        public readonly float Edge, EdgeDepth, MiddleDepth, Rim, RimDepth = float.MinValue;
        public bool Stepped => Rim > Edge * 1.03f;

        public ShoeShape(TrackSize size, params string[] models)
        {
            foreach (string name in models)
            {
                Mesh model = Assets.Model(name);
                Vector3[] points = size.SizeLink(model.vertices);
                Measure(points, model.triangles, ref Edge, ref EdgeDepth, ref MiddleDepth);
                MeasureRim(points, ref Rim, ref RimDepth);
            }
        }

        internal static void MeasureRim(Vector3[] points, ref float rim, ref float depth)
        {
            float reach = 0f;
            foreach (Vector3 p in points) reach = Mathf.Max(reach, Mathf.Abs(p.x));
            foreach (Vector3 p in points) if (Mathf.Abs(p.x) > reach * 0.97f) depth = Mathf.Max(depth, -p.y);
            rim = Mathf.Max(rim, reach);
        }

        // Y looks to the wheels. The edge is that of the parts in the outer half, so guides and pin ends don't count.
        internal static void Measure(Vector3[] points, int[] triangles, ref float edge, ref float edgeDepth, ref float middleDepth)
        {
            float deepest = 0f, reach = 0f;
            foreach (Vector3 p in points) deepest = Mathf.Max(deepest, -p.y);
            foreach (Vector3 p in points) if (-p.y > deepest / 2f) reach = Mathf.Max(reach, Mathf.Abs(p.x));
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], b = points[triangles[i + 1]], c = points[triangles[i + 2]];
                float depth = Mathf.Max(-a.y, Mathf.Max(-b.y, -c.y)), low = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), high = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                if (high > reach * 0.75f || low < -reach * 0.75f) edgeDepth = Mathf.Max(edgeDepth, depth);
                if (low < reach / 2f && high > -reach / 2f) middleDepth = Mathf.Max(middleDepth, depth);
            }
            edge = Mathf.Max(edge, reach);
        }
    }

    // How the lower part of the track gives way to the ground: a belt pulled tight over whatever comes up under its left edge, middle and right edge, and over the highest point anywhere under each link.
    // Each place gets a height for both edges, and stays flat between them. At a wheel the middle can't rise; there it only tilts.
    internal sealed class TrackBend
    {
        public sealed class Place
        {
            public float Along;                     // m, along the track
            public bool Held;                       // against a wheel
            public float Left, Middle, Right;       // how far the ground is inside the flat track, m; below 0 for a gap
            public float Peak = float.MinValue;     // the same for the highest point of the ground round this place, m
            public float PeakSide, PeakAhead;       // where that is: -1 at the left edge to 1 at the right one, and m along the track from here
            public float LiftLeft, LiftRight;       // the answer
            public float Lift => (LiftLeft + LiftRight) / 2f;
        }

        private readonly List<int> hull = new List<int>();
        private float[] heights = new float[0], tops = new float[0], rises = new float[0];
        private const float AtEdge = 0.5f;          // a point further out than this tilts a link that lies against a wheel
        private const float LeastPart = 0.35f;      // of a rise between two places that one of them takes at least, if the other is against a wheel

        // Most is the most a place may rise, m, and tilt how far an edge may rise against a wheel. Returns how much longer the track gets.
        public float Solve(List<Place> places, int count, float most, float tilt)
        {
            if (count < 2) return 0f;
            if (heights.Length < count) { heights = new float[count]; tops = new float[count]; rises = new float[count]; }
            for (int i = 0; i < count; i++)
            {
                Place p = places[i];
                p.LiftLeft = p.LiftRight = 0f;
                if (!Fixed(places, i, count)) continue;
                float right = p.Left + p.Right > 0f ? (p.Right - p.Left) / 2f : Mathf.Clamp(0f, p.Right, -p.Left);
                if (Mathf.Abs(p.PeakSide) > AtEdge && p.Peak > right * p.PeakSide) right = p.Peak / p.PeakSide;
                p.LiftRight = Mathf.Clamp(right, -tilt, tilt);
                p.LiftLeft = -p.LiftRight;
            }
            for (int from = 0; from < count - 1;)
            {
                int to = from + 1;
                while (!Fixed(places, to, count)) to++;
                if (to > from + 1) Free(places, from, to, most);
                from = to;
            }
            float longer = 0f;
            for (int i = 1; i < count; i++)
            {
                float along = places[i].Along - places[i - 1].Along, up = places[i].Lift - places[i - 1].Lift;
                longer += Mathf.Sqrt(along * along + up * up) - along;
            }
            return longer;
        }

        // A link can only turn a little against the next one. A tilt spreads over the links beside it, step by step, and their lower edge comes up with it. In the same way the track can only climb by rise from one pin to the next, so a sharp point lifts the links beside it too. Lifts are the left and right end of each pin, m.
        public static void Spread(Vector2[] lifts, int count, float step, float rise, System.Func<int, bool> held)
        {
            for (int way = 0; way < 2; way++)
                for (int n = 1; n < count; n++)
                {
                    int i = way == 0 ? n : count - 1 - n, beside = way == 0 ? i - 1 : i + 1;
                    float tilt = (lifts[i].y - lifts[i].x) / 2f, next = (lifts[beside].y - lifts[beside].x) / 2f, now = Mathf.Clamp(tilt, next - step, next + step);
                    // The bigger tilt of the two stays, and the smaller one gives way.
                    if (Mathf.Abs(now) <= Mathf.Abs(tilt)) continue;
                    float middle = (lifts[i].x + lifts[i].y) / 2f + (held(i) ? 0f : Mathf.Abs(now - tilt));
                    lifts[i] = new Vector2(middle - now, middle + now);
                }
            for (int way = 0; way < 2; way++)
                for (int n = 1; n < count; n++)
                {
                    int i = way == 0 ? n : count - 1 - n, beside = way == 0 ? i - 1 : i + 1;
                    float more = (lifts[beside].x + lifts[beside].y - lifts[i].x - lifts[i].y) / 2f - rise;
                    if (more > 0f && !held(i)) lifts[i] += new Vector2(more, more);
                }
            // Between two tilts to different sides neither gives way above: they meet halfway.
            for (int n = 0; n < 8; n++)
                for (int i = 1; i < count; i++)
                {
                    float a = (lifts[i - 1].y - lifts[i - 1].x) / 2f, b = (lifts[i].y - lifts[i].x) / 2f, over = (Mathf.Abs(b - a) - step) / 2f;
                    if (over <= 1e-5f) continue;
                    float turn = b > a ? over : -over;
                    lifts[i - 1] += new Vector2(-turn, turn);
                    lifts[i] += new Vector2(turn, -turn);
                }
        }

        // Lays the pins evenly along the line they make, so that the links stay joined where it bends. Lifts go along.
        public static void Even(Vector2[] pins, Vector2[] lifts, int count, Vector2[] was, Vector2[] lifted)
        {
            float all = 0f, at = 0f;
            for (int i = 0; i < count; i++) { was[i] = pins[i]; lifted[i] = lifts[i]; }
            for (int i = 1; i < count; i++) all += (was[i] - was[i - 1]).magnitude;
            int segment = 1;
            for (int i = 1; i < count - 1; i++)
            {
                float to = all * i / (count - 1), length;
                while (at + (length = (was[segment] - was[segment - 1]).magnitude) < to && segment < count - 1) { at += length; segment++; }
                float part = length > 1e-6f ? Mathf.Clamp01((to - at) / length) : 0f;
                pins[i] = Vector2.Lerp(was[segment - 1], was[segment], part);
                lifts[i] = Vector2.Lerp(lifted[segment - 1], lifted[segment], part);
            }
        }

        private static bool Fixed(List<Place> places, int i, int count) { return i == 0 || i == count - 1 || places[i].Held; }

        private void Free(List<Place> places, int from, int to, float most)
        {
            for (int i = from; i <= to; i++) heights[i] = i == from || i == to ? places[i].LiftLeft : Mathf.Min(places[i].Left, most);
            Tighten(places, from, to);
            for (int i = from + 1; i < to; i++) places[i].LiftLeft = tops[i];
            for (int i = from; i <= to; i++) heights[i] = i == from || i == to ? places[i].LiftRight : Mathf.Min(places[i].Right, most);
            Tighten(places, from, to);
            for (int i = from + 1; i < to; i++) places[i].LiftRight = tops[i];
            bool more = false;
            for (int i = from; i <= to; i++)
            {
                heights[i] = i == from || i == to ? 0f : Mathf.Min(places[i].Middle, most) - places[i].Lift;
                more |= heights[i] > 0f;
            }
            if (more) Raise(places, from, to);
            if (!OverPeaks(places, from, to, most)) return;
            for (int i = from; i <= to; i++) heights[i] = rises[i];
            Raise(places, from, to);
        }

        private void Raise(List<Place> places, int from, int to)
        {
            Tighten(places, from, to);
            for (int i = from + 1; i < to; i++)
            {
                places[i].LiftLeft += tops[i];
                places[i].LiftRight += tops[i];
            }
        }

        // How much each place has to rise for the links to pass over the peaks between them.
        private bool OverPeaks(List<Place> places, int from, int to, float most)
        {
            bool any = false;
            for (int i = from; i <= to; i++) rises[i] = 0f;
            for (int i = from; i <= to; i++)
            {
                Place p = places[i];
                if (p.Peak <= 0f) continue;
                int a = p.PeakAhead < 0f ? i - 1 : i, b = a + 1;
                if (a < from || b > to) continue;
                float part = Mathf.Clamp01((p.Along + p.PeakAhead - places[a].Along) / Mathf.Max(1e-4f, places[b].Along - places[a].Along)), side = (p.PeakSide + 1f) / 2f;
                float missing = Mathf.Min(p.Peak, most) - Mathf.Lerp(Mathf.Lerp(places[a].LiftLeft, places[a].LiftRight, side), Mathf.Lerp(places[b].LiftLeft, places[b].LiftRight, side), part);
                if (missing <= 0f) continue;
                any = true;
                float rest = 1f - part, both = part * part + rest * rest;
                if (a == from) rises[b] = Mathf.Max(rises[b], missing / Mathf.Max(LeastPart, part));
                else if (b == to) rises[a] = Mathf.Max(rises[a], missing / Mathf.Max(LeastPart, rest));
                else
                {
                    rises[a] = Mathf.Max(rises[a], missing * rest / both);
                    rises[b] = Mathf.Max(rises[b], missing * part / both);
                }
            }
            rises[from] = rises[to] = 0f;
            return any;
        }

        // The lowest line from one end to the other that passes over all heights and never bends back.
        private void Tighten(List<Place> places, int from, int to)
        {
            hull.Clear();
            for (int i = from; i <= to; i++)
            {
                while (hull.Count > 1 && Above(places, hull[hull.Count - 2], i, hull[hull.Count - 1]) >= heights[hull[hull.Count - 1]]) hull.RemoveAt(hull.Count - 1);
                hull.Add(i);
            }
            for (int n = 1; n < hull.Count; n++)
                for (int i = hull[n - 1]; i <= hull[n]; i++) tops[i] = Above(places, hull[n - 1], hull[n], i);
        }

        private float Above(List<Place> places, int a, int b, int at)
        {
            float all = places[b].Along - places[a].Along;
            return all > 1e-6f ? Mathf.Lerp(heights[a], heights[b], (places[at].Along - places[a].Along) / all) : Mathf.Max(heights[a], heights[b]);
        }
    }
}
