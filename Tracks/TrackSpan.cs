using UnityEngine;

namespace Tracks
{
    // The track between two wheels. It is pulled tight, so ground that comes up between them lifts the tank there, softly, and the track drives on it.
    internal static class TrackSpan
    {
        public const float Free = 0.015f;               // m the ground may come up before it lifts anything: on flat ground the wheels carry it all
        private const float Spacing = 0.25f;            // m between the places that are looked at
        private const int MostPlaces = 12;
        private const float Stiffness = 40f;            // per metre, times half the craft's weight, once the track is tight
        private const float Loose = 0.3f;               // of that while there is slack left
        public const float OnSprings = 0.3f;            // of that when the wheels beside it give way on their suspension
        private const float PinDrag = 0.03f;            // of the pull in the track: its pins turn harder
        private const float Shallow = 0.03f;            // m
        private const float MostPull = 20f;             // times half the craft's weight
        private const float Damping = 0.4f;
        private const float Most = 3f;                  // times half the craft's weight

        public static int Places(float length) { return length < Spacing / 2f ? 0 : Mathf.Clamp(Mathf.RoundToInt(length / Spacing), 1, MostPlaces); }

        // m the middle of a run can be pushed in before this much slack is used up.
        public static float Give(float slack, float length) { return Mathf.Sqrt(Mathf.Max(0f, slack) * length / 2f); }

        // N along the track, when it carries this load in the middle of a run that is pushed in this deep. The flatter it is, the harder it is pulled.
        public static float Pull(float load, float length, float deep, float mass) { return Mathf.Min(load * length / (4f * Mathf.Max(Shallow, deep)), MostPull * mass * 9.81f); }

        public static float Jam(float pull) { return pull * PinDrag; }

        // N. Deep is how far the ground is above the track's outer face (m), closing how fast that grows, mass half the craft's (kg), touching the number of places that share it.
        public static float Force(float deep, float closing, float mass, int touching, float dt, float firmness = 1f, float give = 0f, float hardness = 1f)
        {
            if (deep <= Free || mass <= 0f || dt <= 0f) return 0f;
            float share = 1f / Mathf.Max(1f, touching / 2f);
            float stiffness = Mathf.Min(Stiffness * hardness * mass * 9.81f, 0.15f * mass * firmness / (dt * dt)) * share;
            float damping = 2f * Damping * Mathf.Sqrt(stiffness * mass * firmness * share);
            float loose = Mathf.Min(deep - Free, give);
            return Mathf.Clamp((loose * Loose + deep - Free - loose) * stiffness + closing * damping, 0f, Most * mass * 9.81f * share);
        }
    }
}
