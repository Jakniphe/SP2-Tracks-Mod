using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tracks
{
    // Logs which particle effects show around a track shortly after parts broke off.
    internal sealed class EffectLog : MonoBehaviour
    {
        private const float Near = 40f;                     // m
        private const float Pause = 2f;                     // s between two looks
        private const int MostLogged = 12, MostNamed = 12;

        private static readonly float[] Looks = { 0.3f, 1.5f };     // s after the break
        private static float last = float.NegativeInfinity;
        private static int logged;

        private float started;
        private int look;

        public static void Look(Vector3 place)
        {
            if (logged >= MostLogged || Time.time >= last && Time.time < last + Pause) return;
            logged++;
            last = Time.time;
            GameObject watcher = new GameObject("Track effect log");
            watcher.transform.position = place;
            watcher.AddComponent<EffectLog>().started = Time.time;
        }

        private void Update()
        {
            if (Time.time < started + Looks[look]) return;
            List<ParticleSystem> all = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
                .Where(p => p.particleCount > 0 && (p.transform.position - transform.position).sqrMagnitude < Near * Near).OrderByDescending(p => p.particleCount).ToList();
            TracksPlugin.Log.LogInfo("EFFECTS " + Looks[look].ToString("0.0") + " s after parts broke off: " + all.Count + " showing. " + string.Join("; ", all.Take(MostNamed).Select(Describe)));
            if (++look >= Looks.Length) Destroy(gameObject);
        }

        private static string Describe(ParticleSystem system)
        {
            string path = system.name;
            for (Transform above = system.transform.parent; above != null; above = above.parent) path = above.name + "/" + path;
            return path + ": " + system.particleCount + (system.trails.enabled ? " with trails" : "") + ", speed " + system.main.startSpeedMultiplier.ToString("0.0");
        }
    }
}
