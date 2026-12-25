using System.Collections.Generic;
using Assets.Scripts.Craft.Parts;
using UnityEngine;

namespace Tracks
{
    // Hears what a body's solid shapes press on. The physics engine works that out in its step, so a track reads it in the next one.
    internal sealed class GroundTouch : MonoBehaviour
    {
        // One solid shape with track round it, such as the sprocket.
        public sealed class Shape
        {
            public Collider Solid;
            public Vector3 Push, Point;         // N on this shape, and where, weighed by the push
            public Rigidbody Under;
            public float At = float.NegativeInfinity;

            // For the step that starts now. A body at rest sleeps, and nothing changes for it.
            public bool Pressed(out Vector3 normal, out float load)
            {
                load = Push.magnitude;
                normal = load > 0f ? Push / load : Vector3.up;
                return load > 0f && (Time.fixedTime - At <= Time.fixedDeltaTime * 1.5f || Solid.attachedRigidbody != null && Solid.attachedRigidbody.IsSleeping());
            }
        }

        private const float ToNewton = 100f;            // the game counts in units of 100 kg
        private const float Recent = 0.5f;              // s

        private static readonly List<ContactPoint> points = new List<ContactPoint>();
        private readonly List<Shape> shapes = new List<Shape>();
        private readonly Dictionary<Collider, float> others = new Dictionary<Collider, float>();

        // Bodies are made anew when parts break off, so this is asked every step.
        public static void Listen(Shape shape)
        {
            Rigidbody body = shape.Solid != null ? shape.Solid.attachedRigidbody : null;
            if (body == null) return;
            if (!body.TryGetComponent(out GroundTouch touch)) touch = body.gameObject.AddComponent<GroundTouch>();
            if (touch.shapes.Contains(shape)) return;
            touch.shapes.RemoveAll(s => s.Solid == null || s.Solid == shape.Solid);
            touch.shapes.Add(shape);
        }

        private void OnCollisionStay(Collision collision)
        {
            collision.GetContacts(points);
            foreach (ContactPoint point in points)
            {
                Shape shape = null;
                foreach (Shape s in shapes) if (s.Solid == point.thisCollider) shape = s;
                if (shape == null)
                {
                    if (point.thisCollider != null) others[point.thisCollider] = Time.fixedTime;
                    continue;
                }
                float push = Mathf.Abs(Vector3.Dot(point.impulse, point.normal)) / Time.fixedDeltaTime * ToNewton;
                if (push <= 0f) continue;
                if (shape.At != Time.fixedTime)
                {
                    shape.At = Time.fixedTime;
                    shape.Push = Vector3.zero;
                    shape.Point = point.point;
                }
                float before = shape.Push.magnitude;
                shape.Push += point.normal * push;
                shape.Point = Vector3.Lerp(shape.Point, point.point, push / (before + push));
                shape.Under = collision.rigidbody;
            }
        }

        // The parts of this body that touch something and have no track round them.
        public static string Dragging(Rigidbody body)
        {
            string all = "";
            if (body == null || !body.TryGetComponent(out GroundTouch touch)) return all;
            foreach (KeyValuePair<Collider, float> other in touch.others)
            {
                if (other.Key == null || Time.fixedTime - other.Value > Recent) continue;
                PartScript part = other.Key.GetComponentInParent<PartScript>();
                string name = part != null ? " " + part.Part.PartType.Name + " #" + part.Part.Id : " " + other.Key.name;
                if (!all.Contains(name)) all += name;
            }
            return all;
        }
    }
}
