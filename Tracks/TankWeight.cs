using System.Collections.Generic;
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
            public float LookedAt = float.NegativeInfinity, WorkedOutAt = -1f, Share;
        }

        private static readonly ConditionalWeakTable<AircraftScript, Craft> Crafts = new ConditionalWeakTable<AircraftScript, Craft>();

        // The game counts a rigid wheel as on the ground while it is still a fifth of its radius above it.
        public static bool Stands(BaseWheelScript wheel)
        {
            WheelController controller = wheel.WheelCollider;
            return Vector3.Dot(controller.WheelPosition - controller.HitPoint, controller.HitNormal) <= controller.Radius + Clearance;
        }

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
