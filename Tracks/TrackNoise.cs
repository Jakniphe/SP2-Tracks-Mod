using UnityEngine;

namespace Tracks
{
    // How loud and how high each of a track's sounds plays. No game objects here.
    // The belt's speed drives the clatter, sliding over the ground the scrape and the squeal, and the tank's weight how loud it all is.
    internal sealed class TrackNoise
    {
        public enum Voice { SlowClatter, FastClatter, Scrape, Squeal, Ground }
        public const int Voices = 5;

        private const float Clatter = 0.5f, Scrape = 0.95f, SteelSqueal = 0.55f, RubberSqueal = 0.2f, Ground = 0.35f;
        private const float SlideStarts = 0.12f, SlideFull = 1.2f;  // m/s
        private const float SlipShare = 0.03f;                      // of the belt's speed: what a driving track slips without sliding
        private const float UsualLoad = 100000f;                    // N on one track
        private const float UsualLink = 0.15f;                      // m, of the recordings
        private const float InAir = 0.6f;

        public readonly float[] Volume = new float[Voices], Pitch = { 1f, 1f, 1f, 1f, 1f };

        // Belt and slide in m/s, load in N, offRoad the share of the load on soft ground, link in m. Rubber: the links have pads.
        public void Set(float belt, float slide, float load, float offRoad, float link, bool rubber)
        {
            belt = Mathf.Abs(belt);
            float size = Mathf.Clamp(Mathf.Sqrt(UsualLink / Mathf.Max(0.01f, link)), 0.7f, 1.3f);      // longer links knock deeper
            float loud = load > 0f ? Mathf.Clamp(Mathf.Pow(load / UsualLoad, 0.2f), 0.6f, 1.15f) : InAir;
            float fast = Mathf.Clamp01((belt - 1.5f) / 4f), moving = Mathf.Clamp01(belt / 0.4f), pace = Mathf.Min(1f, belt / 6f);
            float rise = Mathf.Min(belt, 8f) + 0.35f * Mathf.Max(0f, belt - 8f);
            float clatter = Clatter * loud * moving * (0.25f + 0.75f * pace) * Mathf.Lerp(1f, 0.8f, offRoad);
            Volume[(int)Voice.SlowClatter] = clatter * Mathf.Sqrt(1f - fast);
            Volume[(int)Voice.FastClatter] = clatter * Mathf.Sqrt(fast);
            Pitch[(int)Voice.SlowClatter] = size * (rubber ? 0.5f + 0.10f * rise : 0.55f + 0.13f * rise);
            Pitch[(int)Voice.FastClatter] = size * (rubber ? 0.55f + 0.06f * rise : 0.62f + 0.075f * rise);

            float hard = load > 0f ? Mathf.InverseLerp(SlideStarts, SlideFull, slide - SlipShare * belt) : 0f;
            Volume[(int)Voice.Scrape] = Scrape * loud * Mathf.Sqrt(hard) * Mathf.Min(1f, 3f * hard) * Mathf.Lerp(1f, 0.5f, offRoad);
            Pitch[(int)Voice.Scrape] = size * (0.85f + 0.25f * hard);
            Volume[(int)Voice.Squeal] = (rubber ? RubberSqueal : SteelSqueal) * loud * Mathf.InverseLerp(0.2f, 0.7f, hard) * Mathf.Lerp(1f, 0.6f, belt / 12f) * Mathf.Lerp(1f, rubber ? 0f : 0.3f, offRoad);
            Pitch[(int)Voice.Squeal] = size * (0.92f + 0.12f * hard);

            Volume[(int)Voice.Ground] = load > 0f ? Ground * loud * Mathf.Max(moving * (0.2f + 0.8f * Mathf.Min(1f, belt / 7f)), 0.8f * hard) * Mathf.Lerp(0.5f, 1.4f, offRoad) : 0f;
            Pitch[(int)Voice.Ground] = 0.7f + 0.05f * rise;
        }

        public void Quiet() { for (int i = 0; i < Voices; i++) Volume[i] = 0f; }
    }
}
