using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // What a track weighs: the volume of its links times what they are made of, for as many links as go round.
    internal static class TrackMass
    {
        private const float ManganeseSteel = 7870f, Rubber = 1150f;     // kg/m3

        // How much of the measured volume is steel, for links whose shapes reach into each other: buried parts would count twice, and faces left out inside count wrong.
        private static readonly Dictionary<string, float> Solid = new Dictionary<string, float>
        {
            { "french_light", 0.9915f }, { "french_heavy", 0.8204f }, { "russian_light", 0.9978f }, { "russian_light_teeth", 0.9976f },
            { "russian_medium", 0.9991f }, { "russian_medium_second", 0.9991f }, { "russian_heavy", 0.7452f },
            { "british_ribbed", 0.9164f }, { "british_infantry", 0.9675f }, { "british_wwi", 1.0481f }, { "british_rail", 0.9167f },
            { "french_light_rail", 0.9840f }, { "french_heavy_rail", 0.7980f }, { "british_infantry_rail", 0.9937f }, { "russian_light_teeth_rail", 0.9832f }, { "german_heavy_rail", 0.9914f }, { "japanese_heavy_rail", 0.9910f }, { "japanese_medium_rail", 0.9915f },
            { "russian_light_double", 0.9960f }, { "russian_light_teeth_double", 0.9958f },
            { "french_light_double", 0.9920f }, { "french_heavy_single", 0.8156f }, { "russian_medium_double", 0.9983f }, { "russian_medium_double_second", 0.9982f }, { "russian_heavy_single", 0.7449f }, { "british_ribbed_double", 0.9194f }, { "british_infantry_double", 0.9669f }
        };

        // kg, and where the middle of that weight is, in the sprocket's own plane (x forward, y up). None without wheels to run round.
        public static float Weigh(TrackSize size, string shoe, string connector, IList<TrackPath.Wheel> wheels, float slack, float up, out Vector2 middle)
        {
            middle = Vector2.zero;
            TrackPath path = new TrackPath { Up = up, Link = (size.Shoe + size.Connector) / 2f };
            if (!path.Outline(wheels)) return 0f;
            path.Build(slack, size.SharpestHang, 0f, size.ToothStep, size.Shoe, size.Connector);
            int repeats = path.BestCount(size.Shoe, size.Connector);
            path.Lay(repeats, size.Shoe, size.Connector);
            float first = Link(size, shoe), second = Link(size, connector);
            for (int i = 0; i < repeats * 2; i++) middle += (path.Pins[i] + path.Pins[i + 1]) / 2f * (i % 2 == 0 ? first : second);
            float mass = repeats * (first + second);
            middle = mass > 0f ? middle / mass : Vector2.zero;
            return mass;
        }

        // kg per metre of track.
        public static float PerMetre(TrackSize size, string shoe, string connector) { return (Link(size, shoe) + Link(size, connector)) / (size.Shoe + size.Connector); }

        // N, what the ground takes off the hull at one wheel: its share of the track lying between the first and the last wheel on the ground.
        // Never more than the wheel presses down with, so it fades as the wheel lifts off. Upright is 1 on level ground: on a slope the track also hangs from the sprocket.
        public static float Laid(float perMetre, float length, int wheels, float pressed, float upright)
        {
            return wheels > 0 ? Mathf.Clamp(perMetre * length * 9.81f / wheels * Mathf.Max(0f, upright), 0f, Mathf.Max(0f, pressed)) : 0f;
        }

        // kg. The last paint slot is the pins, except on connectors with only one. They fill holes that the castings are modelled without, so they add nothing.
        public static float Link(TrackSize size, string name)
        {
            if (size.LinkMasses.TryGetValue(name, out float mass)) return mass;
            Mesh model = Assets.Model(name);
            Vector3[] points = size.SizeLink(model.vertices);
            int slots = model.subMeshCount;
            for (int i = 0; i < Mathf.Max(1, slots - 1); i++) mass += (float)Volume(points, model.GetTriangles(i)) * (i == 1 ? Rubber : ManganeseSteel);
            if (Solid.TryGetValue(name, out float solid)) mass *= solid;
            return size.LinkMasses[name] = mass;
        }

        // m3, measured across the track. Pads and guides are open where they stand on the plate; those level faces don't count this way.
        internal static double Volume(Vector3[] p, int[] triangles)
        {
            double volume = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = p[triangles[i]], b = p[triangles[i + 1]], c = p[triangles[i + 2]];
                volume += ((double)a.x + b.x + c.x) / 6.0 * (((double)b.y - a.y) * ((double)c.z - a.z) - ((double)b.z - a.z) * ((double)c.y - a.y));
            }
            return volume;
        }
    }
}
