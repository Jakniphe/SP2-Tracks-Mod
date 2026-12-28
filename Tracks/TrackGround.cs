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

        private const float ProvesEvery = 1f;       // s
        private static readonly RaycastHit[] clearHits = new RaycastHit[32];
        private static float provedAt;

        // Now and then the plates are asked all the same.
        private static bool Proves()
        {
            if (Time.fixedTime < provedAt + ProvesEvery && Time.fixedTime >= provedAt || Random.value > 0.1f) return false;
            provedAt = Time.fixedTime;
            return true;
        }

        // Whether a single plate that lies along the ground finds nothing on the wheel's way down to there. It goes to where the wheel's round side would be, so it meets all that the plates round the wheel would.
        private static bool Clear(WheelController wheel, Vector3 start, Vector3 down, Vector3 right, float travel, float radius, float half, Vector3 normal, LayerMask ground)
        {
            normal -= right * Vector3.Dot(normal, right);
            normal.Normalize();
            float straight = -Vector3.Dot(normal, down);
            if (straight < 0.87f || travel <= 0f) return false;
            float aslant = travel * Mathf.Sqrt(Mathf.Max(0f, 1f - straight * straight)), way = travel * straight;
            // From where the axle starts to the wheel's lowest side at the end of its way.
            Vector3 from = start + down * (travel / 2f) + normal * (way / 2f), along = Vector3.Cross(right, normal);
            int count = Physics.BoxCastNonAlloc(from + normal * Thin, new Vector3(half + Thin, Thin, radius + aslant / 2f + Thin), -normal, clearHits, Quaternion.LookRotation(along, normal), way + radius, ground, QueryTriggerInteraction.Ignore);
            if (count == clearHits.Length) return false;
            for (int i = 0; i < count; i++) if (!wheel.vehicleColliders.Contains(clearHits[i].collider)) return false;
            return true;
        }

        public static bool Feel(WheelController wheel, Vector3 origin, Vector3 down, float distance, float radius, bool found, ref WheelHit result, LayerMask ground)
        {
            if (wheel == null || !Carried.TryGetValue(wheel, out Belt belt) || belt.Track == null || wheel.SpringMaxLength <= 0f) return found;
            Cost.Wheels.Start();
            Vector3 right = wheel.transform.right, forward = Vector3.Cross(right, -down).normalized;
            right = Vector3.Cross(-down, forward);
            Vector3 start = origin + right * Vector3.Dot(belt.Track.position - origin, right);
            float best = distance;
            if (found) best = Mathf.Min(best, Travel(Vector3.Dot(result.point - origin, down), Vector3.Dot(result.point - origin, forward), radius) - Nearer);
            bool clear = Clear(wheel, start, down, right, best, radius, belt.Half, found ? result.normal : -down, ground);
            if (clear && !Proves())
            {
                Cost.Wheels.Stop();
                return found;
            }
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
                    if (clear) TracksPlugin.Log.LogInfo("MISSED: " + hit.collider.name + " lifts a wheel " + ((best - travel) * 100f).ToString("0.0") + " cm where the plate found nothing");
                    best = travel;
                    found = true;
                    result.point = hit.point;
                    result.normal = hit.normal;
                    result.collider = hit.collider;
                    result.distance = Mathf.Max(0f, travel);
                }
            }
            Cost.Wheels.Stop();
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
