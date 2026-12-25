using UnityEngine;

namespace Tracks
{
    // The driver's hand on the steering: pulls the lever over a moment, lets go of it sooner, and gives the tank time to come round before pulling harder.
    internal struct TurnLever
    {
        internal const float Pull = 0.25f, Release = 0.05f, Respond = 0.3f;      // s

        public float Now { get; private set; }          // -1 to 1, right is above 0
        public float Expected { get; private set; }     // what the tank should be doing by now

        public void Step(float asked, float dt)
        {
            Now = Ease(Now, asked, LetsGo(Now, asked) ? Release : Pull, dt);
            Expected = Ease(Expected, Now, LetsGo(Expected, Now) ? Release : Respond, dt);
        }

        private static bool LetsGo(float value, float to) { return value * to <= 0f || Mathf.Abs(to) < Mathf.Abs(value); }

        private static float Ease(float value, float to, float time, float dt)
        {
            value = Mathf.Lerp(to, value, Mathf.Exp(-dt / time));
            return Mathf.Abs(value - to) < 0.01f ? to : value;
        }
    }
}
