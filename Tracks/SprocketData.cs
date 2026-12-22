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

    public enum SprocketStyle
    {
        American,
        Czechoslovak,
        [Description("German Light")] GermanLight,
        [Description("German Heavy")] GermanHeavy
    }

    public enum GuideCount { Double, Single }

    // The sprocket's settings and its track's wheels, saved in the craft file.
    [PartModifierDesignerHeader("Track Sprocket")]
    public class SprocketData : PartModifierData, IModifierWithOutputs, IPartIDChangedListener
    {
        private const float MinWidth = 0.385f, MaxWidth = 0.805f, MinScale = 0.5f, MaxScale = 1.5f;
        private const float MaxSlack = 0.4f;
        private const float MinBrake = 5000f, MaxBrake = 150000f, BrakeStep = 5000f;

        [DesignerPropertySlider(MinBrake, MaxBrake, 30, Label = "Brake Torque", Order = 10, Tooltip = "The most the sprocket's brake can hold, with the Brake or Turn input all the way on.")]
        private float _brakeTorque = 40000f;

        [DesignerPropertyToggleButton(Label = "Style", Order = 2, Header = "Style", Tooltip = "American: a Sherman-style sprocket with rubber links. Czechoslovak: steel links joined by one pin, with one guide in the middle and a slot near each end for the teeth. German Light: an open steel link with one guide, and a sprocket with thin paired spokes. German Heavy: a broad steel link with two guides, and a sprocket with a domed hub.")]
        private SprocketStyle _style = SprocketStyle.American;

        [DesignerPropertyToggleButton(Label = "Guides", Order = 3, Tooltip = "Double: the wheels run between two guides on each link. Single: one guide in the middle, for wheels in pairs with a gap between them.")]
        private GuideCount _guides = GuideCount.Double;

        [DesignerPropertySlider(TrackSize.MinTeeth, TrackSize.MaxTeeth, TrackSize.MaxTeeth - TrackSize.MinTeeth + 1, Label = "Teeth", Order = 5, Tooltip = "More teeth make a bigger sprocket. The links keep their size.")]
        private int _teeth = TrackSize.StandardTeeth;

        [DesignerPropertySlider(MinWidth, MaxWidth, 43, Label = "Track Width", Order = 6, Tooltip = "Widens the links and the sprocket. On the American track the room for wheels between the guides stays the same; on the German Heavy track it grows.")]
        private float _width = TrackSize.StandardWidth;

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

        public TrackSize Size => TrackSize.Get(_style, _teeth, _width, _scale);

        private bool OnePin => _style != SprocketStyle.American;

        // The link models, and the paint slot for each of their materials.
        internal string Connector => OnePin ? Size.LinkModel : "sherman_connector";
        internal int[] ShoePaint => OnePin ? new[] { 3, 5 } : new[] { 3, 4, 5 };
        internal int[] ConnectorPaint => OnePin ? new[] { 3, 5 } : new[] { 5 };
        internal string Shoe => !OnePin && _guides == GuideCount.Single ? "sherman_shoe_one" : Size.LinkModel;

        // Metres of track more than the tight track has.
        public float Slack => _slack * _scale;

        public float BrakeTorque => _brakeTorque;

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
            state.SetAttributeValue("style", _style);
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

            _style = Chosen(stateElement, "style", SprocketStyle.American);
            _guides = Chosen(stateElement, "guides", GuideCount.Double);
            _teeth = Mathf.Clamp((int?)stateElement.Attribute("teeth") ?? TrackSize.StandardTeeth, TrackSize.MinTeeth, TrackSize.MaxTeeth);
            _width = Restored(stateElement, "width", TrackSize.UsualWidth(_style), MinWidth, MaxWidth);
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
        protected override float CalculateMass() { return (Size.SprocketMass - SprocketPart.StandardMass) * 0.01f; }

        public override void OnGenericDesignerPropertyChanged(string propertyName, string value)
        {
            base.OnGenericDesignerPropertyChanged(propertyName, value);
            if (propertyName == nameof(_style)) FitWidth();
            else if (propertyName != nameof(_teeth) && propertyName != nameof(_width) && propertyName != nameof(_scale)) return;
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
                _width = TrackSize.UsualWidth(_style);
                break;
            }
            _refreshPanel = true;
        }

        private bool _refreshPanel;

        public override void OnGenericDesignerPropertiesUpdate(IGenericPartProperties genericPartProperties)
        {
            base.OnGenericDesignerPropertiesUpdate(genericPartProperties);
            if (!_refreshPanel) return;
            _refreshPanel = false;
            genericPartProperties.RefreshUI();
        }

        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            if (property.Member.Name == nameof(_guides)) return () => !OnePin;
            return base.GetGenericDesignerPropertyVisibilityCallback(property);
        }

        public override string GetGenericDesignerPropertySliderValueLabel(string propertyName, float sliderValue)
        {
            switch (propertyName)
            {
                case nameof(_teeth): TrackSize shown = TrackSize.Get(_style, Mathf.RoundToInt(sliderValue), _width, _scale); return shown.Teeth + " (" + (shown.TipRadius * 200f).ToString("n0") + " cm)";
                case nameof(_width): return (TrackSize.Get(_style, _teeth, sliderValue, _scale).HalfWidth * 200f).ToString("0.#") + " cm";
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
