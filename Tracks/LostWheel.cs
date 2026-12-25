using System.Reflection;
using System.Runtime.CompilerServices;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using HarmonyLib;
using NWH.WheelController3D;

namespace Tracks
{
    // A wheel that is torn off or lies on its side stops feeling the ground, but keeps what it felt last. Its dust and smoke go by that, wherever it flies.
    internal static class LostWheel
    {
        private static readonly FieldInfo Grounded = typeof(WheelController).GetField("_isGrounded", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly ConditionalWeakTable<WheelController, object> Known = new ConditionalWeakTable<WheelController, object>();

        // For wheels that a track has carried.
        public static void Watch(WheelController wheel) { Known.GetValue(wheel, w => new object()); }

        public static void Quiet(WheelController wheel)
        {
            if (wheel == null || wheel.enabled || !wheel.IsGrounded || !Known.TryGetValue(wheel, out _)) return;
            Grounded?.SetValue(wheel, false);
            wheel.forwardFriction.slip = wheel.sideFriction.slip = 0f;
            wheel.forwardFriction.speed = wheel.sideFriction.speed = 0f;
        }
    }

    [HarmonyPatch(typeof(BaseWheelScript), "UpdateWheelPhysicsMode")]
    internal static class LostWheelPatch
    {
        private static void Postfix(BaseWheelScript __instance) { LostWheel.Quiet(__instance.WheelCollider); }
    }
}
