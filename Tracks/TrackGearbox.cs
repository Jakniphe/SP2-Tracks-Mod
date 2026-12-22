using System.Runtime.CompilerServices;
using HarmonyLib;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // The game's automatic gearbox shifts by the engine's speed. With a track behind it, it shifts by the speed of the tracks,
    // so an engine that revs against a slipping clutch doesn't change gear.
    internal static class TrackGearbox
    {
        internal sealed class Shaft
        {
            public float Speed;         // of the tracks as the gearbox's input sees it, rad/s
            public float Lower = 1f;    // how much lower than first gear a standing turn drives
        }

        private static readonly ConditionalWeakTable<TransmissionComponent, Shaft> Shafts = new ConditionalWeakTable<TransmissionComponent, Shaft>();

        public static void Register(TransmissionComponent transmission) { if (transmission != null) Shafts.GetOrCreateValue(transmission); }

        public static bool TryGet(TransmissionComponent transmission, out Shaft shaft) { return Shafts.TryGetValue(transmission, out shaft); }
    }

    [HarmonyPatch(typeof(TransmissionComponent), nameof(TransmissionComponent.QueryAngularVelocity))]
    internal static class GearboxSpeedPatch
    {
        private static void Postfix(TransmissionComponent __instance, float __result)
        {
            if (TrackGearbox.TryGet(__instance, out TrackGearbox.Shaft shaft)) shaft.Speed = Mathf.Abs(__result);
        }
    }

    // Turning on the spot works like clutch-and-brake steering: the held track is off the engine and the other gets all its torque in first gear.
    // Through a differential the driven track would run at twice that speed with half the pull, so the gearbox drives up to twice as low.
    [HarmonyPatch(typeof(TransmissionComponent), "CalculateTotalGearRatio")]
    internal static class GearboxRatioPatch
    {
        private static void Postfix(TransmissionComponent __instance, ref float __result)
        {
            if (TrackGearbox.TryGet(__instance, out TrackGearbox.Shaft shaft) && Mathf.Abs(__instance.Gear) == 1) __result *= shaft.Lower;
        }
    }

    [HarmonyPatch(typeof(TransmissionComponent), "AutomaticShift")]
    internal static class GearboxShiftPatch
    {
        private static void Prefix(TransmissionComponent __instance, out float __state)
        {
            __state = __instance.inputAngularVelocity;
            if (TrackGearbox.TryGet(__instance, out TrackGearbox.Shaft shaft)) __instance.inputAngularVelocity = shaft.Speed;
        }

        private static void Postfix(TransmissionComponent __instance, float __state) { __instance.inputAngularVelocity = __state; }
    }
}
