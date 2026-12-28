using System;
using System.Linq;
using System.Globalization;
using System.Xml.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Design;
using Assets.Scripts.Design.PartProperties.Attributes;
using Assets.Scripts.Design.UI.PartProperties;
using UnityEngine;

namespace Tracks
{
    public enum WheelPlace { Middle, Inside, Outside, Free }

    // The bogie's settings, saved in the craft file.
    [PartModifierDesignerHeader("Bogie")]
    public class BogieData : PartModifierData
    {
        private const float MinSize = 0.5f, MaxSize = 1.5f, MinArm = 0.30f, MaxArm = 0.50f, MinGap = 0.17f, MaxGap = 0.50f, MinTrack = 0.20f, MaxTrack = 1.21f;
        private const float MaxSpread = 0.12f, MinTyre = 0.08f, MaxTyre = 0.40f, MinLeaves = 4f, MaxLeaves = 15f;
        private const float MinStiffness = 0.1f, MaxStiffness = 2.5f, MaxDamper = 2.5f;
        private const float MostSize = 10f, MostTrack = 10f, MinWheel = 0.10f, MaxWheel = 0.15f, MinSwing = 0.25f, MaxSwing = 0.45f;
        // The Churchill bogie's wheels are modelled for rails from here to here, from the middle of the track.
        internal const float ModelRailIn = 0.104f, ModelRailOut = 0.154f;
        internal const float FlangeOut = 0.018f, NarrowestRail = 0.050f;
        private const float CheekIn = 0.084f, CheekOut = 0.128f, WheelByShaft = 0.137f;
        private const float HullByCheeks = 0.117f, HullByWheels = 0.099f;     // room from the rails to the hull, with the bracket's cheeks outside the wheels or between them
        private const float FlangeHeight = 0.035f;       // over the tread, at every wheel size
        private const float Same = 0.0005f;     // m

        [DesignerPropertySlider(MinSize, MaxSize, 41, Label = "Size", Order = 1, Tooltip = "Makes the whole bogie bigger or smaller. Its wheels keep their own size.")]
        private float _size = 1f;

        [DesignerPropertySlider(MinTrack, MaxTrack, 203, Label = "Track Width", Order = 2, Tooltip = "Set it to the width of the track, and Stand-off to the sprocket's. The wheels then stand as far from the hull as the sprocket does.")]
        private float _track = 0.405f;

        [DesignerPropertySlider(MinArm, MaxArm, 41, Label = "Wheel Spacing", Order = 4, Tooltip = "How far apart the two wheels are. Longer arms also give the wheels more travel.")]
        private float _arm = BogieShape.Vvss.Arm;

        [DesignerPropertySlider(MinGap, MaxGap, 67, Label = "Wheel Gap", Order = 6, Tooltip = "The room between the arms for the width of a wheel.")]
        private float _gap = BogieMotion.StandardGap;

        [DesignerPropertySlider(MinStiffness, MaxStiffness, 49, Label = "Stiffness", Order = 10, Header = "Suspension", Tooltip = "How hard the springs are. The game fits them to the craft's weight, so 100% suits most tanks.")]
        private float _stiffness = 1f;

        [DesignerPropertySlider(0f, MaxDamper, 51, Label = "Damper", Order = 11, Tooltip = "How quickly the wheels stop bouncing.")]
        private float _damper = 1f;

        [DesignerPropertySlider(0f, SprocketData.MaxStandOff, SprocketData.StandOffSteps, Label = "Stand-off", Order = 3, Tooltip = "Pushes the bogie and its wheels further out from the hull. Its back plate stays on the hull. The sprocket has the same setting.")]
        private float _reach;

        [DesignerPropertySlider(0f, MaxSpread, 25, Label = "Wheel Spacing", Order = 4, Tooltip = "How far apart the two wheels are. The spring gets longer with it.")]
        private float _spread;

        [DesignerPropertySlider(MinTyre, MaxTyre, 33, Label = "Wheel Width", Order = 6, Tooltip = "The room for a wheel beside the arms. Set it to the width of your wheels.")]
        private float _tyre = StandardTyre;

        [DesignerPropertySlider(MinLeaves, MaxLeaves, 12, Label = "Leaves", Order = 12, Tooltip = "How many leaves the spring has. More leaves make it stiffer: 7 is standard, 14 is twice as stiff. Above 10 they get thinner, so the stack stays as high as with 10.")]
        private float _leaves = BogieSpring.StandardLeaves;

        [DesignerPropertySlider(0f, 1f, 21, Label = "Load", Order = 13, Tooltip = "Thicker arms and leaves for a heavier tank: 0% suits about 1.2 tonnes on each wheel, 100% about 2.5 tonnes.")]
        private float _load;

        [DesignerPropertySlider(MinSwing, MaxSwing, 41, Label = "Arm Length", Order = 4, Tooltip = "How far the wheel's axle is from the bar. A longer arm also gives the wheel more travel.")]
        private float _swing = 0.36f;

        private const float MaxOffset = 0.30f, MostOffset = 1e5f;     // m, by the slider and in the craft file

        [DesignerPropertyDropdown(Label = "Wheel Position", Order = 7, Tooltip = "Middle: under the middle of the track, for wheels between two rows of guides or Duals over one row. Inside and Outside: just beside the guides, towards the hull or away from it; Duals take a row of guides between their tyres where there are two. Free: anywhere you like, with the Offset slider. The first three follow the track the wheel is in.")]
        private WheelPlace _place = WheelPlace.Middle;

        [DesignerPropertySlider(-MaxOffset, MaxOffset, 121, Label = "Offset", Order = 8, Tooltip = "How far the wheel is from the middle of the track. The offset in the XML properties, in metres, can be any distance.")]
        private float _offset = 0f;

        private const float StandardTyre = 0.12f;
        private const string With = "true", Without = "false";

        [DesignerPropertyToggleButton(With, Without, Label = "Return Roller", Order = 9, Tooltip = "A roller on top that holds the track up on its way back. It turns with the track that runs under this bogie's wheels.")]
        private string _roller = With;

        [DesignerPropertySlider(MinWheel, MaxWheel, 21, Label = "Wheel Size", Order = 6, Tooltip = "How big the flanged wheels are, across their treads.")]
        private float _wheel = BogieShape.Churchill.TreadRadius;

        [DesignerPropertyToggleButton(With, Without, Label = "Arm Direction", Order = 5, Tooltip = "Which way the arm swings: with its shaft ahead of the wheels or behind them.")]
        private string _shaftAhead = With;

        private readonly float[] _hubs = new float[4];      // m along the axle from the middle of the bogie to each wheel's mount, so that its tyre is in the middle
        private static readonly string[] HubNames = { "frontHub", "rearHub", "frontInnerHub", "rearInnerHub" };
        private float _railIn, _railOut, _trackAt;          // m: the rails of the track it runs on, from the track's middle, and from there to the hull; 0 without one
        private bool _flat;                                 // that track has no rails: these are the places on its links
        private bool _refreshReadings, _refreshPanel;

        internal BogieShape Shape { get; }

        public float Size => _size;
        public float Arm => Shape.Adjustable ? _arm : Shape.Torsion ? _swing : Shape.Arm;
        public float Widened => Shape.Adjustable ? (_gap - BogieMotion.StandardGap) / 2f : Shape.Leaf || Shape.Torsion ? (_tyre - StandardTyre) / 2f : 0f;
        public float Lengthened => Arm - Shape.Arm;
        public float Spread => Shape.Leaf ? _spread : 0f;       // of the arms' gudgeons, each way
        public float Load => Shape.Leaf ? _load : 0f;           // 0 to 1
        public int Leaves => Shape.Leaf ? Mathf.RoundToInt(_leaves) : 0;
        public float Stiffness => Shape.Leaf ? _stiffness * Leaves / BogieSpring.StandardLeaves : _stiffness;
        public float Damper => _damper;
        public bool HasRoller => Shape.RollerRadius > 0f && _roller == With;
        public float RollerRadius => Shape.RollerRadius * _size;
        public float RollerHalf => Shape.RollerHalf * _size;
        public Vector3 RollerPlace => new Vector3(0f, Shape.RollerHeight * _size, 0f);
        public float Facing => Shape.Single && _shaftAhead != With ? -1f : 1f;     // -1: front and rear change places

        // The flanged wheels, at 100% size. They stand on the rails of the track they run in; without one, on those a WWI track of this width has.
        public bool Follows => _trackAt > 0f;
        internal float TrackAt => _trackAt;
        // With a plain wheel on its axle the Churchill bogie shows a pair of its own in that one's place. A Flanged Wheel shows itself.
        internal bool OwnWheels { get; private set; }

        internal void Carry(bool ownWheels)
        {
            if (OwnWheels == ownWheels) return;
            OwnWheels = ownWheels;
            _refreshPanel = true;
            RecalculateMass(true);
        }

        // The tread radius, at 100% size, that a Flanged Wheel of this radius has on this bogie.
        internal float Tread(float radius)
        {
            float tread = Mathf.Clamp(radius / _size, MinWheel, MaxWheel);
            return CheekShift > 0f ? Mathf.Min(tread, WheelByShaft) : tread;
        }

        internal bool TakeWheel(float radius)
        {
            float tread = Tread(radius);
            if (Mathf.Abs(tread - _wheel) < 1e-4f) return false;
            _wheel = tread;
            return true;
        }

        public float WheelRadius => CheekShift > 0f ? Mathf.Min(_wheel, WheelByShaft) : _wheel;
        // What rolls: the treads on a track's rails, and the flanges' edges on anything flat.
        public float RollRadius => Follows && !_flat ? WheelRadius : WheelRadius + FlangeHeight;
        public float RailIn => Follows ? Mathf.Max(_railIn / _size, NarrowestRail) : ModelRailIn + (MountFor(_track) - Shape.Mount) / 2f;
        public float RailOut => Follows ? Mathf.Max(_railOut / _size, RailIn + 0.01f) : ModelRailOut + (MountFor(_track) - Shape.Mount) / 2f;
        // Wheels close together have the bracket's cheeks outside them instead of between them, and slimmer springs and a slimmer arm.
        public float CheekShift => Shape.Flanged && RailOut < CheekOut ? RailOut + FlangeOut + 0.003f - CheekIn : 0f;
        public float SpringShare => Mathf.Min(1f, (RailIn - 0.0035f) / 0.0745f);
        public float ArmShare => Mathf.Min(1f, (RailIn - 0.025f) / 0.078f);
        private float Nearest => HullFrom(RailOut);

        // How far the hull has to be for rails that end here.
        internal static float HullFrom(float railOut) { return railOut + (railOut < CheekOut ? HullByCheeks : HullByWheels); }

        // The outer edge of the furthest rails that leave the bracket room.
        internal static float Farthest(float hull) { return hull - HullByWheels >= CheekOut ? hull - HullByWheels : Mathf.Min(hull - HullByCheeks, CheekOut - 0.001f); }
        public float Travel => BogieMotion.Travel(Shape, Arm) * _size;

        // At 100% size, from the middle of the wheels to the hull.
        public float Mount => !Follows ? MountFor(_track) + _reach / _size : Shape.Torsion ? _trackAt / _size : Mathf.Max(_trackAt / _size, Shape.Flanged ? Nearest : Shape.NearestMount + Widened);
        private float MountFor(float track) { return Mathf.Max((track / 2f + BogieShape.MountRoom) / _size, Shape.NearestMount + Widened); }

        // The guides of the track its wheel is in (TrackSize.GuideRows) and half that track's width, and the wheel it has: its width, m, and whether it has two tyres.
        private Vector2 _guides;
        private float _halfTrack, _wheelWidth;
        private bool _duals;

        internal Vector2 Guides => _guides;
        internal float HalfTrack => _halfTrack;

        // Takes the track its wheel is in, whose middle is this far from the hull (0 without one), and that wheel. True if that changes something.
        internal bool Beside(Vector2 guides, float halfTrack, float trackAt, float width, bool duals)
        {
            if (Mathf.Abs(trackAt - _trackAt) < Same && (guides - _guides).sqrMagnitude < Same * Same && Mathf.Abs(halfTrack - _halfTrack) < Same && Mathf.Abs(width - _wheelWidth) < Same && duals == _duals) return false;
            _trackAt = trackAt;
            _guides = guides;
            _halfTrack = halfTrack;
            _wheelWidth = width;
            _duals = duals;
            _before = Offset;
            _refreshPanel = true;
            return true;
        }

        private const float ClearOfGuides = 0.005f, ArmFace = 0.095f, NoGuides = 0.010f;      // m; from the hull to just clear of the arm; the last is half a guide, as long as the wheel isn't in a track

        private float HalfWheel => (_wheelWidth > 0f ? _wheelWidth : _tyre * _size) / 2f;

        // How far in the arm lets the wheel go, m. Below 0 if it doesn't let it reach the middle.
        private float FarthestIn => (Mount - ArmFace) * _size - HalfWheel;

        // From the track's middle to that of a wheel just outside the guides, or of two tyres with a row of guides between them.
        private float BesideGuides => _duals && _guides.x > 0f ? (_guides.x + _guides.y) / 2f : (_guides.y > 0f ? _guides.y : NoGuides) + ClearOfGuides + HalfWheel;

        // There is no room at the hull for Inside, but there is between the two rows of guides.
        private bool Between => BesideGuides > FarthestIn + Same && _guides.x > HalfWheel;

        // Where the wheel should be, if the arm lets it.
        private float Wanted => _place == WheelPlace.Middle ? 0f : _place == WheelPlace.Outside ? BesideGuides : Between ? -Mathf.Max(0f, _guides.x - ClearOfGuides - HalfWheel) : -BesideGuides;

        // How much further out the track has to be for Inside to clear the guides, m; 0 if it does.
        internal float Short => Shape.Torsion && Follows && _place == WheelPlace.Inside && (Between || OnGuides) ? Mathf.Max(0f, BesideGuides - FarthestIn) : 0f;

        // The arm keeps the wheel from the middle.
        internal bool Cramped => Shape.Torsion && Follows && _place == WheelPlace.Middle && FarthestIn < -Same;

        // It stands on the guides of its track.
        internal bool OnGuides => Shape.Torsion && Follows && _wheelWidth > 0f && TrackSize.OnGuides(_guides, Offset, _wheelWidth, _duals);

        // From the middle of the track to the middle of the wheel, m, out from the hull above 0.
        public float Offset
        {
            get
            {
                if (!Shape.Torsion) return 0f;
                if (_place == WheelPlace.Free) return _offset;
                return _place == WheelPlace.Middle && !Follows ? 0f : Mathf.Max(Wanted, -FarthestIn);
            }
        }

        public BogieScript Script { get; private set; }

        // Takes the rails and the place of the track its wheels run in. True if that changes the bogie.
        internal bool Follow(float railIn, float railOut, float trackAt)
        {
            if (Mathf.Abs(railIn - _railIn) + Mathf.Abs(railOut - _railOut) + Mathf.Abs(trackAt - _trackAt) < Same) return false;
            _refreshPanel |= Follows != trackAt > 0f;
            _railIn = railIn;
            _railOut = railOut;
            _trackAt = trackAt;
            return true;
        }

        // Also on a track without rails, where the wheels run beside its guides.
        internal bool Follow(TrackSize track, float trackAt)
        {
            bool turned = _flat == track.HasRails;
            _flat = !track.HasRails;
            return Follow(track.RailIn, track.RailOut, trackAt) || turned;
        }

        // On other rails than those it was built for: a track that was changed in the craft file. Its back plate and its axle stay where they are.
        internal bool TakeRails(TrackSize track)
        {
            const float near = 0.003f;
            if (Mathf.Abs(RailIn * _size - track.RailIn) < near && Mathf.Abs(RailOut * _size - track.RailOut) < near) return false;
            return Follow(track, Mount * _size);
        }

        // Why its wheels can't stand on the rails of their track; null if they do.
        internal string Misfit
        {
            get
            {
                if (!Follows || !Shape.Flanged) return null;
                if (_railIn / _size < NarrowestRail - Same) return "a bogie is too big for this track";
                float missing = Nearest * _size - _trackAt;
                return missing > Same ? "a bogie is " + (missing * 100f).ToString("0.#") + " cm too far out" : null;
            }
        }

        // The bogie this wheel is on, if any.
        internal static BogieData Under(PartData wheel)
        {
            if (wheel == null) return null;
            foreach (PartConnection connection in wheel.PartConnections)
            {
                BogieData bogie = connection.GetOtherPart(wheel)?.GetModifier<BogieData>();
                if (bogie != null) return bogie;
            }
            return null;
        }

        public Type ModifierScriptType => typeof(BogieScript);

        public BogieData() : this(BogieShape.Vvss) { }

        internal BogieData(BogieShape shape) : base(new XElement("TrackBogie"))
        {
            Shape = shape;
            _track = shape.TrackWidth;
        }

        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            string name = property.Member.Name;
            if (name == nameof(_arm) || name == nameof(_gap)) return () => Shape.Adjustable;
            if (name == nameof(_swing) || name == nameof(_place)) return () => Shape.Torsion;
            if (name == nameof(_offset)) return () => Shape.Torsion && _place == WheelPlace.Free;
            if (name == nameof(_tyre)) return () => Shape.Leaf || Shape.Torsion && !Follows;
            if (name == nameof(_spread) || name == nameof(_leaves) || name == nameof(_load)) return () => Shape.Leaf;
            if (name == nameof(_wheel)) return () => Shape.Flanged && OwnWheels;
            if (name == nameof(_shaftAhead)) return () => Shape.Single;
            if (name == nameof(_track) || name == nameof(_reach)) return () => !Follows;
            if (name == nameof(_roller)) return () => Shape.RollerRadius > 0f;
            return base.GetGenericDesignerPropertyVisibilityCallback(property);
        }

        public override PartModifierScript Initialize(GameObject parentGameObject, PartData.PartCreationInfo partCreationInfo, AircraftScript aircraftScript)
        {
            Script = parentGameObject.AddComponent<BogieScript>();
            Script.Data = this;
            return Script;
        }

        // Where this size has the part's connection points.
        internal Vector3 Point(int index)
        {
            if (index == 0) return new Vector3(-Mount, Shape.MountHeight, 0f) * _size;
            if (index < Shape.FirstWheel && Shape.Single) return new Vector3(-0.08f, 0.224f, 0.05f * Facing) * _size;     // on the top plate
            if (index < Shape.FirstWheel) return new Vector3(-Mount + 0.03f, 0.412f, 0f) * _size;     // behind the roller
            Vector2 axle = (BogieMotion.Axle(Shape, Arm, Shape.Droop) + new Vector2(Spread, 0f)) * _size;
            return new Vector3(Hub(index), axle.y, Way(index - Shape.FirstWheel) * axle.x);
        }

        // Which way along the bogie this wheel's axle is measured: 1 ahead, -1 behind.
        internal float Way(int wheel) { return (Shape.End(wheel + Shape.FirstWheel) == 0 ? 1f : -1f) * Facing; }

        internal void TurnRound() { _shaftAhead = _shaftAhead == With ? Without : With; }

        // On a mirrored bogie the other end is the front one.
        public override object GetSymmetricValue(string propertyName, int symmetricPartCount, PartModifierData sourceModifier, object sourceValue)
        {
            if (propertyName == nameof(_shaftAhead) && symmetricPartCount == 2) return (string)sourceValue == With ? Without : With;
            return base.GetSymmetricValue(propertyName, symmetricPartCount, sourceModifier, sourceValue);
        }

        // A bogie scaled in the craft file gets that scale as its Size, so its travel, its wheels' places and its weight are those of a bogie this big.
        private void TakePartScale()
        {
            if (Part == null || !Part.PartScale.HasValue) return;
            Vector3 scale = Part.PartScale.Value;
            float across = Mathf.Abs(scale.x), round = (Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 2f;
            if (!(across > 0.01f && round > 0.01f)) return;
            float out_ = Mount * _size * across;
            if (Follows) _trackAt = out_;       // the track's rails don't change with the bogie
            _size = Mathf.Clamp(_size * round, MinSize, MostSize);
            _track = Mathf.Clamp(_track * across, MinTrack, MostTrack);
            _offset *= across;
            _reach = Mathf.Max(0f, out_ - MountFor(_track) * _size);
            for (int i = 0; i < Shape.Wheels; i++) _hubs[i] *= across;
            Part.PartScale = null;
            TracksPlugin.Log?.LogInfo(Shape.Name + " #" + Part.Id + " was scaled in the craft file; its Size is now " + (_size * 100f).ToString("n0") + "%");
        }

        // Where the middle of a tyre of this width goes: between the arms, or beside the arm with the others across from it.
        // A flanged pair stands over the arm, a wheel on each side of it.
        internal float PairPlace => Offset;
        internal float TyrePlace(int index, float width) { return Shape.WheelSide(index) * (Shape.PairGap * _size + width) / 2f + Offset; }

        internal float Hub(int index)
        {
            float saved = _hubs[index - Shape.FirstWheel];
            return saved != 0f ? saved : TyrePlace(index, 0f);
        }

        // Without its wheel.
        internal Vector3 BarePoint(int index) { SetHub(index, 0f); return Point(index); }

        internal void SetHub(int index, float place) { _hubs[index - Shape.FirstWheel] = place; }

        public override XElement GenerateStateXml()
        {
            XElement state = base.GenerateStateXml();
            state.SetAttributeValue("size", _size);
            state.SetAttributeValue("trackWidth", _track);
            state.SetAttributeValue("reach", _reach);
            if (Shape.Adjustable)
            {
                state.SetAttributeValue("arm", _arm);
                state.SetAttributeValue("gap", _gap);
            }
            if (Shape.Leaf)
            {
                state.SetAttributeValue("spread", _spread);
                state.SetAttributeValue("leaves", Leaves);
                state.SetAttributeValue("load", _load);
            }
            if (Shape.Leaf || Shape.Torsion) state.SetAttributeValue("wheelWidth", _tyre);
            if (Shape.Torsion)
            {
                state.SetAttributeValue("armLength", _swing);
                state.SetAttributeValue("wheelPosition", _place);
                state.SetAttributeValue("offset", _offset);
                if (_halfTrack > 0f) state.SetAttributeValue("guides", string.Join(" ", new[] { _guides.x, _guides.y, _halfTrack }.Select(v => v.ToString("0.#####", CultureInfo.InvariantCulture))));
                if (Follows) state.SetAttributeValue("trackAt", _trackAt);
                if (_wheelWidth > 0f) state.SetAttributeValue("wheel", _wheelWidth);
                if (_duals) state.SetAttributeValue("duals", true);
            }
            if (!Shape.Single && Follows) state.SetAttributeValue("trackAt", _trackAt);
            if (Shape.Single) state.SetAttributeValue("shaftAhead", _shaftAhead);
            if (Shape.Flanged)
            {
                state.SetAttributeValue("wheelRadius", _wheel);
                state.SetAttributeValue("ownWheels", OwnWheels);
                if (Follows && _flat) state.SetAttributeValue("flat", true);
                if (Follows) state.SetAttributeValue("rails", string.Join(" ", new[] { _railIn, _railOut, _trackAt }.Select(v => v.ToString("0.#####", CultureInfo.InvariantCulture))));
            }
            if (Shape.RollerRadius > 0f) state.SetAttributeValue("returnRoller", _roller);
            state.SetAttributeValue("stiffness", _stiffness);
            state.SetAttributeValue("damper", _damper);
            for (int i = 0; i < Shape.Wheels; i++) state.SetAttributeValue(HubNames[i], _hubs[i]);
            return state;
        }

        public override void RestoreFromState(XElement stateElement, int craftXmlVersion)
        {
            base.RestoreFromState(stateElement, craftXmlVersion);
            _size = Restored(stateElement, "size", 1f, MinSize, MostSize);
            _arm = Restored(stateElement, "arm", BogieShape.Vvss.Arm, MinArm, MaxArm);
            _track = Restored(stateElement, "trackWidth", Shape.TrackWidth, MinTrack, MostTrack);
            _gap = Restored(stateElement, "gap", BogieMotion.StandardGap, MinGap, MaxGap);
            _reach = Restored(stateElement, "reach", 0f, 0f, SprocketData.MaxStandOff * MostSize);
            _spread = Restored(stateElement, "spread", 0f, 0f, MaxSpread);
            _tyre = Restored(stateElement, "wheelWidth", StandardTyre, MinTyre, MaxTyre);
            _swing = Restored(stateElement, "armLength", BogieShape.TorsionBar.Arm, MinSwing, MaxSwing);
            _offset = Restored(stateElement, "offset", 0f, -MostOffset, MostOffset);
            _place = Enum.TryParse((string)stateElement.Attribute("wheelPosition"), true, out WheelPlace place) && Enum.IsDefined(typeof(WheelPlace), place) ? place : WheelPlace.Middle;
            _wheelWidth = Restored(stateElement, "wheel", 0f, 0f, MostTrack);
            _duals = (string)stateElement.Attribute("duals") == "true";
            float[] rows = ((string)stateElement.Attribute("guides") ?? "").Split(' ').Select(p => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && n >= 0f && n < MostTrack ? n : 0f).ToArray();
            _guides = rows.Length == 3 && rows[1] > rows[0] ? new Vector2(rows[0], rows[1]) : Vector2.zero;
            _halfTrack = rows.Length == 3 ? rows[2] : 0f;
            _leaves = Mathf.Round(Restored(stateElement, "leaves", BogieSpring.StandardLeaves, MinLeaves, MaxLeaves));
            _load = Restored(stateElement, "load", 0f, 0f, 1f);
            _roller = (string)stateElement.Attribute("returnRoller") == Without ? Without : With;
            _wheel = Restored(stateElement, "wheelRadius", BogieShape.Churchill.TreadRadius, MinWheel, MaxWheel);
            OwnWheels = Shape.Flanged && (string)stateElement.Attribute("ownWheels") != "false";
            _shaftAhead = (string)stateElement.Attribute("shaftAhead") == Without ? Without : With;
            RestoreRails((string)stateElement.Attribute("rails"));
            if (!Shape.Flanged) _trackAt = Restored(stateElement, "trackAt", 0f, 0f, MostTrack);
            _flat = (string)stateElement.Attribute("flat") == "true";
            _stiffness = Restored(stateElement, "stiffness", 1f, MinStiffness, MaxStiffness);
            _damper = Restored(stateElement, "damper", 1f, 0f, MaxDamper);
            for (int i = 0; i < Shape.Wheels; i++) _hubs[i] = Restored(stateElement, HubNames[i], 0f, -5f - MostOffset, 5f + MostOffset);
            TakePartScale();
            _before = Offset;
            RecalculateMass(true);
        }

        private void RestoreRails(string saved)
        {
            _railIn = _railOut = _trackAt = 0f;
            float[] v = (saved ?? "").Split(' ').Select(p => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && n > 0f && n < MostTrack ? n : 0f).ToArray();
            if (!Shape.Flanged || v.Length != 3 || v[0] <= 0f || v[1] <= v[0] || v[2] <= v[1]) return;
            _railIn = v[0];
            _railOut = v[1];
            _trackAt = v[2];
        }

        private static float Restored(XElement state, string name, float standard, float min, float max)
        {
            float value = (float?)state.Attribute(name) ?? standard;
            return float.IsNaN(value) ? standard : Mathf.Clamp(value, min, max);
        }

        // kg
        internal float Weight => (Shape.Mass + Shape.WidthMass * Widened + Shape.ArmMass * (Lengthened + Spread) + Shape.LoadMass * Load + (Shape.Leaf ? BogieSpring.Mass(Leaves, Load, Spread) - BogieSpring.Mass(BogieSpring.StandardLeaves, 0f, 0f) : 0f) + Shape.MountMass * (Shape.Torsion ? Mathf.Max(ShortestAxle, Mount - Shape.Mount + Offset / _size) : Mount - Shape.Mount) + (Shape.Flanged ? Shape.WheelMass * ((OwnWheels ? _wheel * _wheel / (Shape.TreadRadius * Shape.TreadRadius) : 0f) - 1f) : 0f) + (HasRoller ? Shape.RollerMass : 0f)) * _size * _size * _size;

        // The part type has the standard bogie's mass; the game counts in units of 100 kg.
        // Its weight sits up in the bracket.
        protected override float CalculateMass()
        {
            Part.CenterOfMass = new Vector3(0f, Shape.WeightHeight * _size, 0f);
            return (Weight - Shape.Mass) * 0.01f;
        }

        public override string GetGenericDesignerPropertyToggleButtonValueLabel(string propertyName, string value)
        {
            return propertyName == nameof(_shaftAhead) ? value == With ? "Normal" : "Reversed" : base.GetGenericDesignerPropertyToggleButtonValueLabel(propertyName, value);
        }

        public override void OnGenericDesignerPropertyChanged(string propertyName, string value)
        {
            base.OnGenericDesignerPropertyChanged(propertyName, value);
            if (propertyName == nameof(_stiffness) || propertyName == nameof(_damper)) return;
            if (propertyName == nameof(_size) || propertyName == nameof(_gap) || propertyName == nameof(_tyre) || propertyName == nameof(_wheel)) _refreshReadings = true;
            if (propertyName == nameof(_place))
            {
                if (_place == WheelPlace.Free) _offset = _before;       // starts where the wheel is
                _refreshPanel = true;
            }
            if (Script != null) Refit();
            if (propertyName == nameof(_place) && Trouble != null) Designer.Instance.ShowMessage(Trouble);
        }

        // What keeps the wheel from the place that was picked. Free goes anywhere.
        internal string Trouble =>
            _place == WheelPlace.Free ? null
            : Short > 0f ? "No room for the wheel inside the guides. Add " + Mathf.CeilToInt(Short * 100f) + " cm Stand-off to the sprocket."
            : Cramped ? "No room for the wheel in the middle, the arm is in the way. Add " + Mathf.CeilToInt(-FarthestIn * 100f) + " cm Stand-off to the sprocket."
            : OnGuides ? "The wheel runs into the track's guides here. Try another Wheel Position."
            : null;

        private float _before;      // the wheel's place before a setting was changed
        private const float ShortestAxle = -0.08f;

        internal void Refit()
        {
            _before = Offset;
            // The back plate stays where it is on the hull, and the rest of the bogie moves.
            Transform placed = Script.PartScript.transform;
            Vector3 plate = placed.TransformPoint(Part.AttachPoints[0].Position);
            BogieModel.Resize(Script.PartScript, this);
            placed.position += plate - placed.TransformPoint(Part.AttachPoints[0].Position);
            Script.PlaceWheels();
            RecalculateMass(true);
            Designer.Instance.SetAircraftStructureChanged();
        }

        // Its first group of settings is named after the part.
        public override void OnGenericDesignerPropertiesVisible(IGenericPartProperties genericPartPropertiesScript)
        {
            base.OnGenericDesignerPropertiesVisible(genericPartPropertiesScript);
            genericPartPropertiesScript.SetModifierHeaderText(Shape.Name);
        }

        public override void OnGenericDesignerPropertiesUpdate(IGenericPartProperties genericPartProperties)
        {
            base.OnGenericDesignerPropertiesUpdate(genericPartProperties);
            if (_refreshPanel) genericPartProperties.RefreshUI();
            bool readings = _refreshReadings && !_refreshPanel;
            _refreshReadings = _refreshPanel = false;
            if (!readings) return;
            foreach (string name in new[] { nameof(_track), nameof(_arm), nameof(_gap), nameof(_spread), nameof(_tyre), nameof(_swing), nameof(_offset), nameof(_wheel) }) genericPartProperties.GetProperty<SliderProperty>(name)?.RefreshUI();
        }

        public override string GetGenericDesignerPropertySliderValueLabel(string propertyName, float sliderValue)
        {
            switch (propertyName)
            {
                case nameof(_track): return ((MountFor(sliderValue) * _size - BogieShape.MountRoom) * 200f).ToString("0.#") + " cm";
                case nameof(_arm): return (BogieMotion.Axle(Shape, sliderValue, Shape.Droop).x * 2f * _size * 100f).ToString("0.#") + " cm";
                case nameof(_spread): return ((BogieMotion.Axle(Shape, Arm, Shape.Droop).x + sliderValue) * 2f * _size * 100f).ToString("0.#") + " cm";
                case nameof(_offset): return Mathf.Abs(sliderValue) < 0.0005f ? "Middle" : Mathf.Abs(sliderValue * 100f).ToString("0.#") + (sliderValue < 0f ? " cm in" : " cm out");
                case nameof(_reach): return (sliderValue * 100f).ToString("0.#") + " cm";
                case nameof(_leaves): return Mathf.RoundToInt(sliderValue).ToString();
                case nameof(_swing):
                case nameof(_tyre):
                case nameof(_gap): return (sliderValue * _size * 100f).ToString("0.#") + " cm";
                case nameof(_wheel): return ((CheekShift > 0f ? Mathf.Min(sliderValue, WheelByShaft) : sliderValue) * 2f * _size * 100f).ToString("0.#") + " cm";
                case nameof(_size):
                case nameof(_load):
                case nameof(_stiffness):
                case nameof(_damper): return (sliderValue * 100f).ToString("0.#") + "%";
                default: return base.GetGenericDesignerPropertySliderValueLabel(propertyName, sliderValue);
            }
        }
    }
}
