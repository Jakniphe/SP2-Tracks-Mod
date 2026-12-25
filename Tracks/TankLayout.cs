using System.Collections.Generic;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using UnityEngine;

namespace Tracks
{
    // What a Tank Transmission sits between: the engine on one side, sprockets or wheels on the other. Works in the designer and in flight.
    internal sealed class TankLayout
    {
        public bool HasEngine, HasSprocket, Turbine;
        public float Highest;           // rad/s at the transmission's input
        public float Peak;              // N m there
        public float Power;             // W
        public float Radius = 0.3f;     // m, of the sprocket or wheel
        public float After = 1f;        // the ratio of gearboxes behind the transmission
        public float Weight;            // N

        public static TankLayout Find(PartData transmission)
        {
            TankLayout found = new TankLayout();
            if (transmission?.AttachPoints == null || transmission.AttachPoints.Count < 2) return found;
            found.FindEngine(transmission);
            found.FindSprocket(transmission);
            found.Weight = WeightOf(transmission);
            return found;
        }

        // The whole craft's, N.
        public static float WeightOf(PartData transmission)
        {
            float weight = 0f;
            IReadOnlyList<PartData> all = transmission.PartScript?.Aircraft?.Aircraft?.Assembly?.Parts;
            if (all != null) foreach (PartData part in all) weight += part.LoadedMass * 100f * 9.81f;
            return weight;
        }

        public static bool HasTurbine(PartData transmission)
        {
            TankLayout found = new TankLayout();
            if (transmission?.AttachPoints != null && transmission.AttachPoints.Count > 1) found.FindEngine(transmission);
            return found.Turbine;
        }

        private void FindEngine(PartData transmission)
        {
            foreach ((PartData part, float ratio) in Behind(transmission, 0, false))
            {
                JEngineData engine = part.GetModifier<JEngineData>();
                TurboshaftData turbine = part.GetModifier<TurboshaftData>();
                if (engine == null && turbine == null) continue;
                HasEngine = true;
                Turbine = turbine != null;
                float highest = (Turbine ? turbine.MaxRpm : engine.MaxRpm) * Mathf.PI / 30f;
                Power = (Turbine ? turbine.Power : engine.Power * engine.ForcedInductionMultiplier) * 745.7f;
                float peak = Turbine ? turbine.RatedTorque * 2f : PeakTorque(engine.PowerCurve, Power, highest);
                Highest = highest / ratio;
                Peak = peak * ratio;
                return;
            }
        }

        internal static float PeakTorque(AnimationCurve curve, float power, float highest)
        {
            float most = 0f;
            for (float share = 0.15f; share < 1f; share += 0.05f)
                most = Mathf.Max(most, (curve != null ? curve.Evaluate(share) : share * (1f + share - share * share)) / share);
            return most * power / Mathf.Max(1f, highest);
        }

        private void FindSprocket(PartData transmission)
        {
            foreach ((PartData part, float ratio) in Behind(transmission, 1, true))
            {
                SprocketData sprocket = part.GetModifier<SprocketData>();
                BaseWheelData wheel = sprocket == null ? part.GetModifier<BaseWheelData>() : null;
                if (sprocket == null && (wheel == null || HasSprocket)) continue;
                HasSprocket = true;
                Radius = sprocket != null ? sprocket.Size.PinRadius : wheel.Radius;
                After = ratio;
                if (sprocket != null) return;
            }
        }

        // The parts that turn with this side of the transmission, and the ratio of the gearboxes on the way.
        private static IEnumerable<(PartData part, float ratio)> Behind(PartData transmission, int point, bool magic)
        {
            HashSet<PartData> seen = new HashSet<PartData> { transmission };
            Queue<(PartData part, float ratio)> next = new Queue<(PartData, float)>();
            void Add(PartData part, float ratio) { if (part != null && seen.Add(part)) next.Enqueue((part, ratio)); }
            void AddMagic(PartData source, float ratio)
            {
                IReadOnlyList<PartData> all = magic ? source.PartScript?.Aircraft?.Aircraft?.Assembly?.Parts : null;
                if (all == null) return;
                foreach (PartData part in all)
                    if (part.GetModifier<SprocketData>()?.MagicEngineId == source.Id) Add(part, ratio);
            }
            foreach (PartConnection connection in transmission.AttachPoints[point].PartConnections) Add(connection.GetOtherPart(transmission), 1f);
            AddMagic(transmission, 1f);
            while (next.Count > 0)
            {
                (PartData part, float ratio) = next.Dequeue();
                yield return (part, ratio);
                JGearboxData gearbox = part.GetModifier<JGearboxData>();
                if (gearbox != null) ratio *= Mathf.Max(0.01f, gearbox.GearRatio);
                else if (part.GetModifier<JDriveShaftData>() == null && part.GetModifier<JDifferentialData>() == null && part.GetModifier<JDriveHubData>() == null) continue;
                foreach (PartConnection connection in part.PartConnections) Add(connection.GetOtherPart(part), ratio);
                AddMagic(part, ratio);
            }
        }
    }
}
