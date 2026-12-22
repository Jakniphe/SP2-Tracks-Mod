using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // Where the track runs, in the sprocket's own plane: x is forward, y is up, metres.
    // Angles are measured from up towards forward, the way the track travels: over the top forward, down the front, back along the bottom.
    // The path is the line through the link pins. It wraps the outside of every wheel it can reach and dips in to touch the others.
    // Slack hangs in the free runs. All of them carry the same pull, so they all have the same curve and the long ones sag most.
    internal sealed class TrackPath
    {
        [Flags]
        public enum Sides { Auto = 0, Top = 1, Front = 2, Bottom = 4, Back = 8 }

        public struct Wheel
        {
            public Vector2 Centre;
            public float Radius;    // to the pin line
            public Sides Touch;     // Auto: the nearest run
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
        }

        // The free run from one stop to the next, a cubic curve: ends, and direction times length at the ends.
        private struct Run
        {
            public Vector2 A, B, AheadA, AheadB;
            public float Sag;               // how far the hanging turns each end up or down, over the run's length
        }

        private const float Same = 1e-5f;
        private const float ArcStep = Mathf.PI / 180f;
        private const int CurveSteps = 24;

        public readonly List<Vector2> Points = new List<Vector2>();     // closed: the last equals the first
        public readonly List<float> Distance = new List<float>();
        public readonly List<Vector2> Pins = new List<Vector2>();       // two per repeat, and the first again at the end
        public float Length { get; private set; }
        public float Stretch { get; private set; } = 1f;
        public bool Meshed { get; private set; }                        // the pins sit in the sprocket's teeth
        public float TightLength { get; private set; }
        public float Up { get; set; }                                   // the angle of straight up

        private readonly List<Turn> turns = new List<Turn>();
        private readonly List<List<Contact>> contacts = new List<List<Contact>>();
        private readonly List<Stop> stops = new List<Stop>();
        private readonly List<Run> runs = new List<Run>();              // run i goes from stop i to the next
        private IList<Wheel> wheels;
        private float lastCurve = 0.3f;                                 // the likeliest answer for the next frame
        private float meshedStart, meshedEnd;                           // distances between which spacing is exact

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
                foreach (Contact contact in contacts[i]) stops.Add(new Stop { Wheel = contact.Wheel, In = before, Out = before, InBase = before, OutBase = before });
                stops.Add(new Stop { Wheel = turns[i].To, Outline = true, In = before, Out = after, InBase = before, OutBase = after });
            }
            Settle(0f);
            TightLength = RunLength();
            return TightLength > 0f && !float.IsNaN(TightLength);
        }

        // Lays the path with this much more length than the tight track, as far as the sharpest allowed hanging curve (1/m) goes.
        // The angle is how far the sprocket has turned from having a tooth straight up.
        public void Build(float slack, float sharpest, float sprocketAngle, float toothStep, float shoe, float connector)
        {
            if (slack > 1e-5f) Hang(slack, sharpest);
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
                phase = sprocketAngle + Mathf.Round((middle - sprocketAngle) / toothStep) * toothStep - pinLead;
                Meshed = phase > start && phase < end;
            }
            else first = 0;

            // Starting on the sprocket keeps the pins in step with its teeth.
            AddArc(wheels[stops[first].Wheel], Meshed ? phase : stops[first].In, stops[first].Out);
            meshedStart = Meshed ? Tail() : 0f;
            AddRun(runs[first]);
            for (int n = 1; n < stops.Count; n++)
            {
                int i = (first + n) % stops.Count;
                AddArc(wheels[stops[i].Wheel], stops[i].In, stops[i].Out);
                AddRun(runs[i]);
            }
            if (Meshed)
            {
                Add(wheels[0].Centre + Out(start) * wheels[0].Radius);
                meshedEnd = Tail();
                AddArc(wheels[0], start, phase);
            }
            else
            {
                Add(Points[0]);
                Roll(Mathf.Repeat(sprocketAngle, toothStep) / toothStep * (shoe + connector));
            }
            Length = Tail();
        }

        // Finds the curve whose hanging runs take up the slack. The extra length grows with the square of the curve.
        private void Hang(float slack, float sharpest)
        {
            float low = 0f, high = sharpest, wanted = Mathf.Sqrt(slack), curve = Mathf.Min(lastCurve, sharpest);
            float lowValue = -wanted, highValue = float.NaN;
            for (int i = 0; i < 24; i++)
            {
                Settle(curve);
                lastCurve = Mathf.Max(curve, 0.01f);
                float extra = RunLength() - TightLength;
                if (Mathf.Abs(extra - slack) < 5e-5f || high - low < 1e-5f) return;
                float value = Mathf.Sqrt(Mathf.Max(0f, extra)) - wanted;
                if (value < 0f) { low = curve; lowValue = value; }
                else { high = curve; highValue = value; }
                if (float.IsNaN(highValue))
                {
                    curve = Mathf.Min(sharpest, value > -wanted ? curve * wanted / (value + wanted) * 1.02f : curve * 2f);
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

        private void Balance(float curve)
        {
            for (int pass = 0; pass < 20; pass++)
            {
                float change = 0f;
                runs.Clear();
                for (int i = 0; i < stops.Count; i++)
                {
                    Run run = Between(stops[i], stops[(i + 1) % stops.Count], curve);
                    runs.Add(run);
                }
                for (int i = 0; i < stops.Count; i++)
                {
                    Stop stop = stops[i];
                    Run before = runs[(i + stops.Count - 1) % stops.Count], after = runs[i];
                    // Along the wheel, the end of a hanging run turns back against its own movement.
                    float ease = 1f / (1f + curve * wheels[stop.Wheel].Radius / 2f);
                    float arrive = Mathf.Lerp(stop.In, Near(Heading(before.B - before.A + Upward * before.Sag), stop.InBase), ease);
                    float leave = Mathf.Lerp(stop.Out, Near(Heading(after.B - after.A - Upward * after.Sag), stop.OutBase), ease);
                    stop.Pinned = leave < arrive - 1e-4f;
                    if (leave < arrive) arrive = leave = (arrive + leave) / 2f;
                    change = Mathf.Max(change, Mathf.Abs(arrive - stop.In), Mathf.Abs(leave - stop.Out));
                    stop.In = arrive;
                    stop.Out = leave;
                }
                if (change < 1e-5f) break;
            }
            runs.Clear();
            for (int i = 0; i < stops.Count; i++) runs.Add(Between(stops[i], stops[(i + 1) % stops.Count], curve));
        }

        private Vector2 Upward => Out(Up);

        private static float Heading(Vector2 ahead) { return Mathf.Atan2(-ahead.y, ahead.x); }

        private Run Between(Stop from, Stop to, float curve)
        {
            Run run = new Run
            {
                A = wheels[from.Wheel].Centre + Out(from.Out) * wheels[from.Wheel].Radius,
                B = wheels[to.Wheel].Centre + Out(to.In) * wheels[to.Wheel].Radius
            };
            Vector2 gap = run.B - run.A;
            float across = Vector2.Dot(gap, Ahead(Up)), rise = Vector2.Dot(gap, Upward);
            run.Sag = curve * across * across / 2f;
            if (across < 0f)
            {
                // On the underside the track hangs away from the wheels, but not below the ground: neither end turns past the next run.
                float most = from.Outline && to.Outline ? Mathf.Abs(rise) : 0f;
                float last = from.InBase - Up, next = to.OutBase - Up;
                if (Mathf.Cos(last) < -0.05f) most = Mathf.Min(most, rise + across * Mathf.Tan(last));
                if (Mathf.Cos(next) < -0.05f) most = Mathf.Min(most, -across * Mathf.Tan(next) - rise);
                run.Sag = Mathf.Min(run.Sag, Mathf.Max(0f, most));
            }
            run.AheadA = from.Pinned ? Ahead(from.Out) * gap.magnitude : gap - Upward * run.Sag;
            run.AheadB = to.Pinned ? Ahead(to.In) * gap.magnitude : gap + Upward * run.Sag;
            return run;
        }

        // Adds, to every hanging run, the wheel that sticks up furthest through it. False when none does.
        private bool LayOnWheel()
        {
            bool added = false;
            Vector2 right = Ahead(Up);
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
                stops.Insert(i + 1, new Stop { Wheel = wheel, Rest = true, In = angle, Out = angle, InBase = along, OutBase = along });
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

        private float RunLength()
        {
            float length = 0f;
            for (int i = 0; i < stops.Count; i++)
            {
                length += (stops[i].Out - stops[i].In) * wheels[stops[i].Wheel].Radius;
                Run run = runs[i];
                // Gauss's rule with five points.
                length += 0.2844444f * Direction(run, 0.5f).magnitude
                    + 0.2393143f * (Direction(run, 0.2307653f).magnitude + Direction(run, 0.7692347f).magnitude)
                    + 0.1184634f * (Direction(run, 0.0469101f).magnitude + Direction(run, 0.9530899f).magnitude);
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
            float at = 0f, asked = 0f;
            int segment = 0;
            Vector2 pin = Points[0];
            if (keep) { Pins.Clear(); Pins.Add(pin); }
            for (int i = 0; i < repeats * 2; i++)
            {
                float length = i % 2 == 0 ? shoe : connector;
                if (!Meshed || (at > meshedStart && at < meshedEnd)) length *= stretch;
                if (asked > 0f || !Step(ref pin, ref at, ref segment, length)) asked += length;
                if (keep) Pins.Add(asked > 0f ? Points[0] : pin);
            }
            return asked > 0f ? at + asked - Length : at - Length;
        }

        // Moves the pin to the next place on the path that is a straight-line distance away. False when the path ends first.
        private bool Step(ref Vector2 pin, ref float at, ref int segment, float distance)
        {
            for (int i = segment; i < Points.Count - 1; i++)
            {
                if ((Points[i + 1] - pin).sqrMagnitude < distance * distance) continue;
                Vector2 along = Points[i + 1] - Points[i], from = Points[i] - pin;
                float a = along.sqrMagnitude, b = Vector2.Dot(along, from), c = from.sqrMagnitude - distance * distance;
                float part = (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a;
                pin = Points[i] + along * part;
                at = Mathf.Lerp(Distance[i], Distance[i + 1], part);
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
            for (int w = 0; w < wheels.Count; w++)
            {
                if (wheels[w].Touch == Sides.Auto)
                {
                    if (!turns.Exists(t => t.To == w)) Touch(wheels, w, null);
                    continue;
                }
                for (int side = 0; side < 4; side++)
                    if (((int)wheels[w].Touch & (1 << side)) != 0) Touch(wheels, w, side * Mathf.PI / 2f);
            }
            foreach (List<Contact> list in contacts) list.Sort((a, b) => a.Along.CompareTo(b.Along));
        }

        // Pulls the nearest straight run (or the one on the asked side) in to the wheel.
        private void Touch(IList<Wheel> wheels, int w, float? side)
        {
            int best = -1;
            float bestDepth = float.MaxValue;
            Contact contact = default;
            for (int i = 0; i < turns.Count; i++)
            {
                Turn turn = turns[i];
                if (turn.From == w || turn.To == w) continue;
                Vector2 normal = Out(turn.Angle), ahead = Ahead(turn.Angle);
                if (side.HasValue && Vector2.Dot(normal, Out(side.Value)) < 0.7f) continue;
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
            if (best >= 0) contacts[best].Add(contact);
        }

        private int Next(int turn) { return (turn + 1) % turns.Count; }

        private static float Near(float angle, float to) { return to + Mathf.DeltaAngle(to * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad; }

        private void AddArc(Wheel wheel, float start, float end)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((end - start) / ArcStep));
            for (int i = 0; i <= steps; i++) Add(wheel.Centre + Out(Mathf.Lerp(start, end, i / (float)steps)) * wheel.Radius);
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
