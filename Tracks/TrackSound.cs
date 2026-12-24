using System.Collections.Generic;
using Assets.Scripts.Audio;
using UnityEngine;

namespace Tracks
{
    // Plays one track's sounds in flight, with the distance, volume and muffling of the game's wheel sounds. The wheels on the track keep making their own.
    internal sealed class TrackSound : MonoBehaviour
    {
        private const float Rise = 0.08f, Fall = 0.2f;      // s
        private const float Stale = 0.3f;                   // s without news from the track

        private readonly AudioSource[] sources = new AudioSource[TrackNoise.Voices];
        private readonly TrackNoise noise = new TrackNoise();
        private readonly float[] volumes = new float[TrackNoise.Voices];
        private float heard = float.NegativeInfinity;
        private bool rubber;

        public static TrackSound Create(Transform parent, bool rubber)
        {
            GameObject place = new GameObject("Track sound");
            place.transform.SetParent(parent, false);
            TrackSound sound = place.AddComponent<TrackSound>();
            sound.rubber = rubber;
            string kind = rubber ? "rubber" : "steel";
            sound.Add(TrackNoise.Voice.SlowClatter, "track_clatter_" + kind + "_slow");
            sound.Add(TrackNoise.Voice.FastClatter, "track_clatter_" + kind + "_fast");
            sound.Add(TrackNoise.Voice.Scrape, "track_scrape_" + kind);
            sound.Add(TrackNoise.Voice.Squeal, "track_squeal_" + kind);
            sound.Add(TrackNoise.Voice.Ground, "track_ground");
            place.AddComponent<LPFbyDistance>().Filter = place.AddComponent<AudioLowPassFilter>();
            return sound;
        }

        private void Add(TrackNoise.Voice voice, string clip)
        {
            AudioSource source = sources[(int)voice] = gameObject.AddComponent<AudioSource>();
            AudioStore.SetupAudioSource(source, AudioStore.GroundWheelSounds, Assets.Sound(clip));
            source.dopplerLevel = 0f;
            source.volume = 0f;
        }

        // Every physics step. Place is the track's middle, in the parent's space.
        public void Hear(Vector3 place, float belt, List<TrackGrip.Contact> contacts, float link)
        {
            float load = 0f, slide = 0f, soft = 0f;
            foreach (TrackGrip.Contact contact in contacts)
            {
                if (!contact.Touching || contact.Load <= 0f) continue;
                load += contact.Load;
                slide += contact.Load * new Vector2(contact.Speed.x - belt, contact.Speed.y).magnitude;
                if (contact.Hold < 1f) soft += contact.Load;
            }
            transform.localPosition = place;
            noise.Set(belt, load > 0f ? slide / load : 0f, load, load > 0f ? soft / load : 0f, link, rubber);
            heard = Time.time;
        }

        private void Update()
        {
            bool paused = Time.timeScale <= 0f;
            if (Time.time > heard + Stale) noise.Quiet();
            for (int i = 0; i < sources.Length; i++)
            {
                float wanted = noise.Volume[i];
                volumes[i] = Mathf.Lerp(wanted, volumes[i], Mathf.Exp(-Time.unscaledDeltaTime / (wanted > volumes[i] ? Rise : Fall)));
                AudioManager.UpdateSound(sources[i], paused ? 0f : volumes[i], noise.Pitch[i]);
            }
        }
    }
}
