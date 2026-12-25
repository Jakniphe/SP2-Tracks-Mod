using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using NWH.WheelController3D;
using UnityEngine;

namespace Tracks
{
    // A wheel without suspension doesn't know its load. All of a craft's rigid wheels on the ground share the weight its springs don't carry.
    internal static class TankWeight
    {
        private const float Refresh = 1f;       // seconds between looks for wheels

        private const float Clearance = 0.01f;  // m

        private sealed class Craft
        {
            public readonly List<BaseWheelScript> Wheels = new List<BaseWheelScript>();
            public readonly Dictionary<object, float> Laid = new Dictionary<object, float>();       // N, by track
            public float LookedAt = float.NegativeInfinity, WorkedOutAt = -1f, Share;
        }

        private static readonly ConditionalWeakTable<AircraftScript, Craft> Crafts = new ConditionalWeakTable<AircraftScript, Craft>();

        // The game counts a rigid wheel as on the ground while it is still a fifth of its radius above it.
        public static bool Stands(BaseWheelScript wheel)
        {
            WheelController controller = wheel.WheelCollider;
            return Vector3.Dot(controller.WheelPosition - controller.HitPoint, controller.HitNormal) <= controller.Radius + Clearance;
        }

        private static readonly FieldInfo Weight = typeof(BaseWheelScript).GetField("_weightOnWheel", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        // N, the craft's weight on this wheel at rest. The game's own rating of a wheel also goes by how heavy the wheel is, which is far too low for small wheels under a heavy tank.
        public static float AtRest(BaseWheelScript wheel)
        {
            float weight = Weight != null ? (float)Weight.GetValue(wheel) : 0f;
            return weight > 0f ? weight : wheel.WheelCollider.MaxLoad / 2f;
        }

        private const float SameHeight = 0.6f;      // of its suspension's travel: a wheel that hangs higher than this over the lowest one doesn't carry the craft on level ground

        // Which wheels stand on level ground, from how high their lower sides are, m.
        internal static bool Carries(float bottom, float lowest, float travel) { return bottom - lowest <= SameHeight * travel; }

        // The game shares the craft's weight out among all its wheels, also those that hold the track up or hang above the ground. This gives a wheel its share among those that carry it, as a factor.
        public static float Correct(BaseWheelScript wheel)
        {
            float travel = wheel.WheelCollider.SpringMaxLength, all = 0f, carrying = 0f, lowest = float.PositiveInfinity;
            if (Weight == null || travel <= 0f) return 1f;
            List<PartData> parts = new List<PartData>();
            PartGraph.GetConnectedParts(wheel.PartScript.Part, false, parts);
            Vector3 middle = new GroupCenterOfMass(parts).CenterOfMass;
            List<BaseWheelScript> wheels = new List<BaseWheelScript>();
            foreach (PartData part in parts)
            {
                BaseWheelScript found = part.PartScript != null ? part.PartScript.GetModifier<BaseWheelScript>() : null;
                if (found == null) continue;
                wheels.Add(found);
                lowest = Mathf.Min(lowest, Bottom(found));
            }
            foreach (BaseWheelScript other in wheels)
            {
                float share = 1f / Mathf.Max(1f, Vector3.Distance(other.PartScript.transform.position, middle));
                all += share;
                if (other == wheel || Carries(Bottom(other), lowest, travel)) carrying += share;
            }
            float factor = carrying > 0f ? Mathf.Max(1f, all) / Mathf.Max(1f, carrying) : 1f;
            Weight.SetValue(wheel, (float)Weight.GetValue(wheel) * factor);
            return factor;
        }

        // In the craft as it was built.
        private static float Bottom(BaseWheelScript wheel) { return wheel.PartScript.Part.Position.y - wheel.WheelRadius * FlangedWheel.Scale(wheel.PartScript.Part).y; }

        // N of a track that lies on the ground and rests on no wheel.
        public static void Lies(AircraftScript aircraft, object track, float laid) { Crafts.GetOrCreateValue(aircraft).Laid[track] = laid; }

        // N
        public static float OnRigidWheel(BaseWheelScript wheel)
        {
            AircraftScript aircraft = wheel.PartScript.Aircraft;
            Craft craft = Crafts.GetOrCreateValue(aircraft);
            if (craft.WorkedOutAt == Time.fixedTime) return craft.Share;
            craft.WorkedOutAt = Time.fixedTime;
            if (Time.fixedTime - craft.LookedAt >= Refresh)
            {
                craft.LookedAt = Time.fixedTime;
                craft.Wheels.Clear();
                foreach (PartData part in aircraft.Aircraft.Assembly.Parts)
                {
                    BaseWheelScript found = part.PartScript != null ? part.PartScript.GetModifier<BaseWheelScript>() : null;
                    if (found != null && found.WheelCollider != null) craft.Wheels.Add(found);
                }
            }
            float sprung = 0f;
            int rigid = 0;
            foreach (float laid in craft.Laid.Values) sprung += laid;
            foreach (BaseWheelScript other in craft.Wheels)
            {
                if (other == null || other.PartScript.Aircraft != aircraft || !other.WheelCollider.enabled || !other.Grounded) continue;
                if (other.WheelCollider.SpringMaxLength > 0f) sprung += other.WheelCollider.Load;
                else if (Stands(other)) rigid++;
            }
            craft.Share = Mathf.Max(0f, aircraft.CenterOfMass.LoadedMass * 100f * 9.81f - sprung) / Mathf.Max(1, rigid);
            return craft.Share;
        }
    }
}
