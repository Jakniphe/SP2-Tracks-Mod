using System.Collections.Generic;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // Works the clutch and the throttle of an engine that drives tracks the way a tank driver does: lets the clutch in by how hard the tracks can pull,
    // eases it out and in again at a gear change, and holds the revs while it slips.
    internal sealed class TrackClutch
    {
        // The pull the clutch lets through, compared with what the tracks can hold.
        internal const float Start = 0.05f, AfterShift = 0.1f, Firm = 0.5f, Full = 0.95f;
        private const float PullAway = 0.8f, AfterShiftRate = 1.5f, Slowly = 0.3f;    // per second: up to Firm, the same after a gear change, and from there to Full
        private const float MostTorque = 1.5f;      // compared with the engine's peak
        private const float LaunchRevs = 0.55f;     // compared with the engine's highest, at full throttle
        private const float SlipRevs = 0.12f, EaseRevs = 0.1f;  // how far above the tracks the revs may go, and the last part of it where the driver lifts off
        private const float PivotSpeed = 3f, DriveSpeed = 5f;   // m/s: a pivot leaves the pull to one track

        private const float SpinBelow = 2f, SpinUpTo = 3f;      // m/s of the tank, to start and to keep spinning on the spot
        private const float Hands = 0.05f;          // of the throttle, below which the pilot gives none

        private const float LowRevs = 0.7f;         // compared with the engine's highest: up to here a turn may drive lower than first gear

        private readonly IPowertrain powertrain;
        private readonly List<SprocketScript> sprockets = new List<SprocketScript>();
        private EngineComponent engine;
        private float share = Start, holds, foot = 1f, steppedAt = -1f;
        private bool shifted;
        private int gear;

        public TrackClutch(IPowertrain powertrain) { this.powertrain = powertrain; }

        public string State { get; private set; } = "";

        // The throttle the pilot gives, before turning adds any.
        public float Pilot { get; set; } = float.NaN;
        public bool HandsOff => Mathf.Abs(Pilot) < Hands;

        // Set to spin on the spot, on every sprocket of this engine; and doing so.
        public bool Neutral { get; private set; }
        public bool Spinning { get; private set; }
        public float SpinShare { get; private set; }
        public bool Changing { get; private set; }     // a track still has to stop before the spin

        // The way the gearbox drives: 1 forward, -1 in reverse.
        public float Way => gear < 0 ? -1f : 1f;

        private void StepSpin()
        {
            bool neutral = sprockets.Count > 0, turning = false, grounded = false, changing = false;
            float speed = 0f, share = 0f;
            foreach (SprocketScript s in sprockets)
            {
                if (s == null || s.Drive == null) continue;
                neutral &= s.Data.Neutral;
                turning |= s.Lever != 0f;
                changing |= s.ChangingWay;
                float? moving = s.TankSpeed;
                grounded |= moving.HasValue;
                speed = Mathf.Max(speed, moving ?? 0f);
                share = Mathf.Max(share, s.SpinShare());
            }
            Neutral = neutral;
            SpinShare = share;
            Changing = changing;
            Spinning = Spins(neutral && turning && grounded && HandsOff, Spinning, speed);
        }

        internal static bool Spins(bool asked, bool spinning, float speed) { return asked && speed < (spinning ? SpinUpTo : SpinBelow); }

        public void Add(SprocketScript sprocket) { if (!sprockets.Contains(sprocket)) sprockets.Add(sprocket); }

        // Every physics step; more than one sprocket may ask.
        public void Step()
        {
            ClutchComponent clutch = powertrain?.Powertrain?.clutch;
            TransmissionComponent transmission = powertrain?.Powertrain?.transmission;
            if (clutch == null || transmission == null || steppedAt == Time.fixedTime) return;
            steppedAt = Time.fixedTime;
            TrackGearbox.Register(transmission);
            float dt = Time.fixedDeltaTime;
            share = Next(share, clutch.clutchInput, gear, transmission.Gear, ref shifted, dt);
            gear = transmission.Gear;
            StepSpin();

            float now = 0f, turn = 0f, brake = 0f, fastest = 0f;
            foreach (SprocketScript s in sprockets)
            {
                if (s == null || s.Drive == null) continue;
                if (s.Drive.Grip != null) now += s.Drive.Grip.Most * s.Drive.PinRadius;
                turn = Mathf.Max(turn, Mathf.Abs(s.Lever));
                brake = Mathf.Max(brake, Mathf.Clamp01(s.BrakeInput));
                fastest = Mathf.Max(fastest, Mathf.Abs(s.TrackSpeed));
            }
            // A hop doesn't make the driver let go of the clutch.
            holds = now > holds ? now : Mathf.Lerp(now, holds, Mathf.Exp(-dt));
            clutch.slipTorque = Torque(share, holds * (1f + (Spinning ? 0f : Mathf.Clamp01(turn)) * Mathf.InverseLerp(DriveSpeed, PivotSpeed, fastest)), transmission.currentGearRatio, powertrain.EnginePeakTorque);

            if (engine == null && (engine = powertrain.Powertrain.engine) != null) engine.powerModifiers.Add(() => foot);
            if (engine == null || transmission.vehicleController == null) return;
            TrackGearbox.TryGet(transmission, out TrackGearbox.Shaft shaft);
            float tracks = gear != 0 ? shaft.Speed * 30f / Mathf.PI : 0f;
            shaft.Lower = Mathf.Abs(gear) == 1 ? Lower(turn * (1f - brake), tracks / shaft.Lower, powertrain.EngineMaxRpm) : 1f;
            State = (Spinning ? "spinning, " : "") + "gear " + gear + (shaft.Lower > 1.01f ? " / " + shaft.Lower.ToString("0.0") : "") + ", engine " + engine.OutputRPM.ToString("n0") + " rpm";
            foot = gear == 0 ? 1f : Foot(transmission.vehicleController.input.InputSwappedThrottle, engine.OutputRPM, tracks, powertrain.EngineIdleRpm, powertrain.EngineMaxRpm);
        }

        // Tracks is their speed in plain first gear, rpm at the engine.
        internal static float Lower(float turn, float tracks, float highest)
        {
            return Mathf.Clamp(LowRevs * highest / Mathf.Max(1f, tracks), 1f, 1f + Mathf.Clamp01(turn));
        }

        internal static float Next(float share, float engaged, int gearBefore, int gear, ref bool shifted, float dt)
        {
            if (engaged < 0.05f || gear == 0 || gear * gearBefore < 0) { shifted = false; return Start; }
            if (gear != gearBefore) { shifted = gearBefore != 0; return Mathf.Min(share, AfterShift); }
            float rate = share >= Firm ? Slowly : shifted ? AfterShiftRate : PullAway;
            return Mathf.Min(Full, share + rate * dt);
        }

        // What the clutch passes, N m. Holds is the torque at the sprockets that makes the tracks slide.
        internal static float Torque(float share, float holds, float ratio, float peak)
        {
            float most = MostTorque * peak;
            ratio = Mathf.Abs(ratio);
            return holds <= 0f || ratio < 1e-3f ? most * share : Mathf.Min(most, share * holds / ratio);
        }

        // How far the driver keeps the throttle down, of what the pilot asks.
        internal static float Foot(float throttle, float revs, float tracks, float idle, float highest)
        {
            float target = Mathf.Max(tracks, Mathf.Lerp(idle, LaunchRevs * highest, throttle)) + SlipRevs * highest;
            return Mathf.Clamp01((target - revs) / (EaseRevs * highest));
        }
    }
}
