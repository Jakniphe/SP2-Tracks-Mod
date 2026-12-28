using System.Collections.Generic;
using System.Linq;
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
        private const float RunDown = 1.5f;                       // seconds, for a return roller the track has left
        private const float LostDistance = 0.75f;                 // a wheel this far from its place has come off

        private sealed class Runner
        {
            public JWheelScript Wheel;
            public TrackPath.Sides Touch;
            public Vector2 Rest;
            public TrackGrip.Contact Contact;
            public Vector3 Forward, Side;           // along the ground, in the world
            public int Circle = -1;                 // of the path, below 0 if it isn't in it
            public bool Free;                       // the track has let go of it
            public float Borne;                     // N it has been carrying lately
            public float Grip, SideGrip, Stiffness, SideStiffness;   // the wheel's own, for when it leaves the track
            public bool Carried;
            public bool Loose;                      // no longer joined to the sprocket through the craft's parts
            public bool Beside;                     // on one axle with a chosen wheel, which shapes the track for both
            public float Stop;                      // N, the bump stop's push
            public float Wrapped;                   // 0: rolls along the track, 1: the links lie round it and turn with it
            public float Laid;                      // N, the track that lies on the ground here: the hull doesn't carry it
        }

        // A bogie's return roller. It joins the track of the bogie's wheels by itself, holds up what comes down on it and turns with it.
        private sealed class ReturnRoller
        {
            public BogieScript Bogie;
            public Vector2 Rest;
            public int Circle;                      // its place in the path, or -1 when it isn't in it
            public float Speed;                     // degrees a second
        }

        private const float BesideDistance = 0.03f;               // m
        private const float MostLoad = 8f;                        // for grip, compared with the weight on the wheel at rest
        private const int SolidSides = 32;                        // flat enough not to sink between the corners
        private const float OffRoadHold = 0.8f;                   // compared with road
        private const float ToGameForce = 0.01f;                  // the game's mass unit is 100 kg

        private readonly SprocketScript sprocket;
        private readonly TrackPath path = new TrackPath();
        private readonly List<Runner> runners = new List<Runner>();
        private readonly List<ReturnRoller> rollers = new List<ReturnRoller>();
        private float rolledAngle = float.NaN;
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

        // Where the track is pressed on something round the sprocket, or round a wheel that leans on something its suspension doesn't carry: it pulls there too.
        private sealed class Press
        {
            public GroundTouch.Shape Shape;
            public Runner Runner;                   // none for the sprocket
            public Vector3 Forward, Side, Normal, Point;
            public float Load;
            public Rigidbody Under;
            public int Run;                         // of the path, or below 0 under a wheel
            public float Give;                      // m the run can be pushed in before its slack is used up
            public readonly TrackGrip.Contact Contact = new TrackGrip.Contact();
        }

        private const float PressSettles = 0.05f;   // s, the engine's pushes flicker from step to step
        private const float MostPress = 1.5f;       // times the craft's weight
        private const float AsOnSprings = 0.8f;     // cosine: closer than this to the ground under a wheel, its load is counted already
        private readonly List<Press> presses = new List<Press>();

        private const float SpanLook = 0.5f;        // m into the track
        private const float GapLook = 0.15f;        // m out of the track
        private const float LiftedOff = 0.1f;       // m above the tight bottom run, at full scale
        private bool settled;
        private const float MostLift = 0.35f;       // m
        private const float MostTilt = 0.35f;       // of a link against a wheel, height over width
        private const float SlackUsed = 0.1f, JamSettles = 0.2f;        // s
        private const int MostSpans = 240;
        private const float PlateHalf = 0.005f, PlateSpare = 0.003f;       // m: how thick the plate is that feels the ground, and what it may find before that counts
        private const float PlateOver = 0.01f;      // m it has to find above the lines beside it to push as well
        private readonly TrackBend bend = new TrackBend();
        private readonly List<TrackBend.Place> bends = new List<TrackBend.Place>();
        private readonly List<float> runLoads = new List<float>(), runDepths = new List<float>();
        private ShoeShape shape;
        private const float Climb = 0.6f;           // of a link's length, from pin to pin
        private const float Twist = 0.06f;          // of a link against the next, height over width
        private Vector2[] lowPins = new Vector2[0], lowLifts, wasPins, wasLifts;      // the pins that look at the ground
        private Vector2?[] moved = new Vector2?[0]; // where pins went that the ground lifts
        private Vector2[] lifts = new Vector2[0];   // m that each pin's left and right end give way to the ground
        private float used;                         // m of slack that the bends take, drawn
        private readonly List<Press> spans = new List<Press>();        // places on the free runs, which push the hull up themselves
        private readonly RaycastHit[] spanHits = new RaycastHit[16];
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
            if (flying) shape = new ShoeShape(size, Shoe, sprocket.Data.Connector);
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
            return Mathf.Abs(sprocket.transform.InverseTransformPoint(Hub(wheel)).x) <= sprocket.Data.Size.HalfWidth + wheel.Wheel.TotalWidth * FlangedWheel.Scale(wheel.PartScript.Part).x / 2f;
        }

        // Of the tread as it is seen, on a wheel scaled in the craft file too.
        internal static float Radius(JWheelScript wheel) { return wheel.WheelRadius * FlangedWheel.Scale(wheel.PartScript.Part).y; }

        private Vector2 InPlane(JWheelScript wheel)
        {
            Vector3 hub = sprocket.transform.InverseTransformPoint(Hub(wheel));
            return new Vector2(hub.z, hub.y);
        }

        public bool Lowest(Transform floor, out float height)
        {
            height = float.PositiveInfinity;
            foreach (Vector2 pin in path.Pins) height = Mathf.Min(height, floor.InverseTransformPoint(root.TransformPoint(0f, pin.y, pin.x)).y - (size.Thickness - size.WheelSide));
            return path.Pins.Count > 0;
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
            settled = false;
            Grip.Contacts.Clear();
            bool flying = sprocket.LoadContext == CraftLoadContext.Flight;
            Assembly assembly = sprocket.PartScript.Aircraft.Aircraft.Assembly;
            foreach (TrackWheel chosen in sprocket.Data.Wheels)
            {
                PartScript part = assembly.GetPartById(chosen.Id)?.PartScript;
                JWheelScript wheel = part != null ? part.GetModifier<JWheelScript>() : null;
                if (wheel != null && (!flying || LinesUp(sprocket, wheel))) runners.Add(new Runner { Wheel = wheel, Touch = chosen.Touch, Rest = InPlane(wheel), Contact = new TrackGrip.Contact() });
            }
            if (flying) AddBeside(assembly);
            foreach (Runner runner in runners) Grip.Contacts.Add(runner.Contact);
            FindPresses(flying);
            raised = false;
            FindRollers();
        }

        // A wheel under the track next to a chosen one, as on the HVSS bogie, stands on the same links. It belongs to the track too, or its own tyre would grip the ground.
        private void AddBeside(Assembly assembly)
        {
            HashSet<int> taken = new HashSet<int>();
            foreach (PartData part in assembly.Parts)
            {
                SprocketData other = part.GetModifier<SprocketData>();
                if (other != null) foreach (TrackWheel wheel in other.Wheels) taken.Add(wheel.Id);
            }
            Quaternion back = Quaternion.Inverse(Quaternion.Euler(sprocket.PartScript.Part.Rotation));
            List<Runner> chosen = new List<Runner>(runners);
            string joined = "";
            foreach (PartData part in assembly.Parts)
            {
                JWheelScript wheel = part.PartScript != null ? part.PartScript.GetModifier<JWheelScript>() : null;
                if (wheel == null || taken.Contains(part.Id) || !LinesUp(sprocket, wheel)) continue;
                Runner next = chosen.Find(r => SameAxle(back * (part.Position - r.Wheel.PartScript.Part.Position)));
                if (next == null) continue;
                runners.Add(new Runner { Wheel = wheel, Touch = next.Touch, Rest = InPlane(wheel), Contact = new TrackGrip.Contact(), Beside = true });
                joined += " #" + part.Id;
            }
            if (joined != "") TracksPlugin.Log.LogInfo("Track of sprocket #" + sprocket.PartScript.Part.Id + " also carries the wheels beside its own:" + joined);
        }

        // From one wheel to the other, with X along the sprocket's axle.
        internal static bool SameAxle(Vector3 apart) { return new Vector2(apart.y, apart.z).sqrMagnitude <= BesideDistance * BesideDistance; }

        private void FindRollers()
        {
            rollers.Clear();
            foreach (Runner runner in runners)
            {
                if (runner.Wheel == null) continue;
                BogieScript bogie = BogieData.Under(runner.Wheel.PartScript.Part)?.Script;
                if (bogie == null || !bogie.Data.HasRoller || rollers.Exists(r => r.Bogie == bogie)) continue;
                if (Mathf.Abs(Vector3.Dot(sprocket.transform.right, bogie.transform.right)) < 0.95f) continue;
                Vector3 hub = sprocket.transform.InverseTransformPoint(bogie.RollerCentre);
                if (Mathf.Abs(hub.x) <= size.HalfWidth + bogie.Data.RollerHalf) rollers.Add(new ReturnRoller { Bogie = bogie, Rest = new Vector2(hub.z, hub.y) });
            }
        }

        private void AddRollers(bool flying)
        {
            if (!flying) FindRollers();         // bogies move, and their rollers come and go
            foreach (ReturnRoller roller in rollers)
            {
                roller.Circle = -1;
                if (roller.Bogie == null || roller.Bogie.PartScript.Aircraft != sprocket.PartScript.Aircraft) continue;
                Vector3 hub = sprocket.transform.InverseTransformPoint(roller.Bogie.RollerCentre);
                Vector2 centre = new Vector2(hub.z, hub.y);
                if ((centre - roller.Rest).sqrMagnitude > LostDistance * LostDistance) continue;
                roller.Circle = circles.Count;
                circles.Add(new TrackPath.Wheel { Centre = centre, Radius = roller.Bogie.Data.RollerRadius + size.WheelSide, Touch = TrackPath.Sides.Rest });
            }
        }

        // They turn at the track's speed while it lies on them, and run down by themselves when it lifts off. Angle is the sprocket's.
        private void TurnRollers(float angle)
        {
            float moved = float.IsNaN(rolledAngle) ? 0f : Mathf.DeltaAngle(rolledAngle * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * size.PinRadius, time = Time.deltaTime;
            rolledAngle = angle;
            if (time <= 0f) return;
            foreach (ReturnRoller roller in rollers)
            {
                if (roller.Bogie == null) continue;
                if (roller.Circle >= 0 && path.Carries(roller.Circle))
                    roller.Speed = moved / RollingRadius(roller.Bogie.Data.RollerRadius, size.WheelSide, path.Wraps(roller.Circle)) / time * Mathf.Sign(Vector3.Dot(sprocket.transform.right, roller.Bogie.transform.right));
                else roller.Speed *= Mathf.Exp(-time / RunDown);
                if (Mathf.Abs(roller.Speed) > 0.5f) roller.Bogie.TurnRoller(roller.Speed * time);
            }
        }

        private const float Still = 1e-4f, StillTurn = 4e-5f, Again = 0.2f;     // m, radians, and s after which the ground is felt again all the same
        private bool late;                                        // the links have yet to follow the path
        private Vector3 placedAt, placedAhead, placedUp;
        private float placedTime = float.NegativeInfinity, longer;

        // Since the links were last bent over the ground.
        private bool Moved()
        {
            return Time.time - placedTime > Again || (root.position - placedAt).sqrMagnitude > Still * Still || (root.forward - placedAhead).sqrMagnitude > StillTurn * StillTurn || (root.up - placedUp).sqrMagnitude > StillTurn * StillTurn;
        }

        private const float Beside = 2f;                          // m
        private static readonly Plane[] sides = new Plane[6];

        // In the camera's view or close beside it, now and not when the last frame was drawn.
        private bool OnScreen()
        {
            Camera camera = Camera.main;
            if (camera == null) return true;
            GeometryUtility.CalculateFrustumPlanes(camera, sides);
            Vector3 middle = root.TransformPoint(bounds.center);
            float reach = bounds.extents.magnitude + Beside;
            foreach (Plane side in sides) if (side.GetDistanceToPoint(middle) < -reach) return false;
            return true;
        }

        private Aside laying;
        private bool lay, laid, begun, inFlight;
        private float layAngle, stepTime;

        // Reads where everything is, and begins to lay the track there. Share: another processor core may do that until Update asks for it.
        public void Begin(float angle, bool share)
        {
            Cost.Path.Start();
            if (laying == null) laying = new Aside(Lay);
            laying.Finish();
            stepTime = Time.deltaTime;
            if (version != sprocket.Data.WheelsVersion) FindWheels();
            if (size != sprocket.Data.Size)
            {
                size = sprocket.Data.Size;
                shoes.Resize(size);
                connectors.Resize(size);
                drawnAngle = float.NaN;
            }
            bool flying = inFlight = sprocket.LoadContext == CraftLoadContext.Flight;
            circles.Clear();
            circles.Add(new TrackPath.Wheel { Radius = size.PinRadius });
            foreach (Runner runner in runners)
            {
                runner.Circle = -1;
                if (runner.Beside) continue;
                if (flying ? !IsOn(runner) : runner.Wheel == null || !LinesUp(sprocket, runner.Wheel)) continue;
                Vector2 centre = InPlane(runner.Wheel);
                runner.Circle = circles.Count;
                circles.Add(new TrackPath.Wheel { Centre = centre, Radius = Radius(runner.Wheel) + size.WheelSide, Touch = runner.Touch, Free = flying && runner.Free });
            }

            AddRollers(flying);
            if (flying && sprocket.Data.Slack > 0f) sway.Step(Time.deltaTime, path.Depth);
            float up = StraightUp(flying);
            float slack = Slack(flying);
            lay = laid = false;
            begun = true;
            if (Changed(angle) || Mathf.Abs(Mathf.DeltaAngle(up * Mathf.Rad2Deg, drawnUp * Mathf.Rad2Deg)) > 1f || Mathf.Abs(slack - drawnSlack) > 0.005f * slack || Mathf.Abs(sway.Pull - drawnPull) > 1e-3f)
            {
                drawnAngle = angle;
                drawn.Clear();
                drawn.AddRange(circles);
                path.Up = drawnUp = up;
                path.HangsFree = flipped;
                path.KeepSides = flying;
                // In flight the suspension moves the wheels: what the track has let go of is settled when it is laid for the first time.
                path.LetGo = flipped ? HangsOff : flying && settled ? float.PositiveInfinity : LiftedOff * size.Scale;
                path.Link = (size.Shoe + size.Connector) / 2f;
                path.Pull = drawnPull = sway.Pull;
                layAngle = angle;
                lay = true;
                laying.Begin(share);
            }
            Cost.Path.Stop();
        }

        // Only works with numbers, as it may run beside the game: nothing here may touch the scene.
        private void Lay()
        {
            if (!path.Outline(circles)) return;
            if (repeatsFor != circles.Count) usualLength = float.NaN;
            drawnSlack = Slack(inFlight);
            path.Build(drawnSlack, size.SharpestHang, layAngle, size.ToothStep, size.Shoe, size.Connector);
            // The number of links only changes with the wheels, not as they bounce.
            if (!inFlight || repeats == 0 || repeatsFor != circles.Count) repeats = path.BestCount(size.Shoe, size.Connector);
            repeatsFor = circles.Count;
            path.Lay(repeats, size.Shoe, size.Connector);
            laid = true;
        }

        public void Update(float angle)
        {
            if (!begun) Begin(angle, false);
            begun = false;
            Cost.Path.Start();
            bool flying = inFlight;
            if (lay)
            {
                laying.Finish();
                if (laid)
                {
                    settled = true;
                    foreach (Runner runner in runners) if (runner.Circle >= 0 && !flipped) runner.Free = path.HasLetGo(runner.Circle);
                    if (flying) motion.Frame(path.Pins, repeats);
                    FindWrapped();
                }
                else
                {
                    shoes.Show(0);
                    connectors.Show(0);
                    bones = new Transform[0];
                }
            }
            Cost.Path.Stop();
            late |= laid;
            // The links of a track that stands still are where they were, and those of one that is off the screen with its shadow only follow now and then.
            if ((late || flying && bones.Length > 0 && close && Hull != null && !Hull.IsSleeping() && Moved()) && (!flying || bones.Length != repeats * 2 || Time.time - placedTime > Again || nearLinks.Visible || farLinks.Visible || OnScreen()))
            {
                if (flying)
                {
                    Cost.Bend.Start();
                    Bend();
                    Cost.Bend.Stop();
                }
                Cost.Place.Start();
                Place();
                Cost.Place.Stop();
                late = false;
            }
            if (flying) used = Mathf.Lerp(longer, used, Mathf.Exp(-Time.deltaTime / SlackUsed));
            if (flying) TurnRollers(angle);
            if (nearLinks == null)
            {
                shoes.CopyPaint();
                connectors.CopyPaint();
            }
            else Draw();
        }

        // Wheels on one axle turn alike.
        private void FindWrapped()
        {
            foreach (Runner runner in runners)
            {
                if (runner.Wheel == null) continue;
                Vector2 centre = InPlane(runner.Wheel);
                int circle = 0;
                for (int i = 1; i < circles.Count; i++)
                    if (circle == 0 || (circles[i].Centre - centre).sqrMagnitude < (circles[circle].Centre - centre).sqrMagnitude) circle = i;
                if (circle > 0) runner.Wrapped = path.Wraps(circle);
            }
        }

        // The track moves as fast as its pins. Where it is straight, so does the side the wheels touch; round a wheel that side is slower.
        internal static float RollingRadius(float radius, float wheelSide, float wrapped) { return radius + wheelSide * wrapped; }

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
            if (any != null) clip.Look(sprocket.PartScript.Aircraft.transform, root, path.Pins, repeats * 2, shape.MiddleDepth, any.Wheel.WheelCollider.layerMask, Hull, Near, lifts);
            nearLinks.Detail(close, ShadowCastingMode.Off);
            farLinks.Detail(true, close ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On);
        }

        private bool IsOn(Runner runner)
        {
            return runner.Wheel != null && !runner.Loose && runner.Wheel.PartScript.Aircraft == sprocket.PartScript.Aircraft
                && (InPlane(runner.Wheel) - runner.Rest).sqrMagnitude <= LostDistance * LostDistance;
        }

        // When a wheel moves, the track gets looser or tighter at once and then settles back to the slack it was set to.
        private float Slack(bool flying)
        {
            float set = sprocket.Data.Slack, tight = path.TightLength;
            if (set <= 0f || tight <= 0f) return 0f;
            // Upside down it has let go of wheels, and all it went round them hangs.
            if (flipped && !float.IsNaN(usualLength)) return Mathf.Max(0.1f * set, set + Mathf.Max(0f, usualLength - tight) - used);
            if (!flying || float.IsNaN(usualLength)) usualLength = tight;
            else usualLength = Mathf.Lerp(tight, usualLength, Mathf.Exp(-stepTime / SettleTime));
            return Mathf.Max(0.1f * set, TrackSway.Slack(set, usualLength - tight, sway.Bounce) - used);        // the ground takes some up
        }

        private const float HangsOff = 0.02f;       // m
        private const float Flips = 0.15f;          // cosine, to each side of level
        private bool flipped;                       // the craft lies on its back, so the track hangs the other way
        private float drawnUp;

        // The craft's own up, however the sprocket was turned when it was put on, or the real one when the craft is upside down.
        private float StraightUp(bool flying)
        {
            Vector3 up = flying ? Quaternion.Inverse(Quaternion.Euler(sprocket.PartScript.Part.Rotation)) * Vector3.up : sprocket.transform.InverseTransformDirection(Vector3.up);
            if (flying)
            {
                Vector3 real = sprocket.transform.InverseTransformDirection(Vector3.up);
                float along = Vector3.Dot(real, up);
                if (along < -Flips) flipped = true;
                else if (along > Flips) flipped = false;
                if (flipped && real.y * real.y + real.z * real.z > Flips * Flips) up = real;
                else if (flipped) up = -up;
            }
            return Mathf.Atan2(up.z, up.y);
        }

        private bool Changed(float angle)
        {
            if (drawnAngle != angle || drawn.Count != circles.Count) return true;
            for (int i = 0; i < drawn.Count; i++)
                if ((drawn[i].Centre - circles[i].Centre).sqrMagnitude > 1e-9f || drawn[i].Radius != circles[i].Radius || drawn[i].Touch != circles[i].Touch) return true;
            return false;
        }

        private Vector2 Lifted(int pin)
        {
            return lifts.Length > repeats * 2 && moved[pin].HasValue ? moved[pin].Value : path.Pins[pin];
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
                Vector2 pin = Lifted(i), next = Lifted(i + 1), ahead = (next - pin).normalized;
                bounds.Encapsulate(new Vector3(0f, pin.y, pin.x));
                // A model's origin is its first pin, its Z runs to the second and its Y to the wheels.
                Vector2 origin = (pin + next) / 2f - ahead * ((i % 2 == 0 ? size.Shoe : size.Connector) / 2f);
                if (turned)
                {
                    origin = pin + next - origin;
                    ahead = -ahead;
                }
                Vector2 inwards = turned ? new Vector2(-ahead.y, ahead.x) : new Vector2(ahead.y, -ahead.x);
                Vector3 up = new Vector3(0f, inwards.y, inwards.x);
                if (lifts.Length > repeats * 2)
                {
                    Vector2 lift = (lifts[i] + lifts[i + 1]) / 2f;
                    up.x = (lift.x - lift.y) / (2f * shape.Edge);
                }
                (i % 2 == 0 ? shoes : connectors).Links[i / 2].SetLocalPositionAndRotation(new Vector3(0f, origin.y, origin.x),
                    Quaternion.LookRotation(new Vector3(0f, ahead.y, ahead.x), up));
            }
            bounds.Expand(new Vector3(size.HalfWidth * 2f, size.Scale * 0.3f, size.Scale * 0.3f));     // the guides stand 115 mm above the pins
        }

        // Every physics step: the wheels turn with the belt, and leave driving, braking and holding to the track.
        public void CarryWheels(float belt)
        {
            laying?.Finish();
            RaiseWheels();
            Record(belt);
            FeelSway(belt);
            if (sound != null) sound.Hear(bounds.center, belt, Grip.Contacts, size.LinkLength);
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null) continue;
                if (!IsOn(runner))
                {
                    LetGo(runner);
                    continue;
                }
                if (!runner.Carried)
                {
                    runner.Carried = true;
                    LostWheel.Watch(wheel);
                    TrackGround.Carry(wheel, sprocket.transform, size.HalfWidth * TrackGround.Wide);
                    if (raised && !Mathf.Approximately(wheel.Radius, Radius(runner.Wheel) + size.Thickness)) raised = false;    // it is back on the track
                }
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
                float turning = Vector3.Dot(wheel.transform.right, sprocket.transform.right * sprocket.Facing) < 0f ? -1f : 1f;
                wheel.wheel.angularVelocity = turning * belt / RollingRadius(Radius(runner.Wheel), size.WheelSide, runner.Wrapped);
            }
        }

        // The wheel rolls on its own tyre again, as fast as it moves over the ground.
        private void LetGo(Runner runner)
        {
            if (!runner.Carried) return;
            runner.Carried = false;
            runner.Contact.Touching = false;
            WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
            if (wheel == null) return;
            TrackGround.Drop(wheel);
            runner.Wheel.SuppressSteering = false;
            wheel.LongitudinalFrictionGrip = runner.Grip;
            wheel.LateralFrictionGrip = runner.SideGrip;
            wheel.LongitudinalFrictionStiffness = runner.Stiffness;
            wheel.LateralFrictionStiffness = runner.SideStiffness;
            Resize(runner, Radius(runner.Wheel));
            wheel.wheel.angularVelocity = wheel.enabled && wheel.IsGrounded ? wheel.LongitudinalSpeed / Radius(runner.Wheel) : 0f;
            TracksPlugin.Log.LogInfo("Wheel #" + runner.Wheel.PartScript.Part.Id + " is off the track of sprocket #" + sprocket.PartScript.Part.Id);
        }

        // The sprocket is destroyed or switched off.
        public void LetGo()
        {
            foreach (Runner runner in runners) LetGo(runner);
            foreach (Runner runner in runners) runner.Contact.Touching = false;
            foreach (Press press in presses.Concat(spans)) press.Contact.Touching = false;
            Grip.Length = 0f;
            raised = false;
            if (sprocket.PartScript.Aircraft != null) TankWeight.Lies(sprocket.PartScript.Aircraft, this, 0f);
        }

        // After parts broke off: a track only drives and holds wheels on the same piece of the craft as its sprocket.
        public void FindLoose()
        {
            List<PartData> joined = new List<PartData>();
            PartGraph.GetConnectedParts(sprocket.PartScript.Part, false, joined);
            HashSet<PartData> parts = new HashSet<PartData>(joined);
            foreach (Runner runner in runners)
            {
                runner.Loose = runner.Wheel == null || !runner.Wheel.isActiveAndEnabled || !parts.Contains(runner.Wheel.PartScript.Part);
                if (runner.Loose) LetGo(runner);
            }
            rollers.RemoveAll(r => r.Bogie == null || !r.Bogie.isActiveAndEnabled || !parts.Contains(r.Bogie.PartScript.Part));
        }

        private void FeelSway(float belt)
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
            sway.Feel(push * sprocket.Facing, load, lastSpeed.HasValue ? Vector3.Dot(speed - lastSpeed.Value, up) : 0f, Time.fixedDeltaTime);
            lastSpeed = speed;
            if (swayLogged >= 60 || Time.time < swayLog + 2f || Mathf.Abs(belt) < 0.3f) return;
            swayLog = Time.time;
            swayLogged++;
            TracksPlugin.Log.LogInfo("Slack of sprocket #" + sprocket.PartScript.Part.Id + " at " + belt.ToString("n1") + " m/s: track pushes " + (push / 1000f).ToString("n1") + " kN with " + (load / 1000f).ToString("n0") + " kN on it, pull "
                + sway.Pull.ToString("n2") + ", bounce " + sway.Bounce.ToString("n2") + ", deepest " + (path.Depth * 100f).ToString("n0") + " cm, side " + sprocket.Side.ToString("n0"));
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
        public bool Moving(out float speed, out float turning, out float offset)
        {
            speed = turning = offset = 0f;
            if (Grip.Length <= 0f) return false;
            Rigidbody body = Hull;
            Runner on = runners.Find(r => r.Contact.Touching);
            Press leans = on == null ? presses.Concat(spans).FirstOrDefault(p => p.Contact.Touching) : null;
            if (body == null || on == null && leans == null) return false;
            Vector3 forward = on != null ? on.Forward : leans.Forward;
            Vector3 right = sprocket.transform.right * sprocket.Facing, up = Vector3.Cross(forward, right);
            speed = Vector3.Dot(body.linearVelocity, forward);
            turning = Vector3.Dot(body.angularVelocity, up) * sprocket.Side * Mathf.Sign(speed);
            offset = Mathf.Abs(Vector3.Dot(sprocket.transform.position - body.worldCenterOfMass, right));
            return true;
        }

        private void FindPresses(bool flying)
        {
            presses.Clear();
            spans.Clear();
            if (!flying) return;
            Transform drum = sprocket.transform.Find(SprocketPart.ColliderName);
            if (drum != null && runners.Count > 0) presses.Add(new Press { Shape = new GroundTouch.Shape { Solid = drum.GetComponent<Collider>() } });
            foreach (Runner runner in runners) presses.Add(new Press { Shape = new GroundTouch.Shape(), Runner = runner });
            foreach (Press press in presses) Grip.Contacts.Add(press.Contact);
        }

        // Returns the weight that rests on them, N.
        private float FeelPresses(Vector3 right, Rigidbody hull, ref float carried, ref float answers, ref float first, ref float last)
        {
            float rests = 0f, most = MostPress * 9.81f * 100f * sprocket.PartScript.Aircraft.CenterOfMass.LoadedMass;
            foreach (Press press in presses)
            {
                press.Contact.Touching = false;
                WheelController wheel = press.Runner != null && press.Runner.Wheel != null ? press.Runner.Wheel.WheelCollider : null;
                if (press.Runner != null)
                {
                    press.Shape.Solid = wheel != null && IsOn(press.Runner) ? wheel.wheel.meshCollider : null;
                    if (press.Shape.Solid == null) { press.Load = 0f; continue; }
                }
                if (hull == null || press.Shape.Solid == null) continue;
                GroundTouch.Listen(press.Shape);
                bool pressed = press.Shape.Pressed(out Vector3 normal, out float load);
                if (pressed && press.Runner != null && press.Runner.Contact.Touching && Vector3.Dot(normal, wheel.HitNormal) > AsOnSprings) pressed = false;
                if (!pressed)
                {
                    press.Load = 0f;
                    continue;
                }
                press.Load += (Mathf.Min(load, most) - press.Load) * (1f - Mathf.Exp(-Time.fixedDeltaTime / PressSettles));
                press.Under = press.Shape.Under;
                Feel(press, normal, press.Shape.Point, right, hull);
            }
            FeelSpans(right, hull);
            for (int i = 0; i < presses.Count + spans.Count; i++)
            {
                Press press = i < presses.Count ? presses[i] : spans[i - presses.Count];
                if (!press.Contact.Touching) continue;
                carried += press.Load / 9.81f;
                answers = Mathf.Min(answers, MassAt(hull, press.Point, press.Forward), MassAt(hull, press.Point, press.Side));
                rests += press.Load * Mathf.Max(0f, press.Normal.y);
                float place = sprocket.transform.InverseTransformPoint(press.Point).z;
                first = Mathf.Min(first, place);
                last = Mathf.Max(last, place);
            }
            return rests;
        }

        private void Feel(Press press, Vector3 normal, Vector3 point, Vector3 right, Rigidbody hull)
        {
            Vector3 forward = Vector3.Cross(right, normal);
            if (forward.sqrMagnitude < 0.01f) return;
            press.Normal = normal;
            press.Point = point;
            press.Forward = forward.normalized;
            press.Side = Vector3.Cross(normal, press.Forward);
            Vector3 speed = hull.GetPointVelocity(point) - (press.Under != null ? press.Under.GetPointVelocity(point) : Vector3.zero);
            Runner near = runners.Find(r => r.Contact.Touching);
            press.Contact.Touching = true;
            press.Contact.Load = press.Load;
            press.Contact.Speed = new Vector2(Vector3.Dot(speed, press.Forward), Vector3.Dot(speed, press.Side));
            press.Contact.Slope = press.Forward.y / Mathf.Max(0.2f, normal.y);
            press.Contact.Hold = near != null ? near.Contact.Hold : OffRoadHold;
        }

        // The nearest ground from the inside of the track to its outer face.
        private bool FindGround(Vector3 face, Vector3 inwards, float inside, LayerMask ground, out RaycastHit hit)
        {
            Transform craft = sprocket.PartScript.Aircraft.transform;
            int found = Physics.RaycastNonAlloc(face + inwards * inside, -inwards, spanHits, inside + GapLook, ground, QueryTriggerInteraction.Ignore), best = -1;
            for (int h = 0; h < found; h++)
            {
                if (spanHits[h].distance <= 0f || best >= 0 && spanHits[h].distance >= spanHits[best].distance || spanHits[h].collider.transform.IsChildOf(craft)) continue;
                best = h;
            }
            hit = best >= 0 ? spanHits[best] : default;
            return best >= 0;
        }

        // How deep the ground is in the links at one side (-1 or 1) or in the middle (0), m; below 0 for a gap.
        private float DeepAt(Vector2 pin, Vector3 inwards, int side, LayerMask ground, out RaycastHit hit)
        {
            Vector3 face = root.TransformPoint(new Vector3(side * shape.Edge, pin.y, pin.x)) - inwards * (side == 0 ? shape.MiddleDepth : shape.EdgeDepth);
            float deep = FindGround(face, inwards, Look, ground, out hit) ? Look - hit.distance : -GapLook;
            if (side == 0 || !shape.Stepped) return deep;
            face = root.TransformPoint(new Vector3(side * shape.Rim, pin.y, pin.x)) - inwards * shape.RimDepth;
            if (!FindGround(face, inwards, Look, ground, out RaycastHit rim) || Look - rim.distance <= deep) return deep;
            hit = rim;
            return Look - rim.distance;
        }

        // The highest ground anywhere under a piece of track, felt with a plate as wide as the links. Gives how deep that is in the links, m, and where: -1 to 1 across, and m along the track.
        private bool Highest(Vector2 at, Vector2 ahead, float half, LayerMask ground, out float deep, out float across, out float along, out RaycastHit hit)
        {
            deep = across = along = 0f;
            hit = default;
            Vector3 forward = root.TransformDirection(new Vector3(0f, ahead.y, ahead.x)), inwards = root.TransformDirection(new Vector3(0f, -ahead.x, ahead.y));
            Vector3 face = root.TransformPoint(new Vector3(0f, at.y, at.x)) - inwards * shape.MiddleDepth;
            Transform craft = sprocket.PartScript.Aircraft.transform;
            int found = Physics.BoxCastNonAlloc(face + inwards * (Look + PlateHalf), new Vector3(shape.Edge, PlateHalf, half), -inwards, spanHits, Quaternion.LookRotation(forward, inwards), Look, ground, QueryTriggerInteraction.Ignore), best = -1;
            for (int h = 0; h < found; h++)
            {
                if (spanHits[h].distance <= 0f || best >= 0 && spanHits[h].distance >= spanHits[best].distance || spanHits[h].collider.transform.IsChildOf(craft)) continue;
                best = h;
            }
            if (best < 0) return false;
            hit = spanHits[best];
            Vector3 from = hit.point - face;
            across = Mathf.Clamp(Vector3.Dot(from, root.right) / shape.Edge, -1f, 1f);
            along = Mathf.Clamp(Vector3.Dot(from, forward), -half, half);
            deep = Look - hit.distance + (Mathf.Abs(across) > 0.5f ? Mathf.Min(0f, shape.EdgeDepth - shape.MiddleDepth) : 0f) - PlateSpare;
            return deep > 0f;
        }

        private float Look => SpanLook * Mathf.Max(1f, size.Scale);

        private LayerMask? Ground
        {
            get
            {
                Runner any = runners.Find(r => r.Wheel != null && r.Wheel.WheelCollider != null);
                return any != null ? any.Wheel.WheelCollider.layerMask : (LayerMask?)null;
            }
        }

        // Looks for ground that comes up through the track, under both edges and the middle of its links. Under a wheel only the edges count: the wheel feels the middle itself.
        private void FeelSpans(Vector3 right, Rigidbody hull)
        {
            foreach (Press span in spans) { span.Contact.Touching = false; span.Load = 0f; }
            LayerMask? ground = Ground;
            float jam = 0f;
            if (hull != null && ground != null && path.TightLength > 0f)
            {
                float half = sprocket.PartScript.Aircraft.CenterOfMass.LoadedMass * 50f;
                int at = 0, touching = 0;
                bool level = Level(ground.Value);
                bool sprung = runners.Exists(r => r.Contact.Touching && r.Wheel.WheelCollider.SpringMaxLength > 0f);
                for (int i = 0; i < path.Runs; i++)
                {
                    path.FreeRun(i, out Vector2 from, out Vector2 to);
                    Vector2 ahead = (to - from).normalized;
                    float length = (to - from).magnitude, give = TrackSpan.Give(sprocket.Data.Slack, length);
                    int places = TrackSpan.Places(length);
                    if (places == 0) continue;
                    Vector2 inwards = new Vector2(ahead.y, -ahead.x);
                    if (sprocket.transform.TransformDirection(new Vector3(0f, inwards.y, inwards.x)).y < 0.3f) continue;        // the top run
                    bool clear = level && Lines(ahead) || Clear((from + to) / 2f, ahead, length / 2f, ground.Value);
                    int before = touching;
                    if (clear && !Proves())
                    {
                        for (int n = 0; n < places * 3; n++) Keep(ref at);
                        continue;
                    }
                    for (int n = 0; n < places; n++)
                    {
                        Vector2 here = Vector2.Lerp(from, to, (n + 0.5f) / places);
                        float lines = 0f;
                        for (int side = -1; side <= 1; side++) touching += FeelPlace(ref at, ref lines, here, new Vector2(ahead.y, -ahead.x), side, i, give, ground.Value, right, hull);
                        touching += FeelBetween(ref at, lines, here, ahead, length / places / 2f, 0f, i, give, ground.Value, right, hull);
                    }
                    if (clear && touching > before) TracksPlugin.Log.LogInfo("MISSED: ground pushes run " + i + " of sprocket #" + sprocket.PartScript.Part.Id + " in " + (touching - before) + " places where the plate found none");
                }
                Vector3 down = sprocket.transform.InverseTransformDirection(Vector3.down);
                for (int i = 1; i < drawn.Count; i++)
                {
                    if (drawn[i].Touch == TrackPath.Sides.Rest || !path.Lies(i, Mathf.Atan2(down.z, down.y), out float angle)) continue;
                    Vector2 here = drawn[i].Centre + TrackPath.Out(angle) * drawn[i].Radius, inside = -TrackPath.Out(angle);
                    float lines = 0f;
                    if (sprocket.transform.TransformDirection(new Vector3(0f, inside.y, inside.x)).y < 0.3f) continue;
                    if (level && Lines(new Vector2(-inside.y, inside.x)) && Covered(here) || Clear(here, new Vector2(-inside.y, inside.x), (size.Shoe + size.Connector) / 4f, ground.Value))
                    {
                        for (int n = 0; n < 2; n++) Keep(ref at);
                        continue;
                    }
                    for (int side = -1; side <= 1; side += 2) touching += FeelPlace(ref at, ref lines, here, inside, side, -1, 0f, ground.Value, right, hull);
                    // A sprung wheel feels the ground under the middle of the track itself.
                    touching += FeelBetween(ref at, lines, here, new Vector2(-inside.y, inside.x), (size.Shoe + size.Connector) / 4f, sprung ? TrackGround.Wide : 0f, -1, 0f, ground.Value, right, hull);
                }
                float hardness = sprung ? TrackSpan.OnSprings : 1f;
                runLoads.Clear();
                runDepths.Clear();
                for (int i = 0; i < path.Runs; i++) { runLoads.Add(0f); runDepths.Add(0f); }
                foreach (Press press in spans)
                {
                    if (!press.Contact.Touching) continue;
                    Vector3 speed = hull.GetPointVelocity(press.Point) - (press.Under != null ? press.Under.GetPointVelocity(press.Point) : Vector3.zero);
                    float firmness = TrackGrip.FirmnessFor(MassAt(hull, press.Point, press.Normal), half), deep = press.Load;
                    press.Contact.Load = press.Load = TrackSpan.Force(deep, -Vector3.Dot(speed, press.Normal), half, touching, Time.fixedDeltaTime, firmness, press.Give, hardness);
                    if (press.Run < 0) continue;
                    runLoads[press.Run] += press.Load;
                    runDepths[press.Run] = Mathf.Max(runDepths[press.Run], deep);
                }
                for (int i = 0; i < path.Runs; i++)
                {
                    if (runLoads[i] <= 0f) continue;
                    path.FreeRun(i, out Vector2 from, out Vector2 to);
                    jam = Mathf.Max(jam, TrackSpan.Jam(TrackSpan.Pull(runLoads[i], (to - from).magnitude, runDepths[i], half)));
                }
            }
            LogPressed(hull, ground);
            Grip.Jam += (jam - Grip.Jam) * (1f - Mathf.Exp(-Time.fixedDeltaTime / JamSettles));
        }

        private float pressedAt;
        private int pressedLogged;

        // Ground that is deep in the track or inside the circle it takes round the sprocket, for the log.
        private void LogPressed(Rigidbody hull, LayerMask? ground)
        {
            if (hull == null || ground == null || pressedLogged >= 40 || Time.time < pressedAt + 1f) return;
            pressedAt = Time.time;
            float deepest = 0f, load = 0f;
            int places = 0;
            string on = "";
            foreach (Press press in spans)
            {
                if (!press.Contact.Touching) continue;
                places++;
                load += press.Load;
            }
            foreach (float deep in runDepths) deepest = Mathf.Max(deepest, deep);
            float outer = size.PinRadius + size.Thickness - size.WheelSide, near = 0f;
            foreach (Collider other in Physics.OverlapSphere(sprocket.transform.position, outer, ground.Value, QueryTriggerInteraction.Ignore))
            {
                if (other.transform.IsChildOf(sprocket.PartScript.Aircraft.transform)) continue;
                on += " " + other.name;
                if (!(other is MeshCollider) || ((MeshCollider)other).convex) near = Mathf.Max(near, outer - (other.ClosestPoint(sprocket.transform.position) - sprocket.transform.position).magnitude);
            }
            if (deepest < 0.08f && on == "") return;
            pressedLogged++;
            TracksPlugin.Log.LogInfo("PRESSED track of sprocket #" + sprocket.PartScript.Part.Id + ": ground up to " + (deepest * 100f).ToString("n0") + " cm in its runs, " + places + " places carry " + (load / 1000f).ToString("n0") + " kN of " +
                (sprocket.PartScript.Aircraft.CenterOfMass.LoadedMass * 0.981f).ToString("n0") + "; round the sprocket:" + (on == "" ? " nothing" : on + " " + (near * 100f).ToString("n0") + " cm"));
        }

        // Returns 1 if the ground pushes there.
        private int FeelPlace(ref int at, ref float lines, Vector2 pin, Vector2 inside, int side, int run, float give, LayerMask ground, Vector3 right, Rigidbody hull)
        {
            Vector3 inwards = sprocket.transform.TransformDirection(new Vector3(0f, inside.y, inside.x));
            if (inwards.y < 0.3f) return 0;         // the top run
            float deep = DeepAt(pin, inwards, side, ground, out RaycastHit hit);
            lines = Mathf.Max(lines, deep);
            return PushAt(ref at, deep, hit, inwards, run, give, right, hull);
        }

        // Ground that comes up between the lines, such as a corner.
        private int FeelBetween(ref int at, float lines, Vector2 pin, Vector2 ahead, float half, float outside, int run, float give, LayerMask ground, Vector3 right, Rigidbody hull)
        {
            Vector3 inwards = sprocket.transform.TransformDirection(new Vector3(0f, -ahead.x, ahead.y));
            if (inwards.y < 0.3f || !Highest(pin, ahead, half, ground, out float deep, out float across, out _, out RaycastHit hit)) return 0;
            return deep > lines + PlateOver && Mathf.Abs(across) >= outside ? PushAt(ref at, deep, hit, inwards, run, give, right, hull) : 0;
        }

        // Every place has its own, also while nothing touches it: it remembers how far the track is sheared there.
        private bool Keep(ref int at)
        {
            if (at >= MostSpans) return false;
            if (at == spans.Count)
            {
                spans.Add(new Press());
                Grip.Contacts.Add(spans[at].Contact);
            }
            at++;
            return true;
        }

        private const float ProvesEvery = 2f;       // s
        private float provedAt;

        // Now and then a clear run is looked at place by place all the same, for the log.
        private bool Proves()
        {
            if (Time.fixedTime < provedAt + ProvesEvery) return false;
            if (Random.value > 0.2f) return false;      // not always the first run
            provedAt = Time.fixedTime;
            return true;
        }

        private const float ClearSide = 0.005f, ClearUnder = 0.002f;       // m
        private readonly RaycastHit[] clearHits = new RaycastHit[32];

        private const float AsLevel = 0.9995f;      // cosine
        private Vector2 bottom;                     // the way the lower side runs

        private float bottomFirst, bottomLast, bottomHigh;

        // Whether a wheel's lowest place lies in that line too.
        private bool Covered(Vector2 at)
        {
            float along = Vector2.Dot(at, bottom), link = (size.Shoe + size.Connector) / 4f;
            return along - link >= bottomFirst && along + link <= bottomLast && at.x * bottom.y - at.y * bottom.x <= bottomHigh;
        }

        private bool Lines(Vector2 ahead) { return Vector2.Dot(ahead, bottom) > AsLevel; }

        // Whether nothing comes up under all the runs and wheels that lie in one line along the bottom.
        private bool Level(LayerMask ground)
        {
            Vector2 down = -TrackPath.Out(path.Up), all = Vector2.zero;
            for (int i = 0; i < path.Runs; i++)
            {
                path.FreeRun(i, out Vector2 from, out Vector2 to);
                Vector2 run = to - from;
                if (Vector2.Dot(new Vector2(-run.y, run.x), down) > 0.97f * run.magnitude) all += run;
            }
            if (all.sqrMagnitude < 0.01f) return false;
            bottom = all.normalized;
            Vector2 inside = new Vector2(bottom.y, -bottom.x);
            if (sprocket.transform.TransformDirection(new Vector3(0f, inside.y, inside.x)).y < 0.3f) return false;
            float first = float.MaxValue, last = float.MinValue, low = float.MaxValue, high = float.MinValue, link = (size.Shoe + size.Connector) / 4f;
            void Add(Vector2 point, float half)
            {
                float along = Vector2.Dot(point, bottom), up = Vector2.Dot(point, inside);
                first = Mathf.Min(first, along - half);
                last = Mathf.Max(last, along + half);
                low = Mathf.Min(low, up - half * Askew);
                high = Mathf.Max(high, up + half * Askew);
            }
            for (int i = 0; i < path.Runs; i++)
            {
                path.FreeRun(i, out Vector2 from, out Vector2 to);
                if (!Lines((to - from).normalized)) continue;
                Add(from, 0f);
                Add(to, 0f);
            }
            for (int i = 1; i < drawn.Count; i++) if (Vector2.Dot(drawn[i].Centre, inside) - drawn[i].Radius <= low + 0.05f) Add(drawn[i].Centre - inside * drawn[i].Radius, link + drawn[i].Radius * Askew);
            bottomFirst = first;
            bottomLast = last;
            bottomHigh = high + 0.001f;
            if (last <= first || high - low > TrackSpan.Free) return false;     // the plate would lie on level ground
            return Clear(bottom * ((first + last) / 2f) + inside * ((low + high) / 2f), bottom, (last - first) / 2f + Look * Askew, ground, (high - low) / 2f);
        }

        private const float Askew = 0.032f;         // the sine that goes with AsLevel

        // Whether nothing under a piece of track comes up far enough to push it: one plate over all the places that are looked at one by one otherwise.
        private bool Clear(Vector2 at, Vector2 ahead, float half, LayerMask ground, float uneven = 0f)
        {
            float side = shape.Edge, high = Mathf.Min(shape.EdgeDepth, shape.MiddleDepth), low = Mathf.Max(shape.EdgeDepth, shape.MiddleDepth);
            if (shape.Stepped)
            {
                side = Mathf.Max(side, shape.Rim);
                high = Mathf.Min(high, shape.RimDepth);
                low = Mathf.Max(low, shape.RimDepth);
            }
            Vector3 forward = root.TransformDirection(new Vector3(0f, ahead.y, ahead.x)), inwards = root.TransformDirection(new Vector3(0f, -ahead.x, ahead.y));
            Vector3 start = root.TransformPoint(new Vector3(0f, at.y, at.x)) + inwards * (Look - high + PlateHalf + uneven);
            int found = Physics.BoxCastNonAlloc(start, new Vector3(side + ClearSide, PlateHalf, half + ClearSide), -inwards, clearHits, Quaternion.LookRotation(forward, inwards), Look - high + low - TrackSpan.Free + ClearUnder + 2f * uneven, ground, QueryTriggerInteraction.Ignore);
            if (found == clearHits.Length) return false;
            Transform craft = sprocket.PartScript.Aircraft.transform;
            for (int h = 0; h < found; h++) if (!clearHits[h].collider.transform.IsChildOf(craft)) return false;
            return true;
        }

        private int PushAt(ref int at, float deep, RaycastHit hit, Vector3 inwards, int run, float give, Vector3 right, Rigidbody hull)
        {
            if (!Keep(ref at)) return 0;
            Press press = spans[at - 1];
            if (deep <= TrackSpan.Free || Vector3.Dot(hit.normal, inwards) < 0.3f) return 0;
            press.Under = hit.collider.attachedRigidbody;
            press.Load = deep;
            press.Run = run;
            press.Give = give;
            Feel(press, hit.normal, hit.point, right, hull);
            return press.Contact.Touching ? 1 : 0;
        }

        // Where the drawn track gives way to the ground. Only near the camera, every frame: looks under the links and works out how each pin rises and tilts.
        private void Bend()
        {
            if (lifts.Length != repeats * 2 + 1) lifts = new Vector2[repeats * 2 + 1];
            System.Array.Clear(lifts, 0, lifts.Length);
            if (moved.Length != lifts.Length) moved = new Vector2?[lifts.Length];
            System.Array.Clear(moved, 0, moved.Length);
            LayerMask? ground = Ground;
            longer = 0f;
            placedAt = root.position;
            placedAhead = root.forward;
            placedUp = root.up;
            placedTime = Time.time;
            upwards = root.InverseTransformDirection(Vector3.up);
            int pins = repeats * 2;
            if (close && ground != null && pins > 2)
            {
                // The lower part of the track starts after a pin that doesn't look down.
                int start = -1;
                for (int i = 0; i < pins && start < 0; i++) if (!LooksDown(i) && LooksDown((i + 1) % pins)) start = (i + 1) % pins;
                int count = 0, step = (size.Shoe + size.Connector) / 2f < 0.1f ? 2 : 1;
                if (start >= 0) start = Lead(start, step, pins);
                for (int n = 0; start >= 0 && n < pins && LooksDown((start + n) % pins); n += step) count = LookUnder((start + n) % pins, n * path.Length / pins, count, ground.Value);
                longer = bend.Solve(bends, count, MostLift * Mathf.Max(1f, size.Scale), shape.Edge * MostTilt);
                int low = count > 1 ? (count - 1) * step + 1 : 0;
                if (lowPins.Length < low) { lowPins = new Vector2[low]; lowLifts = new Vector2[low]; wasPins = new Vector2[low]; wasLifts = new Vector2[low]; }
                bool any = false;
                for (int n = 0; n < low; n++)
                {
                    TrackBend.Place a = bends[n / step], b = bends[Mathf.Min(count - 1, n / step + 1)];
                    float part = n % step / (float)step;
                    lowLifts[n] = new Vector2(Mathf.Lerp(a.LiftLeft, b.LiftLeft, part), Mathf.Lerp(a.LiftRight, b.LiftRight, part));
                    any |= lowLifts[n] != Vector2.zero;
                }
                if (any)
                {
                    TrackBend.Spread(lowLifts, low, shape.Edge * Twist / step, Climb * (size.Shoe + size.Connector) / 2f, n => bends[Mathf.Min(count - 1, n / step)].Held);
                    for (int n = 0; n < low; n++) lowPins[n] = path.Pins[(start + n) % pins] + Inside((start + n) % pins) * ((lowLifts[n].x + lowLifts[n].y) / 2f);
                    TrackBend.Even(lowPins, lowLifts, low, wasPins, wasLifts);
                    for (int n = 0; n < low; n++)
                    {
                        lifts[(start + n) % pins] = lowLifts[n];
                        moved[(start + n) % pins] = lowPins[n];
                    }
                }
                moved[pins] = moved[0];
                lifts[pins] = lifts[0];
                LogCrumpled(start, low, step);
            }
        }

        private float crumpledAt = float.NegativeInfinity, foldedAt = float.NegativeInfinity;
        private int crumpledLogged;

        private const float Folds = 7f;             // degrees from one link to the next, the wrong way

        // For the log: links under the wheels that fold in towards them, with what the path, the ground and the springs have to do with it.
        private void LogCrumpled(int start, int low, int step)
        {
            if (crumpledLogged >= 30 || Time.time < crumpledAt + 2f || Time.time < foldedAt + 0.25f) return;
            foldedAt = Time.time;
            int pins = repeats * 2, worst = -1;
            float most = Folds;
            for (int n = 2; n < low - 2; n++)
            {
                float fold = Fold(n, true);
                if (fold <= most) continue;
                most = fold;
                worst = n;
            }
            if (worst < 0) return;
            crumpledAt = Time.time;
            crumpledLogged++;
            string near = "", under = "";
            for (int n = Mathf.Max(0, worst - 4); n <= Mathf.Min(low - 1, worst + 4); n++)
            {
                TrackBend.Place place = bends[n / step];
                Vector2 pin = path.Pins[(start + n) % pins], lift = lifts[(start + n) % pins];
                near += " [" + (pin.x * 100f).ToString("0") + " " + (pin.y * 100f).ToString("0.0") + " up " + ((lift.x + lift.y) * 50f).ToString("0.0") + " ground " + (place.Middle * 100f).ToString("0.0") + "/" + (place.Peak < -1f ? "-" : (place.Peak * 100f).ToString("0.0")) + (place.Held ? " wheel" : "") + "]";
            }
            foreach (Runner runner in runners)
            {
                if (runner.Circle < 0 || runner.Circle >= drawn.Count) continue;
                TrackPath.Wheel circle = drawn[runner.Circle];
                under += " #" + runner.Wheel.PartScript.Part.Id + " " + (circle.Centre.x * 100f).ToString("0") + " " + ((circle.Centre.y - circle.Radius) * 100f).ToString("0.0") + (path.HasLetGo(runner.Circle) ? " let go" : path.Carries(runner.Circle) ? "" : " not on it");
            }
            TracksPlugin.Log.LogInfo("CRUMPLED track of sprocket #" + sprocket.PartScript.Part.Id + ": folds " + most.ToString("0") + " degrees, " + Fold(worst, false).ToString("0") + " of them by its path; pins, cm:" + near + "; wheels' lower sides, cm:" + under + "; " + Springs());

            float Fold(int n, bool lifted)
            {
                Vector2 a = At(n - 1, lifted), at = At(n, lifted), c = At(n + 1, lifted), inside = Inside((start + n) % pins);
                return Vector2.Dot((a + c) / 2f - at, inside) < 0f ? Vector2.Angle(at - a, c - at) : 0f;
            }
            Vector2 At(int n, bool lifted) { int pin = (start + n) % pins; return lifted && moved[pin].HasValue ? moved[pin].Value : path.Pins[pin]; }
        }

        // Of small links every second pin feels the ground, and always the same ones as the track moves: a tooth further on, a pin's number changes by two.
        internal static int Lead(int start, int step, int pins) { return step == 2 && start % 2 == 1 ? (start + 1) % pins : start; }

        private Vector2 Inside(int pin)
        {
            int pins = repeats * 2;
            Vector2 ahead = (path.Pins[pin + 1] - path.Pins[(pin + pins - 1) % pins]).normalized;
            return new Vector2(ahead.y, -ahead.x);
        }

        private Vector3 upwards;                                  // the real way up, seen from the track

        private bool LooksDown(int pin)
        {
            Vector2 inside = Inside(pin);
            return inside.y * upwards.y + inside.x * upwards.z > 0.3f;
        }

        private int LookUnder(int pin, float along, int count, LayerMask ground)
        {
            if (count == bends.Count) bends.Add(new TrackBend.Place());
            TrackBend.Place place = bends[count];
            Vector2 at = path.Pins[pin], inside = Inside(pin);
            Vector3 inwards = root.TransformDirection(new Vector3(0f, inside.y, inside.x));
            place.Along = along;
            place.Held = false;
            float link = (size.Shoe + size.Connector) / 2f;
            foreach (TrackPath.Wheel circle in drawn)
                if (circle.Touch != TrackPath.Sides.Rest && (at - circle.Centre).magnitude < Mathf.Sqrt(circle.Radius * circle.Radius + link * link / 4f) + 0.01f * size.Scale) place.Held = true;
            place.Left = DeepAt(at, inwards, -1, ground, out _);
            place.Middle = DeepAt(at, inwards, 0, ground, out _);
            place.Right = DeepAt(at, inwards, 1, ground, out _);
            int pins = repeats * 2;
            Vector2 next = (path.Pins[pin + 1] - at).normalized, last = (at - path.Pins[(pin + pins - 1) % pins]).normalized;
            float half = (link < 0.1f ? 2f : 1f) * link / 2f;
            place.Peak = float.MinValue;
            // Where the track bends, one plate would cut across the corner and reach into level ground: each link gets its own.
            if (Vector2.Dot(next, last) > Straight) LookFor(place, at, (next + last).normalized, half, 0f, ground);
            else
            {
                LookFor(place, at - last * (half / 2f), last, half / 2f, -half / 2f, ground);
                LookFor(place, at + next * (half / 2f), next, half / 2f, half / 2f, ground);
            }
            return count + 1;
        }

        private const float Straight = 0.99985f;    // cosine, 1 degree

        // Keeps the highest ground under this plate, if it is higher than what the place already has. Off is where the plate's middle is along the track.
        private void LookFor(TrackBend.Place place, Vector2 at, Vector2 ahead, float half, float off, LayerMask ground)
        {
            if (!Highest(at, ahead, half, ground, out float peak, out float across, out float further, out _) || peak <= place.Peak) return;
            place.Peak = peak;
            place.PeakSide = across;
            place.PeakAhead = off + further;
        }

        // What holds a track that is driven and doesn't move, for the log.
        public string Held()
        {
            int wheels = 0, round = 0;
            float load = 0f;
            foreach (Runner runner in runners) if (runner.Contact.Touching) { wheels++; load += runner.Contact.Load; }
            foreach (Press press in presses.Concat(spans)) if (press.Contact.Touching) { round++; load += press.Contact.Load; }
            string drags = GroundTouch.Dragging(Hull);
            return wheels + " of " + runners.Count + " wheels on the ground, " + round + " other places, carrying " + (load / 9.81f).ToString("n0") + " kg of " + (sprocket.PartScript.Aircraft.CenterOfMass.LoadedMass * 100f).ToString("n0") +
                " kg, can push " + (Grip.Most / 1000f).ToString("n0") + " kN, rolling takes " + (Grip.Rolling / 1000f).ToString("n1") + " kN, slope takes " + (Grip.Uphill / 1000f).ToString("n0") + " kN, the ground pulls the track tight with " + (Grip.Jam / TrackSpan.Jam(1f) / 1000f).ToString("n0") + " kN; parts dragging:" + (drags == "" ? " none" : drags);
        }

        // Reads what is under each wheel. Side is +1 when the sprocket's X points to the craft's right.
        public void FeelGround()
        {
            Vector3 right = sprocket.transform.right * sprocket.Facing;
            Rigidbody hull = Hull;
            float first = float.MaxValue, last = float.MinValue, carried = 0f, answers = float.MaxValue;
            foreach (Runner runner in runners)
            {
                TrackGrip.Contact contact = runner.Contact;
                contact.Touching = false;
                runner.Stop = runner.Laid = 0f;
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
                contact.Slope = runner.Forward.y / Mathf.Max(0.2f, normal.y);
                contact.Hold = runner.Wheel.IsOffroad ? OffRoadHold : 1f;
                contact.Load = wheel.SpringMaxLength > 0f ? wheel.Load : TankWeight.OnRigidWheel(runner.Wheel) * Mathf.Max(0f, normal.y);
                if (wheel.SpringMaxLength > 0f)
                {
                    float rest = TankWeight.AtRest(runner.Wheel), deep = wheel.SpringLength > 0f ? 0f : wheel.Radius - Vector3.Dot(wheel.WheelPosition - point, normal);
                    runner.Stop = BumpStop.Force(BumpStop.Squeeze(wheel.SpringLength, wheel.SpringMaxLength, deep), -Vector3.Dot(speed, normal), Mathf.Max(rest, runner.Borne) / 9.81f, Time.fixedDeltaTime, Grip.Firmness);
                    contact.Load = Mathf.Min(contact.Load + runner.Stop, MostLoad * rest);
                    runner.Borne = BumpStop.Borne(runner.Borne, contact.Load, rest, Time.fixedDeltaTime);
                }
                carried += contact.Load / 9.81f;
                answers = Mathf.Min(answers, MassAt(hull, point, runner.Forward), MassAt(hull, point, runner.Side));
                float place = InPlane(runner.Wheel).x;
                first = Mathf.Min(first, place);
                last = Mathf.Max(last, place);
            }
            int standing = 0;
            float laid = 0f, perMetre = TrackMass.PerMetre(size, Shoe, sprocket.Data.Connector);
            foreach (Runner runner in runners) if (runner.Contact.Touching) standing++;
            foreach (Runner runner in runners)
            {
                // A wheel without suspension carries its share of the whole craft, the track included.
                if (!runner.Contact.Touching || runner.Wheel.WheelCollider.SpringMaxLength <= 0f) continue;
                runner.Laid = TrackMass.Laid(perMetre, last - first, standing, runner.Wheel.WheelCollider.Load, runner.Wheel.WheelCollider.HitNormal.y);
                runner.Contact.Load += runner.Laid;
                laid += runner.Laid;
            }
            carried += laid / 9.81f;
            float rests = FeelPresses(right, hull, ref carried, ref answers, ref first, ref last);
            if (hull != null) TankWeight.Lies(sprocket.PartScript.Aircraft, this, laid + rests);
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
                Vector3 force = (runner.Forward * contact.Force.x + runner.Side * contact.Force.y + runner.Wheel.WheelCollider.HitNormal * (runner.Stop + runner.Laid)) * ToGameForce;
                all += runner.Forward * contact.Force.x / 1000f + runner.Side * contact.Force.y / 1000f;
                stops += runner.Stop / 1000f;
                hull.AddForceAtPosition(force, wheel.HitPoint);
                Rigidbody under = wheel.HitCollider != null ? wheel.HitCollider.attachedRigidbody : null;
                if (under != null) under.AddForceAtPosition(-force, wheel.HitPoint);
            }
            for (int i = 0; i < presses.Count + spans.Count; i++)
            {
                Press press = i < presses.Count ? presses[i] : spans[i - presses.Count];
                if (!press.Contact.Touching) continue;
                Vector3 force = (press.Forward * press.Contact.Force.x + press.Side * press.Contact.Force.y) * ToGameForce;
                if (press.Shape == null) force += press.Normal * press.Load * ToGameForce;      // elsewhere the solid shape is pushed already
                all += force / ToGameForce / 1000f;
                hull.AddForceAtPosition(force, press.Point);
                if (press.Under != null) press.Under.AddForceAtPosition(-force, press.Point);
            }
            jolts.Pushed(all, stops);
            if (reported || Grip.Length <= 0f) return;
            reported = true;
            float load = 0f, laid = 0f;
            foreach (Runner runner in runners) if (runner.Contact.Touching) { load += runner.Contact.Load; laid += runner.Laid; }
            TracksPlugin.Log.LogInfo("Track of sprocket #" + sprocket.PartScript.Part.Id + " is on the ground: " + Grip.Length.ToString("0.0") + " m, friction "
                + Grip.Friction.ToString("0.00") + ", carrying " + (load / 9.81f).ToString("n0") + " kg, " + (laid / 9.81f).ToString("n0") + " kg of it track on the ground");
        }

        // The wheels stand on the track, not on the ground.
        private void RaiseWheels()
        {
            if (raised || version < 0) return;
            raised = true;
            foreach (Runner runner in runners)
            {
                WheelController wheel = runner.Wheel != null ? runner.Wheel.WheelCollider : null;
                if (wheel == null || !IsOn(runner)) continue;
                if (wheel.wheel.meshCollider == null) { raised = false; continue; }   // the wheel hasn't started yet
                Resize(runner, Radius(runner.Wheel) + size.Thickness);
            }
            if (raised) Separate();
        }

        private static void Resize(Runner runner, float radius)
        {
            WheelController wheel = runner.Wheel.WheelCollider;
            if (Mathf.Approximately(wheel.Radius, radius)) return;
            wheel.Radius = radius;
            MeshCollider solid = wheel.wheel.meshCollider;
            if (wheel.SpringMaxLength > 0f || solid == null) return;       // has a bump stop
            // A wheel without suspension stands on its solid shape, which includes the track.
            Mesh old = solid.sharedMesh;
            solid.sharedMesh = WheelControllerUtility.CreateCylinderMesh(SolidSides, wheel.Width * 1.05f, radius / FlangedWheel.Scale(runner.Wheel.PartScript.Part).y);      // its object has the scale
            Object.Destroy(old);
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
