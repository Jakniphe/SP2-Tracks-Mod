using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // Looks at a few links ten times a second for ground above their outer face, and logs where on the track it is.
    internal sealed class ClipCheck
    {
        private const int PerFrame = 6, MostLogged = 40;
        private const float Inside = 0.3f, Worth = 0.02f;   // m: how far inside the track a look starts, and how deep a link must be

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private int next, logged;
        private const float Every = 0.1f;           // s
        private float loggedAt, lookedAt;

        public void Look(Transform craft, Transform root, List<Vector2> pins, int count, float outer, LayerMask ground, Rigidbody hull, System.Func<Vector2, string> near, Vector2[] lifts)
        {
            if (logged >= MostLogged || count < 2 || hull == null || Time.time < lookedAt + Every) return;
            lookedAt = Time.time;
            for (int n = 0; n < PerFrame; n++)
            {
                next = (next + 1) % count;
                Vector2 a = pins[next], b = pins[next + 1], ahead = (b - a).normalized, middle = (a + b) / 2f, inwards = new Vector2(ahead.y, -ahead.x);
                Vector3 up = root.TransformDirection(new Vector3(0f, inwards.y, inwards.x));
                if (up.y < 0.3f) continue;                  // the top run
                Vector3 face = root.TransformPoint(new Vector3(0f, middle.y, middle.x)) - up * outer;
                int found = Physics.RaycastNonAlloc(face + up * Inside, -up, hits, Inside, ground, QueryTriggerInteraction.Ignore);
                float deep = 0f;
                Collider what = null;
                for (int i = 0; i < found; i++)
                {
                    if (hits[i].collider.transform.IsChildOf(craft) || hits[i].distance <= 0f || Inside - hits[i].distance <= deep) continue;
                    deep = Inside - hits[i].distance;
                    what = hits[i].collider;
                }
                if (next < lifts.Length) deep -= (lifts[next].x + lifts[next].y) / 2f;
                if (deep < Worth || Time.time < loggedAt + 0.5f) continue;
                loggedAt = Time.time;
                logged++;
                TracksPlugin.Log.LogInfo("A link is " + (deep * 100f).ToString("n0") + " cm in " + what.name + " at " + near(middle) + "; " + (hull.linearVelocity.magnitude * 3.6f).ToString("n0") +
                    " km/h, falling " + (-hull.linearVelocity.y).ToString("n1") + " m/s");
            }
        }
    }
}
