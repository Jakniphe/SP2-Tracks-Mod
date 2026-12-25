using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // Friction between one track and the ground, in N, m and s. No game objects here: the track fills in the contacts and applies the forces.
    // The track shears a little against the ground before it slides. The shear holds the tank still on a slope and gives the slip while driving:
    // links come in unsheared at the front and shear further until they lift off at the back.
    internal sealed class TrackGrip
    {
        // The ground under one wheel. X is forward along the ground, Y is to the side.
        public sealed class Contact
        {
            public bool Touching;
            public float Load;
            public Vector2 Speed;       // of the hull over the ground
            public float Hold = 1f;     // of this ground, compared with road
            public float Slope;         // metres up for a metre forward
            public Vector2 Shear;       // how far the track has moved over the ground without sliding
            public Vector2 Force;       // on the tank
        }

        private const float RoadHold = 0.45f;           // what a bigger track adds to
        private const float LeastHold = 0.8f;           // friction of a small track on road: its edges bite as well as a tank's
        private const float MoreAtMost = 0.2f;          // than 1, for the biggest tracks
        private const float SideHold = 0.65f;           // compared with along the track
        private const float FullShear = 0.02f;          // m, where the track starts to slide
        private const float Damping = 0.4f;             // of the tank rocking on the shear
        internal const float RollingResistance = 0.035f; // of the load: pins, wheels and ground
        private const float Gravity = 9.81f;

        public readonly List<Contact> Contacts = new List<Contact>();

        public float Length;                            // of track on the ground
        public float Jam;                               // N, what it takes to pull the track round more while the ground stretches it
        public float Width;
        public float Firmness = 1f;                     // below 1 when the body the track pushes on is much lighter than the load on the wheels

        // A bigger track holds better for the same weight, but steel on the ground never holds much more than that weight.
        public float Friction
        {
            get
            {
                float friction = Mathf.Max(LeastHold, RoadHold * (1f + Mathf.Log(1f + Length * Width)));
                return friction <= 1f ? friction : 1f + MoreAtMost * (1f - Mathf.Exp((1f - friction) / MoreAtMost));
            }
        }

        // What it takes to keep the belt moving, N.
        public float Rolling
        {
            get
            {
                float load = 0f;
                foreach (Contact c in Contacts) if (c.Touching) load += c.Load;
                return load * RollingResistance + Jam;
            }
        }

        // The part of the weight that pulls backward down the slope, N; below 0 when it pulls forward.
        public float Uphill
        {
            get
            {
                float pull = 0f;
                foreach (Contact c in Contacts) if (c.Touching) pull += c.Load * c.Slope;
                return pull;
            }
        }

        // What sliding sideways takes in a turn, W.
        public float Scrub
        {
            get
            {
                float power = 0f;
                foreach (Contact c in Contacts) if (c.Touching) power += Mathf.Max(0f, -c.Force.y * c.Speed.y);
                return power;
            }
        }

        // The most the ground can push, N.
        public float Most
        {
            get
            {
                float most = 0f;
                foreach (Contact c in Contacts) if (c.Touching) most += c.Load * c.Hold;
                return most * Friction;
            }
        }

        // Mass is the least that the body answers a push at the wheels with, and carried the load on them, both in kg.
        // A tank's hull is well above the limit; a sprocket on a small body of its own would be thrown to and fro by a grip made for the whole tank.
        public static float FirmnessFor(float mass, float carried)
        {
            return carried > 0f ? Mathf.Clamp(2f * mass / carried, 0.00001f, 1f) : 1f;
        }

        // The push on the tank along the track if the belt runs at this speed for the step. Grows with the belt's speed.
        public float Push(float belt, float beltBefore, float dt)
        {
            float push = 0f;
            float friction = Friction;
            foreach (Contact c in Contacts) if (c.Touching) push += Rub(c, friction, belt, beltBefore, dt, out _).x;
            return push;
        }

        // Ends the step: keeps the shear and the forces.
        public void Settle(float belt, float beltBefore, float dt)
        {
            float friction = Friction;
            foreach (Contact c in Contacts)
            {
                Vector2 shear = Vector2.zero;
                c.Force = c.Touching ? Rub(c, friction, belt, beltBefore, dt, out shear) : Vector2.zero;
                c.Shear = shear;
            }
        }

        private Vector2 Rub(Contact c, float friction, float belt, float beltBefore, float dt, out Vector2 shear)
        {
            shear = Vector2.zero;
            float along = c.Load * c.Hold * friction, across = along * SideHold;
            if (along <= 0f) return Vector2.zero;
            // Stiff enough to be at the limit at full shear, but never too stiff for the length of the step.
            float mass = c.Load / Gravity, stiffness = Mathf.Min(along / FullShear, 0.3f * mass * Firmness / (dt * dt));
            float damping = 2f * Damping * Mathf.Sqrt(stiffness * mass * Firmness);
            Vector2 slide = new Vector2(c.Speed.x - belt, c.Speed.y);
            float renewed = 1f + Mathf.Abs(beltBefore) * dt / Mathf.Max(0.2f, Length / 2f);
            shear = (c.Shear + slide * dt) / renewed;
            Vector2 force = -(shear * stiffness + slide * damping);
            float over = Mathf.Sqrt(force.x * force.x / (along * along) + force.y * force.y / (across * across));
            if (over > 1f) force /= over;
            Vector2 held = shear * stiffness;
            float most = Mathf.Sqrt(held.x * held.x / (along * along) + held.y * held.y / (across * across));
            if (most > 1f) shear /= most;
            return force;
        }
    }
}
