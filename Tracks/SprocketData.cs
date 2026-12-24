using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Design;
using Assets.Scripts.Design.UI.PartProperties;
using Assets.Scripts.Design.PartProperties.Attributes;
using Assets.Scripts.Design.Symmetry;
using UnityEngine;

namespace Tracks
{
    // A wheel the track runs round, by part ID, and where the track has to touch it.
    public struct TrackWheel
    {
        public int Id;
        internal TrackPath.Sides Touch;
    }

    // A sprocket with one of its tracks, as saved in the craft file.
    public enum SprocketStyle { American, Czechoslovak, GermanLight, GermanHeavy, FrenchLight, FrenchHeavy, FrenchPostwar, RussianLight, RussianNotched, RussianMedium, RussianHeavy, British, BritishInfantry, BritishWwi, AmericanE8 }

    public enum Country { American, German, Czechoslovak, French, Russian, British }

    public enum GuideCount { [Description("Double Guides")] Double, [Description("Single Guide")] Single, [Description("E8 Steel")] E8 }

    public enum TrackWeight { Light, Heavy }

    public enum FrenchTrack { Light, Heavy, Postwar }

    public enum RussianTrack { Light, [Description("Light Notched")] Notched, Medium, Heavy }

    public enum BritishTrack { Ribbed, Infantry, [Description("WWI")] Wwi }

    public enum SteeringKind { Brake, Neutral }

    // The sprocket's settings and its track's wheels, saved in the craft file.
    [PartModifierDesignerHeader("Track Sprocket")]
    public class SprocketData : PartModifierData, IModifierWithOutputs, IPartIDChangedListener
    {
        private const float MinRussianWidth = 0.24f, MinBritishWidth = 0.42f, MinInfantryWidth = 0.54f, MinWwiWidth = 0.46f, MinFrenchWidth = 0.35f, MinWidth = 0.385f, MaxWidth = 0.805f, MinScale = 0.5f, MaxScale = 1.5f;
        private const float MaxSlack = 0.4f;
        private const int MinSteelTeeth = 12;
        private const float MinBrake = 5000f, MaxBrake = 150000f, BrakeStep = 5000f;

        [DesignerPropertySlider(MinBrake, MaxBrake, 30, Label = "Brake Torque", Order = 10, Tooltip = "The most the sprocket's brake can hold, with the Brake input all the way on. Steering has a brake of its own.")]
        private float _brakeTorque = 40000f;

        [DesignerPropertyToggleButton(Label = "Steering", Order = 9, Tooltip = "Brake: Turn alone swings the craft round one held track. Neutral: Turn alone drives the tracks against each other and spins the craft on the spot. With throttle both turn the same way. Neutral needs a gearbox, and the same setting on both sides.")]
        private SteeringKind _steering = SteeringKind.Brake;

        [DesignerPropertyToggleButton(Label = "Style", Order = 2, Header = "Style", Tooltip = "The country the sprocket and its tracks look like. American: a toothed plate with a wavy opening, bolted onto a bowl-shaped hub, for rubber or steel links. German: eight open spokes and a domed hub, for steel links. Czechoslovak: a dished plate with round holes, for steel links with one guide in the middle. French: a closed riveted disc and a bolted cap. Russian: a cast wheel with thick ribs, for steel links with one or two guides. British: a flat rim that steps down into a bowl, and a ring of small bolts, for steel links with one guide.")]
        private Country _country = Country.American;

        [DesignerPropertyToggleButton(Label = "Track", Order = 3, Tooltip = "Double Guides: the wheels run between two guides on each link. Single Guide: one guide in the middle, for wheels in pairs with a gap between them. E8 Steel: broad steel links in two halves with a zigzag ridge and one guide in the middle, as on the M4A3E8 Sherman.")]
        private GuideCount _guides = GuideCount.Double;

        [DesignerPropertyToggleButton(Label = "Track", Order = 4, Tooltip = "Light: a narrow open link with one guide, as on early Panzers. Heavy: a broad link with two guides, as on the Panther and Tiger.")]
        private TrackWeight _weight = TrackWeight.Light;

        [DesignerPropertyToggleButton(Label = "Track", Order = 4, Tooltip = "Light: short steel links with one zigzag bar and one guide, as on the Somua S35. Heavy: a broad ridge on each link and two guides, as on the Char B1; Scale 140% gives its real size. Postwar: a rubber pad between two steel bars and two guides, as on the AMX-13 and AMX-30.")]
        private FrenchTrack _french = FrenchTrack.Light;

        [DesignerPropertyToggleButton(Label = "Track", Order = 4, Tooltip = "Light: long flat plates, as on the BT-2, on a wheel with rollers that push the guides. Light Notched: shorter flat plates with a notch in each side for a toothed wheel. Medium: a cast waffle pattern, in the manner of the T-34. Heavy: broad links with two ridged halves side by side and two guides.")]
        private RussianTrack _russian = RussianTrack.Light;

        [DesignerPropertyToggleButton(Label = "Track", Order = 4, Tooltip = "Ribbed: short links with a round bar across and five ribs, in the manner of the Centurion and Crusader. Infantry: long broad links with one big flat shoe whose ends sweep up, in the manner of the Churchill. WWI: flat bolted plates with a low ridge front and back, on two rails, in the manner of the Mark I to V.")]
        private BritishTrack _british = BritishTrack.Ribbed;

        [DesignerPropertySlider(TrackSize.MinTeeth, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.MinTeeth + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int _teeth = TrackSize.StandardTeeth;

        // A style that takes fewer sizes has its own slider for the same setting.
        [DesignerPropertySlider(MinSteelTeeth, TrackSize.MaxTeeth, TrackSize.MaxTeeth - MinSteelTeeth + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int SteelTeeth { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(TrackSize.FewestRollers, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.FewestRollers + 1, Label = "Rollers", Order = 5, Tooltip = "More rollers make a bigger sprocket. The links keep their size.")]
        private int Rollers { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(TrackSize.FewestLong, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.FewestLong + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int LongTeeth { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(MinWidth, MaxWidth, 43, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. The room for wheels beside or between the guides grows with it.")]
        private float _width = TrackSize.StandardWidth;

        [DesignerPropertySlider(0.45f, MaxWidth, 72, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket.")]
        private float CzechoslovakWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(0.65f, MaxWidth, 32, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. The room for wheels beside or between the guides grows with it.")]
        private float HeavyWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinFrenchWidth, MaxWidth, 92, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. Between two guides, the room for wheels grows with it.")]
        private float FrenchWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinRussianWidth, MaxWidth, 114, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket.")]
        private float RussianWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinBritishWidth, MaxWidth, 78, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. The ribs stay evenly spaced.")]
        private float BritishWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinInfantryWidth, MaxWidth, 54, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. The knuckles grow evenly.")]
        private float InfantryWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinWwiWidth, MaxWidth, 70, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. The rails move apart and the plates reach further out.")]
        private float WwiWidth { get => _width; set => _width = value; }

        [DesignerPropertySlider(MinScale, MaxScale, 21, Label = "Scale", Order = 7, Tooltip = "Makes the links and the sprocket bigger or smaller as a whole.")]
        private float _scale = 1f;

        [DesignerPropertySlider(0f, MaxSlack, 41, Exponent = 1.5f, Label = "Track Slack", Order = 8, Tooltip = "Extra track length. It hangs between the wheels, most in the longest gaps, and lies on wheels under it.")]
        private float _slack = 0f;

        [DesignerPropertyButton(Label = "Edit Track", Style = ButtonStyle.Primary, Order = 0, Tooltip = "Pick the wheels the track runs round.")]
        private bool _editTrack = false;

        [DesignerPropertyButton(Label = "Remove Track", Style = ButtonStyle.Danger, Order = 1)]
        private bool _removeTrack = false;

        private readonly List<TrackWheel> _wheels = new List<TrackWheel>();
        private bool _lostWheel;

        public IReadOnlyList<TrackWheel> Wheels => _wheels;

        // Goes up with every change of the wheels.
        public int WheelsVersion { get; private set; }

        private Assembly _assembly;
        private CraftLoadContext _loadContext;
        private bool _weighed;
        private float _trackMass;           // kg
        private Vector2 _trackMiddle;       // from the sprocket, x forward

        private SprocketStyle Style
        {
            get => _country == Country.American ? (_guides == GuideCount.E8 ? SprocketStyle.AmericanE8 : SprocketStyle.American) : _country == Country.Czechoslovak ? SprocketStyle.Czechoslovak :
                _country == Country.French ? SprocketStyle.FrenchLight + (int)_french :
                _country == Country.Russian ? SprocketStyle.RussianLight + (int)_russian :
                _country == Country.British ? SprocketStyle.British + (int)_british :
                _weight == TrackWeight.Heavy ? SprocketStyle.GermanHeavy : SprocketStyle.GermanLight;
            set
            {
                if (value == SprocketStyle.AmericanE8) _guides = GuideCount.E8;
                else if (value == SprocketStyle.American && _guides == GuideCount.E8) _guides = GuideCount.Double;
                _country = value == SprocketStyle.American || value == SprocketStyle.AmericanE8 ? Country.American : value == SprocketStyle.Czechoslovak ? Country.Czechoslovak : 
                    value >= SprocketStyle.British ? Country.British : value >= SprocketStyle.RussianLight ? Country.Russian : value >= SprocketStyle.FrenchLight ? Country.French : Country.German;
                _weight = value == SprocketStyle.GermanHeavy ? TrackWeight.Heavy : TrackWeight.Light;
                _french = _country == Country.French ? (FrenchTrack)(value - SprocketStyle.FrenchLight) : FrenchTrack.Light;
                _russian = _country == Country.Russian ? (RussianTrack)(value - SprocketStyle.RussianLight) : RussianTrack.Light;
                _british = _country == Country.British ? (BritishTrack)(value - SprocketStyle.British) : BritishTrack.Ribbed;
            }
        }

        public TrackSize Size => TrackSize.Get(Style, _teeth, _width, _scale);

        private bool OnePin => _country != Country.American;

        private bool Rubber => TrackSize.HasPads(Style);

        // The link models, and the paint slot for each of their materials.
        internal string Connector => Style == SprocketStyle.American ? "sherman_connector" : Size.SecondLinkModel;
        internal int[] ShoePaint => Rubber ? new[] { 3, 4, 5 } : new[] { 3, 5 };
        internal int[] ConnectorPaint => OnePin ? ShoePaint : new[] { 5 };
        internal string Shoe => !OnePin && _guides == GuideCount.Single ? "sherman_shoe_one" : Size.LinkModel;

        // Metres of track more than the tight track has.
        public float Slack => _slack * _scale;

        public float BrakeTorque => _brakeTorque;

        public bool Neutral => _steering == SteeringKind.Neutral;

        public SprocketScript Script { get; private set; }

        public Type ModifierScriptType => typeof(SprocketScript);

        public SprocketData() : base(new XElement("TrackSprocket")) { }

        public override PartModifierScript Initialize(GameObject parentGameObject, PartData.PartCreationInfo partCreationInfo, AircraftScript aircraftScript)
        {
            Script = parentGameObject.AddComponent<SprocketScript>();
            Script.Data = this;
            return Script;
        }

        public override XElement GenerateStateXml()
        {
            XElement state = base.GenerateStateXml();
            state.SetAttributeValue("brakeTorque", _brakeTorque);
            state.SetAttributeValue("steering", _steering);
            state.SetAttributeValue("style", Style);
            state.SetAttributeValue("guides", _guides);
            state.SetAttributeValue("teeth", _teeth);
            state.SetAttributeValue("width", _width);
            state.SetAttributeValue("scale", _scale);
            state.SetAttributeValue("slack", _slack);
            // "part ID" or "part ID:sides"
            if (_wheels.Count > 0)
                state.SetAttributeValue("wheels", string.Join(" ", _wheels.Select(w => w.Touch == TrackPath.Sides.Auto ? Number(w.Id) : Number(w.Id) + ":" + Number((int)w.Touch))));
            return state;
        }

        public override void RestoreFromState(XElement stateElement, int craftXmlVersion)
        {
            base.RestoreFromState(stateElement, craftXmlVersion);
            float saved = (float?)stateElement.Attribute("brakeTorque") ?? _brakeTorque;
            if (!float.IsNaN(saved)) _brakeTorque = Mathf.Clamp(saved, MinBrake, MaxBrake);

            _steering = Chosen(stateElement, "steering", SteeringKind.Brake);
            _guides = Chosen(stateElement, "guides", GuideCount.Double);
            Style = Chosen(stateElement, "style", SprocketStyle.American);
            _teeth = Mathf.Clamp((int?)stateElement.Attribute("teeth") ?? TrackSize.StandardTeeth, TrackSize.FewestRollers, TrackSize.MaxTeeth);
            _width = Restored(stateElement, "width", TrackSize.UsualWidth(Style), MinRussianWidth, MaxWidth);
            KeepInRange();
            _scale = Restored(stateElement, "scale", 1f, MinScale, MaxScale);
            _slack = Restored(stateElement, "slack", 0f, 0f, MaxSlack);
            RecalculateMass(true);

            _wheels.Clear();
            foreach (string item in ((string)stateElement.Attribute("wheels") ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = item.Split(':');
                int touch = 0;
                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) continue;
                if (parts.Length > 1) int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out touch);
                if (!_wheels.Exists(w => w.Id == id)) _wheels.Add(new TrackWheel { Id = id, Touch = (TrackPath.Sides)(touch & 15) });
            }
            WheelsVersion++;
        }

        private static T Chosen<T>(XElement state, string name, T standard) where T : struct
        {
            return Enum.TryParse((string)state.Attribute(name), true, out T value) && Enum.IsDefined(typeof(T), value) ? value : standard;
        }

        private static float Restored(XElement state, string name, float standard, float min, float max)
        {
            float value = (float?)state.Attribute(name) ?? standard;
            return value >= min && value <= max ? value : float.IsNaN(value) ? standard : Mathf.Clamp(value, min, max);
        }

        // The part type has the standard sprocket's mass; the game counts in units of 100 kg.
        // The balance point goes to the middle of the weight of sprocket and track.
        protected override float CalculateMass()
        {
            WeighTrack();
            float all = Size.SprocketMass + _trackMass;
            Part.CenterOfMass = Part.PartType.CenterOfMass + new Vector3(0f, _trackMiddle.y, _trackMiddle.x) * (_trackMass / all);
            return (all - SprocketPart.StandardMass) * 0.01f;
        }

        // kg
        internal float TrackMass { get { WeighTrack(); return _trackMass; } }

        // In flight the track keeps the weight it started with, whatever becomes of its wheels.
        private void WeighTrack()
        {
            bool flying = _loadContext == CraftLoadContext.Flight;
            if (flying && _weighed) return;
            _trackMass = 0f;
            _trackMiddle = Vector2.zero;
            PartScript script = Script != null ? Script.PartScript : null;
            Assembly assembly = !flying && script != null ? script.Aircraft?.Aircraft?.Assembly : _assembly;
            if (assembly == null) return;
            _weighed = true;
            // Parts in the designer are where their objects are; what was saved can be out of date.
            Vector3 Place(PartData part) { return !flying && part.PartScript != null ? part.PartScript.transform.position : part.Position; }
            Quaternion Turned(PartData part) { return !flying && part.PartScript != null ? part.PartScript.transform.rotation : Quaternion.Euler(part.Rotation); }
            Vector3 place = Place(Part);
            Quaternion back = Quaternion.Inverse(Turned(Part));
            List<TrackPath.Wheel> circles = new List<TrackPath.Wheel> { new TrackPath.Wheel { Radius = Size.PinRadius } };
            foreach (TrackWheel chosen in _wheels)
            {
                PartData part = assembly.GetPartById(chosen.Id);
                JWheelData wheel = part?.GetModifier<JWheelData>();
                if (wheel == null || Mathf.Abs((back * Turned(part) * Vector3.right).x) < 0.95f) continue;
                Vector3 hub = back * (Place(part) - place);
                if (Mathf.Abs(hub.x) > Size.HalfWidth + wheel.TotalWidth / 2f) continue;
                circles.Add(new TrackPath.Wheel { Centre = new Vector2(hub.z, hub.y), Radius = wheel.Radius + Size.WheelSide, Touch = chosen.Touch });
            }
            Vector3 up = back * Vector3.up;
            _trackMass = Tracks.TrackMass.Weigh(Size, Shoe, Connector, circles, Slack, Mathf.Atan2(up.z, up.y), out _trackMiddle);
            if (flying) TracksPlugin.Log.LogInfo("Track of sprocket #" + Part.Id + " weighs " + _trackMass.ToString("n0") + " kg, its middle " + _trackMiddle.x.ToString("n2") + " m ahead of the sprocket and " + (-_trackMiddle.y).ToString("n2") + " m below it");
        }

        public override void OnAssemblyLoaded(Assembly assembly, CraftLoadContext loadContext)
        {
            base.OnAssemblyLoaded(assembly, loadContext);
            _assembly = assembly;
            _loadContext = loadContext;
            RecalculateMass(true);
        }

        public override void OnGenericDesignerPropertyChanged(string propertyName, string value)
        {
            base.OnGenericDesignerPropertyChanged(propertyName, value);
            if (propertyName == nameof(_slack)) RecalculateMass(true);
            if (propertyName == nameof(_country) || propertyName == nameof(_weight) || propertyName == nameof(_french) || propertyName == nameof(_russian) || propertyName == nameof(_british)) FitWidth();
            else if (propertyName == nameof(_guides))
            {
                // Double and Single Guide have the same sizes.
                if (Style != SprocketStyle.AmericanE8 && Mathf.Abs(_width - TrackSize.UsualWidth(SprocketStyle.AmericanE8)) > 0.0006f) return;
                FitWidth();
            }
            else if (propertyName != nameof(_teeth) && propertyName != nameof(SteelTeeth) && propertyName != nameof(Rollers) && propertyName != nameof(LongTeeth) && propertyName != nameof(_width) && propertyName != nameof(CzechoslovakWidth) && propertyName != nameof(HeavyWidth) && propertyName != nameof(FrenchWidth) && propertyName != nameof(RussianWidth) && propertyName != nameof(BritishWidth) && propertyName != nameof(InfantryWidth) && propertyName != nameof(WwiWidth) && propertyName != nameof(_scale)) return;
            if (propertyName == nameof(_scale)) _refreshReadings = true;
            if (Script == null) return;
            SprocketPart.Resize(Script.PartScript, Size);
            RecalculateMass(true);
            Designer.Instance.SetAircraftStructureChanged();
        }

        // A new style starts at its own width, unless the player has chosen one.
        private void FitWidth()
        {
            foreach (SprocketStyle style in Enum.GetValues(typeof(SprocketStyle)))
            {
                if (Mathf.Abs(_width - TrackSize.UsualWidth(style)) > 0.0006f) continue;
                _width = TrackSize.UsualWidth(Style);
                break;
            }
            KeepInRange();
            _refreshPanel = true;
        }

        // What the style can have at least.
        private void KeepInRange()
        {
            _teeth = Mathf.Max(_teeth, TrackSize.FewestTeeth(Style));
            _width = Mathf.Max(_width, TrackSize.NarrowestWidth(Style));
        }

        private bool _refreshPanel, _refreshReadings;

        // The settings whose readings include the scale.
        private static readonly string[] scaled = { nameof(_teeth), nameof(SteelTeeth), nameof(Rollers), nameof(LongTeeth), nameof(_width), nameof(CzechoslovakWidth), nameof(HeavyWidth), nameof(FrenchWidth), nameof(RussianWidth), nameof(BritishWidth), nameof(InfantryWidth), nameof(WwiWidth), nameof(_slack) };

        public override void OnGenericDesignerPropertiesUpdate(IGenericPartProperties genericPartProperties)
        {
            base.OnGenericDesignerPropertiesUpdate(genericPartProperties);
            if (_refreshPanel) genericPartProperties.RefreshUI();
            else if (_refreshReadings)
                foreach (string name in scaled) genericPartProperties.GetProperty<SliderProperty>(name)?.RefreshUI();
            _refreshPanel = _refreshReadings = false;
        }

        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            switch (property.Member.Name)
            {
                case nameof(_guides): return () => _country == Country.American;
                case nameof(_weight): return () => _country == Country.German;
                case nameof(_french): return () => _country == Country.French;
                case nameof(_russian): return () => _country == Country.Russian;
                case nameof(_british): return () => _country == Country.British;
                case nameof(_teeth): return () => TrackSize.FewestTeeth(Style) == TrackSize.MinTeeth;
                case nameof(SteelTeeth): return () => TrackSize.FewestTeeth(Style) == MinSteelTeeth;
                case nameof(Rollers): return () => TrackSize.FewestTeeth(Style) == TrackSize.FewestRollers;
                case nameof(LongTeeth): return () => TrackSize.FewestTeeth(Style) == TrackSize.FewestLong;
                case nameof(_width): return () => _country == Country.American || Style == SprocketStyle.GermanLight;
                case nameof(CzechoslovakWidth): return () => Style == SprocketStyle.Czechoslovak || Style == SprocketStyle.RussianMedium;
                case nameof(HeavyWidth): return () => Style == SprocketStyle.GermanHeavy || Style == SprocketStyle.RussianHeavy;
                case nameof(FrenchWidth): return () => _country == Country.French || Style == SprocketStyle.RussianNotched;
                case nameof(RussianWidth): return () => Style == SprocketStyle.RussianLight;
                case nameof(BritishWidth): return () => Style == SprocketStyle.British;
                case nameof(InfantryWidth): return () => Style == SprocketStyle.BritishInfantry;
                case nameof(WwiWidth): return () => Style == SprocketStyle.BritishWwi;
                default: return base.GetGenericDesignerPropertyVisibilityCallback(property);
            }
        }

        public override string GetGenericDesignerPropertySliderValueLabel(string propertyName, float sliderValue)
        {
            switch (propertyName)
            {
                case nameof(_teeth):
                case nameof(SteelTeeth):
                case nameof(Rollers):
                case nameof(LongTeeth): TrackSize shown = TrackSize.Get(Style, Mathf.RoundToInt(sliderValue), _width, _scale); return shown.Teeth + " (" + (shown.TipRadius * 200f).ToString("n0") + " cm)";
                case nameof(_width):
                case nameof(CzechoslovakWidth):
                case nameof(HeavyWidth):
                case nameof(FrenchWidth):
                case nameof(RussianWidth):
                case nameof(BritishWidth):
                case nameof(InfantryWidth):
                case nameof(WwiWidth): return (TrackSize.Get(Style, _teeth, sliderValue, _scale).HalfWidth * 200f).ToString("0.#") + " cm";
                case nameof(_brakeTorque): return (Mathf.Round(sliderValue / BrakeStep) * BrakeStep / 1000f).ToString("n0") + " kN·m";
                case nameof(_slack): return sliderValue < 0.0005f ? "Tight" : (sliderValue * _scale * 100f).ToString("0.#") + " cm";
                case nameof(_scale): return (sliderValue * 100f).ToString("n0") + "%";
                default: return base.GetGenericDesignerPropertySliderValueLabel(propertyName, sliderValue);
            }
        }

        private static string Number(int value) { return value.ToString(CultureInfo.InvariantCulture); }

        internal int IndexOf(int id) { return _wheels.FindIndex(w => w.Id == id); }

        internal void SetWheels(IEnumerable<TrackWheel> wheels)
        {
            List<TrackWheel> chosen = wheels.ToList();
            _wheels.Clear();
            _wheels.AddRange(chosen);
            WheelsVersion++;
            RecalculateMass(true);
        }

        // Gives the mirrored sprockets the mirrored wheels.
        internal void UpdateMirrored()
        {
            foreach (SprocketData other in Mirrored()) other.MirrorFrom(this);
        }

        private List<SprocketData> Mirrored()
        {
            List<PartData> others = new List<PartData>();
            Part.PartScript.Aircraft.Aircraft.Assembly.GetOtherSymmetricParts(Part, others);
            return others.Select(p => p.GetModifier<SprocketData>()).Where(d => d != null).ToList();
        }

        // A mirrored sprocket faces the other way, so its front is the source's back.
        internal void MirrorFrom(SprocketData source)
        {
            SetWheels(source._wheels.Select(w =>
            {
                TrackPath.Sides touch = w.Touch & (TrackPath.Sides.Top | TrackPath.Sides.Bottom);
                if ((w.Touch & TrackPath.Sides.Front) != 0) touch |= TrackPath.Sides.Back;
                if ((w.Touch & TrackPath.Sides.Back) != 0) touch |= TrackPath.Sides.Front;
                return new TrackWheel { Id = MirrorOf(source.Part.PartScript.Aircraft.Aircraft.Assembly, w.Id), Touch = touch };
            }));
        }

        // The wheel's mirrored partner, or the wheel at the mirrored place. Itself when there is none: the track leaves out wheels that don't line up.
        private static int MirrorOf(Assembly assembly, int id)
        {
            PartData wheel = assembly.GetPartById(id);
            if (wheel == null) return id;
            List<PartData> others = new List<PartData>();
            assembly.GetOtherSymmetricParts(wheel, others);
            if (others.Count > 0) return others[0].Id;
            SymmetryConfig symmetry = Designer.Instance?.Symmetry;
            if (symmetry == null || symmetry.Mode != SymmetryMode.Mirrored || wheel.PartScript == null) return id;
            Vector3 place = SymmetryUtility.GetMirroredPosition(wheel.PartScript.transform.position, symmetry);
            PartData match = assembly.Parts.FirstOrDefault(p => p != wheel && p.PartScript != null && p.GetModifier<JWheelData>() != null
                && (p.PartScript.transform.position - place).sqrMagnitude < 1e-4f);
            return match != null ? match.Id : id;
        }

        // The designer remakes a mirrored wheel when its partner is moved: take the new one from the other side's track.
        internal void RecoverWheels()
        {
            if (!_lostWheel) return;
            _lostWheel = false;
            foreach (SprocketData other in Mirrored())
                if (other._wheels.Count > _wheels.Count) { MirrorFrom(other); return; }
        }

        void IPartIDChangedListener.OnPartIDsRemapped(Dictionary<int, int> idMap)
        {
            SetWheels(_wheels.Select(w => idMap.TryGetValue(w.Id, out int id) ? new TrackWheel { Id = id, Touch = w.Touch } : w));
        }

        void IPartIDChangedListener.OnPartRemoved(PartData part)
        {
            if (part == null || _wheels.RemoveAll(w => w.Id == part.Id) == 0) return;
            _lostWheel = true;
            WheelsVersion++;
            RecalculateMass(true);
        }

        public override void OnGenericDesignerPropertyButtonClicked(IConfigurableProperty property)
        {
            base.OnGenericDesignerPropertyButtonClicked(property);
            Designer designer = Designer.Instance;
            if (designer == null || Script == null) return;
            if (property.Member.Name == nameof(_editTrack)) designer.Tools.SelectTool(new TrackTool(designer, Script));
            else if (property.Member.Name == nameof(_removeTrack) && _wheels.Count > 0)
            {
                SetWheels(new TrackWheel[0]);
                UpdateMirrored();
                designer.CreateUndoStepForSelectedPart("Remove Track");
            }
        }
    }
}
