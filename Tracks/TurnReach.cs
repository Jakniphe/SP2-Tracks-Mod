using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using UnityEngine;

namespace Tracks
{
    // How fast a craft can turn: from standing by its engine, gears, weight and tracks, worked out by driving a simple one of the same measures; at speed by the ground's grip.
    internal static class TurnReach
    {
        internal struct Tank
        {
            public float Mass;              // kg
            public float[] Places;          // m to the right of the middle, of each track
            public float Length, Width;     // m of each track on the ground
            public float Radius, Inertia;   // m and kg m2 of a sprocket with its track
            public float Highest, Peak;     // rad/s and N m of the engine, at the transmission's input
            public float First;             // engine turns for a sprocket turn in first gear
            public bool GearsDown;          // for a turn, as a Tank Transmission does
            public bool Turbine, Neutral;

            public bool Known => Mass > 1f && Places != null && Places.Any(p => p < -0.05f) && Places.Any(p => p > 0.05f) && Length > 0.1f && Radius > 0.01f && Highest > 1f && Peak > 1f && First > 0.01f;

            public string Key => string.Join("/", new[] { Mass, Length, Width, Radius, Inertia, Highest, Peak, First, GearsDown ? 1f : 0f, Turbine ? 1f : 0f, Neutral ? 1f : 0f }.Concat(Places ?? new float[0]).Select(v => v.ToString("g3")));
        }

        internal const float Usual = 60f * Mathf.Deg2Rad;       // rad/s, on the move, and where the engine isn't known
        private const float Most = 90f * Mathf.Deg2Rad;         // a light craft could spin faster than anyone can steer
        private const float Crawl = 1f, Driving = 3f;           // m/s
        private const float Time = 5f, Step = 0.02f, Settled = 4f;     // s
        private const int Wheels = 5;
        private const float Stands = 0.1f;          // m that a wheel may be higher than the lowest and still be on the ground
        private const float LowestRevs = 0.3f;      // of the highest, where a common clutch slips

        private static string known;
        private static float rate;

        // rad/s from standing, lever all the way over; 0 if it can't be told, as with a common transmission, whose clutch the game works.
        public static float Standing(Tank tank)
        {
            if (!tank.Known || !tank.GearsDown) return 0f;
            string key = tank.Key;
            if (key != known)
            {
                rate = Drive(tank);
                known = key;
            }
            return Mathf.Min(rate, Most);
        }

        // What a driver asks for at this speed. Share is the Turn Speed setting.
        internal static float Asked(float standing, float speed, float share)
        {
            // From 100% on nothing holds it back but the craft itself.
            float moving = Mathf.Max(Usual, standing), still = standing > 0f && share < 0.999f ? standing : moving;
            return share * Mathf.Lerp(still, moving, Mathf.InverseLerp(Crawl, Driving, Mathf.Abs(speed)));
        }

        internal static float Drive(Tank tank)
        {
            int count = tank.Places.Length;
            float outmost = tank.Places.Max(Mathf.Abs), turning = 0f, ahead = 0f, aside = 0f, sum = 0f, spun = 0f, inertia = tank.Mass * (tank.Length * tank.Length + 4f * outmost * outmost) / 6f;
            TrackGrip[] grips = new TrackGrip[count];
            SprocketDrive[] drives = new SprocketDrive[count];
            for (int i = 0; i < count; i++)
            {
                grips[i] = new TrackGrip { Length = tank.Length, Width = tank.Width };
                for (int w = 0; w < Wheels; w++) grips[i].Contacts.Add(new TrackGrip.Contact { Touching = true, Load = tank.Mass * 9.81f / count / Wheels });
                drives[i] = new SprocketDrive { inertia = tank.Inertia, PinRadius = tank.Radius, Grip = grips[i] };
                if (tank.Neutral && tank.Places[i] > 0f) drives[i].Reverse(true);
            }
            float holds = grips.Sum(g => g.Most) * tank.Radius, highest = tank.Highest * 30f / Mathf.PI;
            for (float t = 0f; t < Time; t += Step)
            {
                float axle = Mathf.Max(0f, drives.Average(d => d.Reversed ? -d.AngularVelocity : d.AngularVelocity)), fastest = drives.Max(d => Mathf.Abs(d.AngularVelocity)) * tank.Radius;
                float lower = tank.GearsDown ? TrackClutch.Lower(1f, axle * tank.First * 30f / Mathf.PI, highest, TrackClutch.Lowest(holds, tank.First, tank.Peak)) : 1f, ratio = tank.First * lower;
                float throttle = tank.Neutral ? 1f : TurnPower.Throttle(0f, 1f, 0f, fastest, 0f, true, false);
                float torque = Pull(tank, axle * ratio / tank.Highest) * throttle * ratio;
                if (tank.GearsDown) torque = Mathf.Min(torque, 0.95f * holds);
                Vector2 push = Vector2.zero;
                float twist = 0f;
                for (int i = 0; i < count; i++)
                {
                    float place = tank.Places[i];
                    for (int w = 0; w < Wheels; w++) grips[i].Contacts[w].Speed = new Vector2(ahead - turning * place, aside + turning * Along(tank, w));
                    if (!tank.Neutral)
                    {
                        drives[i].TurnTorque = place > 0f ? SprocketScript.SteerTorque(0f, grips[i].Most * tank.Radius, torque / count) : 0f;
                        drives[i].TurnSpeed = Mathf.Max(0f, turning * (outmost - Mathf.Abs(place)));
                    }
                    drives[i].ForwardStep(torque / count, 1f, Step);
                    for (int w = 0; w < Wheels; w++)
                    {
                        Vector2 force = grips[i].Contacts[w].Force;
                        push += force;
                        twist += Along(tank, w) * force.y - place * force.x;
                    }
                }
                float before = ahead;
                ahead += (push.x / tank.Mass + turning * aside) * Step;
                aside += (push.y / tank.Mass - turning * before) * Step;
                turning += twist / inertia * Step;
                if (t < Settled) continue;
                sum += Mathf.Abs(turning);
                spun++;
            }
            return spun > 0f ? sum / spun : 0f;
        }

        private static float Along(Tank tank, int wheel) { return tank.Length * (0.5f - wheel / (Wheels - 1f)); }

        // N m at the transmission's input, at this share of the highest revs.
        private static float Pull(Tank tank, float share)
        {
            if (share > 1.02f) return 0f;
            if (tank.Turbine) return tank.Peak * Mathf.Clamp01(1f - share / 1.9f);
            share = Mathf.Clamp(share, LowestRevs, 1f);
            return tank.Peak * (1f + share - share * share) / 1.25f;
        }

        public static Tank Measure(SprocketData sprocket)
        {
            IReadOnlyList<PartData> all = sprocket.Part?.PartScript?.Aircraft?.Aircraft?.Assembly?.Parts;
            Tank tank = new Tank { Radius = sprocket.Size.PinRadius, Width = sprocket.Size.HalfWidth * 2f, Neutral = sprocket.Neutral };
            if (all == null) return tank;
            tank.Mass = TankLayout.WeightOf(sprocket.Part) / 9.81f;
            tank.Inertia = sprocket.Size.SprocketInertia + sprocket.TrackMass * tank.Radius * tank.Radius;
            List<float> places = new List<float>();
            int engines = 0;
            foreach (PartData part in all)
            {
                if (part.GetModifier<SprocketData>() != null) places.Add(part.Position.x);
                JTransmissionData gears = part.GetModifier<JTransmissionData>();
                if (gears == null) continue;
                TankLayout layout = TankLayout.Find(part);
                if (!layout.HasEngine || !layout.HasSprocket) continue;
                engines++;
                if (engines > 1) continue;
                TransmissionData own = part.GetModifier<TransmissionData>();
                List<float> ratios = own != null ? own.GearRatios(layout) : gears.GenerateGearRatios();
                tank.First = ratios.Count > 2 ? Mathf.Abs(ratios[2]) * layout.After * (own != null ? 1f : gears.FinalGearRatio) : 0f;
                tank.GearsDown = own != null;
                tank.Turbine = layout.Turbine;
                tank.Highest = layout.Highest;
                tank.Peak = layout.Peak;
            }
            tank.Peak *= engines;
            if (places.Count > 0)
            {
                float middle = (places.Min() + places.Max()) / 2f;
                tank.Places = places.Select(p => p - middle).OrderBy(p => p).ToArray();
            }
            List<Vector2> under = new List<Vector2>();
            foreach (TrackWheel chosen in sprocket.Wheels)
            {
                PartData part = all.FirstOrDefault(p => p.Id == chosen.Id);
                BaseWheelData wheel = part?.GetModifier<BaseWheelData>();
                if (wheel != null) under.Add(new Vector2(part.Position.z, part.Position.y - wheel.Radius * FlangedWheel.Scale(part).y));
            }
            if (under.Count == 0) return tank;
            float lowest = under.Min(w => w.y);
            under.RemoveAll(w => w.y > lowest + Stands);
            tank.Length = under.Max(w => w.x) - under.Min(w => w.x) + sprocket.Size.Shoe + sprocket.Size.Connector;
            return tank;
        }
    }
}
