using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // Where the track runs, in the sprocket's own plane: x is forward, y is up, metres.
    // Angles are measured from up towards forward, the way the track travels: over the top forward, down the front, back along the bottom.
    // The path is the line through the link pins. It wraps the outside of every wheel it can reach and dips in to touch the others.
    // Slack hangs in the free runs. With no drive they all carry the same pull, so they all have the same curve and the long ones sag most.
    // The sprocket's pull makes the runs on one side of it tighter and those on the other looser; between them, the track on the ground takes it up.
    internal sealed class TrackPath
    {
        [Flags]
        public enum Sides { Auto = 0, Top = 1, Front = 2, Bottom = 4, Back = 8, Rest = 16 }

        public struct Wheel
        {
            public Vector2 Centre;
            public float Radius;    // to the pin line
            public bool Free;       // the track has let go of it, and only takes it up again where it nearly reaches it
            public Sides Touch;     // Auto: the nearest run, or with KeepSides the one it touched before. Rest: only holds up track that comes down on it
        }

        private struct Contact
        {
            public int Wheel;
            public float Along;
        }

        private struct Turn
        {
            public int From, To;
            public float Angle;     // of the outward normal, adding up round the loop
        }

        // A wheel on the way round: the track arrives at one angle and leaves at another.
        private sealed class Stop
        {
            public int Wheel;
            public bool Outline;            // the tight track turns here
            public bool Rest;               // only here because the hanging track lies on it
            public bool Pinned;             // the track is bent over a single point, against its own curve
            public float In, Out;
            public float InBase, OutBase;   // the angles of the tight runs before and after
            public float Loose = 1f;        // the curve of the run after it, compared with a track without drive

            // Worked out once, from the wheel and the tight runs.
            public Vector2 Centre;
            public float Radius, Flat, LinkTurn;                    // Flat: the circle of the pins of links that lie round it; LinkTurn: the angle of half a link
            public bool Links;
            public float CosIn, TanIn, CosOut, TanOut;

            // For the angles In and Out.
            public float EndsIn = float.NaN, EndsOut = float.NaN;
            public Vector2 Arrives, Leaves, WayIn, WayOut;          // where the runs end and start, and outwards there
            public bool Moved;                                      // in the last pass
        }

        // The free run from one stop to the next, a cubic curve: ends, and direction times length at the ends.
        private sealed class Run
        {
            public Vector2 A, B, AheadA, AheadB;
            public float Curve;
            public float Sag;               // how far the hanging turns each end up or down, over the run's length
            public bool Changed;            // in this pass
        }

        private const float Same = 1e-5f;
        private const float NearlyThere = 0.02f;                        // m
        private const float Downwards = -0.5f;                          // cosine to straight up: a run that looks down hangs away from a lifted wheel
        private const float ArcStep = Mathf.PI / 180f;
        private const int CurveSteps = 24;
        private const float Gather = 1.8f;                              // the full pull changes a run's curve by e to this power

        public readonly List<Vector2> Points = new List<Vector2>();     // closed: the last equals the first
        public readonly List<float> Distance = new List<float>();
        public readonly List<Vector2> Pins = new List<Vector2>();       // two per repeat, and the first again at the end
        public float Length { get; private set; }
        public float Stretch { get; private set; } = 1f;
        public bool Meshed { get; private set; }                        // the pins sit in the sprocket's teeth
        public float TightLength { get; private set; }
        public float Up                                                 // the angle of straight up
        {
            get { return up; }
            set { up = value; upward = Out(value); right = Ahead(value); }
        }
        private float up;
        private Vector2 upward = Out(0f), right = Ahead(0f);
        public float Pull { get; set; }                                 // -1..1, above 0 when the sprocket pulls on the run that arrives at it
        public float Link { get; set; }                                 // m from pin to pin: a link is flat, so on a wheel its pins stand further out than its middle
        public bool KeepSides { get; set; }                             // a wheel stays on its side of the track when it moves nearer to the other
        public bool HangsFree { get; set; }                             // there is no ground under the lower run: it hangs as deep as its slack lets it
        public float LetGo { get; set; } = float.PositiveInfinity;      // m that a wheel may stand above the tight bottom run before the track no longer follows it up
        public float Depth { get; private set; }                        // m, how far the deepest run hangs

        private readonly List<Turn> turns = new List<Turn>();
        private readonly List<List<Contact>> contacts = new List<List<Contact>>();
        private readonly List<Stop> stops = new List<Stop>();
        private readonly List<Vector2> facing = new List<Vector2>();    // per wheel: the outward direction of the run it touches, or zero
        private readonly HashSet<int> free = new HashSet<int>();
        private readonly List<Run> runs = new List<Run>();              // run i goes from stop i to the next
        private IList<Wheel> wheels;
        private float sharpest;
        private float lastCurve = 0.3f;                                 // the likeliest answer for the next frame
        private float meshedStart, meshedEnd;                           // distances between which spacing is exact

        // Whether the track lies on this wheel or goes round it.
        public bool Carries(int wheel) { return stops.Exists(s => s.Wheel == wheel); }

        // Whether the wheel stands too high for the bottom run.
        public bool HasLetGo(int wheel) { return free.Contains(wheel); }

        public int Runs => runs.Count;

        // The outward angle at which the track lies on this wheel, nearest to the given one; false if it isn't within a right angle's two thirds of it.
        public bool Lies(int wheel, float angle, out float at)
        {
            float least = Mathf.PI / 3f;
            at = 0f;
            bool found = false;
            foreach (Stop stop in stops)
            {
                if (stop.Wheel != wheel || stop.Rest) continue;
                float middle = (stop.In + stop.Out) / 2f, near = Mathf.Clamp(Near(angle, middle), stop.In, stop.Out), off = Mathf.Abs(near - Near(angle, middle));
                if (off >= least) continue;
                least = off;
                at = near;
                found = true;
            }
            return found;
        }

        // The ends of a free run between two wheels, in the way the track travels.
        public void FreeRun(int run, out Vector2 from, out Vector2 to) { from = runs[run].A; to = runs[run].B; }

        // 0: the track runs straight on past this wheel, or only bends over it, and the wheel rolls along it. 1: its links lie round the wheel and turn with it.
        public float Wraps(int wheel)
        {
            float most = 0f;
            foreach (Stop stop in stops) if (stop.Wheel == wheel) most = Mathf.Max(most, Wrapped(stop));
            return most;
        }

        private float Wrapped(Stop stop) { return Link <= 0f ? 1f : Mathf.InverseLerp(0.55f, 1.3f, (stop.Out - stop.In) / (2f * Mathf.Atan(Link / 2f / wheels[stop.Wheel].Radius))); }

        public static Vector2 Out(float angle) { return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)); }
        public static Vector2 Ahead(float angle) { return new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)); }

        // Finds the tight track. Wheel 0 is the sprocket.
        public bool Outline(IList<Wheel> around)
        {
            wheels = around;
            stops.Clear();
            if (wheels.Count < 2 || !FindTurns(wheels)) return false;
            FindContacts(wheels);
            for (int i = 0; i < turns.Count; i++)
            {
                float before = turns[i].Angle, after = turns[Next(i)].Angle + (Next(i) <= i ? 2f * Mathf.PI : 0f);
                foreach (Contact contact in contacts[i]) stops.Add(Prepare(new Stop { Wheel = contact.Wheel, In = before, Out = before, InBase = before, OutBase = before }));
                stops.Add(Prepare(new Stop { Wheel = turns[i].To, Outline = true, In = before, Out = after, InBase = before, OutBase = after }));
            }
            Settle(0f);
            TightLength = RunLength();
            ShareSlack();
            return TightLength > 0f && !float.IsNaN(TightLength);
        }

        // The track carries the sprocket's pull as far as the ground, where it goes over bit by bit.
        private void ShareSlack()
        {
            int first = stops.FindIndex(s => s.Outline && s.Wheel == 0);
            if (first < 0 || Pull == 0f) return;
            float all = 0f, passed = 0f;
            for (int i = 0; i < stops.Count; i++) all += OnGround(i);
            for (int n = 0; n < stops.Count; n++)
            {
                int i = (first + n) % stops.Count;
                float here = OnGround(i);
                stops[i].Loose = Mathf.Exp(Gather * Pull * (1f - 2f * (passed + here / 2f) / all));
                passed += here;
            }
        }

        // How much of the run lies along the bottom, m.
        private float OnGround(int i)
        {
            return (runs[i].B - runs[i].A).magnitude * (Level(stops[i].OutBase) + 0.001f);
        }

        // 1 for a run along the bottom, 0 for one that is clearly sloped or on another side.
        private float Level(float angle) { return LevelFor(Mathf.Cos(angle - Up)); }

        private static float LevelFor(float cos)
        {
            if (cos >= -0.9f) return 0f;
            float level = Mathf.InverseLerp(0.9f, 0.985f, -cos);
            return level * level * (3f - 2f * level);
        }

        private Stop Prepare(Stop stop)
        {
            Wheel wheel = wheels[stop.Wheel];
            stop.Centre = wheel.Centre;
            stop.Radius = wheel.Radius;
            stop.Links = stop.Wheel != 0 && Link > 0f;
            stop.Flat = FlatCircle(wheel.Radius);
            stop.LinkTurn = Mathf.Atan(Link / 2f / wheel.Radius);
            stop.CosIn = Mathf.Cos(stop.InBase - Up);
            stop.TanIn = Mathf.Tan(stop.InBase - Up);
            stop.CosOut = Mathf.Cos(stop.OutBase - Up);
            stop.TanOut = Mathf.Tan(stop.OutBase - Up);
            return stop;
        }

        // Where the pins go round. Links lie flat, so where they wrap a wheel their pins stand out from it; a track that only bends over a wheel stays on it.
        private static float PinCircle(Stop stop) { return stop.Links ? Mathf.Lerp(stop.Radius, stop.Flat, Mathf.InverseLerp(0.55f, 1.3f, (stop.Out - stop.In) / (2f * stop.LinkTurn))) : stop.Radius; }

        // Through both pins of a link whose middle touches the wheel.
        private float FlatCircle(float radius) { return Mathf.Sqrt(radius * radius + Link * Link / 4f); }

        // Where the run before a wheel ends, and the one after it starts. The pins come in on their own circle, but a run along the ground stays down,
        // and there a link lies flat until the wheel has passed its middle: the track rises half a link away from the wheel.
        private void FindEnds(Stop stop)
        {
            if (stop.EndsIn == stop.In && stop.EndsOut == stop.Out) return;
            stop.EndsIn = stop.In;
            stop.EndsOut = stop.Out;
            stop.WayIn = Out(stop.In);
            stop.WayOut = stop.Out == stop.In ? stop.WayIn : Out(stop.Out);
            float circle = PinCircle(stop), levelIn = LevelFor(stop.WayIn.x * upward.x + stop.WayIn.y * upward.y), levelOut = LevelFor(stop.WayOut.x * upward.x + stop.WayOut.y * upward.y);
            stop.Arrives = End(stop, stop.WayIn, stop.WayOut, circle, levelIn, levelOut, -Link / 2f);
            stop.Leaves = End(stop, stop.WayOut, stop.WayIn, circle, levelOut, levelIn, Link / 2f);
        }

        private static Vector2 End(Stop stop, Vector2 way, Vector2 other, float circle, float level, float otherLevel, float half)
        {
            float from = circle + (stop.Radius - circle) * level, rises = otherLevel * (1f - level);
            Vector2 end = new Vector2(stop.Centre.x + way.x * from, stop.Centre.y + way.y * from);
            if (!stop.Links || rises <= 0f) return end;
            Vector2 flat = stop.Out - stop.In < stop.LinkTurn
                ? new Vector2(stop.Centre.x + other.x * stop.Radius + other.y * half, stop.Centre.y + other.y * stop.Radius - other.x * half)
                : new Vector2(stop.Centre.x + way.x * stop.Flat, stop.Centre.y + way.y * stop.Flat);
            return Vector2.Lerp(end, flat, rises);
        }

        // The pins' way round a wheel: straight on until they are on their circle, along it, and straight off. A short way has one corner. Gives its length.
        private float Wrap(Stop stop, bool add)
        {
            FindEnds(stop);
            Vector2 centre = stop.Centre, start = stop.Arrives, end = stop.Leaves;
            float turn = stop.Out - stop.In;
            // How far out the two runs pass the axle, and how far along them the ends are from there.
            float a = Vector2.Dot(start - centre, Out(stop.In)), b = Vector2.Dot(end - centre, Out(stop.Out));
            float begun = Vector2.Dot(start - centre, Ahead(stop.In)), left = Vector2.Dot(end - centre, Ahead(stop.Out));
            float pins = Mathf.Max(PinCircle(stop), a, b), on = Mathf.Acos(Mathf.Min(1f, a / pins)), off = Mathf.Acos(Mathf.Min(1f, b / pins)), length;
            if (add) Add(start);
            if (turn >= on + off)
            {
                length = Mathf.Abs(a * Mathf.Tan(on) - begun) + Mathf.Abs(b * Mathf.Tan(off) + left) + (turn - on - off) * pins;
                if (add) AddArc(centre, pins, stop.In + on, stop.Out - off);
            }
            else
            {
                float sin = Mathf.Sin(turn), cos = Mathf.Cos(turn), before = sin > 1e-4f ? (b - a * cos) / sin - begun : 0f, after = sin > 1e-4f ? (a - b * cos) / sin + left : 0f;
                bool corner = before > 0f && after > 0f;
                length = corner ? before + after : (end - start).magnitude;
                if (add && corner) Add(start + Ahead(stop.In) * before);
            }
            if (add) Add(end);
            return length;
        }

        // Lays the path with this much more length than the tight track, as far as the sharpest allowed hanging curve (1/m) goes.
        // The angle is how far the sprocket has turned from having a tooth straight up.
        public void Build(float slack, float sharpest, float sprocketAngle, float toothStep, float shoe, float connector)
        {
            if (slack > 1e-5f) Hang(slack, sharpest);
            Depth = 0f;
            foreach (Run run in runs) Depth = Mathf.Max(Depth, run.Sag / 4f);
            Points.Clear();
            Distance.Clear();
            Pins.Clear();
            int first = stops.FindIndex(s => s.Outline && s.Wheel == 0);
            float pinLead = Mathf.Asin(shoe / 2f / wheels[0].Radius);
            float start = 0f, end = 0f, phase = 0f;
            Meshed = false;
            if (first >= 0)
            {
                start = stops[first].In;
                end = stops[first].Out;
                float middle = (start + end) / 2f;
                phase = sprocketAngle - pinLead;
                phase += Mathf.Round((middle - phase) / toothStep) * toothStep;
                Meshed = phase > start && phase < end;
            }
            else first = 0;

            // Starting on the sprocket keeps the pins in step with its teeth.
            if (Meshed) AddArc(wheels[0].Centre, wheels[0].Radius, phase, stops[first].Out);
            else Wrap(stops[first], true);
            meshedStart = Meshed ? Tail() : 0f;
            AddRun(runs[first]);
            for (int n = 1; n < stops.Count; n++)
            {
                int i = (first + n) % stops.Count;
                Wrap(stops[i], true);
                AddRun(runs[i]);
            }
            if (Meshed)
            {
                Add(wheels[0].Centre + Out(start) * wheels[0].Radius);
                meshedEnd = Tail();
                AddArc(wheels[0].Centre, wheels[0].Radius, start, phase);
            }
            else
            {
                Add(Points[0]);
                Roll(Mathf.Repeat(sprocketAngle, toothStep) / toothStep * (shoe + connector));
            }
            Length = Tail();
            count = Points.Count;
            if (xs.Length < count) { xs = new float[count * 2]; ys = new float[count * 2]; ats = new float[count * 2]; }
            for (int i = 0; i < count; i++)
            {
                Vector2 point = Points[i];
                xs[i] = point.x;
                ys[i] = point.y;
                ats[i] = Distance[i];
            }
        }

        private float[] xs = new float[0], ys = new float[0], ats = new float[0];      // the points and distances, for the pins
        private int count;

        // Finds the curve whose hanging runs take up the slack. The extra length grows with the square of the curve.
        private void Hang(float slack, float sharpest)
        {
            this.sharpest = sharpest;
            // When the loose runs are full, the tight ones take the rest, until they too hang as sharply as allowed.
            float most = sharpest;
            foreach (Stop stop in stops) most = Mathf.Max(most, sharpest / stop.Loose);
            float low = 0f, high = most, wanted = Mathf.Sqrt(slack), curve = Mathf.Min(lastCurve, most);
            float lowValue = -wanted, highValue = float.NaN;
            for (int i = 0; i < 24; i++)
            {
                Settle(curve);
                lastCurve = Mathf.Max(curve, 0.01f);
                float extra = RunLength() - TightLength;
                if (Mathf.Abs(extra - slack) < Mathf.Min(5e-5f, 0.003f * slack) || high - low < 1e-5f) return;
                float value = Mathf.Sqrt(Mathf.Max(0f, extra)) - wanted;
                if (value < 0f) { low = curve; lowValue = value; }
                else { high = curve; highValue = value; }
                if (float.IsNaN(highValue))
                {
                    curve = Mathf.Min(most, value > -wanted ? curve * wanted / (value + wanted) * (i < 4 ? 1.02f : 1.5f) : curve * 2f);
                    if (curve <= low) return;       // already the sharpest
                }
                else
                {
                    float part = i % 4 == 3 ? 0.5f : Mathf.Clamp(-lowValue / (highValue - lowValue), 0.02f, 0.98f);
                    curve = Mathf.Lerp(low, high, part);
                }
            }
        }

        // Works out every stop's angles for this curve, and which wheels the hanging track lies on.
        private void Settle(float curve)
        {
            for (int round = 0; round < wheels.Count * 3; round++)
            {
                Balance(curve);
                int lifted = stops.FindIndex(s => s.Rest && s.Pinned);
                if (lifted >= 0) { stops.RemoveAt(lifted); continue; }
                if (!LayOnWheel()) return;
            }
            Balance(curve);
        }

        // A stop only changes with itself and the runs beside it, and a run with the stops at its ends: what has come to rest isn't worked out again.
        private void Balance(float curve)
        {
            while (runs.Count > stops.Count) { spare.Push(runs[runs.Count - 1]); runs.RemoveAt(runs.Count - 1); }
            while (runs.Count < stops.Count) runs.Add(spare.Count > 0 ? spare.Pop() : new Run());
            foreach (Stop stop in stops) stop.Moved = true;
            for (int pass = 0; pass < 20; pass++)
            {
                float change = 0f;
                FindRuns(curve);
                Run before = runs[stops.Count - 1];
                bool changed = before.Changed;
                for (int i = 0; i < stops.Count; i++)
                {
                    Stop stop = stops[i];
                    Run after = runs[i];
                    if (!changed && !after.Changed && !stop.Moved) { before = after; continue; }
                    changed = after.Changed;
                    // Along the wheel, the end of a hanging run turns back against its own movement.
                    float arrive = Mathf.Lerp(stop.In, Near(Mathf.Atan2(before.A.y - before.B.y - upward.y * before.Sag, before.B.x - before.A.x + upward.x * before.Sag), stop.InBase), 1f / (1f + before.Curve * stop.Radius / 2f));
                    float leave = Mathf.Lerp(stop.Out, Near(Mathf.Atan2(after.A.y - after.B.y + upward.y * after.Sag, after.B.x - after.A.x - upward.x * after.Sag), stop.OutBase), 1f / (1f + after.Curve * stop.Radius / 2f));
                    bool pinned = leave < arrive - 1e-4f;
                    if (leave < arrive) arrive = leave = (arrive + leave) / 2f;
                    change = Mathf.Max(change, Mathf.Max(Mathf.Abs(arrive - stop.In), Mathf.Abs(leave - stop.Out)));
                    stop.Moved = arrive != stop.In || leave != stop.Out || pinned != stop.Pinned;
                    stop.Pinned = pinned;
                    stop.In = arrive;
                    stop.Out = leave;
                    before = after;
                }
                if (change < 1e-5f) break;
            }
            FindRuns(curve);
        }

        private void FindRuns(float curve)
        {
            Stop from = stops[0], first = from;
            for (int i = 0; i < stops.Count; i++)
            {
                Stop to = i + 1 < stops.Count ? stops[i + 1] : first;
                runs[i].Changed = from.Moved || to.Moved;
                if (runs[i].Changed) Between(runs[i], from, to, curve);
                from = to;
            }
        }

        private readonly Stack<Run> spare = new Stack<Run>();

        private Vector2 Upward => upward;

        private static float Heading(Vector2 ahead) { return Mathf.Atan2(-ahead.y, ahead.x); }

        private void Between(Run run, Stop from, Stop to, float curve)
        {
            FindEnds(from);
            FindEnds(to);
            run.A = from.Leaves;
            run.B = to.Arrives;
            Vector2 gap = new Vector2(run.B.x - run.A.x, run.B.y - run.A.y);
            float across = gap.x * right.x + gap.y * right.y, rise = gap.x * upward.x + gap.y * upward.y;
            run.Curve = Mathf.Min(curve * from.Loose, sharpest);
            run.Sag = run.Curve * across * across / 2f;
            if (across < 0f && !HangsFree)
            {
                // On the underside the track hangs away from the wheels, but not below the ground: neither end turns past the next run.
                float most = from.Outline && to.Outline ? Mathf.Abs(rise) : 0f;
                if (from.CosIn < -0.05f) most = Mathf.Min(most, rise + across * from.TanIn);
                if (to.CosOut < -0.05f) most = Mathf.Min(most, -across * to.TanOut - rise);
                // It comes up to that little by little, so the other runs never have to take the rest at once.
                run.Sag = most > 1e-6f ? run.Sag / Mathf.Sqrt(1f + run.Sag * run.Sag / (most * most)) : 0f;
            }
            run.AheadA = new Vector2(gap.x - upward.x * run.Sag, gap.y - upward.y * run.Sag);
            if (from.Pinned) run.AheadA = new Vector2(from.WayOut.y, -from.WayOut.x) * run.AheadA.magnitude;
            run.AheadB = new Vector2(gap.x + upward.x * run.Sag, gap.y + upward.y * run.Sag);
            if (to.Pinned) run.AheadB = new Vector2(to.WayIn.y, -to.WayIn.x) * run.AheadB.magnitude;
        }

        // Adds, to every hanging run, the wheel that sticks up furthest through it. False when none does.
        private bool LayOnWheel()
        {
            bool added = false;
            for (int i = stops.Count - 1; i >= 0; i--)      // backwards: a new stop goes in behind this one
            {
                int wheel = -1;
                float deepest = 1e-4f, angle = 0f;
                Run run = runs[i];
                Stop to = stops[(i + 1) % stops.Count];
                float across = Vector2.Dot(run.B - run.A, right);
                if (across < 0.001f) continue;
                float lowest = Mathf.Min(Vector2.Dot(run.A, Upward), Vector2.Dot(run.B, Upward)) - run.Sag;
                for (int w = 0; w < wheels.Count; w++)
                {
                    if (w == stops[i].Wheel || w == to.Wheel) continue;
                    Vector2 top = wheels[w].Centre + Upward * wheels[w].Radius;
                    if (Vector2.Dot(top, Upward) < lowest) continue;
                    float part = 0f, turned = 0f;
                    for (int n = 0; n < 4; n++)
                    {
                        part = Vector2.Dot(top - run.A, right) / across;
                        turned = Heading(Direction(run, Mathf.Clamp01(part)));
                        top = wheels[w].Centre + Out(turned) * wheels[w].Radius;
                    }
                    if (part <= 0f || part >= 1f) continue;
                    float depth = Vector2.Dot(top - Position(run, part), Upward);
                    if (depth <= deepest) continue;
                    deepest = depth;
                    wheel = w;
                    angle = turned;
                }
                if (wheel < 0) continue;
                float along = stops[i].OutBase;
                angle = Near(angle, along);
                stops.Insert(i + 1, Prepare(new Stop { Wheel = wheel, Rest = true, In = angle, Out = angle, InBase = along, OutBase = along, Loose = stops[i].Loose }));
                added = true;
            }
            return added;
        }

        private static Vector2 Position(Run run, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return run.A * (2f * t3 - 3f * t2 + 1f) + run.AheadA * (t3 - 2f * t2 + t) + run.B * (3f * t2 - 2f * t3) + run.AheadB * (t3 - t2);
        }

        private static Vector2 Direction(Run run, float t)
        {
            float t2 = t * t;
            return (run.B - run.A) * (6f * t - 6f * t2) + run.AheadA * (3f * t2 - 4f * t + 1f) + run.AheadB * (3f * t2 - 2f * t);
        }

        private static float Speed(Run run, float t)
        {
            float t2 = t * t, gap = 6f * t - 6f * t2, a = 3f * t2 - 4f * t + 1f, b = 3f * t2 - 2f * t;
            float x = (run.B.x - run.A.x) * gap + run.AheadA.x * a + run.AheadB.x * b, y = (run.B.y - run.A.y) * gap + run.AheadA.y * a + run.AheadB.y * b;
            return Mathf.Sqrt(x * x + y * y);
        }

        private float RunLength()
        {
            float length = 0f;
            for (int i = 0; i < stops.Count; i++)
            {
                length += Wrap(stops[i], false);
                Run run = runs[i];
                // Gauss's rule with five points.
                length += 0.2844444f * Speed(run, 0.5f) + 0.2393143f * (Speed(run, 0.2307653f) + Speed(run, 0.7692347f)) + 0.1184634f * (Speed(run, 0.0469101f) + Speed(run, 0.9530899f));
            }
            return length;
        }

        // How many repeats of shoe and connector fit best.
        public int BestCount(float shoe, float connector)
        {
            float at = 0f;
            int segment = 0, elements = 0;
            Vector2 pin = Points[0];
            while (elements < 4000 && Step(ref pin, ref at, ref segment, elements % 2 == 0 ? shoe : connector)) elements++;
            return Mathf.Max(3, Mathf.RoundToInt((elements + (Length - at) / ((shoe + connector) / 2f)) / 2f));
        }

        // Lays the pins, each one element's length from the last. Off the sprocket the spacing gives a little so the loop closes.
        public void Lay(int repeats, float shoe, float connector)
        {
            float low = 0.5f, high = 1.5f, stretch = Mathf.Clamp(Stretch, 0.9f, 1.1f);
            for (int i = 0; i < 30 && high - low > 1e-6f; i++)
            {
                float over = Walk(repeats, shoe, connector, stretch, false);
                if (Mathf.Abs(over) < 2e-5f) break;
                if (over > 0f) high = stretch; else low = stretch;
                float guess = stretch - over / Length;
                stretch = guess > low && guess < high ? guess : (low + high) / 2f;
            }
            Stretch = stretch;
            Walk(repeats, shoe, connector, stretch, true);
            Pins[Pins.Count - 1] = Pins[0];
        }

        private float Walk(int repeats, float shoe, float connector, float stretch, bool keep)
        {
            float at = 0f, over = 0f;
            int segment = 0;
            bool ended = false;
            Vector2 pin = Points[0], end = Points[Points.Count - 1];
            if (keep) { Pins.Clear(); Pins.Add(pin); }
            for (int i = 0; i < repeats * 2; i++)
            {
                float length = i % 2 == 0 ? shoe : connector;
                // A link that is partly on the teeth takes that much less of the stretch, so the track moves on evenly as links come and go there.
                float loose = Meshed ? Mathf.Clamp01((Mathf.Min(at + length, meshedEnd) - Mathf.Max(at, meshedStart)) / length) : 1f;
                length *= 1f + (stretch - 1f) * loose;
                if (ended) over += length;
                else if (!Step(ref pin, ref at, ref segment, length))
                {
                    ended = true;
                    over = length - (end - pin).magnitude;     // straight across, as the link lies
                }
                if (keep) Pins.Add(ended ? Points[0] : pin);
            }
            return ended ? over : at - Length;
        }

        // Moves the pin to the next place on the path that is a straight-line distance away. False when the path ends first.
        private bool Step(ref Vector2 pin, ref float at, ref int segment, float distance)
        {
            float x = pin.x, y = pin.y, square = distance * distance;
            for (int i = segment; i < count - 1; i++)
            {
                float toX = xs[i + 1] - x, toY = ys[i + 1] - y;
                if (toX * toX + toY * toY < square) continue;
                float alongX = xs[i + 1] - xs[i], alongY = ys[i + 1] - ys[i], fromX = xs[i] - x, fromY = ys[i] - y;
                float a = alongX * alongX + alongY * alongY, b = alongX * fromX + alongY * fromY, c = fromX * fromX + fromY * fromY - square;
                float part = (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a;
                pin = new Vector2(xs[i] + alongX * part, ys[i] + alongY * part);
                at = Mathf.Lerp(ats[i], ats[i + 1], part);
                segment = i;
                return true;
            }
            return false;
        }

        // The outline of the wheels, found by turning a line round them: at each turn it passes from one wheel to the next.
        private bool FindTurns(IList<Wheel> wheels)
        {
            turns.Clear();
            int now = 0;
            for (int i = 1; i < wheels.Count; i++)
            {
                float higher = wheels[i].Centre.y + wheels[i].Radius - wheels[now].Centre.y - wheels[now].Radius;
                if (higher > Same || (higher > -Same && wheels[i].Centre.x > wheels[now].Centre.x)) now = i;
            }
            float angle = 0f, full = 2f * Mathf.PI;
            while (turns.Count <= wheels.Count * 4)
            {
                int next = -1;
                float least = float.MaxValue, farthest = 0f;
                for (int i = 0; i < wheels.Count; i++)
                {
                    Vector2 gap = wheels[i].Centre - wheels[now].Centre;
                    float difference = wheels[now].Radius - wheels[i].Radius;
                    if (i == now || gap.magnitude <= Mathf.Abs(difference) + Same) continue;
                    float turn = Mathf.Repeat(Tangent(gap, difference) - angle + Same, full) - Same;
                    float reach = gap.magnitude;
                    if (turn < least - Same || (turn < least + Same && reach > farthest)) { least = Mathf.Min(least, turn); farthest = reach; next = i; }
                }
                if (next < 0) return false;
                angle += Mathf.Max(0f, least);
                if (turns.Count > 0 && angle >= turns[0].Angle + full - 10f * Same) return true;
                turns.Add(new Turn { From = now, To = next, Angle = angle });
                now = next;
            }
            return false;
        }

        // The outward direction of the line that touches one circle and then another ahead of it.
        private static float Tangent(Vector2 gap, float radiusDifference)
        {
            return Mathf.Atan2(gap.x, gap.y) - Mathf.Acos(Mathf.Clamp(radiusDifference / gap.magnitude, -1f, 1f));
        }

        private void FindContacts(IList<Wheel> wheels)
        {
            while (contacts.Count < turns.Count) contacts.Add(new List<Contact>());
            foreach (List<Contact> list in contacts) list.Clear();
            free.Clear();
            if (!KeepSides || facing.Count != wheels.Count)
            {
                facing.Clear();
                foreach (Wheel wheel in wheels) facing.Add(Vector2.zero);
            }
            for (int w = 0; w < wheels.Count; w++)
            {
                if (wheels[w].Touch == Sides.Auto)
                {
                    if (turns.Exists(t => t.To == w)) facing[w] = Vector2.zero;
                    else if (facing[w] == Vector2.zero || !Touch(wheels, w, facing[w])) Touch(wheels, w, Vector2.zero);
                    continue;
                }
                bool touches = turns.Exists(t => t.To == w) || (wheels[w].Touch & Sides.Rest) != 0;
                for (int side = 0; side < 4; side++)
                    if (((int)wheels[w].Touch & (1 << side)) != 0) touches |= Touch(wheels, w, Out(side * Mathf.PI / 2f));
                // No track passes the chosen side: it must not run through the wheel.
                if (!touches) Touch(wheels, w, Vector2.zero);
            }
            foreach (List<Contact> list in contacts) list.Sort((a, b) => a.Along.CompareTo(b.Along));
        }

        // Pulls the nearest straight run in to the wheel; with a side given, the nearest that faces that way. False when there is none.
        private bool Touch(IList<Wheel> wheels, int w, Vector2 side)
        {
            int best = -1;
            float bestDepth = float.MaxValue;
            Contact contact = default;
            for (int i = 0; i < turns.Count; i++)
            {
                Turn turn = turns[i];
                if (turn.From == w || turn.To == w) continue;
                Vector2 normal = Out(turn.Angle), ahead = Ahead(turn.Angle);
                if (side != Vector2.zero && Vector2.Dot(normal, side) < 0.7f) continue;
                Wheel from = wheels[turn.From], to = wheels[turn.To];
                Vector2 start = from.Centre + normal * from.Radius, end = to.Centre + normal * to.Radius;
                Vector2 point = wheels[w].Centre + normal * wheels[w].Radius;
                float along = Vector2.Dot(point - start, ahead), depth = Vector2.Dot(start - point, normal);
                if (along <= 0f || along >= Vector2.Dot(end - start, ahead) || depth >= bestDepth) continue;
                // A wheel hidden behind its neighbour has nothing to touch.
                if ((point - from.Centre).magnitude < from.Radius + 0.001f || (point - to.Centre).magnitude < to.Radius + 0.001f) continue;
                best = i;
                bestDepth = depth;
                contact = new Contact { Wheel = w, Along = along };
            }
            if (best < 0) return false;
            facing[w] = Out(turns[best].Angle);
            if (bestDepth > (wheels[w].Free ? NearlyThere : LetGo) && Vector2.Dot(facing[w], Out(Up)) < Downwards)
            {
                free.Add(w);
                return true;
            }
            contacts[best].Add(contact);
            return true;
        }

        private int Next(int turn) { return (turn + 1) % turns.Count; }

        private static float Near(float angle, float to)
        {
            float apart = angle - to;
            return apart > -Mathf.PI && apart <= Mathf.PI ? angle : angle - 2f * Mathf.PI * Mathf.Ceil((apart - Mathf.PI) / (2f * Mathf.PI));
        }

        private void AddArc(Vector2 centre, float radius, float start, float end)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((end - start) / ArcStep));
            for (int i = 0; i <= steps; i++) Add(centre + Out(Mathf.Lerp(start, end, i / (float)steps)) * radius);
        }

        // A straight run ends where the next wheel's arc starts, so it needs no points of its own.
        private void AddRun(Run run)
        {
            Vector2 gap = run.B - run.A;
            if ((run.AheadA - gap).sqrMagnitude < 1e-10f && (run.AheadB - gap).sqrMagnitude < 1e-10f) return;
            for (int i = 1; i <= CurveSteps; i++) Add(Position(run, i / (float)CurveSteps));
        }

        private float Tail() { return Distance.Count > 0 ? Distance[Distance.Count - 1] : 0f; }

        private void Add(Vector2 point)
        {
            if (Points.Count == 0) { Points.Add(point); Distance.Add(0f); return; }
            float step = (point - Points[Points.Count - 1]).magnitude;
            if (step < 1e-6f) return;
            Distance.Add(Tail() + step);
            Points.Add(point);
        }

        // Moves the start of the loop along it.
        private void Roll(float distance)
        {
            int i = Distance.FindIndex(d => d > distance);
            if (i <= 0) return;
            Vector2 start = Vector2.Lerp(Points[i - 1], Points[i], Mathf.InverseLerp(Distance[i - 1], Distance[i], distance));
            List<Vector2> old = new List<Vector2>(Points);
            Points.Clear();
            Distance.Clear();
            Add(start);
            for (int p = i; p < old.Count; p++) Add(old[p]);
            for (int p = 1; p < i; p++) Add(old[p]);
            Add(start);
        }
    }
}
