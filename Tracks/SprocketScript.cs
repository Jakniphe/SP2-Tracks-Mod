using System;
using System.Linq;
using System.Collections.Generic;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain.Tree;
using Assets.Scripts.Craft.Parts.Modifiers.Variables;
using Assets.Scripts.Flight;
using NWH.Common.Utility;
using UnityEngine;

namespace Tracks
{
    // The sprocket at work: takes the engine's power at the hub, brakes, and turns the model. The part itself is fixed to what it is mounted on.
    public class SprocketScript : PowertrainModifierScript
    {
        private const float TurnGrip = 0.52f;       // of the friction, for the pull to the outside in a turn; the tracks slide sideways at 0.65
        private const float TurnGain = 11f;
        private const float SpinGain = 14f;
        private const float StillTurning = 0.02f;   // rad/s more than asked, which the steering leaves alone
        private const float Standing = 0.5f;        // m/s
        private const float Straightening = 2f;     // s after the lever is back
        private const float Central = 0.05f;        // m
        private const float AxleSlip = 0.1f;        // m/s that a track in the air may run faster than those on the ground
        private const float SteerHold = 1.5f;       // of what the ground can turn the sprocket with
        private const float ReverseSpeed = 0.15f;   // m/s of the track, up to which it may change direction
        private const float PivotSpeed = 2.5f;      // m/s, below which the inside track may stop
        private const float KeepsRolling = 0.25f;   // of the tank's speed, for the inside track above it: a stopped track has no power to pass on

        private SprocketDrive _drive;
        private TrackClutch _clutch;
        private TurnLever _lever;
        private float _turnLogged, _steeredAt = float.NegativeInfinity;
        private int _turnsLogged;
        private bool _driven;       // an engine is connected
        private IInputController _brake, _turn;
        private Transform _model;
        private Track _track;
        private float _angle;       // degrees
        private float _facing = 1f; // +1 when the part's X points to the craft's right, -1 when mirrored: which way the sprocket turns to drive forward
        private float _side = 1f;   // +1 on the right side of the craft, -1 on the left: which way it steers
        private float _reach = float.NaN;    // rad/s
        private float _out;         // m from the middle between the tracks
        private bool _turned, _checked, _straightens;
        private float _flightTime;

        public SprocketData Data { get; internal set; }

        [VariableOutput("RPM")]
        public float Rpm => _drive != null ? UnitConverter.AngularVelocityToRPM(_drive.AngularVelocity) : 0f;

        [VariableOutput("Torque")]
        public float Torque => _drive != null ? _drive.inputTorque : 0f;

        internal Track Track => _track;
        internal SprocketDrive Drive => _drive;
        internal float Side => _side;
        internal float Facing => _facing;

        // What the pilot asks of this sprocket, and how fast it moves its track (m/s, forward above 0).
        internal float Lever => _lever.Now;
        internal float TurnInput => _turn != null ? _turn.Value : 0f;
        internal float BrakeInput => (_brake != null ? Mathf.Max(0f, _brake.Value) : 0f) + (PartScript.Aircraft.Controls.ParkingBrake ? 1f : 0f);
        internal float TrackSpeed => _drive != null ? _drive.AngularVelocity * Data.Size.PinRadius : 0f;

        public override PowertrainNode CreatePowertrainNode(PowertrainNodeConnection inputConnection)
        {
            if (inputConnection == null) throw new ArgumentNullException(nameof(inputConnection));
            inputConnection.ChildConnectionTransform = transform.Find(SprocketPart.EngineName);
            return new PowertrainNode(this, inputConnection)
            {
                InitializePowertrain = (powertrain, input) =>
                {
                    _drive = NewDrive();
                    _driven = true;
                    TracksPlugin.Log.LogInfo("Sprocket #" + PartScript.Part.Id + " is connected to an engine");
                    TurnPower.Register(powertrain, this);
                    _clutch = TurnPower.Clutch(powertrain);
                    _clutch.Add(this);
                    return _drive;
                }
            };
        }

        protected override void RegisterUpdateMethods(in PartModifierUpdateRegistrar registrar)
        {
            registrar.RegisterStart(OnStart, CraftUpdateFlags.FlightDefault);
            registrar.RegisterFixedUpdate(OnFixedUpdate, CraftUpdateFlags.FlightLocal);
            registrar.RegisterLateUpdate(OnLateUpdate, CraftUpdateFlags.Default, 200);   // after the wheels have moved
        }

        public override void OnMirrored(PartData sourcePart)
        {
            base.OnMirrored(sourcePart);
            SprocketData source = sourcePart.GetModifier<SprocketData>();
            if (source != null) Data.MirrorFrom(source);
        }

        private void OnStart(in CraftUpdateFrameData frame)
        {
            _brake = GetInputController("Brake", controls => controls.Brake);
            _turn = GetInputController("Turn", controls => controls.Roll);
            TurnPower.Join(this);
            JoinMagicEngine();
            PartScript.Aircraft.OnAircraftStructureChanged += OnBroken;
            _facing = (Quaternion.Euler(PartScript.Part.Rotation) * Vector3.right).x < 0f ? -1f : 1f;
            FindSide();
        }

        private void FindSide()
        {
            float left = float.MaxValue, right = float.MinValue, at = PartScript.Part.Position.x;
            foreach (PartData part in PartScript.Aircraft.Aircraft.Assembly.Parts)
            {
                if (part.GetModifier<SprocketData>() == null) continue;
                left = Mathf.Min(left, part.Position.x);
                right = Mathf.Max(right, part.Position.x);
            }
            float middle = left <= right ? (left + right) / 2f : at;
            _out = Mathf.Abs(at - middle);
            _side = SideAt(at - middle, _facing, Data.TrackSide);
            if (_side != _facing) TracksPlugin.Log.LogInfo("Sprocket #" + PartScript.Part.Id + " faces inward and steers for the " + (_side < 0f ? "left" : "right"));
        }

        // By where the sprocket is from the middle between the outermost ones, m. Right in the middle its mount decides.
        internal static float SideAt(float off, float facing, TrackSide chosen)
        {
            if (chosen != TrackSide.Auto) return chosen == TrackSide.Left ? -1f : 1f;
            return Mathf.Abs(off) < Central ? facing : Mathf.Sign(off);
        }

        // The engine builds its powertrain at the end of the first frame, with everything that has asked to join by then.
        private void JoinMagicEngine()
        {
            if (Data.MagicEngineId <= 0 || IsConnectedToEngine) return;
            PartScript source = PartScript.Aircraft.GetPartById(Data.MagicEngineId)?.PartScript;
            IMagicPowertrainSource engine = source != null ? source.GetModifierWithInterface<IMagicPowertrainSource>() : null;
            if (engine == null) return;
            engine.RegisterSink(this);
            TracksPlugin.Log.LogInfo("Sprocket #" + PartScript.Part.Id + " takes its power from part #" + Data.MagicEngineId + " without a shaft");
        }

        // Still part of the vehicle it was built into.
        internal static bool Works(SprocketScript s)
        {
            return s != null && s.isActiveAndEnabled && (s.PartScript.ConnectedToMainCockpit || !s.PartScript.Part.InitiallyConnectedToMainCockpit);
        }

        private void OnBroken()
        {
            if (this == null || !isActiveAndEnabled || _track == null) return;
            _track.FindLoose();
            EffectLog.Look(transform.position);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            // Not when the whole flight ends.
            if (_track != null && LoadContext == CraftLoadContext.Flight && gameObject.scene.isLoaded)
            {
                _track.LetGo();
                EffectLog.Look(transform.position);
            }
        }

        private void OnDestroy()
        {
            if (PartScript != null && PartScript.Aircraft != null) PartScript.Aircraft.OnAircraftStructureChanged -= OnBroken;
        }

        private void OnFixedUpdate(in CraftUpdateFrameData frame)
        {
            _drive ??= NewDrive();
            Cost.CountStep();
            if (!_checked && (_flightTime += frame.DeltaTime) > 2f) CheckEngine();
            _track?.CarryWheels(TrackSpeed);
            if (_brake == null) return;
            _clutch?.Step();
            _drive.BrakeTorque = Mathf.Clamp01(BrakeInput) * Data.BrakeTorque;
            Steer();
            ShareAxles();
            if (_drive.Grip == null && _track != null)
            {
                _drive.Grip = _track.Grip;
                _drive.BeforeStep = () => _track.FeelGround();
                _drive.AfterStep = _track.PushTank;
            }
            // Without an engine, or with it switched off, the track still rolls and brakes.
            if (!_drive.Stepped) _drive.ForwardStep(0f, 0f, frame.DeltaTime);
            _drive.Stepped = false;
            LogStuck(frame.DeltaTime);
        }

        // An engine pulls at the track and it stands still, for a while.
        private void LogStuck(float time)
        {
            bool stuck = _track != null && Mathf.Abs(_drive.inputTorque) > StuckTorque && Mathf.Abs(TrackSpeed) < 0.05f && BrakeInput < 0.05f && _drive.TurnTorque <= 0f;
            _stuckFor = stuck ? _stuckFor + time : 0f;
            if (_stuckFor < 2f || _stucksLogged >= 10) return;
            _stuckFor = -8f;
            _stucksLogged++;
            TracksPlugin.Log.LogInfo("STUCK: sprocket #" + PartScript.Part.Id + " gets " + (_drive.inputTorque / 1000f).ToString("n1") + " kNm, " + (_drive.inputTorque / _drive.PinRadius / 1000f).ToString("n0") + " kN at the track; " + _track.Held());
        }

        private const float StuckTorque = 100f;     // N m
        private float _stuckFor;
        private int _stucksLogged;

        private SprocketDrive NewDrive()
        {
            return new SprocketDrive { name = "TrackSprocket-" + PartScript.Part.Id, inertia = Data.Size.SprocketInertia + Data.TrackMass * Data.Size.PinRadius * Data.Size.PinRadius, PinRadius = Data.Size.PinRadius };
        }

        private void CheckEngine()
        {
            _checked = true;
            if (_driven || !PartScript.Aircraft.IsPrimaryLocalPlayer) return;
            string message = SprocketPart.Name + " #" + PartScript.Part.Id + " is not connected to an engine. Use drive shafts, or pick a Magic Engine in its settings.";
            FlightSceneScript.Instance.FlightUI.ShowMessage(message);
            TracksPlugin.Log.LogInfo(message);
        }

        // Spinning on the spot, this track runs forward (1) or backward (-1): the one on the inside of the turn against the other.
        internal static float SpinWay(float lever, float side) { return lever * side > 0f ? -1f : 1f; }

        // The fastest a track may run in a spin (m/s). The tank turns slower than its tracks ask, so they run faster until it comes round.
        internal static float SpinSpeed(float lever, float fastest, float turning, float offset)
        {
            float wanted = Mathf.Clamp01(Mathf.Abs(lever)) * fastest;
            return offset * Mathf.Clamp(wanted + SpinGain * (wanted - turning), 0f, 2.6f * wanted);
        }

        // How fast it is asked to turn with the lever all the way over, rad/s, and the friction the driver counts on for that.
        private float Fastest(float speed)
        {
            if (float.IsNaN(_reach))
            {
                _reach = TurnReach.Standing(TurnReach.Measure(Data));
                TracksPlugin.Log.LogInfo("Sprocket #" + PartScript.Part.Id + " can turn the craft at " + (_reach * Mathf.Rad2Deg).ToString("0") + " deg/s from standing, asks for " + Data.TurnShare.ToString("p0"));
            }
            return TurnReach.Asked(_reach, speed, Data.TurnShare);
        }

        private float Bites => _track.Grip.Friction * Data.TurnShare;

        // How fast the tank turns the way the lever points, compared with what the lever asks.
        internal float SpinShare()
        {
            if (_lever.Now == 0f || _track == null || !_track.Moving(out float speed, out float turning, out _)) return 0f;
            return turning * Mathf.Sign(speed) * _side * Mathf.Sign(_lever.Now) / (Mathf.Abs(_lever.Now) * Fastest(0f));
        }

        // The tank's speed over the ground, m/s; none while this track is in the air.
        internal float? TankSpeed => _track != null && _track.Moving(out float speed, out _, out _) ? Mathf.Abs(speed) : (float?)null;

        // The steering has a brake of its own, strong enough to stop the track against the ground and the engine, however weak the craft's brakes are.
        internal static float SteerTorque(float brake, float ground, float engine) { return Mathf.Max(brake, SteerHold * ground + Mathf.Abs(engine)); }

        private float SteerBrake => SteerTorque(Data.BrakeTorque, _drive.Grip != null ? _drive.Grip.Most * _drive.PinRadius : 0f, _drive.inputTorque);

        private bool InAir => _track != null && !_track.Moving(out _, out _, out _);

        // How fast a track further out or in than another on its side goes round with it, m/s. Turning is towards that side, rad/s.
        internal static float Beside(float speed, float turning, float from, float to) { return Mathf.Max(0f, speed - turning * (to - from)); }

        // Tracks of one side that share an engine run together, as if a shaft joined their axles: one that hangs in the air doesn't spin away with the engine's power.
        private void ShareAxles()
        {
            _drive.Locked = false;
            _drive.GivenTorque = 0f;
            if (_clutch == null || _clutch.Sprockets.Count < 3 || _clutch.Spinning || _drive.Reversed || _track == null) return;
            int grounded = 0;
            float ground = 0f, taken = 0f;
            foreach (SprocketScript s in _clutch.Sprockets)
            {
                if (!Works(s) || s._drive == null || s._track == null || s._side != _side || s._drive.Reversed) continue;
                if (s.InAir) taken += s._drive.TakenTorque / s._drive.PinRadius;
                else
                {
                    grounded++;
                    ground = Mathf.Max(ground, Beside(Mathf.Abs(s.TrackSpeed), s._track.Moving(out _, out float turning, out _) ? turning : 0f, s._out, _out));
                }
            }
            if (grounded == 0) return;
            if (InAir)
            {
                _drive.Locked = true;
                _drive.TurnTorque = SteerBrake;
                _drive.TurnSpeed = ground + AxleSlip;
            }
            else _drive.GivenTorque = taken * _drive.PinRadius / grounded;
        }

        // The track still has to stop before it can run the way the spin needs.
        internal bool ChangingWay { get; private set; }

        // Spins the tank on the spot. True while it has the track in hand, which includes stopping it to change direction.
        private bool Spin(bool spinning)
        {
            ChangingWay = false;
            bool reversed = spinning && SpinWay(_lever.Now, _side) * _clutch.Way < 0f;
            if (reversed != _drive.Reversed)
            {
                if (Mathf.Abs(TrackSpeed) > ReverseSpeed)
                {
                    ChangingWay = true;
                    _drive.TurnTorque = SteerBrake;
                    return true;
                }
                _drive.Reverse(reversed);
            }
            if (!spinning) return false;
            _drive.TurnTorque = SteerBrake;
            if (_track.Moving(out float speed, out float turning, out float offset))
                _drive.TurnSpeed = SpinSpeed(_lever.Now, Fastest(0f), turning * Mathf.Sign(speed) * _side * Mathf.Sign(_lever.Now), offset);
            if (_lever.Now * _side > 0f) LogSpin(speed, offset);
            return true;
        }

        // Turning slows the track on the inside of the turn: the right one (side +1) for a right turn (turn above 0).
        private void Steer()
        {
            _lever.Step(_turn.Value, Time.fixedDeltaTime);
            float asked = _lever.Now * _side, turn = Mathf.Clamp01(asked);
            _drive.TurnTorque = turn > 0f ? SteerBrake : 0f;
            _drive.TurnSpeed = 0f;
            _drive.GivenPower = 0f;
            _straightens = false;
            if (Spin(_clutch != null && _clutch.Spinning && _track != null && _lever.Now != 0f)) return;
            if (_track == null || !_track.Moving(out float speed, out float turning, out float offset)) return;
            _straightens = Straightens(asked, speed, turning, offset);
            if (_straightens) return;
            // The other track is held back to end the turn: this one takes its power.
            SprocketScript other = TurnPower.Opposite(this);
            if (other != null && other._straightens)
            {
                _drive.TurnTorque = 0f;
                _drive.GivenPower = TurnPower.FromInside(this);
                return;
            }
            if (_lever.Now == 0f) return;
            if (turn > 0f)
            {
                _drive.TurnSpeed = InsideSpeed(turn, Mathf.Clamp01(_lever.Expected * _side), Fastest(speed), speed, turning, offset, Bites);
                LogTurn(turn, speed, turning, offset);
            }
            else _drive.GivenPower = TurnPower.FromInside(this) * PassedOn(Mathf.Clamp01(-_lever.Now * _side), Fastest(speed), speed, -turning, Bites);
        }

        // Once the tank turns more than asked, or goes on turning when the lever is back, this track is the one that holds it, whichever side it is on.
        private bool Straightens(float asked, float speed, float turning, float offset)
        {
            // Only a turn that the tracks made: a half-track also steers with its wheels.
            if (_lever.Now != 0f) _steeredAt = Time.fixedTime;
            else if (Time.fixedTime - _steeredAt > Straightening) return false;
            float expected = _lever.Expected * _side;
            if (Mathf.Abs(speed) < Standing)
            {
                // Hardly moving: both tracks stop, unless the pilot drives off.
                if (asked != 0f || Mathf.Abs(turning) < StillTurning || _clutch != null && !_clutch.HandsOff) return false;
                _drive.TurnTorque = SteerBrake;
                _drive.TurnSpeed = 0f;
                return true;
            }
            if (!TooFar(asked, expected, Fastest(speed), speed, turning, Bites)) return false;
            _drive.TurnTorque = SteerBrake;
            _drive.TurnSpeed = InsideSpeed(asked, expected, Fastest(speed), speed, turning, offset, Bites);
            return true;
        }

        // The tank turns away from this track's side, more than asked.
        internal static bool TooFar(float turn, float expected, float fastest, float speed, float turning, float friction)
        {
            if (turn > 0f) return false;
            speed = Mathf.Abs(speed);
            float wanted = WantedTurn(turn, fastest, speed, friction);
            return wanted + TurnGain * (WantedTurn(expected, fastest, speed, friction) - turning) > TurnGain * StillTurning;
        }

        // Once a second while spinning on the spot.
        private void LogSpin(float speed, float offset)
        {
            if (_turnsLogged >= 120 || Time.time < _turnLogged + 1f) return;
            _turnLogged = Time.time;
            _turnsLogged++;
            SprocketScript outside = TurnPower.Opposite(this);
            float asked = Mathf.Abs(_lever.Now) * Fastest(0f) * Mathf.Rad2Deg;
            TracksPlugin.Log.LogInfo("Spin " + _lever.Now.ToString("p0") + ": " + (SpinShare() * asked).ToString("n1") + " of " + asked.ToString("n1") + " deg/s, inside track " + TrackSpeed.ToString("n1") + ", outside " +
                (outside != null ? outside.TrackSpeed.ToString("n1") : "none") + " (at most " + _drive.TurnSpeed.ToString("n1") + ") m/s, tank " + speed.ToString("n1") + " m/s, offset " + offset.ToString("n2") + " m, " + _clutch.State);
        }

        // Once a second in a turn at speed.
        private void LogTurn(float turn, float speed, float turning, float offset)
        {
            if (Mathf.Abs(speed) < 4f && turn < 0.5f || _turnsLogged >= 120 || Time.time < _turnLogged + 1f) return;
            _turnLogged = Time.time;
            _turnsLogged++;
            SprocketScript outside = TurnPower.Opposite(this);
            TracksPlugin.Log.LogInfo("Turn " + turn.ToString("p0") + " at " + (speed * 3.6f).ToString("n0") + " km/h: " + (turning * Mathf.Rad2Deg).ToString("n1") + " of " +
                (WantedTurn(turn, Fastest(speed), speed, Bites) * Mathf.Rad2Deg).ToString("n1") + " deg/s, inside track " + TrackSpeed.ToString("n1") + " (asked " + _drive.TurnSpeed.ToString("n1") + ") m/s, outside " +
                (outside != null ? outside.TrackSpeed.ToString("n1") : "none") + " m/s with " + ((outside != null ? outside.Drive.GivenPower : 0f) / 1000f).ToString("n0") + " kW passed on, offset " + offset.ToString("n2") +
                " m, friction " + _track.Grip.Friction.ToString("n2") + ", hull " + (PartScript.Body.RigidBody.PhysxRigidBody.mass * 100f).ToString("n0") + " kg" + (_clutch != null ? ", " + _clutch.State : ""));
        }

        // The speed the inside track needs for this turn (m/s). Speed is the tank's, turning how fast it already turns the asked way (rad/s), offset from its middle to the track.
        // Slowly that is a standstill; faster, the turn stays gentle enough for the tracks not to slide sideways.
        internal static float InsideSpeed(float turn, float expected, float fastest, float speed, float turning, float offset, float friction)
        {
            speed = Mathf.Abs(speed);
            float wanted = WantedTurn(turn, fastest, speed, friction), missing = WantedTurn(expected, fastest, speed, friction) - turning;
            // The tracks drag sideways, so the tank turns less than they ask. The driver pulls harder until it comes round.
            float slowest = KeepsRolling * speed * Mathf.InverseLerp(PivotSpeed, 2f * PivotSpeed, speed);
            return Mathf.Max(slowest, speed - (wanted + TurnGain * missing) * offset);
        }

        // rad/s
        internal static float WantedTurn(float turn, float fastest, float speed, float friction)
        {
            return turn * Mathf.Min(fastest, TurnGrip * friction * 9.81f / Mathf.Max(0.1f, Mathf.Abs(speed)));
        }

        // How much of the inside track's power the outside one takes: none once the tank turns faster than asked, which would spin it.
        internal static float PassedOn(float turn, float fastest, float speed, float turning, float friction)
        {
            float wanted = WantedTurn(turn, fastest, speed, friction);
            return Mathf.InverseLerp(1.15f * wanted, 0.95f * wanted, turning);
        }

        private void OnLateUpdate(in CraftUpdateFrameData frame)
        {
            if (_model == null && (_model = transform.Find(SprocketPart.SpinningName)) == null) return;
            if (LoadContext == CraftLoadContext.Flight) BeginOthers();
            if (_begunAt != Time.frameCount) TurnModel();
            if (LoadContext == CraftLoadContext.Designer)
            {
                Data.RecoverWheels();
                LeadBogies();
            }
            if (_track != null && LoadContext == CraftLoadContext.Designer && _track.Shoe != Data.Shoe)
            {
                _track.Remove();
                _track = null;
            }
            if (_track == null)
            {
                if (Data.Wheels.Count == 0) return;
                _track = new Track(this);
                if (LoadContext != CraftLoadContext.Designer) ShapeBogies();
            }
            DrawTest.Working.Start();
            _track.Update(_angle * Mathf.Deg2Rad);
            DrawTest.Working.Stop();
        }

        private static readonly List<SprocketScript> Laying = new List<SprocketScript>();
        private int _begunAt = -1, _updatedAt = -1;

        // The first sprocket of a frame has the tracks of all the others laid on other processor cores while it lays its own. The wheels have all moved by then.
        private void BeginOthers()
        {
            _updatedAt = Time.frameCount;
            if (!Laying.Contains(this)) Laying.Add(this);
            if (_begunAt == Time.frameCount) return;
            for (int i = Laying.Count - 1; i >= 0; i--)
            {
                SprocketScript other = Laying[i];
                if (other == null) { Laying.RemoveAt(i); continue; }
                if (other == this || other._updatedAt != Time.frameCount - 1 || other._begunAt == Time.frameCount || !other.isActiveAndEnabled || other._track == null || other._model == null) continue;
                other._begunAt = Time.frameCount;
                other.TurnModel();
                other._track.Begin(other._angle * Mathf.Deg2Rad, true);
            }
        }

        // The height of the track's ground side over a floor, once the track is laid.
        internal bool Lowest(Transform floor, out float height)
        {
            height = float.PositiveInfinity;
            return _track != null && _track.Lowest(floor, out height);
        }

        private void LeadBogies()
        {
            foreach (TrackWheel wheel in Data.Wheels)
            {
                BogieData bogie = BogieData.Under(PartScript.Aircraft.Aircraft.Assembly.GetPartById(wheel.Id));
                if (bogie != null && bogie.Script != null) bogie.Script.Lead(this);
            }
            foreach (FlangedWheelScript wheel in Flanges()) wheel.Lead(this);
        }

        // The Flanged Wheels in this track, those beside a chosen wheel too.
        private IEnumerable<FlangedWheelScript> Flanges()
        {
            if (FlangedWheelScript.All.Count == 0 || Data.Wheels.Count == 0) yield break;
            List<Vector3> hubs = new List<Vector3>();
            foreach (TrackWheel wheel in Data.Wheels)
            {
                PartScript part = PartScript.Aircraft.Aircraft.Assembly.GetPartById(wheel.Id)?.PartScript;
                JWheelScript found = part != null ? part.GetModifier<JWheelScript>() : null;
                if (found != null) hubs.Add(Tracks.Track.Hub(found));
            }
            foreach (FlangedWheelScript flanged in FlangedWheelScript.All)
            {
                if (flanged == null || flanged.PartScript == null || flanged.PartScript.Aircraft != PartScript.Aircraft || !Tracks.Track.LinesUp(this, flanged.Wheel)) continue;
                Vector3 hub = Tracks.Track.Hub(flanged.Wheel);
                if (hubs.Exists(h => Tracks.Track.SameAxle(transform.InverseTransformDirection(h - hub)))) yield return flanged;
            }
        }

        private void ShapeBogies()
        {
            foreach (BogieData bogie in Flanged()) if (bogie.TakeRails(Data.Size)) BogieModel.Reshape(bogie.Script.PartScript, bogie);
            foreach (FlangedWheelScript wheel in Flanges()) if (wheel.Take(this)) wheel.Shape();
        }

        // The bogies with flanged wheels in this track.
        private IEnumerable<BogieData> Flanged()
        {
            foreach (TrackWheel wheel in Data.Wheels)
            {
                BogieData bogie = BogieData.Under(PartScript.Aircraft.Aircraft.Assembly.GetPartById(wheel.Id));
                if (bogie != null && bogie.Shape.Flanged && bogie.Script != null) yield return bogie;
            }
        }

        private void TurnModel()
        {
            if (_drive == null) return;
            // Turning about the craft's right moves the top forward, which is driving forward.
            _angle = Mathf.Repeat(_angle + _facing * _drive.AngularVelocity * Mathf.Rad2Deg * Time.deltaTime, 360f);
            _model.localRotation = Quaternion.Euler(_angle, 0f, 0f);
            if (!_turned && Mathf.Abs(Rpm) > 10f)
            {
                _turned = true;
                TracksPlugin.Log.LogInfo("Sprocket #" + PartScript.Part.Id + " is turning: " + Rpm.ToString("n0") + " rpm, " + Torque.ToString("n0") + " N m");
            }
        }
    }
}
