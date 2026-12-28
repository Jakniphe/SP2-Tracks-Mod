using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // Turning asks the engine for power by itself: the engine's throttle rises to what the turn needs when the pilot gives less.
    internal static class TurnPower
    {
        public const float TurnSpeed = 4f;      // m/s of the faster track, where the added throttle reaches zero
        private const float EaseTime = 0.3f;    // s
        private const float FullPowerSpeed = 2f;  // m/s, full added throttle up to here

        internal sealed class Engine
        {
            public IPowertrain Powertrain;
            public TrackClutch Clutch;
            private float turn, easedAt;

            // The turn input as the engine's throttle follows it.
            public float Ease(float asked)
            {
                turn = Follow(turn, asked, Time.time - easedAt);
                easedAt = Time.time;
                return turn;
            }

            internal static float Follow(float turn, float asked, float dt)
            {
                turn = Mathf.Lerp(asked, turn, Mathf.Exp(-dt / EaseTime));
                return turn < 0.01f && asked < 0.01f ? 0f : turn;
            }

            public readonly List<SprocketScript> Sprockets = new List<SprocketScript>();
        }

        private static readonly ConditionalWeakTable<AircraftScript, List<SprocketScript>> Crafts = new ConditionalWeakTable<AircraftScript, List<SprocketScript>>();
        private static readonly ConditionalWeakTable<IPowertrain, TrackClutch> Clutches = new ConditionalWeakTable<IPowertrain, TrackClutch>();

        // One clutch per engine, however many tracks it drives.
        public static TrackClutch Clutch(IPowertrain powertrain) { return Clutches.GetValue(powertrain, p => new TrackClutch(p)); }

        public static void Join(SprocketScript sprocket)
        {
            List<SprocketScript> all = Crafts.GetOrCreateValue(sprocket.PartScript.Aircraft);
            all.RemoveAll(s => s == null);
            if (!all.Contains(sprocket)) all.Add(sprocket);
        }

        // This outside track's share of the power the turn takes from the inside tracks, W. All pull alike, so the outermost, which goes the longest way, gets the most.
        public static float FromInside(SprocketScript outside)
        {
            if (!Crafts.TryGetValue(outside.PartScript.Aircraft, out List<SprocketScript> all)) return 0f;
            float power = 0f;
            float together = 0f, own = Pace(outside);
            foreach (SprocketScript s in all)
            {
                if (!SprocketScript.Works(s) || s.Drive == null || s.PartScript.Aircraft != outside.PartScript.Aircraft) continue;
                if (s.Side == outside.Side) together += Pace(s);
                else if (s.Drive.AngularVelocity * outside.Drive.AngularVelocity > 0f) power += s.Drive.TakenPower;
            }
            return power * own / Mathf.Max(own, together);
        }

        private static float Pace(SprocketScript s) { return Mathf.Max(0.1f, Mathf.Abs(s.TrackSpeed)); }

        // The first track on the other side, if any.
        public static SprocketScript Opposite(SprocketScript sprocket)
        {
            return Crafts.TryGetValue(sprocket.PartScript.Aircraft, out List<SprocketScript> all)
                ? all.Find(s => SprocketScript.Works(s) && s.Drive != null && s.Side != sprocket.Side && s.PartScript.Aircraft == sprocket.PartScript.Aircraft) : null;
        }

        private static readonly ConditionalWeakTable<InputControllerScript, Engine> Engines = new ConditionalWeakTable<InputControllerScript, Engine>();

        public static void Register(IPowertrain powertrain, SprocketScript sprocket)
        {
            InputControllerScript throttle = (powertrain as PartModifierScript)?.PartScript.GetModifier<InputControllerScript>();
            if (throttle == null) return;
            Engine engine = Engines.GetOrCreateValue(throttle);
            engine.Powertrain = powertrain;
            engine.Clutch = Clutch(powertrain);
            if (sprocket != null && !engine.Sprockets.Contains(sprocket)) engine.Sprockets.Add(sprocket);
        }

        public static bool TryGet(InputControllerScript throttle, out Engine engine) { return Engines.TryGetValue(throttle, out engine); }

        public static float Throttle(InputControllerScript controller, Engine engine)
        {
            engine.Clutch.Pilot = controller.Value;
            float turn = 0f, brake = 0f, fastest = 0f, forward = 0f;
            foreach (SprocketScript s in engine.Sprockets)
            {
                if (!SprocketScript.Works(s) || s.PartScript.Aircraft != controller.PartScript.Aircraft) continue;
                turn = Mathf.Max(turn, Mathf.Abs(s.TurnInput));
                brake = Mathf.Max(brake, s.BrakeInput);
                fastest = Mathf.Max(fastest, Mathf.Abs(s.TrackSpeed));
                forward += s.TrackSpeed;
            }
            turn = engine.Ease(turn);
            if (turn <= 0f) return controller.Value;
            if (engine.Clutch.Neutral && engine.Clutch.HandsOff)
                return engine.Clutch.Spinning ? engine.Clutch.Changing ? 0f : Spin(turn, brake, engine.Clutch.SpinShare) : controller.Value;
            JTransmissionScript transmission = engine.Powertrain.PrimaryTransmission;
            bool automatic = transmission != null && transmission.Data.TransmissionType == JTransmissionData.JTransmissionType.Automatic;
            return Throttle(controller.Value, turn, brake, fastest, engine.Clutch.SpinShare, automatic, automatic && transmission.Gear < 0f && forward < -0.2f);
        }

        // A light pull already asks for all the engine has: it takes as much to drag the tracks sideways in a slow turn as in a fast one.
        internal static float Asked(float turn) { return Mathf.InverseLerp(0f, 0.1f, turn); }

        // The throttle for spinning on the spot. Share is how fast the tank turns, compared with what the pilot asks.
        internal static float Spin(float turn, float brake, float share)
        {
            return Asked(turn) * (1f - Mathf.Clamp01(brake)) * Mathf.InverseLerp(1.15f, 0.95f, share);
        }

        // A throttle below zero is reverse with an automatic gearbox, and braking without one.
        internal static float Throttle(float pilot, float turn, float brake, float speed, float share, bool automatic, bool reversing)
        {
            if (pilot < 0f && !automatic) return pilot;
            float added = Asked(turn) * (1f - Mathf.Clamp01(brake)) * Mathf.InverseLerp(TurnSpeed, FullPowerSpeed, speed) * Mathf.InverseLerp(1.15f, 0.95f, share);
            if (added <= Mathf.Abs(pilot)) return pilot;
            return pilot < 0f || (pilot == 0f && reversing) ? -added : added;
        }
    }

    [HarmonyPatch(typeof(InputControllerScript), nameof(InputControllerScript.UpdateValue))]
    internal static class ThrottlePatch
    {
        private static readonly AccessTools.FieldRef<InputControllerScript, float> Value =
            AccessTools.FieldRefAccess<InputControllerScript, float>("<Value>k__BackingField");

        private static void Postfix(InputControllerScript __instance)
        {
            if (__instance.Active && TurnPower.TryGet(__instance, out TurnPower.Engine engine))
            {
                float throttle = TurnPower.Throttle(__instance, engine);
                Value(__instance) = TankGearbox.TryGet(engine.Powertrain.Powertrain?.transmission, out TankGearbox gearbox) ? gearbox.Throttle(throttle) : throttle;
            }
        }
    }

    // The game steadies a locking differential when something light hangs on it; a sprocket is light.
    [HarmonyPatch(typeof(DifferentialNodeBuilder), "DrivesLightShaft")]
    internal static class LightShaftPatch
    {
        private static void Postfix(NWH.VehiclePhysics2.Powertrain.PowertrainComponent component, ref bool __result)
        {
            if (component is SprocketDrive) __result = true;
        }
    }
}
