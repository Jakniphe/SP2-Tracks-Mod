using System.Runtime.CompilerServices;
using HarmonyLib;
using NWH.WheelController3D;
using UnityEngine;

namespace Tracks
{
    // A wheel on a track stands on its links, which are wider than its tyre: it also feels a corner of the ground that comes up beside or between the places where the game looks.
    internal static class TrackGround
    {
        public const float Wide = 0.5f;             // of the track's half width, which the wheel feels; further out the links tilt instead
        private const float Nearer = 0.01f;         // m, before it counts instead of what the game found
        private const int Plates = 2;               // round the wheel on each side of its lowest one
        private const float Turn = 22.5f;           // degrees from one to the next
        private const float Thin = 0.005f;          // m
        private const float LeastUp = 0.3f;         // cosine

        private sealed class Belt { public Transform Track; public float Half; }

        private static readonly ConditionalWeakTable<WheelController, Belt> Carried = new ConditionalWeakTable<WheelController, Belt>();
        private static readonly RaycastHit[] hits = new RaycastHit[16];

        public static void Carry(WheelController wheel, Transform track, float half)
        {
            Belt belt = Carried.GetOrCreateValue(wheel);
            belt.Track = track;
            belt.Half = half;
        }

        public static void Drop(WheelController wheel) { Carried.Remove(wheel); }

        // How far a wheel goes down until it stands on a point that lies this far below its start and this far ahead of it, m.
        internal static float Travel(float below, float ahead, float radius) { return below - Mathf.Sqrt(Mathf.Max(0f, radius * radius - ahead * ahead)); }

        public static bool Feel(WheelController wheel, Vector3 origin, Vector3 down, float distance, float radius, bool found, ref WheelHit result, LayerMask ground)
        {
            if (wheel == null || !Carried.TryGetValue(wheel, out Belt belt) || belt.Track == null || wheel.SpringMaxLength <= 0f) return found;
            Vector3 right = wheel.transform.right, forward = Vector3.Cross(right, -down).normalized;
            right = Vector3.Cross(-down, forward);
            Vector3 start = origin + right * Vector3.Dot(belt.Track.position - origin, right);
            float best = distance;
            if (found) best = Mathf.Min(best, Travel(Vector3.Dot(result.point - origin, down), Vector3.Dot(result.point - origin, forward), radius) - Nearer);
            float half = radius * Mathf.Tan(Turn / 2f * Mathf.Deg2Rad);
            for (int n = -Plates; n <= Plates; n++)
            {
                Vector3 outwards = Quaternion.AngleAxis(n * Turn, right) * down;
                int count = Physics.BoxCastNonAlloc(start + outwards * (radius - Thin), new Vector3(belt.Half, Thin, half), down, hits, Quaternion.LookRotation(Vector3.Cross(right, -outwards), -outwards), distance, ground, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = hits[i];
                    if (hit.distance <= 0f || Vector3.Dot(hit.normal, down) > -LeastUp || wheel.vehicleColliders.Contains(hit.collider)) continue;
                    float ahead = Vector3.Dot(hit.point - origin, forward);
                    if (Mathf.Abs(ahead) >= radius) continue;
                    float travel = Travel(Vector3.Dot(hit.point - origin, down), ahead, radius);
                    if (travel >= best) continue;
                    best = travel;
                    found = true;
                    result.point = hit.point;
                    result.normal = hit.normal;
                    result.collider = hit.collider;
                    result.distance = Mathf.Max(0f, travel);
                }
            }
            return found;
        }
    }

    [HarmonyPatch(typeof(StandardGroundDetection), nameof(StandardGroundDetection.WheelCast))]
    internal static class TrackGroundPatch
    {
        private static void Postfix(WheelController ____wheelController, Vector3 origin, Vector3 direction, float distance, float radius, ref WheelHit wheelHit, LayerMask layerMask, ref bool __result)
        {
            __result = TrackGround.Feel(____wheelController, origin, direction, distance, radius, __result, ref wheelHit, layerMask);
        }
    }
}
