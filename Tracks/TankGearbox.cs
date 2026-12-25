using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using HarmonyLib;
using NWH.VehiclePhysics2;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // A Tank Transmission in flight: picks the gears and moves smoothly from one ratio to the next, while the engine eases off for a moment.
    internal sealed class TankGearbox
    {
        private const float Asks = 0.02f;           // of the throttle
        private const float TurnsRound = 1.5f;      // m/s, up to which it changes between forward and reverse
        private const float Stopped = 0.3f, NeutralAfter = 0.5f;    // m/s and s, before it goes into neutral
        private const float InTurn = 0.3f;          // of the lever, where it no longer shifts up

        private readonly IPowertrain powertrain;
        private readonly JTransmissionScript script;
        private readonly TransmissionData data;
        private readonly TransmissionComponent transmission;
        private readonly ClutchComponent clutch;
        private readonly InputControllerScript band;
        private float[] forward = { 1f };       // from the engine to the sprocket
        private float radius = 0.3f, after = 1f, highest = 300f;

        // The sprocket turns this much slower than the transmission's output, and the engine this much faster than its input.
        public float After => after;
        public float Before => powertrain.EngineMaxRpm * Mathf.PI / 30f / Mathf.Max(1f, highest);
        public float Highest => highest;
        public float Peak => powertrain.EnginePeakTorque * Before;

        // A turbine that is still speeding up has less.
        public float PeakNow => powertrain is TurboshaftScript turbine ? Peak * Mathf.Clamp(turbine.Spool, 0.1f, 1f) : Peak;

        // Of first gear or reverse, to the sprocket.
        public float Lowest => laidOut && transmission.gears.Count > 2 ? Mathf.Abs(transmission.gears[transmission.Gear < 0 ? 0 : 2]) * after : 0f;

        private float from, shifting = 1f, steppedAt = -1f, shiftStep = -1f, idleFor;
        private int gearBefore, logged;
        private const float WeighEvery = 1f, Heavier = 0.04f;       // s, and the change of weight that takes new gears
        private const float GainsOver = 0.4f;       // s
        private float weighedAt, weight, gains, axleBefore;
        private bool laidOut;
        private readonly TankGears.Shifter shifter = new TankGears.Shifter();

        // Filled in by the clutch, every physics step.
        public float Speed;         // of the tracks as the transmission's input sees it, rad/s
        public float Axle = float.NaN;      // of the sprockets, rad/s, forward above 0
        public bool Turning;        // at walking pace, which takes first gear
        public float Lever;         // how hard it turns
        public float Lower = 1f;    // how much lower than first gear a standing turn or a hill drives
        public float Needed;        // N m at the sprockets, to hold the speed on this ground
        public bool RollsBack;      // against the gear, which takes first gear

        public readonly bool Turbine;
        public float Guard { get; private set; }

        // The throttle the pilot and the steering ask for, before a turbine's idle.
        public float Asked { get; set; } = float.NaN;

        // The engine's pull, of what it has.
        public float Pull => (Turbine && transmission.Gear != 0 && Mathf.Abs(Wanted) < Asks ? 0f : 1f) * TankGears.ShiftPull(data.Feel, shifting);

        private float Wanted => float.IsNaN(Asked) ? powertrain.InputThrottle : Asked;

        private TankGearbox(IPowertrain powertrain, JTransmissionScript script, TransmissionData data)
        {
            this.powertrain = powertrain;
            this.script = script;
            this.data = data;
            transmission = powertrain.Powertrain.transmission;
            clutch = powertrain.Powertrain.clutch;
            Turbine = powertrain is TurboshaftScript;
            // A turbine doesn't stall, so its clutch stays in whenever a gear is.
            if (Turbine) clutch.controlType = ClutchComponent.ClutchControlType.Manual;
            foreach (PartModifierScript modifier in script.PartScript.Modifiers)
                if (modifier is InputControllerScript input && input.InputController != null && input.InputController.Name == TransmissionPart.BandInput) band = input;
            if (!data.Manual)
            {
                transmission.transmissionType = TransmissionComponent.TransmissionShiftType.External;
                transmission.shiftDelegate = Shift;
            }
        }

        private static readonly ConditionalWeakTable<TransmissionComponent, TankGearbox> ByGears = new ConditionalWeakTable<TransmissionComponent, TankGearbox>();
        private static readonly ConditionalWeakTable<JTransmissionScript, TankGearbox> ByPart = new ConditionalWeakTable<JTransmissionScript, TankGearbox>();
        private static readonly ConditionalWeakTable<TurboshaftScript, TankGearbox> ByTurbine = new ConditionalWeakTable<TurboshaftScript, TankGearbox>();

        public static void Fit(IPowertrain powertrain, JTransmissionScript script, TransmissionData data)
        {
            TankGearbox gearbox = new TankGearbox(powertrain, script, data);
            ByGears.Add(gearbox.transmission, gearbox);
            ByPart.Add(script, gearbox);
            if (powertrain is TurboshaftScript turbine) ByTurbine.Add(turbine, gearbox);
            TurnPower.Register(powertrain, null);
        }

        public static bool TryGet(TransmissionComponent transmission, out TankGearbox gearbox) { gearbox = null; return transmission != null && ByGears.TryGetValue(transmission, out gearbox); }
        public static bool TryGet(JTransmissionScript script, out TankGearbox gearbox) { gearbox = null; return script != null && ByPart.TryGetValue(script, out gearbox); }
        public static bool TryGet(TurboshaftScript turbine, out TankGearbox gearbox) { gearbox = null; return turbine != null && ByTurbine.TryGetValue(turbine, out gearbox); }

        // What the engine gets for a throttle: a turbine keeps spinning.
        public float Throttle(float asked)
        {
            Asked = asked;
            return Turbine ? Mathf.Max(Mathf.Abs(asked), data.Idle) : asked;
        }

        // Once, when the whole craft is there.
        private void LayOut()
        {
            bool again = laidOut;
            laidOut = true;
            weighedAt = Time.fixedTime;
            TankLayout layout = TankLayout.Find(script.PartScript.Part);
            List<float> ratios = data.GearRatios(layout);
            weight = layout.Weight;
            if (again && transmission.Gear != 0 && Mathf.Abs(transmission.currentGearRatio) > 1e-3f)
            {
                from = transmission.currentGearRatio;
                shifting = 0f;
            }
            transmission.gears = ratios;
            transmission.finalGearRatio = 1f;
            transmission.forwardGearCount = ratios.Count - 2;
            transmission.reverseGearCount = 1;
            radius = layout.Radius;
            after = layout.After;
            highest = layout.HasEngine ? layout.Highest : powertrain.EngineMaxRpm * Mathf.PI / 30f;
            forward = ratios.Skip(2).Select(r => r * layout.After).ToArray();
            TracksPlugin.Log.LogInfo("Tank Transmission #" + script.PartScript.Part.Id + ": engine turns per sprocket turn " + string.Join(", ", forward.Select(r => r.ToString("n1"))) + ", good for " +
                string.Join(", ", forward.Select(r => (TankGears.SpeedIn(r, highest, radius) * 3.6f).ToString("n0"))) + " km/h, craft " + (layout.Weight / 9810f).ToString("n1") + " t");
        }

        // The ratio the transmission drives with now; plain is the gear's own.
        public float Ratio(float plain)
        {
            bool step = steppedAt != Time.fixedTime;
            steppedAt = Time.fixedTime;
            // The craft's weight can come or go: armor, fuel, lost parts.
            if (laidOut && step && !data.Custom && Time.fixedTime - weighedAt >= WeighEvery)
            {
                weighedAt = Time.fixedTime;
                if (Mathf.Abs(TankLayout.WeightOf(script.PartScript.Part) - weight) > Heavier * weight)
                {
                    LayOut();
                    plain = transmission.gears[transmission.gearIndex];
                }
            }
            if (!laidOut)
            {
                LayOut();
                plain = transmission.gears[transmission.gearIndex];
            }
            int gear = transmission.Gear;
            if (Turbine) clutch.clutchInput = gear == 0 ? 0f : 1f;
            float target = Mathf.Abs(gear) == 1 ? plain * Lower : plain;
            if (gear != gearBefore)
            {
                bool eases = gear * gearBefore > 0 && Mathf.Abs(transmission.currentGearRatio) > 1e-3f;
                from = transmission.currentGearRatio;
                shifting = eases ? 0f : 1f;
                gearBefore = gear;
            }
            else if (step && shifting < 1f) shifting = Mathf.Min(1f, shifting + Time.fixedDeltaTime / TankGears.ShiftTime(data.Feel));
            return shifting < 1f && target != 0f ? TankGears.Eased(from, target, shifting) : target;
        }

        // The torque at the transmission's input, at a share of its highest revs.
        private float Torque(float share)
        {
            if (share > 1.02f) return 0f;
            float peak = Peak;
            if (Turbine) return peak * Mathf.Clamp01(1f - share / 1.9f);
            EngineComponent engine = powertrain.Powertrain.engine;
            share = Mathf.Clamp(share, 0.1f, 1f);
            float gain = engine.forcedInduction.useForcedInduction ? engine.forcedInduction.powerGainMultiplier : 1f;
            return Mathf.Min(peak, engine.powerCurve.Evaluate(share) * engine.maxPower * 1000f * gain / (share * highest));
        }

        // Takes the place of the game's automatic shifting.
        private void Shift(VehicleController vehicle)
        {
            if (!laidOut || shiftStep == Time.fixedTime) return;
            shiftStep = Time.fixedTime;
            Guard = 0f;
            float asked = Wanted, axle = float.IsNaN(Axle) ? vehicle.LocalForwardVelocity / radius : Axle, speed = axle * radius;
            gains = Mathf.Lerp((Mathf.Abs(axle) - axleBefore) / Time.fixedDeltaTime, gains, Mathf.Exp(-Time.fixedDeltaTime / GainsOver));
            axleBefore = Mathf.Abs(axle);
            int gear = transmission.Gear;
            idleFor = Mathf.Abs(asked) < Asks && Mathf.Abs(speed) < Stopped ? idleFor + Time.fixedDeltaTime : 0f;
            if (asked < -Asks && gear >= 0)
            {
                if (speed < TurnsRound) Into(-1);
                else Guard = -asked;
                return;
            }
            if (asked > Asks && gear <= 0)
            {
                if (speed > -TurnsRound) Into(Mathf.Max(1, Best(1, axle, asked)));
                else Guard = asked;
                return;
            }
            if (gear != 0 && idleFor > NeutralAfter) { Into(0); return; }
            if (gear <= 0) return;
            float ahead = RollsBack ? 0f : Mathf.Abs(axle);
            int to = shifter.Next(gear, Turning ? 1 : Best(gear, ahead, asked), ahead, Needed, Torque(ahead * forward[gear - 1] / highest) * forward[gear - 1], Turning, Lever > InTurn, Time.fixedDeltaTime);
            if (to == gear) return;
            if (logged++ < 60)
                TracksPlugin.Log.LogInfo("Tank Transmission: gear " + gear + " to " + to + " at " + (speed * 3.6f).ToString("n0") + " km/h, " + powertrain.EngineRpm.ToString("n0") + " rpm, throttle " + asked.ToString("p0") + ", ground takes " + (Needed / 1000f).ToString("n1") + " kN m");
            Into(to);
        }

        private int Best(int gear, float axle, float asked)
        {
            // A turn needs the engine's power as much as the throttle does.
            float demand = Mathf.Clamp01(Mathf.Max(Mathf.Abs(asked), Lever)), lean = band != null ? band.Value : 0f;
            TankGears.Band revs = data.Custom ? TankGears.Band.Custom(data.Up, data.Down, lean) : TankGears.Band.Automatic(data.Style, demand, lean);
            revs.Gains = gains;
            return TankGears.Choose(forward, gear, Mathf.Max(0f, axle), highest, Torque, Needed, demand, revs, Mathf.Abs(Lever) > InTurn, weight * radius);
        }

        private void Into(int gear) { transmission.ShiftInto(gear, true); }
    }

    [HarmonyPatch(typeof(TransmissionComponent), nameof(TransmissionComponent.QueryAngularVelocity))]
    internal static class GearboxSpeedPatch
    {
        private static void Postfix(TransmissionComponent __instance, float __result)
        {
            if (TankGearbox.TryGet(__instance, out TankGearbox gearbox)) gearbox.Speed = Mathf.Abs(__result);
        }
    }

    [HarmonyPatch(typeof(TransmissionComponent), "CalculateTotalGearRatio")]
    internal static class GearboxRatioPatch
    {
        private static void Postfix(TransmissionComponent __instance, ref float __result)
        {
            if (TankGearbox.TryGet(__instance, out TankGearbox gearbox)) __result = gearbox.Ratio(__result);
        }
    }

    // A piston engine eases off through its throttle; the turbine's torque doesn't go by the engine's power.
    [HarmonyPatch(typeof(TurboshaftScript), "CalculateTurbineTorque")]
    internal static class TurbinePullPatch
    {
        private static void Postfix(TurboshaftScript __instance, ref float __result)
        {
            if (__result > 0f && TankGearbox.TryGet(__instance, out TankGearbox gearbox)) __result *= gearbox.Pull;
        }
    }
}
