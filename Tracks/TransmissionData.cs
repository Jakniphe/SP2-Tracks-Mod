using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft;
using Assets.Scripts.Design.PartProperties.Attributes;
using Assets.Scripts.Design.Symmetry;
using Assets.Scripts.Design.UI.PartProperties;
using Assets.Scripts.Design;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using System;
using UnityEngine;

namespace Tracks
{
    // The settings of the Tank Transmission. Below them the part is the game's own transmission, whose settings follow these.
    [PartModifierDesignerHeader("Tank Transmission")]
    public class TransmissionData : PartModifierData
    {
        public enum ShiftingKind { Automatic, Manual }
        public enum GearSetup { Automatic, Custom }

        private const float MinSpeed = 5f, MaxSpeed = 150f;     // km/h
        private const int MostGears = 10;
        private const float MostRatio = 100f;

        [DesignerPropertyToggleButton(Label = "Gear Setup", Order = 1, Tooltip = "Automatic: the ratios come from the settings below, the engine, the sprocket and the craft's weight. Custom: your own ratios and shift points, starting from the automatic ones.")]
        private GearSetup _setup = GearSetup.Automatic;

        [DesignerPropertySlider(MinSpeed, MaxSpeed, 146, Label = "Top Speed", Order = 2, Tooltip = "The speed with the engine at full revs in the last gear. The engine has to be strong enough to get there.")]
        private float _topSpeed = 45f;

        [DesignerPropertySlider(1f, MostGears, MostGears, Label = "Gears", Order = 3)]
        private int _gears = 5;

        [DesignerPropertyToggleButton(Label = "Driving Style", Order = 4, Tooltip = "Pull: a very low first gear, low gears close together and high revs. Speed: a taller first gear, high gears close together and lower revs. Balanced: in between.")]
        private DrivingStyle _style = DrivingStyle.Balanced;

        [DesignerPropertyToggleButton(Label = "Shifting", Order = 5, Tooltip = "Automatic: it picks the gears itself. Manual: you shift with the Manual Shift input.")]
        private ShiftingKind _shifting = ShiftingKind.Automatic;

        [DesignerPropertySlider(0f, 1f, 21, Label = "Shift Feel", Order = 6, Tooltip = "Low is smooth. High is quick, with a firm kick at each gear change.")]
        private float _feel = 0.35f;

        [DesignerPropertySlider(0f, 0.9f, 19, Label = "Tactical Idle", Order = 7, Tooltip = "For gas turbines: how fast the turbine keeps spinning with the throttle closed. The higher, the sooner it has its full power.")]
        private float _idle = 0.7f;

        [DesignerPropertySlider(0.5f, 0.95f, 46, Label = "Shift Up RPM", Order = 8)]
        private float _up = 0.88f;

        [DesignerPropertySlider(0.2f, 0.8f, 61, Label = "Shift Down RPM", Order = 9)]
        private float _down = 0.42f;

        [DesignerPropertySpinner(0.1f, 10f, 0.1f, AllowManualEntry = true, Label = "Final Gear Ratio", Order = 10, Tooltip = "Multiplies every gear. Higher pulls harder, lower drives faster.")]
        private float _final = 1f;

        [DesignerPropertyCustomWidget(WidgetTemplate = "property-gear-ratios", Order = 11)]
        private List<float> _ratios = new List<float>();

        [DesignerPropertySpinner(0.1f, MostRatio, 0.1f, AllowManualEntry = true, Label = "Gear Ratio: R", Order = 12)]
        private float _reverse = 3f;

        [DesignerPropertyLabel(Label = "Gear Speeds", Header = "Result", Type = DesignerPropertyLabelAttribute.LabelType.LabelAndValue, Order = 20, Tooltip = "Where each gear runs out of revs, in km/h.")]
        private string _speeds = "";

        [DesignerPropertyLabel(Label = "Engine", Type = DesignerPropertyLabelAttribute.LabelType.LabelAndValue, Order = 21, Tooltip = "The fastest the engine can push this weight along flat ground, before air drag.")]
        private string _reach = "";

        private bool _refresh, _typing;

        public int Gears => _gears;
        public DrivingStyle Style => _style;
        public bool Custom => _setup == GearSetup.Custom;
        public bool Manual => _shifting == ShiftingKind.Manual;
        public float Feel => _feel;
        public float Idle => _idle;
        public float Up => _up;
        public float Down => _down;

        public TransmissionScript Script { get; private set; }

        public TransmissionData() : base(new XElement("TankTransmission")) { }

        // The part's settings; none for any other part.
        internal static TransmissionData Of(PartModifierData modifier)
        {
            PartData part = modifier?.Part;
            return part != null && TransmissionPart.Is(part.PartType) ? part.GetModifier<TransmissionData>() : null;
        }

        public override PartModifierScript Initialize(GameObject parentGameObject, PartData.PartCreationInfo partCreationInfo, AircraftScript aircraftScript)
        {
            Script = parentGameObject.AddComponent<TransmissionScript>();
            return Script;
        }

        // The transmission's own ratios: reverse, neutral, and from first gear to last.
        internal List<float> GearRatios(TankLayout layout)
        {
            if (Custom)
            {
                Fill(layout);
                return new[] { -Mathf.Max(0.01f, _reverse * _final), 0f }.Concat(_ratios.Take(_gears).Select(r => Mathf.Max(0.01f, r * _final))).ToList();
            }
            float[] total = Automatic(layout);
            return new[] { -TankGears.Reverse(total) / layout.After, 0f }.Concat(total.Select(r => r / layout.After)).ToList();
        }

        private float[] Automatic(TankLayout layout)
        {
            bool known = layout.HasEngine && layout.Weight > 0f;
            return TankGears.Ratios(_topSpeed / 3.6f, _gears, _style, known ? layout.Highest : 300f, known ? layout.Peak : 1000f, known ? layout.Weight : 150000f, layout.Radius);
        }

        // Custom ratios start from the automatic ones, and so does a gear that is added.
        private void Fill(TankLayout layout)
        {
            if (_ratios.Count >= _gears) return;
            float[] total = Automatic(layout);
            if (_ratios.Count == 0) _reverse = Rounded(TankGears.Reverse(total) / layout.After);
            for (int i = _ratios.Count; i < _gears; i++) _ratios.Add(i == 0 || total[i] / layout.After < _ratios[i - 1] ? Rounded(total[i] / layout.After) : Rounded(_ratios[i - 1] * 0.8f));
        }

        private static float Rounded(float ratio) { return Mathf.Clamp(Mathf.Round(ratio * 100f) / 100f, 0.01f, MostRatio); }

        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo GameGears = typeof(JTransmissionData).GetField("_numGears", Hidden), GameShifting = typeof(JTransmissionData).GetField("_transmissionType", Hidden);

        // The game's settings for the same part follow these and stay out of sight.
        internal void Lead(IEnumerable<PartModifierData> modifiers)
        {
            foreach (PartModifierData modifier in modifiers)
            {
                if (modifier is JTransmissionData game)
                {
                    GameGears.SetValue(game, _gears);
                    GameShifting.SetValue(game, Manual ? JTransmissionData.JTransmissionType.Manual : JTransmissionData.JTransmissionType.Automatic);
                    game.IsGenericDesignerPropertiesVisible = false;
                }
                if (modifier is InputControllerData input && input.Name == TransmissionPart.ShiftInput) input.IsGenericDesignerPropertiesVisible = Manual;
                if (modifier is InputControllerData band && band.Name == TransmissionPart.BandInput) band.IsGenericDesignerPropertiesVisible = !Manual;
            }
        }

        public override XElement GenerateStateXml()
        {
            XElement state = base.GenerateStateXml();
            state.SetAttributeValue("setup", _setup);
            state.SetAttributeValue("topSpeed", _topSpeed);
            state.SetAttributeValue("gears", _gears);
            state.SetAttributeValue("style", _style);
            state.SetAttributeValue("shifting", _shifting);
            state.SetAttributeValue("feel", _feel);
            state.SetAttributeValue("idle", _idle);
            state.SetAttributeValue("up", _up);
            state.SetAttributeValue("down", _down);
            state.SetAttributeValue("final", _final);
            state.SetAttributeValue("reverse", _reverse);
            if (_ratios.Count > 0) state.SetAttributeValue("ratios", string.Join(",", _ratios.Select(r => r.ToString("0.###", CultureInfo.InvariantCulture))));
            return state;
        }

        public override void RestoreFromState(XElement stateElement, int craftXmlVersion)
        {
            base.RestoreFromState(stateElement, craftXmlVersion);
            _setup = Chosen(stateElement, "setup", GearSetup.Automatic);
            _topSpeed = Restored(stateElement, "topSpeed", 45f, 1f, 1000f);
            _gears = Mathf.Clamp((int?)stateElement.Attribute("gears") ?? 5, 1, MostGears);
            _style = Chosen(stateElement, "style", DrivingStyle.Balanced);
            _shifting = Chosen(stateElement, "shifting", ShiftingKind.Automatic);
            _feel = Restored(stateElement, "feel", 0.35f, 0f, 1f);
            _idle = Restored(stateElement, "idle", 0.7f, 0f, 1f);
            _up = Restored(stateElement, "up", 0.88f, 0.3f, 1f);
            _down = Restored(stateElement, "down", 0.42f, 0.05f, 0.9f);
            _final = Restored(stateElement, "final", 1f, 0.01f, 100f);
            _reverse = Restored(stateElement, "reverse", 3f, 0.01f, 1000f);
            _ratios.Clear();
            foreach (string item in ((string)stateElement.Attribute("ratios") ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (_ratios.Count < MostGears && float.TryParse(item, NumberStyles.Float, CultureInfo.InvariantCulture, out float ratio) && ratio > 0f) _ratios.Add(Mathf.Min(ratio, 1000f));
        }

        private static T Chosen<T>(XElement state, string name, T standard) where T : struct
        {
            return Enum.TryParse((string)state.Attribute(name), true, out T value) && Enum.IsDefined(typeof(T), value) ? value : standard;
        }

        private static float Restored(XElement state, string name, float standard, float min, float max)
        {
            float value = (float?)state.Attribute(name) ?? standard;
            return float.IsNaN(value) ? standard : Mathf.Clamp(value, min, max);
        }

        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            switch (property.Member.Name)
            {
                case nameof(_topSpeed): return () => !Custom;
                case nameof(_style): return () => !Custom;
                case nameof(_up):
                case nameof(_down): return () => Custom && !Manual;
                case nameof(_final):
                case nameof(_ratios):
                case nameof(_reverse): return () => Custom;
                case nameof(_idle): return () => TankLayout.HasTurbine(Part);
                default: return base.GetGenericDesignerPropertyVisibilityCallback(property);
            }
        }

        public override string GetGenericDesignerPropertySliderValueLabel(string propertyName, float sliderValue)
        {
            switch (propertyName)
            {
                case nameof(_topSpeed): return sliderValue.ToString("n0") + " km/h";
                case nameof(_feel):
                case nameof(_idle):
                case nameof(_up):
                case nameof(_down): return (sliderValue * 100f).ToString("0") + "%";
                default: return base.GetGenericDesignerPropertySliderValueLabel(propertyName, sliderValue);
            }
        }

        public override void OnGenericDesignerPropertiesVisible(IGenericPartProperties genericPartPropertiesScript)
        {
            base.OnGenericDesignerPropertiesVisible(genericPartPropertiesScript);
            ShowResult();
            _refresh = true;
        }

        public override void OnGenericDesignerPropertiesUpdate(IGenericPartProperties genericPartProperties)
        {
            base.OnGenericDesignerPropertiesUpdate(genericPartProperties);
            if (!_refresh) return;
            _refresh = false;
            genericPartProperties.RefreshUI();
            bool typing = _typing;
            _typing = false;
            if (!Custom || typing) return;
            Fill(TankLayout.Find(Part));
            GearRatiosWidget widget = genericPartProperties.GetProperty<CustomWidgetProperty>(nameof(_ratios))?.Widget?.GetComponent<GearRatiosWidget>();
            if (widget != null) widget.SetRatios(_ratios, _gears);
        }

        public override void OnGenericDesignerPropertyChanged(string propertyName, string value)
        {
            base.OnGenericDesignerPropertyChanged(propertyName, value);
            if (propertyName == nameof(_up)) _down = Mathf.Min(_down, _up - 0.1f);
            if (propertyName == nameof(_down)) _up = Mathf.Max(_up, _down + 0.1f);
            Lead(Part.Modifiers);
            if (propertyName == nameof(_gears))
            {
                JTransmissionData game = Part.GetModifier<JTransmissionData>();
                if (game?.Script != null)
                {
                    game.Script.UpdateMeshes(true);
                    game.Script.OnEngineScaleChanged(1f);       // moves what is connected behind it
                    game.RecalculateMass(true);
                }
                Designer.Instance.SetAircraftStructureChanged();
            }
            if (propertyName == nameof(_shifting)) PartPropertiesPanelScript.RefreshSectionVisibility();
            ShowResult();
            _typing = propertyName == nameof(_ratios);     // its boxes already show it
            _refresh = true;
        }

        private void ShowResult()
        {
            TankLayout layout = TankLayout.Find(Part);
            if (!layout.HasEngine) { _speeds = "Connect an engine"; _reach = "None"; return; }
            _speeds = !layout.HasSprocket ? "Connect a sprocket" :
                string.Join(", ", GearRatios(layout).Skip(2).Select(r => (TankGears.SpeedIn(r * layout.After, layout.Highest, layout.Radius) * 3.6f).ToString("0")));
            float reach = 0.9f * layout.Power / Mathf.Max(1f, TrackGrip.RollingResistance * layout.Weight) * 3.6f;
            _reach = (layout.Power / 745.7f).ToString("n0") + " hp" + (layout.HasSprocket ? ", up to " + reach.ToString("n0") + " km/h" : "");
        }
    }

    // The game shows the settings of a part's scripts, so the Tank Transmission has one. TankGearbox does the work in flight.
    public class TransmissionScript : PartModifierScript { }
}
