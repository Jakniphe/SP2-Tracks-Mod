using UnityEngine;

namespace Tracks
{
    // Rubber at the end of a wheel's suspension travel. It pushes on the hull, so a hard bump neither lets the track sink into the ground nor lands on the light wheel bodies.
    internal static class BumpStop
    {
        private const float Travel = 0.04f, Share = 0.25f;      // m, and at most this part of the suspension's
        private const float Stiffness = 240f;                   // per metre, times the weight on the wheel
        private const float Damping = 0.4f;
        private const float Most = 15f;                         // times the weight on the wheel

        // How far the wheel is into the stop. Deep is how far the ground is above the bottom of a fully squeezed wheel.
        public static float Squeeze(float length, float longest, float deep)
        {
            return Mathf.Max(0f, Mathf.Min(Travel, Share * longest) - length + Mathf.Max(0f, deep));
        }

        private const float Settles = 0.5f, MostBorne = 4f;     // s, and times the weight at rest

        // N the wheel has been carrying lately, for a stop that holds it. More than its weight at rest where other wheels hang in the air.
        public static float Borne(float before, float load, float rest, float dt)
        {
            return Mathf.Clamp(Mathf.Lerp(load, Mathf.Max(before, rest), Mathf.Exp(-dt / Settles)), rest, MostBorne * rest);
        }

        // N. Mass is what the wheel carries at rest (kg), closing how fast the hull comes down (m/s), firmness as in TrackGrip.
        public static float Force(float squeeze, float closing, float mass, float dt, float firmness = 1f)
        {
            if (squeeze <= 0f || mass <= 0f || dt <= 0f) return 0f;
            float stiffness = Mathf.Min(Stiffness * mass * 9.81f, 0.15f * mass * firmness / (dt * dt));     // never too stiff for the length of the step
            return Mathf.Clamp(squeeze * stiffness + closing * 2f * Damping * Mathf.Sqrt(stiffness * mass * firmness), 0f, Most * mass * 9.81f);
        }
    }

    // Logs what was going on when the hull's speed or turning jumps within one physics step.
    internal sealed class JoltLog
    {
        private const float Turn = 0.8f, Speed = 1.5f;      // rad/s and m/s in one step
        private const int MostLogged = 30;

        private Vector3 turning, moving;
        private Vector3 pushed;         // kN, by this track in the last step
        private float up;
        private bool known;
        private int logged;

        public void Pushed(Vector3 force, float stops) { pushed = force; up = stops; }

        public void Step(Rigidbody hull, int sprocket, System.Func<string> wheels)
        {
            Vector3 turn = hull.angularVelocity, move = hull.linearVelocity;
            if (known && logged < MostLogged && ((turn - turning).magnitude > Turn || (move - moving).magnitude > Speed))
            {
                logged++;
                TracksPlugin.Log.LogInfo("JOLT #" + sprocket + " at " + Time.fixedTime.ToString("0.00") + " s: turning " + turning.ToString("0.0") + " to " + turn.ToString("0.0") + " rad/s, moving " + moving.ToString("0.0") + " to " +
                    move.ToString("0.0") + " m/s; this track pushed " + pushed.ToString("0.0") + " kN and its stops " + up.ToString("0.0") + " kN; " + wheels());
            }
            turning = turn;
            moving = move;
            known = true;
        }
    }
}
