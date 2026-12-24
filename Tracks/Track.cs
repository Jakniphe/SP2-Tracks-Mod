using System.Collections.Generic;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using NWH.WheelController3D;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tracks
{
    // One sprocket's track: finds its wheels, lays the path round them and puts a shoe or connector between every two pins.
    // Links are pictures only: no colliders. The sprocket carries their weight.
    internal sealed class Track
    {
        private const float SettleTime = 1.5f;                    // seconds
        private const float LostDistance = 0.75f;                 // a wheel this far from its place has come off

        private sealed class Runner
        {
            public JWheelScript Wheel;
            public TrackPath.Sides Touch;
            public Vector2 Rest;
            public TrackGrip.Contact Contact;
            public Vector3 Forward, Side;           // along the ground, in the world
            public float Grip, SideGrip, Stiffness, SideStiffness;   // the wheel's own, for when it leaves the track
            public bool Carried;
            public float Stop;                      // N, the bump stop's push
        }

        private const float MostLoad = 4f;                        // for grip, compared with what the game rates the wheel for
        private const int SolidSides = 32;                        // flat enough not to sink between the corners
        private const float OffRoadHold = 0.8f;                   // compared with road
        private const float ToGameForce = 0.01f;                  // the game's mass unit is 100 kg

        private readonly SprocketScript sprocket;
        private readonly TrackPath path = new TrackPath();
        private readonly List<Runner> runners = new List<Runner>();
        private readonly List<TrackPath.Wheel> circles = new List<TrackPath.Wheel>(), drawn = new List<TrackPath.Wheel>();
        private readonly LinkSet shoes, connectors;
        private readonly TrackSkin nearLinks, farLinks;           // in flight
        private readonly SprocketDetail wheel;
        private Transform[] bones = new Transform[0];
        private Bounds bounds;
        private bool close = true;
        private readonly JoltLog jolts = new JoltLog();
        private readonly ClipCheck clip = new ClipCheck();
        private readonly Transform root;
        private TrackSize size;
        private int version = -1, repeats, repeatsFor;
        private float drawnAngle = float.NaN, drawnSlack;
        private float usualLength = float.NaN;                    // of the tight track, over the last moments
        private bool raised, reported;
        private readonly MotionLog motion;
        private readonly TrackSway sway = new TrackSway();
        private readonly TrackSound sound;                        // in flight
        private float drawnPull, swayLog;
        private int swayLogged;
        private Vector3? lastSpeed;                               // of the hull at the sprocket

        public readonly TrackGrip Grip = new TrackGrip();
        private bool firmnessLogged;
        public readonly string Shoe;                              // the model

        public Track(SprocketScript sprocket)
        {
            this.sprocket = sprocket;
            motion = new MotionLog(sprocket.PartScript.Part.Id);
            root = new GameObject("Track") { layer = 21 }.transform;
            root.SetParent(sprocket.transform, false);
            size = sprocket.Data.Size;
            Shoe = sprocket.Data.Shoe;
            bool flying = sprocket.LoadContext == CraftLoadContext.Flight;
            shoes = new LinkSet(sprocket.PartScript, root, Shoe, size, !flying, sprocket.Data.ShoePaint);
            connectors = new LinkSet(sprocket.PartScript, root, sprocket.Data.Connector, size, !flying, sprocket.Data.ConnectorPaint);
            if (!flying) return;
            LinkPiece farShoe = new LinkPiece(sprocket.PartScript, root, Shoe + "_far", size, sprocket.Data.ShoePaint);
            LinkPiece farConnector = new LinkPiece(sprocket.PartScript, root, sprocket.Data.Connector + "_far", size, sprocket.Data.ConnectorPaint);
            sprocket.PartScript.PartMaterialScript.BakeMeshData();
            nearLinks = new TrackSkin(root, "Links", shoes.Piece, connectors.Piece);
            farLinks = new TrackSkin(root, "Far links", farShoe, farConnector);
            SprocketPart.CoverWithTrack(sprocket.transform, size);
            sound = TrackSound.Create(root, size.RubberPads);
            wheel = new SprocketDetail(sprocket.PartScript, sprocket.transform.Find(SprocketPart.SpinningName), size);
        }

        public static Vector3 Hub(JWheelScript wheel)
        {
            GameObject axle = wheel.WheelCollider != null ? wheel.WheelCollider.NonRotatingVisual : null;
            return axle != null ? axle.transform.position : wheel.transform.position;
        }

        // The wheel's axle is parallel to the sprocket's and it stands under the track.
        public static bool LinesUp(SprocketScript sprocket, JWheelScript wheel)
        {
            if (wheel == null || wheel.Wheel == null) return false;
            if (Mathf.Abs(Vector3.Dot(sprocket.transform.right, wheel.transform.right)) < 0.95f) return false;
            return Mathf.Abs(sprocket.transform.InverseTransformPoint(Hub(wheel)).x) <= sprocket.Data.Size.HalfWidth + wheel.Wheel.TotalWidth / 2f;
        }

        private Vector2 InPlane(JWheelScript wheel)
        {
            Vector3 hub = sprocket.transform.InverseTransformPoint(Hub(wheel));
            return new Vector2(hub.z, hub.y);
        }

        // In the designer, before a track with other links takes its place.
        public void Remove()
        {
            foreach (LinkSet set in new[] { shoes, connectors }) sprocket.PartScript.PartMaterialScript.RemoveRenderer(set.Piece.Source, true);
            Object.Destroy(root.gameObject);
        }

        private void FindWheels()
        {
            version = sprocket.Data.WheelsVersion;
            runners.Clear();
            Grip.Contacts.Clear();
            bool flying = sprocket.LoadContext == CraftLoadContext.Flight;
            Assembly assembly = sprocket.PartScript.Aircraft.Aircraft.Assembly;
            foreach (TrackWheel chosen in sprocket.Data.Wheels)
            {
                PartScript part = assembly.GetPartById(chosen.Id)?.PartScript;
                JWheelScript wheel = part != null ? part.GetModifier<JWheelScript>() : null;
                if (wheel != null && (!flying || LinesUp(sprocket, wheel))) runners.Add(new Runner { Wheel = wheel, Touch = chosen.Touch, Rest = InPlane(wheel), Contact = new TrackGrip.Contact() });
            }
            foreach (Runner runner in runners) Grip.Contacts.Add(runner.Contact);
            raised = false;
        }

        public void Update(float angle)
        {
            if (version != sprocket.Data.WheelsVersion) FindWheels();
            if (size != sprocket.Data.Size)
            {
                size = sprocket.Data.Size;
                shoes.Resize(size);
                connectors.Resize(size);
                drawnAngle = float.NaN;
            }
            bool flying = sprocket.LoadContext == CraftLoadContext.Flight;
            circles.Clear();
            circles.Add(new TrackPath.Wheel { Radius = size.PinRadius });
            foreach (Runner runner in runners)
            {
                if (flying ? !IsOn(runner) : runner.Wheel == null || !LinesUp(sprocket, runner.Wheel)) continue;
                Vector2 centre = InPlane(runner.Wheel);
                circles.Add(new TrackPath.Wheel { Centre = centre, Radius = runner.Wheel.WheelRadius + size.WheelSide, Touch = runner.Touch });
            }

            if (flying && sprocket.Data.Slack > 0f) sway.Step(Time.deltaTime, path.Depth);
            float slack = Slack(flying);
            if (Changed(angle) || Mathf.Abs(slack - drawnSlack) > 0.005f * slack || Mathf.Abs(sway.Pull - drawnPull) > 1e-3f)
            {
                drawnAngle = angle;
                drawn.Clear();
                drawn.AddRange(circles);
                path.Up = StraightUp(flying);
                path.KeepSides = flying;
                path.Link = (size.Shoe + size.Connector) / 2f;
                path.Pull = drawnPull = sway.Pull;
                if (path.Outline(circles))
                {
                    if (repeatsFor != circles.Count) usualLength = float.NaN;
                    drawnSlack = Slack(flying);
                    path.Build(drawnSlack, size.SharpestHang, angle, size.ToothStep, size.Shoe, size.Connector);
                    // The number of links only changes with the wheels, not as they bounce.
                    if (!flying || repeats == 0 || repeatsFor != circles.Count) repeats = path.BestCount(size.Shoe, size.Connector);
                    repeatsFor = circles.Count;
                    path.Lay(repeats, size.Shoe, size.Connector);
                    Place();
                    if (flying) motion.Frame(path.Pins, repeats);
                }
                else
                {
                    shoes.Show(0);
                    connectors.Show(0);
                    bones = new Transform[0];
                }
            }
            if (nearLinks == null)
            {
                shoes.CopyPaint();
                connectors.CopyPaint();
            }
            else Draw();
        }

        // For the log.
        private string Springs()
        {
            string text = "springs";
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null) continue;
                text += " #" + runner.Wheel.PartScript.Part.Id + (runner.Contact.Touching ? " " : " (air) ") + (wheel.SpringMaxLength > 0f ? (wheel.SpringLength * 100f).ToString("0.0") + " cm" : "rigid") + " " +
                    (runner.Contact.Load / 1000f).ToString("0.0") + " kN,";
            }
            return text;
        }

        // The wheel closest to a point on the track, for the log.
        private string Near(Vector2 point)
        {
            float best = point.magnitude;
            string name = "the sprocket (" + (best * 100f).ToString("n0") + " cm away)";
            foreach (Runner runner in runners)
            {
                if (!IsOn(runner)) continue;
                Vector2 from = point - InPlane(runner.Wheel);
                if (from.magnitude >= best) continue;
                best = from.magnitude;
                WheelController wheel = runner.Wheel.WheelCollider;
                name = "wheel #" + runner.Wheel.PartScript.Part.Id + " (" + (from.x * 100f).ToString("n0") + " cm ahead, " + (-from.y * 100f).ToString("n0") + " cm below it" +
                    (wheel != null && wheel.SpringMaxLength > 0f ? ", spring " + (wheel.SpringLength * 100f).ToString("n0") + " of " + (wheel.SpringMaxLength * 100f).ToString("n0") + " cm" : ", no spring") + ")";
            }
            return name;
        }

        private void Draw()
        {
            close = TrackDetail.IsClose(sprocket.transform.position, close);
            wheel.Show(close, DrawTest.Hidden);
            if (bones.Length == 0 || DrawTest.Hidden)
            {
                nearLinks.Hide();
                farLinks.Hide();
                return;
            }
            nearLinks.Update(bones, bones.Length, bounds);
            farLinks.Update(bones, bones.Length, bounds);
            Runner any = runners.Find(r => r.Wheel != null && r.Wheel.WheelCollider != null);
            if (any != null) clip.Look(sprocket.PartScript.Aircraft.transform, root, path.Pins, repeats * 2, size.Thickness - size.WheelSide, any.Wheel.WheelCollider.layerMask, Hull, Near);
            nearLinks.Detail(close, ShadowCastingMode.Off);
            farLinks.Detail(true, close ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On);
        }

        private bool IsOn(Runner runner)
        {
            return runner.Wheel != null && runner.Wheel.PartScript.Aircraft == sprocket.PartScript.Aircraft
                && (InPlane(runner.Wheel) - runner.Rest).sqrMagnitude <= LostDistance * LostDistance;
        }

        // When a wheel moves, the track gets looser or tighter at once and then settles back to the slack it was set to.
        private float Slack(bool flying)
        {
            float set = sprocket.Data.Slack, tight = path.TightLength;
            if (set <= 0f || tight <= 0f) return 0f;
            if (!flying || float.IsNaN(usualLength)) usualLength = tight;
            else usualLength = Mathf.Lerp(tight, usualLength, Mathf.Exp(-Time.deltaTime / SettleTime));
            return TrackSway.Slack(set, usualLength - tight, sway.Bounce);
        }

        // The craft's own up, however the sprocket was turned when it was put on.
        private float StraightUp(bool flying)
        {
            Vector3 up = flying ? Quaternion.Inverse(Quaternion.Euler(sprocket.PartScript.Part.Rotation)) * Vector3.up : sprocket.transform.InverseTransformDirection(Vector3.up);
            return Mathf.Atan2(up.z, up.y);
        }

        private bool Changed(float angle)
        {
            if (drawnAngle != angle || drawn.Count != circles.Count) return true;
            for (int i = 0; i < drawn.Count; i++)
                if ((drawn[i].Centre - circles[i].Centre).sqrMagnitude > 1e-9f || drawn[i].Radius != circles[i].Radius || drawn[i].Touch != circles[i].Touch) return true;
            return false;
        }

        private void Place()
        {
            shoes.Show(repeats);
            connectors.Show(repeats);
            if (nearLinks != null && bones.Length != repeats * 2)
            {
                bones = new Transform[repeats * 2];
                for (int i = 0; i < bones.Length; i++) bones[i] = (i % 2 == 0 ? shoes : connectors).Links[i / 2];
            }
            // Links with a front point it forwards on the ground on both sides of the craft; on the left, that is the way the path runs there.
            bool turned = !size.TwoWay && (Quaternion.Euler(sprocket.PartScript.Part.Rotation) * Vector3.right).x >= 0f;
            bounds = new Bounds(new Vector3(0f, path.Pins[0].y, path.Pins[0].x), Vector3.zero);
            for (int i = 0; i < repeats * 2; i++)
            {
                Vector2 pin = path.Pins[i], next = path.Pins[i + 1], ahead = (next - pin).normalized;
                bounds.Encapsulate(new Vector3(0f, pin.y, pin.x));
                // A model's origin is its first pin, its Z runs to the second and its Y to the wheels.
                Vector2 origin = (pin + next) / 2f - ahead * ((i % 2 == 0 ? size.Shoe : size.Connector) / 2f);
                if (turned)
                {
                    origin = pin + next - origin;
                    ahead = -ahead;
                }
                Vector2 inwards = turned ? new Vector2(-ahead.y, ahead.x) : new Vector2(ahead.y, -ahead.x);
                (i % 2 == 0 ? shoes : connectors).Links[i / 2].SetLocalPositionAndRotation(new Vector3(0f, origin.y, origin.x),
                    Quaternion.LookRotation(new Vector3(0f, ahead.y, ahead.x), new Vector3(0f, inwards.y, inwards.x)));
            }
            bounds.Expand(new Vector3(size.HalfWidth * 2f, size.Scale * 0.3f, size.Scale * 0.3f));     // the guides stand 115 mm above the pins
        }

        // Every physics step: the wheels turn with the belt, and leave driving, braking and holding to the track.
        public void CarryWheels(float belt, float side)
        {
            RaiseWheels();
            Record(belt);
            FeelSway(belt, side);
            if (sound != null) sound.Hear(bounds.center, belt, Grip.Contacts, size.LinkLength);
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null) continue;
                if (!IsOn(runner))
                {
                    if (!runner.Carried) continue;
                    runner.Carried = false;
                    runner.Wheel.SuppressSteering = false;
                    wheel.LongitudinalFrictionGrip = runner.Grip;
                    wheel.LateralFrictionGrip = runner.SideGrip;
                    wheel.LongitudinalFrictionStiffness = runner.Stiffness;
                    wheel.LateralFrictionStiffness = runner.SideStiffness;
                    continue;
                }
                runner.Carried = true;
                runner.Wheel.SuppressSteering = true;
                // The wheel gets its own values again whenever the ground under it changes.
                if (wheel.LongitudinalFrictionStiffness > 0f)
                {
                    runner.Grip = wheel.LongitudinalFrictionGrip;
                    runner.SideGrip = wheel.LateralFrictionGrip;
                    runner.Stiffness = wheel.LongitudinalFrictionStiffness;
                    runner.SideStiffness = wheel.LateralFrictionStiffness;
                }
                wheel.LongitudinalFrictionGrip = wheel.LateralFrictionGrip = 0f;
                wheel.LongitudinalFrictionStiffness = wheel.LateralFrictionStiffness = 0f;
                wheel.BrakeTorque = 0f;
                float turning = Vector3.Dot(wheel.transform.right, sprocket.transform.right * side) < 0f ? -1f : 1f;
                wheel.wheel.angularVelocity = turning * belt / (runner.Wheel.WheelRadius + size.WheelSide);
            }
        }

        private void FeelSway(float belt, float side)
        {
            Rigidbody hull = Hull;
            if (hull == null || sprocket.Data.Slack <= 0f) return;
            float push = Grip.Rolling * Mathf.Clamp(belt / 0.3f, -1f, 1f), load = 0f;
            foreach (TrackGrip.Contact contact in Grip.Contacts)
            {
                if (!contact.Touching) continue;
                push += contact.Force.x;
                load += contact.Load;
            }
            Vector3 speed = hull.GetPointVelocity(sprocket.transform.position), up = sprocket.transform.TransformDirection(new Vector3(0f, Mathf.Cos(path.Up), Mathf.Sin(path.Up)));
            sway.Feel(push * side, load, lastSpeed.HasValue ? Vector3.Dot(speed - lastSpeed.Value, up) : 0f, Time.fixedDeltaTime);
            lastSpeed = speed;
            if (swayLogged >= 60 || Time.time < swayLog + 2f || Mathf.Abs(belt) < 0.3f) return;
            swayLog = Time.time;
            swayLogged++;
            TracksPlugin.Log.LogInfo("Slack of sprocket #" + sprocket.PartScript.Part.Id + " at " + belt.ToString("n1") + " m/s: track pushes " + (push / 1000f).ToString("n1") + " kN with " + (load / 1000f).ToString("n0") + " kN on it, pull "
                + sway.Pull.ToString("n2") + ", bounce " + sway.Bounce.ToString("n2") + ", deepest " + (path.Depth * 100f).ToString("n0") + " cm, side " + side.ToString("n0"));
        }

        private void Record(float belt)
        {
            Rigidbody body = Hull;
            motion.Step(belt, body, sprocket.transform, runners.Count);
            for (int i = 0; i < runners.Count; i++)
                if (runners[i].Wheel != null && runners[i].Wheel.WheelCollider != null) motion.Wheel(i, runners[i].Contact.Touching, runners[i].Wheel.WheelCollider.SpringLength, runners[i].Contact.Load, runners[i].Contact.Force.x);
        }

        // Each wheel is a light body of its own, held to the hull by a joint. The track pulls on the hull itself, so its forces don't bend the joints.
        private Rigidbody Hull => sprocket.PartScript.Body != null && sprocket.PartScript.Body.RigidBody != null ? sprocket.PartScript.Body.RigidBody.PhysxRigidBody : null;

        // How the tank moves: forward (m/s), turning towards this track's side when driving that way (rad/s), and how far this track is from its middle.
        public bool Moving(float side, out float speed, out float turning, out float offset)
        {
            speed = turning = offset = 0f;
            if (Grip.Length <= 0f) return false;
            Rigidbody body = Hull;
            Runner on = runners.Find(r => r.Contact.Touching);
            if (body == null || on == null) return false;
            Vector3 right = sprocket.transform.right * side, up = Vector3.Cross(on.Forward, right);
            speed = Vector3.Dot(body.linearVelocity, on.Forward);
            turning = Vector3.Dot(body.angularVelocity, up) * side * Mathf.Sign(speed);
            offset = Mathf.Abs(Vector3.Dot(sprocket.transform.position - body.worldCenterOfMass, right));
            return true;
        }

        // Reads what is under each wheel. Side is +1 when the sprocket's X points to the craft's right.
        public void FeelGround(float side)
        {
            Vector3 right = sprocket.transform.right * side;
            Rigidbody hull = Hull;
            float first = float.MaxValue, last = float.MinValue, carried = 0f, answers = float.MaxValue;
            foreach (Runner runner in runners)
            {
                TrackGrip.Contact contact = runner.Contact;
                contact.Touching = false;
                runner.Stop = 0f;
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null || !wheel.enabled || !wheel.IsGrounded || hull == null || !IsOn(runner)) continue;
                if (wheel.SpringMaxLength <= 0f && !TankWeight.Stands(runner.Wheel)) continue;
                Vector3 point = wheel.HitPoint, normal = wheel.HitNormal, forward = Vector3.Cross(right, normal);
                if (forward.sqrMagnitude < 0.01f) continue;
                contact.Touching = true;
                runner.Forward = forward.normalized;
                runner.Side = Vector3.Cross(normal, runner.Forward);
                Rigidbody under = wheel.HitCollider != null ? wheel.HitCollider.attachedRigidbody : null;
                Vector3 speed = hull.GetPointVelocity(point) - (under != null ? under.GetPointVelocity(point) : Vector3.zero);
                contact.Speed = new Vector2(Vector3.Dot(speed, runner.Forward), Vector3.Dot(speed, runner.Side));
                contact.Hold = runner.Wheel.IsOffroad ? OffRoadHold : 1f;
                contact.Load = wheel.SpringMaxLength > 0f ? wheel.Load : TankWeight.OnRigidWheel(runner.Wheel) * Mathf.Max(0f, normal.y);
                if (wheel.SpringMaxLength > 0f)
                {
                    float deep = wheel.SpringLength > 0f ? 0f : wheel.Radius - Vector3.Dot(wheel.WheelPosition - point, normal);
                    runner.Stop = BumpStop.Force(BumpStop.Squeeze(wheel.SpringLength, wheel.SpringMaxLength, deep), -Vector3.Dot(speed, normal), wheel.MaxLoad / (2f * 9.81f), Time.fixedDeltaTime, Grip.Firmness);
                    contact.Load = Mathf.Min(contact.Load + runner.Stop, MostLoad * wheel.MaxLoad);
                }
                carried += contact.Load / 9.81f;
                answers = Mathf.Min(answers, MassAt(hull, point, runner.Forward), MassAt(hull, point, runner.Side));
                float place = InPlane(runner.Wheel).x;
                first = Mathf.Min(first, place);
                last = Mathf.Max(last, place);
            }
            Grip.Length = last >= first ? last - first + size.Shoe + size.Connector : 0f;
            Grip.Width = size.HalfWidth * 2f;
            Grip.Firmness = TrackGrip.FirmnessFor(answers, carried);
            if (Grip.Firmness >= 1f || firmnessLogged) return;
            firmnessLogged = true;
            TracksPlugin.Log.LogInfo("Sprocket #" + sprocket.PartScript.Part.Id + " sits on a light body of " + (hull.mass / ToGameForce).ToString("n0") + " kg, which answers like " + answers.ToString("n1") + " kg under " + carried.ToString("n0") + " kg of load: softer grip");
        }

        // How heavy the body feels to a push at this point, kg: away from its middle it also turns, and gives way more easily.
        private static float MassAt(Rigidbody body, Vector3 point, Vector3 way)
        {
            Vector3 arm = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * Vector3.Cross(point - body.worldCenterOfMass, way), inertia = body.inertiaTensor;
            float gives = 1f / Mathf.Max(1e-6f, body.mass);
            for (int i = 0; i < 3; i++) if (inertia[i] > 1e-9f) gives += arm[i] * arm[i] / inertia[i];
            return 1f / gives / ToGameForce;
        }

        public void PushTank()
        {
            Rigidbody hull = Hull;
            if (hull == null) return;
            Vector3 all = Vector3.zero;
            float stops = 0f;
            jolts.Step(hull, sprocket.PartScript.Part.Id, Springs);
            foreach (Runner runner in runners)
            {
                TrackGrip.Contact contact = runner.Contact;
                if (!contact.Touching) continue;
                WheelController wheel = runner.Wheel.WheelCollider;
                Vector3 force = (runner.Forward * contact.Force.x + runner.Side * contact.Force.y + runner.Wheel.WheelCollider.HitNormal * runner.Stop) * ToGameForce;
                all += runner.Forward * contact.Force.x / 1000f + runner.Side * contact.Force.y / 1000f;
                stops += runner.Stop / 1000f;
                hull.AddForceAtPosition(force, wheel.HitPoint);
                Rigidbody under = wheel.HitCollider != null ? wheel.HitCollider.attachedRigidbody : null;
                if (under != null) under.AddForceAtPosition(-force, wheel.HitPoint);
            }
            jolts.Pushed(all, stops);
            if (reported || Grip.Length <= 0f) return;
            reported = true;
            float load = 0f;
            foreach (TrackGrip.Contact contact in Grip.Contacts) if (contact.Touching) load += contact.Load;
            TracksPlugin.Log.LogInfo("Track of sprocket #" + sprocket.PartScript.Part.Id + " is on the ground: " + Grip.Length.ToString("0.0") + " m, friction "
                + Grip.Friction.ToString("0.00") + ", carrying " + (load / 9.81f).ToString("n0") + " kg");
        }

        // The wheels stand on the track, not on the ground.
        private void RaiseWheels()
        {
            if (raised || version < 0) return;
            raised = true;
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null) continue;
                MeshCollider solid = wheel.wheel.meshCollider;
                if (solid == null) { raised = false; continue; }   // the wheel hasn't started yet
                float radius = runner.Wheel.WheelRadius + size.Thickness;
                if (Mathf.Approximately(wheel.Radius, radius)) continue;
                wheel.Radius = radius;
                if (wheel.SpringMaxLength > 0f) continue;          // has a bump stop
                // A wheel without suspension stands on its solid shape, which includes the track.
                Mesh old = solid.sharedMesh;
                solid.sharedMesh = WheelControllerUtility.CreateCylinderMesh(SolidSides, wheel.Width * 1.05f, radius);
                Object.Destroy(old);
            }
            if (raised) Separate();
        }

        // With the track under them, wheels that stand close together overlap. They don't push each other away, nor take each other or the hull for ground.
        private void Separate()
        {
            Collider[] craft = sprocket.PartScript.Aircraft.GetComponentsInChildren<Collider>(true);
            Transform body = sprocket.transform.Find(SprocketPart.ColliderName);
            Collider drum = body != null ? body.GetComponent<Collider>() : null;
            if (drum != null) foreach (Collider other in craft) if (other != drum) Physics.IgnoreCollision(drum, other);
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null) continue;
                wheel.vehicleColliders?.UnionWith(craft);
                foreach (Collider other in craft) if (other != wheel.wheel.meshCollider) Physics.IgnoreCollision(wheel.wheel.meshCollider, other);
            }
        }

        // The links as the paint tool wants them: what to draw, and which paint slot each piece of it has.
        public void AddPaintable(List<PartMaterialScript.RendererMaterialMap> maps)
        {
            shoes.AddPaintable(maps);
            connectors.AddPaintable(maps);
        }

        // All copies of one piece. In the designer each is an object of its own, which can be painted; in flight it is only a place, and the track is drawn as a whole.
        private sealed class LinkSet
        {
            public readonly List<Transform> Links = new List<Transform>();
            public readonly LinkPiece Piece;

            private readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
            private readonly List<Material> materials = new List<Material>(), original = new List<Material>();
            private readonly List<PartMaterialScript.RendererMaterialMap> paintable = new List<PartMaterialScript.RendererMaterialMap>();
            private readonly int[] paintSlots;
            private readonly Transform root;
            private readonly bool drawn;
            private int shown;

            public LinkSet(PartScript part, Transform root, string modelName, TrackSize size, bool drawn, params int[] paintSlots)
            {
                this.root = root;
                this.drawn = drawn;
                this.paintSlots = paintSlots;
                Piece = new LinkPiece(part, root, modelName, size, paintSlots);
            }

            public void Resize(TrackSize size) { Piece.Resize(size); }

            public void Show(int count)
            {
                while (Links.Count < count)
                {
                    GameObject link = new GameObject("Link") { layer = 21 };
                    link.transform.SetParent(root, false);
                    Links.Add(link.transform);
                    if (!drawn) continue;
                    link.AddComponent<PartRendererScript>().ExcludeFromPartMaterials = true;
                    link.AddComponent<MeshFilter>().sharedMesh = Piece.Mesh;
                    MeshRenderer renderer = link.AddComponent<MeshRenderer>();
                    renderer.enabled = Piece.Source.enabled;
                    renderer.probeAnchor = Piece.Source.probeAnchor;
                    renderer.SetSharedMaterials(materials);
                    link.SetActive(false);
                    renderers.Add(renderer);
                    paintable.Add(new PartMaterialScript.RendererMaterialMap(renderer, null, null, paintSlots, true, PartDragType.None, true, null, null));
                }
                if (!drawn) return;
                for (; shown > count; shown--) Links[shown - 1].gameObject.SetActive(false);
                for (; shown < count; shown++) Links[shown].gameObject.SetActive(true);
            }

            public void AddPaintable(List<PartMaterialScript.RendererMaterialMap> maps) { maps.AddRange(paintable); }

            public void CopyPaint()
            {
                Piece.Source.GetSharedMaterials(original);
                bool same = original.Count == materials.Count && (renderers.Count == 0 || renderers[0].enabled == Piece.Source.enabled);
                for (int i = 0; same && i < original.Count; i++) same = original[i] == materials[i];
                if (same) return;
                materials.Clear();
                materials.AddRange(original);
                foreach (MeshRenderer renderer in renderers)
                {
                    renderer.SetSharedMaterials(materials);
                    renderer.enabled = Piece.Source.enabled;
                }
            }
        }
    }
}
