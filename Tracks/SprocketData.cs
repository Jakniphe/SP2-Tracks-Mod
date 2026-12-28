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
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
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
    public enum SprocketStyle { American, Czechoslovak, GermanLight, GermanHeavy, FrenchLight, FrenchHeavy, FrenchPostwar, RussianLight, RussianNotched, RussianMedium, RussianHeavy, British, BritishInfantry, BritishWwi, AmericanE8, BritishRail, FrenchLightRail, FrenchHeavyRail, BritishInfantryRail, RussianNotchedRail, RussianLightDouble, RussianNotchedDouble, GermanHeavySingle, GermanHeavyRail, JapaneseHeavy, JapaneseHeavySingle, JapaneseHeavyRail, JapaneseMedium, JapaneseMediumSingle, JapaneseMediumRail, AmericanE8Rubber, AmericanE8Double, AmericanE8RubberDouble, CzechoslovakDouble, GermanLightDouble, FrenchLightDouble, FrenchHeavySingle, FrenchPostwarSingle, RussianMediumDouble, RussianHeavySingle, BritishDouble, BritishInfantryDouble, AmericanSingle }

    public enum Country { American, German, Czechoslovak, French, Russian, British, Japanese }

    public enum AmericanTrack { [Description("Sherman Rubber")] Rubber, [Description("E8 Steel")] E8, [Description("E8 Rubber")] E8Rubber }

    public enum GuideCount { Double, Single }

    public enum SingleOrDouble { Single, Double }

    public enum AnyGuides { Single, Double, Rail }

    public enum TrackWeight { Light, Heavy }

    public enum JapaneseTrack { Medium, Heavy }

    public enum FrenchTrack { Light, Heavy, Postwar }

    public enum RussianTrack { Light, [Description("Light Notched")] Notched, Medium, Heavy }

    public enum BritishTrack { Ribbed, Infantry, [Description("WWI")] Wwi }

    public enum SteeringKind { Brake, Neutral }
    public enum TrackSide { Auto, Left, Right }

    // The sprocket's settings and its track's wheels, saved in the craft file.
    [PartModifierDesignerHeader("Track Sprocket")]
    public class SprocketData : PartModifierData, IModifierWithOutputs, IPartIDChangedListener, ISelectPartPropertyModifier
    {
        private const float MinWidth = TrackSize.SlimmestWidth, MaxWidth = 1f, MinScale = 0.5f, MaxScale = 3f, MostScale = 10f, MostWidth = 3f, MostStandOff = 3f;     // the last three only by the part's own scale
        private const float MaxSlack = 0.4f;
        private const float MinTurn = 0.1f, MaxTurn = 1.25f, OldTurn = 60f;       // the last in degrees a second, what older crafts have
        private const int MinSteelTeeth = 12;
        private const float MinBrake = 5000f, MaxBrake = 150000f, MostBrake = 1e8f, BrakeStep = 5000f;

        [DesignerPropertySlider(MinBrake, MaxBrake, 30, Label = "Brake Torque", Order = 15, Tooltip = "The most the sprocket's brake can hold, with the Brake input all the way on. Steering has a brake of its own.")]
        private float _brakeTorque = 40000f;

        [DesignerPropertyPartId(Label = "Magic Engine", Order = 10, Header = "Drive", MustBeConnected = true, StartMessage = "Select a transmission, gearbox or engine to power this sprocket.", NoOptionsMessage = "There is no engine, transmission or gearbox for this sprocket.", Tooltip = "Drives the sprocket straight from a transmission, gearbox or engine, without drive shafts or a differential. Pick the same one for the sprockets on both sides: they share its pull as with a differential. A sprocket with a drive shaft on its hub uses that instead.")]
        private int _magicEngineId;

        [DesignerPropertyToggleButton(Label = "Steering", Order = 11, Tooltip = "Brake: Turn alone swings the craft round one held track. Neutral: Turn alone drives the tracks against each other and spins the craft on the spot. With throttle both turn the same way. Neutral needs a gearbox, and the same setting on both sides.")]
        private SteeringKind _steering = SteeringKind.Brake;

        [DesignerPropertyDropdown(Label = "Track Side", Order = 12, Tooltip = "Which side of the craft this track steers for. Auto goes by where the sprocket sits, whichever way it faces, and suits nearly every craft, with four tracks side by side too. Pick Left or Right if a track turns the craft the wrong way.")]
        private TrackSide _trackSide = TrackSide.Auto;

        [DesignerPropertySlider(MinTurn, MaxTurn, 24, Label = "Turn Speed", Order = 13, Tooltip = "How hard the craft turns with the Turn input all the way on. 100% is all that its engine and the ground's grip allow. Less makes it calmer; more takes the tracks up to where they begin to slide at speed. Give all sprockets the same.")]
        private float _turnSpeed = 1f;

        [DesignerPropertyLabel(Label = "Turns At", Type = DesignerPropertyLabelAttribute.LabelType.LabelAndValue, Order = 14, Tooltip = "How fast this craft turns with that, in degrees a second: from standing, which the engine, the gears, the weight and the tracks' length decide, and at 25 km/h, which the ground's grip decides.")]
        private string _turnsAt = "";

        [DesignerPropertyDropdown(Label = "Style", Order = 2, Header = "Style", Tooltip = "The country the sprocket and its tracks look like. American: a toothed plate with a wavy opening, bolted onto a bowl-shaped hub, for rubber or steel links. German: eight open spokes and a domed hub, for steel links. Czechoslovak: a dished plate with round holes, for steel links. French: a closed riveted disc and a bolted cap. Russian: a cast wheel with thick ribs, for steel links. British: a flat rim that steps down into a bowl, and a ring of small bolts, for steel links. Japanese: the German wheel on a narrower track.")]
        private Country _country = Country.American;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Sherman Rubber: plain blocks of rubber round a steel core, as on most Shermans. E8 Steel: broad steel links in two halves with a zigzag ridge, as on the M4A3E8 Sherman. E8 Rubber: the same links with a rubber pad on each half instead of the ridge.")]
        private AmericanTrack _american = AmericanTrack.Rubber;

        [DesignerPropertyToggleButton(Label = "Guides", Order = 4, Tooltip = "Double: the wheels run between two guides on each link. Single: one guide in the middle, for wheels in pairs with a gap between them.")]
        private GuideCount _guides = GuideCount.Double;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Light: a narrow open link, as on early Panzers. Heavy: a broad link with a row of waffles and a tall ridge, as on the Tiger.")]
        private TrackWeight _weight = TrackWeight.Light;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Light: short steel links with one zigzag bar, as on the Somua S35. Heavy: a broad ridge on each link, as on the Char B1; Scale 140% gives its real size. Postwar: a rubber pad between two steel bars, as on the AMX-13 and AMX-30.")]
        private FrenchTrack _french = FrenchTrack.Light;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Light: long flat plates, as on the BT-2, on a wheel with rollers that push the guides. Light Notched: shorter flat plates with a notch in each side for a toothed wheel. Medium: a cast waffle pattern, in the manner of the T-34. Heavy: broad links with two ridged halves side by side.")]
        private RussianTrack _russian = RussianTrack.Light;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Ribbed: short links with a round bar across and five ribs, in the manner of the Centurion and Crusader. Infantry: long broad links with one big flat shoe whose ends sweep up, in the manner of the Churchill. WWI: flat bolted plates with a low ridge front and back, on two rails, in the manner of the Mark I to V.")]
        private BritishTrack _british = BritishTrack.Ribbed;

        [DesignerPropertyDropdown(Label = "Track", Order = 3, Tooltip = "Medium: deep pockets between straight ribs and a cut ridge with sloped ends. Heavy: a row of waffles and a tall ridge, as on the heavy German track, but cut off straight at the sides.")]
        private JapaneseTrack _japanese = JapaneseTrack.Heavy;

        [DesignerPropertyToggleButton(Label = "Guides", Order = 4, Tooltip = "Single: one guide in the middle, for wheels in pairs with a gap between them. Double: the wheels run between two guides on each link.")]
        private SingleOrDouble _lightGuides = SingleOrDouble.Single;

        [DesignerPropertyToggleButton(Label = "Guides", Order = 4, Tooltip = "Single: one guide in the middle, for wheels in pairs with a gap between them. Double: the wheels run between two guides on each link. Rail: flat plates that hang from two rails, for the flanged wheels of the Churchill Bogie.")]
        private AnyGuides _notchedGuides = AnyGuides.Single;

        [DesignerPropertyToggleButton(Label = "Guides", Order = 4, Tooltip = "Single: one guide in the middle, for wheels in pairs with a gap between them. Double: the wheels run between two guides on each link. Rail: flat plates that hang from two rails, for the flanged wheels of the Churchill Bogie.")]
        private AnyGuides _waffleGuides = AnyGuides.Double;

        [DesignerPropertySlider(TrackSize.MinTeeth, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.MinTeeth + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int _teeth = TrackSize.StandardTeeth;

        // A style that takes fewer sizes has its own slider for the same setting.
        [DesignerPropertySlider(MinSteelTeeth, TrackSize.MaxTeeth, TrackSize.MaxTeeth - MinSteelTeeth + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int SteelTeeth { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(TrackSize.FewestRollers, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.FewestRollers + 1, Label = "Rollers", Order = 5, Tooltip = "More rollers make a bigger sprocket. The links keep their size.")]
        private int Rollers { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(TrackSize.FewestLong, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.FewestLong + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int LongTeeth { get => _teeth; set => _teeth = value; }

        [DesignerPropertySlider(MinWidth, MaxWidth, 171, Label = "Track Width", Order = 6, Tooltip = "Widens or slims the links and the sprocket. The room for wheels beside or between the guides changes with it. On very narrow tracks the whole link gets slimmer evenly, guides and teeth too.")]
        private float _width = TrackSize.StandardWidth;

        // The bogies have the same setting.
        internal const float MaxStandOff = 0.30f;
        internal const int StandOffSteps = 61;

        [DesignerPropertySlider(0f, MaxStandOff, StandOffSteps, Label = "Stand-off", Order = 7, Tooltip = "Pushes the sprocket and its track further out from the hull. Its flange stays on the hull. Bogies with the same Track Width and Stand-off line up with it.")]
        private float _standOff;

        [DesignerPropertySlider(MinScale, MaxScale, 51, Label = "Scale", Order = 8, Tooltip = "Makes the links and the sprocket bigger or smaller as a whole.")]
        private float _scale = 1f;

        [DesignerPropertySlider(0f, MaxSlack, 41, Exponent = 1.5f, Label = "Track Slack", Order = 9, Tooltip = "Extra track length. It hangs between the wheels, most in the longest gaps, and lies on wheels under it.")]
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
            get
            {
                bool rail = _notchedGuides == AnyGuides.Rail, two = _notchedGuides == AnyGuides.Double, one = _guides == GuideCount.Single, both = _lightGuides == SingleOrDouble.Double;
                switch (_country)
                {
                    case Country.American:
                        if (_american == AmericanTrack.E8) return both ? SprocketStyle.AmericanE8Double : SprocketStyle.AmericanE8;
                        if (_american == AmericanTrack.E8Rubber) return both ? SprocketStyle.AmericanE8RubberDouble : SprocketStyle.AmericanE8Rubber;
                        return one ? SprocketStyle.AmericanSingle : SprocketStyle.American;
                    case Country.Czechoslovak: return both ? SprocketStyle.CzechoslovakDouble : SprocketStyle.Czechoslovak;
                    case Country.French:
                        if (_french == FrenchTrack.Postwar) return one ? SprocketStyle.FrenchPostwarSingle : SprocketStyle.FrenchPostwar;
                        if (_french == FrenchTrack.Heavy) return _waffleGuides == AnyGuides.Single ? SprocketStyle.FrenchHeavySingle : _waffleGuides == AnyGuides.Rail ? SprocketStyle.FrenchHeavyRail : SprocketStyle.FrenchHeavy;
                        return rail ? SprocketStyle.FrenchLightRail : two ? SprocketStyle.FrenchLightDouble : SprocketStyle.FrenchLight;
                    case Country.Russian:
                        if (_russian == RussianTrack.Light) return both ? SprocketStyle.RussianLightDouble : SprocketStyle.RussianLight;
                        if (_russian == RussianTrack.Notched) return two ? SprocketStyle.RussianNotchedDouble : rail ? SprocketStyle.RussianNotchedRail : SprocketStyle.RussianNotched;
                        if (_russian == RussianTrack.Heavy) return one ? SprocketStyle.RussianHeavySingle : SprocketStyle.RussianHeavy;
                        return both ? SprocketStyle.RussianMediumDouble : SprocketStyle.RussianMedium;
                    case Country.British:
                        if (_british == BritishTrack.Wwi) return SprocketStyle.BritishWwi;
                        if (_british == BritishTrack.Infantry) return rail ? SprocketStyle.BritishInfantryRail : two ? SprocketStyle.BritishInfantryDouble : SprocketStyle.BritishInfantry;
                        return rail ? SprocketStyle.BritishRail : two ? SprocketStyle.BritishDouble : SprocketStyle.British;
                    case Country.Japanese when _japanese == JapaneseTrack.Medium:
                        return _waffleGuides == AnyGuides.Single ? SprocketStyle.JapaneseMediumSingle : _waffleGuides == AnyGuides.Rail ? SprocketStyle.JapaneseMediumRail : SprocketStyle.JapaneseMedium;
                    case Country.Japanese:
                        return _waffleGuides == AnyGuides.Single ? SprocketStyle.JapaneseHeavySingle : _waffleGuides == AnyGuides.Rail ? SprocketStyle.JapaneseHeavyRail : SprocketStyle.JapaneseHeavy;
                    default:
                        if (_weight == TrackWeight.Light) return both ? SprocketStyle.GermanLightDouble : SprocketStyle.GermanLight;
                        return _waffleGuides == AnyGuides.Single ? SprocketStyle.GermanHeavySingle : _waffleGuides == AnyGuides.Rail ? SprocketStyle.GermanHeavyRail : SprocketStyle.GermanHeavy;
                }
            }
            set
            {
                _american = value == SprocketStyle.AmericanE8 || value == SprocketStyle.AmericanE8Double ? AmericanTrack.E8 : value == SprocketStyle.AmericanE8Rubber || value == SprocketStyle.AmericanE8RubberDouble ? AmericanTrack.E8Rubber : AmericanTrack.Rubber;
                _weight = value == SprocketStyle.GermanHeavy || value == SprocketStyle.GermanHeavySingle || value == SprocketStyle.GermanHeavyRail ? TrackWeight.Heavy : TrackWeight.Light;
                _french = value == SprocketStyle.FrenchHeavy || value == SprocketStyle.FrenchHeavySingle || value == SprocketStyle.FrenchHeavyRail ? FrenchTrack.Heavy : value == SprocketStyle.FrenchPostwar || value == SprocketStyle.FrenchPostwarSingle ? FrenchTrack.Postwar : FrenchTrack.Light;
                _russian = value == SprocketStyle.RussianNotched || value == SprocketStyle.RussianNotchedDouble || value == SprocketStyle.RussianNotchedRail ? RussianTrack.Notched :
                    value == SprocketStyle.RussianMedium || value == SprocketStyle.RussianMediumDouble ? RussianTrack.Medium : value == SprocketStyle.RussianHeavy || value == SprocketStyle.RussianHeavySingle ? RussianTrack.Heavy : RussianTrack.Light;
                _british = value == SprocketStyle.BritishInfantry || value == SprocketStyle.BritishInfantryDouble || value == SprocketStyle.BritishInfantryRail ? BritishTrack.Infantry : value == SprocketStyle.BritishWwi ? BritishTrack.Wwi : BritishTrack.Ribbed;
                _guides = value == SprocketStyle.AmericanSingle || value == SprocketStyle.FrenchPostwarSingle || value == SprocketStyle.RussianHeavySingle ? GuideCount.Single : GuideCount.Double;
                _lightGuides = value == SprocketStyle.AmericanE8Double || value == SprocketStyle.AmericanE8RubberDouble || value == SprocketStyle.CzechoslovakDouble || value == SprocketStyle.GermanLightDouble ||
                    value == SprocketStyle.RussianLightDouble || value == SprocketStyle.RussianMediumDouble ? SingleOrDouble.Double : SingleOrDouble.Single;
                _notchedGuides = value == SprocketStyle.FrenchLightDouble || value == SprocketStyle.RussianNotchedDouble || value == SprocketStyle.BritishDouble || value == SprocketStyle.BritishInfantryDouble ? AnyGuides.Double :
                    value == SprocketStyle.FrenchLightRail || value == SprocketStyle.RussianNotchedRail || value == SprocketStyle.BritishRail || value == SprocketStyle.BritishInfantryRail ? AnyGuides.Rail : AnyGuides.Single;
                _japanese = value == SprocketStyle.JapaneseMedium || value == SprocketStyle.JapaneseMediumSingle || value == SprocketStyle.JapaneseMediumRail ? JapaneseTrack.Medium : JapaneseTrack.Heavy;
                _waffleGuides = value == SprocketStyle.FrenchHeavySingle || value == SprocketStyle.GermanHeavySingle || value == SprocketStyle.JapaneseHeavySingle || value == SprocketStyle.JapaneseMediumSingle ? AnyGuides.Single : value == SprocketStyle.FrenchHeavyRail || value == SprocketStyle.GermanHeavyRail || value == SprocketStyle.JapaneseHeavyRail || value == SprocketStyle.JapaneseMediumRail ? AnyGuides.Rail : AnyGuides.Double;
                switch (value)
                {
                    case SprocketStyle.American: case SprocketStyle.AmericanSingle: case SprocketStyle.AmericanE8: case SprocketStyle.AmericanE8Rubber: case SprocketStyle.AmericanE8Double: case SprocketStyle.AmericanE8RubberDouble: _country = Country.American; break;
                    case SprocketStyle.Czechoslovak: case SprocketStyle.CzechoslovakDouble: _country = Country.Czechoslovak; break;
                    case SprocketStyle.GermanLight: case SprocketStyle.GermanLightDouble: case SprocketStyle.GermanHeavy: case SprocketStyle.GermanHeavySingle: case SprocketStyle.GermanHeavyRail: _country = Country.German; break;
                    case SprocketStyle.JapaneseHeavy: case SprocketStyle.JapaneseHeavySingle: case SprocketStyle.JapaneseHeavyRail: case SprocketStyle.JapaneseMedium: case SprocketStyle.JapaneseMediumSingle: case SprocketStyle.JapaneseMediumRail: _country = Country.Japanese; break;
                    case SprocketStyle.British: case SprocketStyle.BritishDouble: case SprocketStyle.BritishInfantryDouble: case SprocketStyle.BritishInfantry: case SprocketStyle.BritishWwi: case SprocketStyle.BritishRail: case SprocketStyle.BritishInfantryRail: _country = Country.British; break;
                    case SprocketStyle.FrenchLight: case SprocketStyle.FrenchLightDouble: case SprocketStyle.FrenchHeavySingle: case SprocketStyle.FrenchPostwarSingle: case SprocketStyle.FrenchHeavy: case SprocketStyle.FrenchPostwar: case SprocketStyle.FrenchLightRail: case SprocketStyle.FrenchHeavyRail: _country = Country.French; break;
                    default: _country = Country.Russian; break;
                }
            }
        }

        public TrackSize Size => TrackSize.Get(Style, _teeth, _width, _scale, _standOff);

        private bool OnePin => _country != Country.American;

        private bool Rubber => TrackSize.HasPads(Style);

        // The link models, and the paint slot for each of their materials.
        internal string Connector => Size.SecondLinkModel;
        internal int[] ShoePaint => Rubber ? new[] { 3, 4, 5 } : new[] { 3, 5 };
        internal int[] ConnectorPaint => OnePin ? ShoePaint : new[] { 5 };
        internal string Shoe => Size.LinkModel;

        // Where its track has guides, see TrackSize.GuideRows.
        internal Vector2 GuideRows
        {
            get
            {
                TrackSize size = Size;
                if (_guidesOf == size && _guidesOn == Shoe) return _rows;
                _guidesOf = size;
                _guidesOn = Shoe;
                _rows = size.GuideRows(size.SizeLink(Assets.Model(Shoe).vertices));
                if (_rows.y <= 0f) _rows = size.GuideRows(size.SizeLink(Assets.Model(Connector).vertices));
                return _rows;
            }
        }

        private TrackSize _guidesOf;
        private string _guidesOn;
        private Vector2 _rows;

        // Metres of track more than the tight track has.
        public float Slack => _slack * _scale;

        public float BrakeTorque => _brakeTorque;

        // rad/s
        // Of what the craft can do.
        public float TurnShare => _turnSpeed;

        private const float ShownSpeed = 25f / 3.6f, Again = 1f;       // m/s, and s between looks at the craft
        private float _measured = float.NegativeInfinity;

        private float _turnShown;

        private bool ShowTurn()
        {
            _measured = Time.unscaledTime;
            string before = _turnsAt;
            TurnReach.Tank tank = TurnReach.Measure(this);
            float standing = TurnReach.Standing(tank);
            _turnsAt = TurnWords(standing, _turnSpeed, new TrackGrip { Length = tank.Length, Width = tank.Width }.Friction, _wheels.Count > 0);
            return _turnsAt != before;
        }

        internal static string TurnWords(float standing, float share, float friction, bool track)
        {
            if (!track) return "Pick the wheels first";
            float moving = SprocketScript.WantedTurn(1f, TurnReach.Asked(standing, ShownSpeed, share), ShownSpeed, friction * share);
            string fast = (moving * Mathf.Rad2Deg).ToString("0") + "\u00b0/s at " + (ShownSpeed * 3.6f).ToString("0") + " km/h";
            return standing > 0f ? (Mathf.Min(1f, share) * standing * Mathf.Rad2Deg).ToString("0") + "\u00b0/s standing, " + fast : fast;
        }

        // The part ID of what drives the sprocket without a shaft; 0 for none.
        public int MagicEngineId => _magicEngineId;

        public TrackSide TrackSide => _trackSide;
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
            if (_trackSide != TrackSide.Auto) state.SetAttributeValue("trackSide", _trackSide);
            state.SetAttributeValue("turnShare", _turnSpeed);
            state.SetAttributeValue("style", Style);
            state.SetAttributeValue("guides", _guides);
            state.SetAttributeValue("teeth", _teeth);
            state.SetAttributeValue("width", _width);
            state.SetAttributeValue("standOff", _standOff);
            state.SetAttributeValue("scale", _scale);
            if (!float.IsNaN(_line)) state.SetAttributeValue("line", _line);
            state.SetAttributeValue("slack", _slack);
            if (_magicEngineId > 0) state.SetAttributeValue("magicEngineId", _magicEngineId);
            // "part ID" or "part ID:sides"
            if (_wheels.Count > 0)
                state.SetAttributeValue("wheels", string.Join(" ", _wheels.Select(w => w.Touch == TrackPath.Sides.Auto ? Number(w.Id) : Number(w.Id) + ":" + Number((int)w.Touch))));
            return state;
        }

        // A part scaled in the craft file only looks bigger. The track, its grip and the wheels on it go by these settings, so they take the scale over.
        private void TakePartScale()
        {
            if (Part == null || !Part.PartScale.HasValue) return;
            Vector3 scale = Part.PartScale.Value;
            float across = Mathf.Abs(scale.x), round = (Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 2f;
            if (!(across > 0.01f && round > 0.01f)) return;
            float hull = -Size.MountX * across;
            _width = Mathf.Clamp(_width * across / round, MinWidth, MostWidth);
            KeepInRange();
            _scale = Mathf.Clamp(_scale * round, MinScale, MostScale);
            if (round > 1f) _brakeTorque = Mathf.Min(_brakeTorque * round * round * round, MostBrake);     // like the weight of a tank that much bigger
            _standOff = Mathf.Clamp(hull - Size.HalfWidth - BogieShape.MountRoom, 0f, MostStandOff);     // its flange stays on the hull
            Part.PartScale = null;
            TracksPlugin.Log?.LogInfo("Sprocket #" + Part.Id + " was scaled in the craft file; its Scale is now " + (_scale * 100f).ToString("n0") + "%");
        }

        private float _line = float.NaN;        // m from the hull to where the middle of the track belongs, when Stand-off can't put it there at this scale

        // At another scale the track stays in line with its wheels: Stand-off takes up the difference, as far as it goes.
        private void KeepLine(float line)
        {
            if (!float.IsNaN(_line)) line = _line;
            _standOff = Mathf.Clamp(Mathf.Round((line - Size.HalfWidth - BogieShape.MountRoom) * 1000f) / 1000f, 0f, Mathf.Max(MaxStandOff, _standOff));
            _line = Mathf.Abs(-Size.MountX - line) > 0.002f ? line : float.NaN;
        }

        // The same for a scale that was changed in the XML panel.
        internal static void KeepLine(XElement before, XElement after)
        {
            if (before == null || string.IsNullOrEmpty((string)after.Attribute("wheels"))) return;
            SprocketData old = new SprocketData(), now = new SprocketData();
            old.RestoreSize(before);
            now.RestoreSize(after);
            if (Mathf.Abs(old._scale - now._scale) < 1e-4f || Mathf.Abs(old._standOff - now._standOff) > 1e-4f || Mathf.Abs(old._width - now._width) > 1e-4f) return;
            now.KeepLine(-old.Size.MountX);
            after.SetAttributeValue("standOff", now._standOff.ToString("0.####", CultureInfo.InvariantCulture));
            after.SetAttributeValue("line", float.IsNaN(now._line) ? null : now._line.ToString("0.####", CultureInfo.InvariantCulture));
        }

        // The size a saved sprocket has.
        internal static TrackSize SizeIn(XElement state)
        {
            SprocketData data = new SprocketData();
            data.RestoreSize(state);
            return data.Size;
        }

        private void RestoreSize(XElement stateElement)
        {
            Style = Chosen(stateElement, "style", SprocketStyle.American);
            if (Style == SprocketStyle.American) _guides = Chosen(stateElement, "guides", GuideCount.Double);
            _teeth = Mathf.Clamp((int?)stateElement.Attribute("teeth") ?? TrackSize.StandardTeeth, TrackSize.FewestRollers, TrackSize.MaxTeeth);
            _width = Restored(stateElement, "width", TrackSize.UsualWidth(Style), MinWidth, MostWidth);
            KeepInRange();
            _scale = Restored(stateElement, "scale", 1f, MinScale, MostScale);
            _standOff = Restored(stateElement, "standOff", 0f, 0f, MostStandOff);
            _line = stateElement.Attribute("line") != null ? Restored(stateElement, "line", float.NaN, 0.05f, 10f) : float.NaN;
        }

        public override void RestoreFromState(XElement stateElement, int craftXmlVersion)
        {
            base.RestoreFromState(stateElement, craftXmlVersion);
            float saved = (float?)stateElement.Attribute("brakeTorque") ?? _brakeTorque;
            if (!float.IsNaN(saved)) _brakeTorque = Mathf.Clamp(saved, MinBrake, MostBrake);

            _magicEngineId = Mathf.Max(0, (int?)stateElement.Attribute("magicEngineId") ?? 0);
            _steering = Chosen(stateElement, "steering", SteeringKind.Brake);
            _trackSide = Chosen(stateElement, "trackSide", TrackSide.Auto);
            _turnSpeed = Restored(stateElement, "turnShare", Mathf.Clamp(Restored(stateElement, "turnSpeed", OldTurn, 0f, 1000f) / OldTurn, MinTurn, MaxTurn), MinTurn, MaxTurn);
            RestoreSize(stateElement);
            TakePartScale();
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
                Vector2 scale = FlangedWheel.Scale(part);
                if (Mathf.Abs(hub.x) > Size.HalfWidth + wheel.TotalWidth * scale.x / 2f) continue;
                circles.Add(new TrackPath.Wheel { Centre = new Vector2(hub.z, hub.y), Radius = wheel.Radius * scale.y + Size.WheelSide, Touch = chosen.Touch });
            }
            foreach (BogieData bogie in _wheels.Select(w => BogieData.Under(assembly.GetPartById(w.Id))).Where(b => b != null && b.HasRoller).Distinct())
            {
                Quaternion turned = back * Turned(bogie.Part);
                Vector3 hub = back * (Place(bogie.Part) - place) + turned * bogie.RollerPlace;
                if (Mathf.Abs((turned * Vector3.right).x) < 0.95f || Mathf.Abs(hub.x) > Size.HalfWidth + bogie.RollerHalf) continue;
                circles.Add(new TrackPath.Wheel { Centre = new Vector2(hub.z, hub.y), Radius = bogie.RollerRadius + Size.WheelSide, Touch = TrackPath.Sides.Rest });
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
            if (propertyName == nameof(_country) || propertyName == nameof(_american) || propertyName == nameof(_weight) || propertyName == nameof(_french) || propertyName == nameof(_russian) || propertyName == nameof(_british) || propertyName == nameof(_japanese)) FitWidth();
            else if (propertyName != nameof(_guides) && propertyName != nameof(_lightGuides) && propertyName != nameof(_notchedGuides) && propertyName != nameof(_waffleGuides) && propertyName != nameof(_teeth) && propertyName != nameof(_standOff) && propertyName != nameof(SteelTeeth) && propertyName != nameof(Rollers) && propertyName != nameof(LongTeeth) && propertyName != nameof(_width) && propertyName != nameof(_scale)) return;
            if (propertyName == nameof(_scale)) _refreshReadings = true;
            if (propertyName == nameof(_scale) && _wheels.Count > 0) KeepLine(-Part.AttachPoints[SprocketPart.MountPoint].Position.x);
            else if (propertyName != nameof(_teeth) && propertyName != nameof(SteelTeeth) && propertyName != nameof(Rollers) && propertyName != nameof(LongTeeth)) _line = float.NaN;
            if (Script == null) return;
            // The flange stays where it is on the hull, and the sprocket moves.
            Transform placed = Script.PartScript.transform;
            Vector3 flange = placed.TransformPoint(Part.AttachPoints[SprocketPart.MountPoint].Position);
            SprocketPart.Resize(Script.PartScript, Size);
            placed.position += flange - placed.TransformPoint(Part.AttachPoints[SprocketPart.MountPoint].Position);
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
            _width = Mathf.Max(_width, MinWidth);
        }

        private bool _refreshPanel, _refreshReadings;

        // The settings whose readings change with the scale.
        private static readonly string[] scaled = { nameof(_teeth), nameof(SteelTeeth), nameof(Rollers), nameof(LongTeeth), nameof(_width), nameof(_standOff), nameof(_slack) };

        public override void OnGenericDesignerPropertiesUpdate(IGenericPartProperties genericPartProperties)
        {
            base.OnGenericDesignerPropertiesUpdate(genericPartProperties);
            if (Time.unscaledTime - _measured > Again || _turnShown != _turnSpeed)
            {
                _turnShown = _turnSpeed;
                _refreshPanel |= ShowTurn();
            }
            if (_refreshPanel) genericPartProperties.RefreshUI();
            else if (_refreshReadings)
                foreach (string name in scaled) genericPartProperties.GetProperty<SliderProperty>(name)?.RefreshUI();
            _refreshPanel = _refreshReadings = false;
        }

        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            switch (property.Member.Name)
            {
                case nameof(_american): return () => _country == Country.American;
                case nameof(_guides): return () => _country == Country.American && _american == AmericanTrack.Rubber || _country == Country.French && _french == FrenchTrack.Postwar || _country == Country.Russian && _russian == RussianTrack.Heavy;
                case nameof(_weight): return () => _country == Country.German;
                case nameof(_french): return () => _country == Country.French;
                case nameof(_russian): return () => _country == Country.Russian;
                case nameof(_japanese): return () => _country == Country.Japanese;
                case nameof(_british): return () => _country == Country.British;
                case nameof(_lightGuides): return () => _country == Country.American && _american != AmericanTrack.Rubber || _country == Country.Czechoslovak || _country == Country.German && _weight == TrackWeight.Light || _country == Country.Russian && (_russian == RussianTrack.Light || _russian == RussianTrack.Medium);
                case nameof(_notchedGuides): return () => _country == Country.Russian && _russian == RussianTrack.Notched || _country == Country.British && _british != BritishTrack.Wwi || _country == Country.French && _french == FrenchTrack.Light;
                case nameof(_waffleGuides): return () => _country == Country.German && _weight == TrackWeight.Heavy || _country == Country.Japanese || _country == Country.French && _french == FrenchTrack.Heavy;
                case nameof(_teeth): return () => TrackSize.FewestTeeth(Style) == TrackSize.MinTeeth;
                case nameof(SteelTeeth): return () => TrackSize.FewestTeeth(Style) == MinSteelTeeth;
                case nameof(Rollers): return () => TrackSize.FewestTeeth(Style) == TrackSize.FewestRollers;
                case nameof(LongTeeth): return () => TrackSize.FewestTeeth(Style) == TrackSize.FewestLong;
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
                case nameof(_width): return (TrackSize.Get(Style, _teeth, sliderValue, _scale).HalfWidth * 200f).ToString("0.#") + " cm";
                case nameof(_brakeTorque): return (Mathf.Round(sliderValue / BrakeStep) * BrakeStep / 1000f).ToString("n0") + " kN·m";
                case nameof(_turnSpeed): return (sliderValue * 100f).ToString("0") + "%";
                case nameof(_standOff): return (sliderValue * 100f).ToString("0.#") + " cm";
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

        internal static TrackSide Across(TrackSide side) { return side == TrackSide.Left ? TrackSide.Right : side == TrackSide.Right ? TrackSide.Left : side; }

        public override object GetSymmetricValue(string propertyName, int symmetricPartCount, PartModifierData sourceModifier, object sourceValue)
        {
            if (propertyName == nameof(_trackSide) && symmetricPartCount == 2)
            {
                if (sourceValue is TrackSide side) return Across(side);
                if (sourceValue is string name && Enum.TryParse(name, true, out TrackSide named)) return Across(named).ToString();
            }
            return base.GetSymmetricValue(propertyName, symmetricPartCount, sourceModifier, sourceValue);
        }

        // A mirrored sprocket faces the other way, so its front is the source's back.
        internal void MirrorFrom(SprocketData source)
        {
            _trackSide = Across(source._trackSide);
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
            if (_magicEngineId > 0 && idMap.TryGetValue(_magicEngineId, out int engine)) _magicEngineId = engine;
            SetWheels(_wheels.Select(w => idMap.TryGetValue(w.Id, out int id) ? new TrackWheel { Id = id, Touch = w.Touch } : w));
        }

        void IPartIDChangedListener.OnPartRemoved(PartData part)
        {
            if (part != null && _magicEngineId == part.Id)
            {
                _magicEngineId = 0;
                _refreshPanel = true;
            }
            if (part == null || _wheels.RemoveAll(w => w.Id == part.Id) == 0) return;
            _lostWheel = true;
            WheelsVersion++;
            RecalculateMass(true);
        }

        bool ISelectPartPropertyModifier.OnPartSelectionToolFilterPart(string fieldName, PartData part)
        {
            return fieldName == nameof(_magicEngineId) && part?.PartScript != null && part.PartScript.GetModifierWithInterface<IMagicPowertrainSource>() != null;
        }

        void ISelectPartPropertyModifier.OnPartSelectionToolClosed(string fieldName, PartData part) { }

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
