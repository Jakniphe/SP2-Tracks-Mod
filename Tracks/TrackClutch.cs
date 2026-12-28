using System.Collections.Generic;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // With a Tank Transmission, works the clutch and the throttle of an engine that drives tracks the way a tank driver does: lets the clutch in by how hard
    // the tracks can pull and holds the revs while it slips. Any other transmission is left to the game; for it this only sees which way it drives and when the tank spins on the spot.
    internal sealed class TrackClutch
    {
        // The pull the clutch lets through, compared with what the tracks can hold.
        internal const float Start = 0.05f, Firm = 0.5f, Full = 0.95f;
        private const float PullAway = 0.8f, Closing = 1.5f;   // per second: up to Firm, and from there to Full
        private const float MostTorque = 1.5f;      // compared with the engine's peak
        private const float LaunchRevs = 0.55f;     // compared with the engine's highest, at full throttle
        private const float SlipRevs = 0.12f, EaseRevs = 0.1f;  // how far above the tracks the revs may go, and the last part of it where the driver lifts off
        private const float PivotSpeed = 3f, DriveSpeed = 5f;   // m/s: a pivot leaves the pull to one track

        private const float SpinBelow = 2f, SpinUpTo = 3f;      // m/s of the tank, to start and to keep spinning on the spot
        private const float Hands = 0.05f;          // of the throttle, below which the pilot gives none

        private const float LeastLower = 2f, MostLower = 8f, TurnPull = 0.9f;   // how much lower than first gear a turn may drive at full lever, and the pull that is for, compared with what makes the tracks slide
        private const float TurnRate = 4f;          // per second: how quickly the clutch comes in for a turn at walking pace, which no jerk forward can follow
        private const float LowRevs = 0.7f;         // compared with the engine's highest: up to here a turn or a hill may drive lower than first gear
        private const float HillPull = 1.4f;        // compared with what the hill takes, so that the tank also picks up speed
        private const float RollingBack = 0.1f;     // rad/s of the sprockets together, against the gear
        private const float Tries = 0.3f;           // of the throttle: the pilot wants to get away
        private const float Caught = 0.15f, Away = 0.6f;        // m/s of the tracks: below the first the tank hangs on something, over the second it is off it
        private const float Sure = 1.4f;            // times the pull that takes, as an engine at low revs has less than its peak; the clutch passes no more than the tracks can hold
        private const float Patience = 0.7f, DigsIn = 1f;       // s the tank hangs before it gears down, and that this takes
        private const float HillEase = 0.4f;        // s, so that a bump doesn't count as a hill

        private readonly IPowertrain powertrain;
        private readonly List<SprocketScript> sprockets = new List<SprocketScript>();
        private EngineComponent engine;
        private float share = Start, holds, slope, drag, hill, turnDrag, foot = 1f, steppedAt = -1f;
        private float caught;                       // s
        private bool turningSlowly, eases;
        private int gear, hillsLogged;
        private float hillLogged = -10f;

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
                if (!SprocketScript.Works(s) || s.Drive == null) continue;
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

        public IReadOnlyList<SprocketScript> Sprockets => sprockets;

        public void Add(SprocketScript sprocket) { if (!sprockets.Contains(sprocket)) sprockets.Add(sprocket); }

        // Every physics step; more than one sprocket may ask.
        public void Step()
        {
            ClutchComponent clutch = powertrain?.Powertrain?.clutch;
            TransmissionComponent transmission = powertrain?.Powertrain?.transmission;
            if (clutch == null || transmission == null || steppedAt == Time.fixedTime) return;
            steppedAt = Time.fixedTime;
            float dt = Time.fixedDeltaTime;
            StepSpin();
            if (engine == null) engine = powertrain.Powertrain.engine;
            if (!TankGearbox.TryGet(transmission, out TankGearbox box))
            {
                gear = transmission.Gear;
                State = (Spinning ? "spinning, " : "") + "gear " + gear + ", engine " + powertrain.EngineRpm.ToString("n0") + " rpm";
                return;
            }
            hill = Hill(slope, drag, transmission.Gear < 0 ? -1f : 1f);
            share = Next(share, clutch.clutchInput, gear, transmission.Gear, turningSlowly || Rolls(share, hill, holds), dt);
            gear = transmission.Gear;

            int working = 0;
            float now = 0f, uphill = 0f, rolling = 0f, scrub = 0f, forward = 0f, turn = 0f, brake = 0f, fastest = 0f;
            foreach (SprocketScript s in sprockets)
            {
                if (!SprocketScript.Works(s) || s.Drive == null) continue;
                if (s.Drive.Grip != null)
                {
                    now += s.Drive.Grip.Most * s.Drive.PinRadius;
                    uphill += s.Drive.Grip.Uphill * s.Drive.PinRadius;
                    rolling += s.Drive.Grip.Rolling * s.Drive.PinRadius;
                }
                if (s.Drive.Grip != null) scrub += s.Drive.Grip.Scrub;
                working++;
                forward += s.Drive.outputAngularVelocity;
                turn = Mathf.Max(turn, Mathf.Abs(s.Lever));
                brake = Mathf.Max(brake, Mathf.Clamp01(s.BrakeInput));
                fastest = Mathf.Max(fastest, Mathf.Abs(s.TrackSpeed));
            }
            turningSlowly = turn > Hands && brake < 0.5f && fastest < PivotSpeed;
            box.Turning = turningSlowly;
            box.Lever = turn;
            box.Axle = working > 0 ? forward / working : float.NaN;
            // A hop doesn't make the driver let go of the clutch.
            holds = now > holds ? now : Mathf.Lerp(now, holds, Mathf.Exp(-dt));
            // In the air the last hill still counts.
            if (now > 0f)
            {
                slope = Mathf.Lerp(uphill, slope, Mathf.Exp(-dt / HillEase));
                drag = Mathf.Lerp(rolling, drag, Mathf.Exp(-dt / HillEase));
            }
            hill = Hill(slope, drag, Way);
            // In a turn the tracks also have to be dragged sideways.
            float axle = working > 0 ? Mathf.Abs(forward / working) : 0f;
            turnDrag = Mathf.Lerp(turn > Hands && axle > 1f ? scrub / axle : 0f, turnDrag, Mathf.Exp(-dt / HillEase));
            caught = Hangs(caught, Mathf.Abs(Pilot) > Tries && brake < 0.2f && gear != 0 && now > 0f && share >= Firm, fastest, dt);
            box.Needed = Mathf.Max(hill + turnDrag, Digs(caught, holds));
            box.RollsBack = Way * forward < -RollingBack;
            float peak = box.Peak, first = box.Lowest, highest = box.Highest * 30f / Mathf.PI;
            clutch.slipTorque = Torque(share, holds * (1f + (Spinning ? 0f : TurnPower.Asked(turn)) * Mathf.InverseLerp(DriveSpeed, PivotSpeed, fastest)), transmission.currentGearRatio * box.After, peak);

            float tracks = gear != 0 ? box.Speed * 30f / Mathf.PI : 0f, plain = tracks / box.Lower;
            box.Lower = Mathf.Abs(gear) == 1 ? Mathf.Max(Lower(turn * (1f - brake), plain, highest, Lowest(holds, first, peak)),
                Climb(box.RollsBack ? 0f : plain, highest, hill, holds, first, box.PeakNow),
                Free(caught, plain, highest, holds, first, box.PeakNow)) : 1f;
            State = (Spinning ? "spinning, " : "") + "gear " + gear + (box.Lower > 1.01f ? " / " + box.Lower.ToString("0.0") : "") + ", engine " + powertrain.EngineRpm.ToString("n0") + " rpm";
            if (turn == 0f && hill > 2f * drag) LogHill(fastest, box.RollsBack);
            if (engine == null || transmission.vehicleController == null) return;
            if (!eases)
            {
                eases = true;
                engine.powerModifiers.Add(() => foot * box.Pull);
            }
            foot = gear == 0 || box.Turbine ? 1f : Foot(transmission.vehicleController.input.InputSwappedThrottle, engine.OutputRPM, tracks * box.Before, powertrain.EngineIdleRpm, powertrain.EngineMaxRpm);
        }

        // Every two seconds on a hill.
        private void LogHill(float speed, bool back)
        {
            if (hillsLogged >= 60 || Time.time < hillLogged + 2f) return;
            hillLogged = Time.time;
            hillsLogged++;
            TracksPlugin.Log.LogInfo("Hill: takes " + (hill / 1000f).ToString("n1") + " kN m of the " + (holds / 1000f).ToString("n1") + " the tracks can hold, tracks " + speed.ToString("n1") + " m/s" + (back ? " backward" : "") + ", " + State);
        }

        // Tracks is their speed in plain first gear, rpm at the engine.
        internal static float Lower(float turn, float tracks, float highest, float lowest)
        {
            return Mathf.Clamp(LowRevs * highest / Mathf.Max(1f, tracks), 1f, Mathf.Lerp(1f, lowest, TurnPower.Asked(turn)));
        }

        // As low as the engine needs to drag the tracks sideways through a turn, which takes more the heavier the tank and the longer its tracks. Ratio is first gear's.
        internal static float Lowest(float holds, float ratio, float peak)
        {
            float first = Mathf.Abs(ratio) * peak;
            return first < 1e-3f ? LeastLower : Mathf.Clamp(TurnPull * holds / first, LeastLower, MostLower);
        }

        // The torque at the sprockets that holds the tank's speed, N m. Slope is what the hill takes when driving forward, drag what the track takes either way.
        internal static float Hill(float slope, float drag, float way) { return Mathf.Max(0f, way * slope + drag); }

        // How much lower than first gear to drive straight up a hill: as low as the hill takes, but no lower than the tracks can grip. Needed is the torque at the sprockets that holds the tank's speed.
        internal static float Climb(float tracks, float highest, float needed, float holds, float ratio, float peak)
        {
            float first = Mathf.Abs(ratio) * peak;
            if (first < 1e-3f) return 1f;
            float lowest = Mathf.Clamp(Mathf.Min(HillPull * needed, Full * holds) / first, 1f, MostLower);
            return Mathf.Clamp(LowRevs * highest / Mathf.Max(1f, tracks), 1f, lowest);
        }

        // How long the tracks have stood still although they are driven, s. It lasts while the tank crawls off what holds it.
        internal static float Hangs(float before, bool driven, float speed, float dt)
        {
            if (driven && speed < Caught) return Mathf.Min(Patience + DigsIn, before + dt);
            return driven && speed < Away && before > Patience ? before : Mathf.Max(0f, before - 2f * dt);
        }

        // The torque at the sprockets that a tank which hangs on something is geared down for: in the end nearly all that the tracks can hold.
        internal static float Digs(float hangs, float holds) { return Mathf.Clamp01((hangs - Patience) / DigsIn) * Full * holds; }

        // How much lower than first gear it then drives.
        internal static float Free(float hangs, float tracks, float highest, float holds, float ratio, float peak)
        {
            float first = Mathf.Abs(ratio) * peak;
            return first < 1e-3f ? 1f : Mathf.Clamp(LowRevs * highest / Mathf.Max(1f, tracks), 1f, Mathf.Clamp(Sure * Digs(hangs, holds) / first, 1f, MostLower));
        }

        // The clutch doesn't hold the tank on the hill yet, so it has to come in quickly.
        internal static bool Rolls(float share, float needed, float holds) { return share * holds < 1.1f * needed; }

        internal static float Next(float share, float engaged, int gearBefore, int gear, bool turning, float dt)
        {
            if (engaged < 0.05f || gear == 0 || gear * gearBefore < 0) return Start;
            return Mathf.Min(Full, share + (turning ? TurnRate : share >= Firm ? Closing : PullAway) * dt);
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
