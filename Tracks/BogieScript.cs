using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using NWH.WheelController3D;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tracks
{
    // The bogie at work. Each wheel has its own spring in the game's wheel physics, as on the stock double wishbone; the bogie says how hard and how long it is,
    // moves the wheel along its arm's arc, and moves its own parts to match.
    public class BogieScript : PartModifierScript, IWheelSuspension
    {
        private const float Settled = 0.0005f;      // m
        private const float Silent = 0.2f, DropSpeed = 200f;    // s, and degrees a second

        private readonly float[] _slopes = new float[4];        // of the arm, by each wheel
        private readonly float[] _drawn = { float.NaN, float.NaN };
        private readonly Vector3[] _home = new Vector3[4], _moved = new Vector3[4];     // of each wheel's controller, in its own parent
        private readonly float[] _heard = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };        // when each wheel last reported, s
        private readonly WheelController[] _controllers = new WheelController[4];

        public BogieData Data { get; internal set; }

        public float Stiffness => Data.Stiffness * BogieMotion.Softness;
        public float Damper => Data.Damper;
        public float SuspensionLength => Data.Travel;

        protected override void RegisterUpdateMethods(in PartModifierUpdateRegistrar registrar)
        {
            registrar.RegisterUpdate(OnDesignerUpdate, CraftUpdateFlags.DesignerDefault);
            registrar.RegisterFixedUpdate(OnFixedUpdate, CraftUpdateFlags.FlightLocalUnpaused);
            registrar.RegisterLateUpdate(OnLateUpdate, CraftUpdateFlags.FlightUnpaused);
        }

        public void OnConnectedWheelRebuilt() { }

        public bool TryGetExtendedWheelRotation(out Quaternion worldRotation)
        {
            worldRotation = Quaternion.identity;
            return false;
        }

        // Every frame in flight, from each wheel on the bogie.
        public void UpdateSuspensionVisuals(BaseWheelScript wheel, AttachPointData attachPoint)
        {
            BogieShape shape = Data.Shape;
            int number = attachPoint != null ? attachPoint.Id - shape.FirstWheel : -1;
            WheelController controller = wheel != null ? wheel.WheelCollider : null;
            if (number < 0 || number >= shape.Wheels || controller == null || controller.SpringMaxLength <= 0f || wheel.WheelDisconnected) return;
            _heard[number] = Time.time;
            if (shape.Flanged && _wheel != wheel) { _wheel = wheel as JWheelScript; _worn = true; }
            if (shape.Flanged) FlangedWheel.Hide(_wheel);
            _slopes[number] = BogieMotion.Slope(shape, Data.Arm, controller.SpringLength / Data.Size);
            float along = (BogieMotion.Axle(shape, Data.Arm, _slopes[number]).x - BogieMotion.Axle(shape, Data.Arm, shape.Droop).x) * Data.Size * Data.Way(number);

            Transform moving = controller.transform;
            if (_controllers[number] != controller || moving.localPosition != _moved[number])     // new, or put back by the game
            {
                if (_controllers[number] != controller)
                {
                    KeepApart(controller);
                    if (_controllers[number] != null) _controllers[number].jundrooExternalSuspensionForce = 0f;
                }
                _controllers[number] = controller;
                _home[number] = moving.localPosition;
                // The game puts it as far above the axle as the spring is long, in the wheel's own measure: too far on a wheel scaled in the craft file.
                if (wheel.PartScript.Part.PartScale.HasValue) _home[number].y /= Mathf.Max(Mathf.Abs(wheel.PartScript.Part.PartScale.Value.y), 0.01f);
            }
            Vector3 way = transform.forward * along;
            moving.localPosition = _home[number] + (moving.parent != null ? moving.parent.InverseTransformVector(way) : way);
            _moved[number] = moving.localPosition;
        }

        // A wheel all the way up reaches into the bracket's collider.
        private void KeepApart(WheelController controller)
        {
            Collider wheel = controller.wheel?.meshCollider, own = transform.Find(BogieModel.ColliderName).GetComponent<Collider>();
            if (wheel != null && own != null) Physics.IgnoreCollision(wheel, own);
        }

        private const float Watched = 6f, Look = 0.25f, Different = 0.02f;      // s, s, and a share of the weight
        private static readonly MethodInfo Fit = typeof(BaseWheelScript).GetMethod("UpdateWheelColliderSettings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        private static float _told = float.NegativeInfinity;
        private readonly HashSet<BaseWheelScript> _fitted = new HashSet<BaseWheelScript>();
        private float _fittedTo, _flown, _nextLook;

        // The game has just made this wheel's spring for the craft's weight.
        internal void Fitted(BaseWheelScript wheel)
        {
            _fitted.Add(wheel);
            _fittedTo = TankLayout.WeightOf(PartScript.Part);
        }

        // Other mods' weight, such as armor plates, can come a moment after the wheels are made. Their springs are then made again.
        private void WatchWeight()
        {
            if (_flown > Watched || Fit == null) return;
            _flown += Time.fixedDeltaTime;
            if (_flown < _nextLook || _fitted.Count == 0) return;
            _nextLook = _flown + Look;
            float before = _fittedTo, weight = TankLayout.WeightOf(PartScript.Part);
            if (before <= 0f || Mathf.Abs(weight - before) <= Different * before) return;
            foreach (BaseWheelScript wheel in new List<BaseWheelScript>(_fitted))
                if (wheel != null && !wheel.WheelDisconnected && wheel.WheelCollider != null) Fit.Invoke(wheel, null);
            _fittedTo = weight;
            if (Time.time - _told < 1f) return;
            _told = Time.time;
            TracksPlugin.Log.LogInfo("Bogie springs fitted again: the craft weighs " + (weight / 9810f).ToString("n1") + " t, not " + (before / 9810f).ToString("n1") + " t");
        }

        // Two wheels on one leaf spring press on the ground equally hard: its clamp rocks, so the spring's ends push on both arms alike.
        private void OnFixedUpdate(in CraftUpdateFrameData frame)
        {
            WatchWeight();
            if (!Data.Shape.Leaf) return;
            ShareLoad(OnGround(0) && OnGround(1) ? BogieMotion.Shared(Force(_controllers[0]), Force(_controllers[1])) : 0f);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Data != null && Data.Shape.Leaf) ShareLoad(0f);
        }

        private void ShareLoad(float moved)
        {
            if (_controllers[0] != null) _controllers[0].jundrooExternalSuspensionForce = -moved;
            if (_controllers[1] != null) _controllers[1].jundrooExternalSuspensionForce = moved;
        }

        private bool OnGround(int number) { return _controllers[number] != null && Time.time - _heard[number] <= Silent && _controllers[number].IsGrounded; }

        private static float Force(WheelController controller) { return Mathf.Max(controller.SpringForce + controller.DamperForce, 0f); }

        private JWheelScript _wheel;        // the stock wheel under the flanged ones
        private Transform _flanged;
        private bool _worn, _lost;

        // They turn with the stock wheel, and go where it goes when it breaks off.
        private void TurnWheels()
        {
            if (_lost) return;
            if (_flanged == null) _flanged = transform.Find(BogieModel.RootName).Find(BogieModel.Wheels);
            if (_wheel == null || _wheel.WheelDisconnected)
            {
                _lost = _worn;
                if (_worn && _wheel != null && Data.OwnWheels) _flanged.SetParent(_wheel.transform, true);
                else BogieModel.Show(_flanged, false);
                return;
            }
            BogieModel.Show(_flanged, Data.OwnWheels);
            WheelController controller = _wheel.WheelCollider;
            if (controller == null || PartScript.Culled) return;
            float way = Vector3.Dot(controller.transform.right, transform.right) < 0f ? -1f : 1f;
            _flanged.localRotation = Quaternion.Euler(controller.wheel.axleAngle * way * Data.Facing, 0f, 0f);
        }

        public override void OnMirrored(PartData sourcePart)
        {
            base.OnMirrored(sourcePart);
            if (!Data.Shape.Single) return;
            Data.TurnRound();
            BogieModel.Turn(PartScript, Data);
        }

        private void OnLateUpdate(in CraftUpdateFrameData frame)
        {
            if (Data.Shape.Flanged) TurnWheels();
            if (_lost) return;
            float front = ArmSlope(0), rear = ArmSlope(1);
            if (PartScript.Culled || Mathf.Abs(front - _drawn[0]) + Mathf.Abs(rear - _drawn[1]) < 0.02f) return;
            _drawn[0] = front;
            _drawn[1] = rear;
            BogieModel.Pose(transform, Data, front, rear);
        }

        public Vector3 RollerCentre => transform.TransformPoint(Data.RollerPlace);

        // Degrees, over the top forward.
        public void TurnRoller(float turn)
        {
            if (_rollerModel == null) _rollerModel = transform.Find(BogieModel.RootName).Find(BogieModel.Roller);
            _rollerAngle = Mathf.Repeat(_rollerAngle + turn, 360f);
            if (!PartScript.Culled) _rollerModel.localRotation = Quaternion.Euler(_rollerAngle, 0f, 0f);
        }

        private Transform _rollerModel;
        private float _rollerAngle;

        private readonly float[] _arms = { float.NaN, float.NaN };

        // The arm lies between its wheels; one that lost them hangs down.
        private float ArmSlope(int end)
        {
            float sum = 0f;
            int count = 0;
            for (int i = end; i < Data.Shape.Wheels; i += 2)
            {
                if (Time.time - _heard[i] > Silent) continue;
                sum += _slopes[i];
                count++;
            }
            if (count > 0) _arms[end] = sum / count;
            else _arms[end] = float.IsNaN(_arms[end]) ? Data.Shape.Droop : Mathf.MoveTowards(_arms[end], Data.Shape.Droop, DropSpeed * Time.deltaTime);
            return _arms[end];
        }

        private void OnDesignerUpdate(in CraftUpdateFrameData frame)
        {
            BogieClick.Keep(PartScript, Data);
            // Not while the player is moving something.
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return;
            BogieAxles.Separate(PartScript.Part);
            if (Data.Shape.Flanged)
            {
                FollowTrack();
                WearWheel();
            }
            else if (Data.Shape.Torsion) FollowGuides();
            else FollowRails();
            PlaceWheels();
        }

        private const int Patience = 5;             // frames
        private SprocketScript _leader;
        private int _led, _alone;

        // Every frame in the designer, from the sprocket whose track runs under its wheels.
        internal void Lead(SprocketScript sprocket)
        {
            if (_leader != null && _leader != sprocket && Time.frameCount - _led <= Patience) return;
            _leader = sprocket;
            _led = Time.frameCount;
        }

        // The Churchill bogie's wheels stand on the rails of their track, or beside its guides, wherever its back plate is on the hull.
        private void FollowTrack()
        {
            bool changed = false;
            if (_leader != null && Time.frameCount - _led <= Patience)
            {
                _alone = 0;
                TrackSize size = _leader.Data.Size;
                Transform track = _leader.PartScript.transform;
                float at = Vector3.Dot(track.position - transform.TransformPoint(PartScript.Part.AttachPoints[0].Position), transform.right);
                if (Mathf.Abs(Vector3.Dot(track.right, transform.right)) > 0.99f && at > size.RailOut) changed = Data.Follow(size, at);
            }
            else if (Data.Follows && ++_alone > Patience) changed = Data.Follow(0f, 0f, 0f);
            if (changed) Data.Refit();
        }

        // With Flanged Wheels on it, any other bogie reaches out from the hull until they are in the middle of their track.
        private void FollowRails()
        {
            bool changed = false;
            if (_leader != null && Time.frameCount - _led <= Patience && HasFlanged())
            {
                _alone = 0;
                Transform track = _leader.PartScript.transform;
                float at = Vector3.Dot(track.position - transform.TransformPoint(PartScript.Part.AttachPoints[0].Position), transform.right);
                if (Mathf.Abs(Vector3.Dot(track.right, transform.right)) > 0.99f && at > 0.01f) changed = Data.Follow(0f, 0f, at);
            }
            else if (Data.Follows && ++_alone > Patience) changed = Data.Follow(0f, 0f, 0f);
            if (changed) Data.Refit();
        }

        private bool HasFlanged()
        {
            for (int i = Data.Shape.FirstWheel; i < Data.Shape.FirstWheel + Data.Shape.Wheels; i++)
                foreach (PartConnection connection in PartScript.Part.AttachPoints[i].PartConnections)
                    if (FlangedPart.Of(connection.GetOtherPart(PartScript.Part)) != null) return true;
            return false;
        }

        // The torsion bar's wheel stands where its Wheel Position says in the track it is in, wherever its plate is on the hull.
        private void FollowGuides()
        {
            Vector2 guides = Data.Guides;
            float half = Data.HalfTrack, at = Data.TrackAt;
            if (_leader != null && Time.frameCount - _led <= Patience)
            {
                _alone = 0;
                Transform track = _leader.PartScript.transform;
                float place = Vector3.Dot(track.position - transform.TransformPoint(PartScript.Part.AttachPoints[0].Position), transform.right);
                if (Mathf.Abs(Vector3.Dot(track.right, transform.right)) > 0.99f && place > 0.01f)
                {
                    guides = _leader.Data.GuideRows;
                    half = _leader.Data.Size.HalfWidth;
                    at = place;
                }
            }
            else if (++_alone > Patience)
            {
                guides = Vector2.zero;
                half = at = 0f;
            }
            AttachPointData point = PartScript.Part.AttachPoints[Data.Shape.FirstWheel];
            PartScript part = point.PartConnections.Count > 0 ? point.PartConnections[0].GetOtherPart(PartScript.Part)?.PartScript : null;
            JWheelScript wheel = part != null ? part.GetModifier<JWheelScript>() : null;
            float offset = Data.Offset, mount = Data.Mount;
            if (!Data.Beside(guides, half, at, wheel != null ? wheel.Wheel.TotalWidth * FlangedWheel.Scale(part.Part).x : 0f, wheel != null && wheel.Wheel.Duals)) return;
            if (Mathf.Abs(Data.Offset - offset) > Settled || Mathf.Abs(Data.Mount - mount) > Settled) Data.Refit();
        }

        // A plain wheel on the Churchill bogie's axle becomes its flanged pair, and itself again when it is taken off. A Flanged Wheel keeps its look, and the bogie takes its size.
        private void WearWheel()
        {
            AttachPointData point = PartScript.Part.AttachPoints[Data.Shape.FirstWheel];
            PartScript part = point.PartConnections.Count > 0 ? point.PartConnections[0].GetOtherPart(PartScript.Part)?.PartScript : null;
            JWheelScript wheel = part != null ? part.GetModifier<JWheelScript>() : null;
            if (_wheel != null && _wheel != wheel) FlangedWheel.Restore(_wheel);
            _wheel = wheel;
            FlangedWheelData flanged = FlangedPart.Of(wheel != null ? part.Part : null);
            Data.Carry(wheel != null && flanged == null);
            if (flanged != null && Data.TakeWheel(flanged.OwnRadius)) Data.Refit();
            if (wheel != null) FlangedWheel.Fit(wheel, Data);
            BogieModel.Show(transform.Find(BogieModel.RootName).Find(BogieModel.Wheels), Data.OwnWheels);
        }

        // Puts the connected wheels on their axles, with the tyre in the middle between the arms or close beside its arm.
        internal void PlaceWheels()
        {
            for (int index = Data.Shape.FirstWheel; index < Data.Shape.FirstWheel + Data.Shape.Wheels; index++)
            {
                AttachPointData point = PartScript.Part.AttachPoints[index];
                if (point.PartConnections.Count == 0)
                {
                    if ((Data.Shape.Torsion || Data.Shape.Pairs) && (point.Position - Data.BarePoint(index)).sqrMagnitude > Settled * Settled)
                    {
                        point.Position = Data.BarePoint(index);
                        PartScript.AttachPointScripts[index].transform.localPosition = point.Position;
                    }
                    continue;
                }
                PartScript part = point.PartConnections[0].GetOtherPart(PartScript.Part)?.PartScript;
                JWheelScript wheel = part != null ? part.GetModifier<JWheelScript>() : null;
                if (wheel == null || wheel.WheelCollider == null) continue;
                bool over = Data.Shape.Pairs && FlangedPart.Of(part.Part)?.IsPair == true;
                float place = (over ? Data.PairPlace : Data.TyrePlace(index, wheel.Wheel.TotalWidth * FlangedWheel.Scale(part.Part).x)) + Vector3.Dot(part.transform.position - wheel.WheelCollider.transform.position, transform.right);
                if (Mathf.Abs(place - Data.Hub(index)) > Settled)
                {
                    Data.SetHub(index, place);
                    point.Position = Data.Point(index);
                    PartScript.AttachPointScripts[index].transform.localPosition = point.Position;
                }
                Vector3 target = transform.TransformPoint(Data.Point(index));
                if ((part.transform.position - target).sqrMagnitude > Settled * Settled) part.transform.position = target;
            }
        }
    }
}
