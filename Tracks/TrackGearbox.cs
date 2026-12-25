using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // The game's automatic gearbox shifts by the engine's speed. With a track behind it, it shifts by the speed of the tracks,
    // so an engine that revs against a slipping clutch doesn't change gear, and stays in a gear that can pull the tank up the hill it is on.
    internal static class TrackGearbox
    {
        internal sealed class Shaft
        {
            public float Speed;         // of the tracks as the gearbox's input sees it, rad/s
            public bool Turning;        // at walking pace, which takes first gear
            public float Lower = 1f;    // how much lower than first gear a standing turn or a hill drives
            public float Needed;        // N m at the sprockets, to hold the speed on this ground
            public bool RollsBack;      // against the gear, which takes first gear
            public float Peak;          // N m, the engine's
            public float Highest;       // rpm, the engine's
        }

        private const float Spare = 1.1f;       // the pull the next gear up must have, compared with what the ground takes
        private const float TopRevs = 0.95f;    // compared with the engine's highest, after shifting down
        private const float Standing = 0.5f;    // rad/s of the sprockets

        // The highest gear, up to this one, that pulls the tank over this ground without revving too high. Gears are first to last, axle is the sprockets' speed in rad/s.
        internal static int Fitting(IReadOnlyList<float> gears, int neutral, float final, int gear, float axle, Shaft shaft)
        {
            if (axle < Standing) return Mathf.Min(gear, 1);
            while (gear > 1 && Pull(gears, neutral, final, gear, shaft) < shaft.Needed && axle * 30f / Mathf.PI * Mathf.Abs(gears[neutral + gear - 1] * final) < TopRevs * shaft.Highest) gear--;
            return gear;
        }

        internal static bool MayShiftUp(IReadOnlyList<float> gears, int neutral, float final, int gear, Shaft shaft)
        {
            return neutral + gear + 1 >= gears.Count || Pull(gears, neutral, final, gear + 1, shaft) >= Spare * shaft.Needed;
        }

        private static float Pull(IReadOnlyList<float> gears, int neutral, float final, int gear, Shaft shaft) { return Mathf.Abs(gears[neutral + gear] * final) * shaft.Peak; }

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
    // Through a differential the driven track would run at twice that speed with half the pull, so the gearbox drives at least twice as low, and lower still for a heavy tank with a weak engine.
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
        private const float HeldBelow = 0.98f;      // of the revs where the gearbox shifts up

        private static bool Prefix(TransmissionComponent __instance, out float __state)
        {
            __state = __instance.inputAngularVelocity;
            if (!TrackGearbox.TryGet(__instance, out TrackGearbox.Shaft shaft)) return true;
            // The gearbox by itself only shifts while the craft moves forward or back, so a tank that stopped in second gear would try to turn in it.
            if (shaft.Turning && __instance.Gear > 0)
            {
                if (__instance.Gear > 1) __instance.ShiftInto(1, true);
                return false;
            }
            float speed = shaft.Speed / (Mathf.Abs(__instance.Gear) == 1 ? shaft.Lower : 1f);
            if (__instance.Gear > 0 && shaft.Peak > 0f)
            {
                int gear = __instance.Gear, neutral = __instance.reverseGearCount;
                float axle = shaft.RollsBack ? 0f : shaft.Speed / Mathf.Max(1e-3f, Mathf.Abs(__instance.currentGearRatio));
                int fitting = TrackGearbox.Fitting(__instance.gears, neutral, __instance.finalGearRatio, gear, axle, shaft);
                if (fitting < gear)
                {
                    __instance.ShiftInto(fitting, fitting == 1);
                    return false;
                }
                if (!TrackGearbox.MayShiftUp(__instance.gears, neutral, __instance.finalGearRatio, gear, shaft)) speed = Mathf.Min(speed, HeldBelow * __instance.UpshiftRPM * Mathf.PI / 30f);
            }
            __instance.inputAngularVelocity = speed;
            return true;
        }

        private static void Postfix(TransmissionComponent __instance, float __state) { __instance.inputAngularVelocity = __state; }
    }
}
