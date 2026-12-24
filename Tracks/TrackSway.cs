using UnityEngine;

namespace Tracks
{
    // How the track's slack moves. The sprocket pulls one side of the track tight and the slack gathers on the other; bumps make the hanging runs bounce.
    // Both swing like a weight on a spring, as fast as a run hanging that deep would. No game objects here. Only the picture follows from it.
    internal sealed class TrackSway
    {
        private const float FullPull = 0.12f;       // of the weight on the track: a pull that has moved most of the slack
        private const float WeightTime = 1f;        // s, over which the weight on the track is taken
        private const float PullDamping = 0.35f, BounceDamping = 0.2f;
        private const float MostBounce = 0.8f;
        private const float MostKick = 0.5f;        // m/s in one physics step
        private const float Slowest = 1f, Fastest = 2.5f;   // Hz
        private const float LeastGive = 0.05f;      // m: a tighter track takes the wheels' movements as calmly as one with this much slack
        private const float LongestStep = 0.005f;   // s

        public float Pull { get; private set; }     // -1..1, above 0 when the run that arrives at the sprocket is the tight one
        public float Bounce => MostBounce * (float)System.Math.Tanh(bounce / MostBounce);      // how much more the runs hang, as a power of e of the slack

        private float wanted, pullSpeed, bounce, bounceSpeed, weight, depth = 0.1f;

        // The slack right now, m, when the wheels take this much less track than usual. It never quite goes and never grows past three times its setting.
        public static float Slack(float set, float spare, float bounce)
        {
            return set * Mathf.Exp(Mathf.Clamp(spare / Mathf.Max(set, LeastGive) + bounce, -2f, 1f));
        }

        // Every physics step: the track's pull at the sprocket along the path and the weight on it, N, and how much the tank's upward speed changed, m/s.
        public void Feel(float pull, float load, float kick, float dt)
        {
            weight = weight <= 0f ? load : Mathf.Lerp(load, weight, Mathf.Exp(-dt / WeightTime));
            float share = weight > 1f ? pull / (FullPull * weight) : 0f;
            wanted = share / Mathf.Sqrt(1f + share * share);
            // A run hangs deeper with the root of its slack.
            bounceSpeed += 2f / depth * Mathf.Clamp(kick, -MostKick, MostKick);
        }

        // Every frame. Deep is how far the deepest run hangs, m.
        public void Step(float dt, float deep)
        {
            depth = Mathf.Max(0.05f, deep);
            float swing = 2f * Mathf.PI * Mathf.Clamp(Mathf.Sqrt(9.81f / (8f * depth)) / 2f, Slowest, Fastest);
            dt = Mathf.Min(dt, 0.1f);
            int steps = Mathf.CeilToInt(dt / LongestStep);
            for (int i = 0; i < steps; i++)
            {
                float step = dt / steps;
                pullSpeed += (swing * swing * (wanted - Pull) - 2f * PullDamping * swing * pullSpeed) * step;
                Pull = Mathf.Clamp(Pull + pullSpeed * step, -1.3f, 1.3f);
                bounceSpeed -= (swing * swing * bounce + 2f * BounceDamping * swing * bounceSpeed) * step;
                bounce += bounceSpeed * step;
            }
        }
    }
}
