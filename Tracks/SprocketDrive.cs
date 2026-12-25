using System;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // The sprocket's end of the drivetrain: a flywheel with a brake and bearing friction, that pulls the track over the ground.
    // Torque in N m, inertia in kg m2, speed in rad/s; positive is driving forward.
    [Serializable]
    public class SprocketDrive : PowertrainComponent
    {
        private const float BearingTorque = 20f, BearingRadius = 0.3f;      // N m of a tank's sprocket, and its size (m); smaller ones have smaller bearings
        private const float ShaftGive = 0.1f;       // s, the twist of the shafts and gears between engine and track
        private const float PassedOn = 0.9f;        // the rest heats the gears
        private const float MostGiven = 40000f;     // N m, or what the ground can hold

        public float AngularVelocity { get; private set; }

        public float BrakeTorque { get; set; }

        // Turning brakes the track only as far down as this speed (m/s, either way), with at most this torque.
        public float TurnTorque { get; set; }
        public float TurnSpeed { get; set; }

        // Turning passes the power it takes from the inside track on to the outside one, W.
        public float TakenPower { get; private set; }
        public float GivenPower { get; set; }

        public float PinRadius { get; set; } = 1f;

        // A reversing gear at the hub: the drivetrain runs forward while the track runs backward.
        public bool Reversed { get; private set; }

        public void Reverse(bool reversed)
        {
            if (Reversed == reversed) return;
            Reversed = reversed;
            shaft = 0f;
        }

        private float Way => Reversed ? -1f : 1f;

        internal TrackGrip Grip { get; set; }

        // Before and after each step with a track: reads the ground, and puts the forces on the tank.
        internal Action BeforeStep, AfterStep;

        private float shaft;    // the torque that comes through

        // Set by every step; whoever steps the sprocket when nothing drives it clears it.
        internal bool Stepped;

        public override float QueryAngularVelocity(float angularVelocity, float dt)
        {
            inputAngularVelocity = angularVelocity;
            outputAngularVelocity = Way * AngularVelocity;
            return outputAngularVelocity;
        }

        public override float QueryInertia() { return inertia; }

        // Returns the torque the load puts back on the drivetrain.
        public override float ForwardStep(float torque, float inertiaSum, float dt)
        {
            if (float.IsNaN(torque) || float.IsNaN(inertiaSum)) { torque = 0f; inertiaSum = 0f; }
            inputTorque = torque;
            inputInertia = inertiaSum;
            outputInertia = inertia + inertiaSum;
            if (dt <= 0f) return 0f;

            Stepped = true;
            BeforeStep?.Invoke();
            shaft += (Way * torque - shaft) * (1f - Mathf.Exp(-dt / ShaftGive));
            torque = shaft;
            if (GivenPower > 0f) torque += Mathf.Sign(AngularVelocity) * Mathf.Min(GivenPower / Mathf.Max(1f, Mathf.Abs(AngularVelocity)), Mathf.Max(MostGiven, Grip != null ? Grip.Most * PinRadius : 0f));
            TakenPower = 0f;
            float before = AngularVelocity, speed = Next(torque, 0f, dt), slowest = TurnSpeed / PinRadius;
            if (TurnTorque > 0f && Mathf.Abs(speed) > slowest)
            {
                float braked = Next(torque, TurnTorque, dt);
                speed = Mathf.Sign(speed) * Mathf.Max(slowest, braked * Mathf.Sign(speed));
                TakenPower = PassedOn * Mathf.Clamp(Mathf.Abs(Left(speed, torque, dt)) - Friction, 0f, TurnTorque) * Mathf.Abs(speed);
            }
            Grip?.Settle(speed * PinRadius, before * PinRadius, dt);
            AngularVelocity = speed;
            AfterStep?.Invoke();

            float load = Way * (shaft - (speed - before) * outputInertia / dt);
            outputAngularVelocity = Way * AngularVelocity;
            outputTorque = load;
            return -load;
        }

        private float Bearings => BearingTorque * Mathf.Min(1f, Mathf.Pow(PinRadius / BearingRadius, 3f));

        private float Friction => Mathf.Max(0f, BrakeTorque) + Bearings + (Grip != null ? Grip.Rolling * PinRadius : 0f);

        // The speed at the end of the step. The ground pushes back harder the faster the belt runs, and so strongly that only the end speed gives a steady answer.
        private float Next(float torque, float turning, float dt)
        {
            float friction = Friction + turning;
            // Friction takes away at most what would stop the sprocket within the step, so it holds without shaking.
            float left = Left(0f, torque, dt);
            if (Mathf.Abs(left) <= friction) return 0f;
            torque -= Mathf.Sign(left) * friction;
            float free = AngularVelocity + torque / outputInertia * dt;
            if (Grip == null) return free;
            float most = Grip.Most * PinRadius / outputInertia * dt, low = free - most, high = free + most;
            for (int i = 0; i < 40 && high - low > 1e-5f; i++)
            {
                float middle = (low + high) / 2f;
                if (Left(middle, torque, dt) > 0f) low = middle; else high = middle;
            }
            return (low + high) / 2f;
        }

        // The torque left over if the sprocket ends the step at this speed.
        private float Left(float speed, float torque, float dt)
        {
            float ground = Grip != null ? Grip.Push(speed * PinRadius, AngularVelocity * PinRadius, dt) * PinRadius : 0f;
            return torque - ground - (speed - AngularVelocity) * outputInertia / dt;
        }

        public override bool VC_Disable(bool calledByParent)
        {
            if (!base.VC_Disable(calledByParent)) return false;
            AngularVelocity = shaft = 0f;
            Reversed = false;
            return true;
        }
    }
}
