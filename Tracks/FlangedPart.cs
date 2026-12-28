using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Design;
using Assets.Scripts.Design.PartProperties.Attributes;
using Assets.Scripts.Design.UI.PartProperties;
using HarmonyLib;
using NWH.WheelController3D;
using UnityEngine;

namespace Tracks
{
    // The Flanged Wheel: a stock wheel that has these settings with it, so it goes on anything that takes a wheel. The stock wheel does the rolling and isn't seen.
    internal static class FlangedPart
    {
        public const string Name = "Flanged Wheel", Icon = "FlangedWheel", GamePart = "JWheel-1", StateName = "TrackFlangedWheel.State";

        public static FlangedWheelData Of(PartData part) { return part?.GetModifier<FlangedWheelData>(); }

        public static bool Wants(PartType type, XElement part) { return type != null && type.PartTypeId == GamePart && part?.Element(StateName) != null; }

        public static DesignerPart ListEntry()
        {
            FlangedWheelData data = new FlangedWheelData();
            // Its mount faces the craft on the right side, like the game's own wheels in the list.
            XElement wheel = XElement.Parse("<Part id='1' partType='" + GamePart + "' position='0,0,0' rotation='0,180,0' materials='4,4,4,10,1,4,4,4'>" +
                "<JWheel.State turningAngle='0' turningAngleDampening='0' reversed='true' tire='TireStreetLowProfileSmooth' rim='RimOffRoad6' turningRate='150' brake='1' frictionPreset='Racing' " +
                "tractionForward='1' tractionSideways='1' frictionForcePoint='0' duals='false' rimOffset='0.5' />" +
                "<InputController.State activationGroup='0' invert='false' min='-1' max='1' input='Roll' zeroOnDeactivate='false' />" +
                "<InputController.State activationGroup='0' invert='false' min='-1' max='1' input='Brake' zeroOnDeactivate='false' /></Part>");
            wheel.Element("JWheel.State").SetAttributeValue("size", Number(data.RollRadius / FlangedWheel.RadiusPart));
            wheel.Element("JWheel.State").SetAttributeValue("width", Number(data.Width / (data.RollRadius / FlangedWheel.RadiusPart * FlangedWheel.WidthPart)));
            wheel.Add(new XElement(StateName, new XAttribute("diameter", Number(FlangedWheelData.StandardDiameter))));
            return new DesignerPart
            {
                Name = Name,
                Icon = Icon,
                Category = "Wheels",
                Description = "Steel wheels with flanges, as on the Churchill, for any suspension that takes a wheel. In a track they take their width and place from its rails, or from the room beside its guides. (Tracks mod: without the mod it is a plain wheel.)",
                Mass = data.Weight,
                StudioScale = 1f,
                AssemblyElement = new XElement("Assembly", new XElement("Parts", wheel)),
            };
        }

        private static string Number(float value) { return value.ToString("0.#####", CultureInfo.InvariantCulture); }
    }

    // The wheels' settings, saved in the craft file with the stock wheel's own.
    [PartModifierDesignerHeader("Flanged Wheel")]
    public class FlangedWheelData : PartModifierData
    {
        internal const float MinDiameter = 0.20f, MaxDiameter = 1.20f, StandardDiameter = 0.50f, FlangeHeight = 0.035f, FlangeOut = BogieData.FlangeOut;
        private const float MostRail = 10f, Same = 0.0005f, Reach = 0.15f;
        private const string Pair = "Pair", Single = "Single";

        [DesignerPropertySlider(MinDiameter, MaxDiameter, 101, Label = "Diameter", Order = 1, Tooltip = "How big the wheels are across their treads. The flanges stand 3.5 cm over them. Their width and place come from the track they run in. A Churchill bogie has room for 20 to 30 cm at 100% size.")]
        private float _diameter = StandardDiameter;

        [DesignerPropertyToggleButton(Pair, Single, Label = "Wheels", Order = 2, Tooltip = "Pair: two wheels on one axle, one for each rail, for suspensions that hold a wheel in the middle of the track. On an HVSS bogie it goes over the arm and takes both of its sides. Single: one wheel for the rail on its side, for suspensions with a wheel on each side.")]
        private string _wheels = Pair;

        private float _railIn = BogieData.ModelRailIn, _railOut = BogieData.ModelRailOut;       // m from the middle of the track
        private float _at;              // m, how far out along its own axle the stock wheel's middle is from the track's
        private bool _inTrack, _flat;   // that track has no rails: these are the places on its links

        public Type ModifierScriptType => typeof(FlangedWheelScript);
        internal FlangedWheelScript Script { get; private set; }

        public FlangedWheelData() : base(new XElement("TrackFlangedWheel")) { }

        // On a Churchill bogie: the tread radius the bogie has room for, at 100% size, and the bogie's size. 0 off it.
        private float _fitted, _scale = 1f;

        internal float OwnRadius => _diameter / 2f;
        internal bool Fitted => _fitted > 0f;
        internal float Scale => _scale;
        public float Radius => Fitted ? _fitted : OwnRadius;
        public bool IsPair => Fitted || _wheels != Single;
        public float RailIn => _railIn;
        public float RailOut => _railOut;
        public bool InTrack => _inTrack;

        // On rails the treads roll, on anything flat the flanges' edges.
        public float RollRadius => _inTrack && !_flat ? Radius : Radius + FlangeHeight;
        // Of the stock wheel.
        public float Width => IsPair ? 2f * (_railOut + FlangeOut) : _railOut - _railIn + FlangeOut;
        // From the stock wheel's middle to the track's, unless its rails are out of reach.
        internal float Middle => _inTrack && Mathf.Abs(Off) <= Reach ? -_at : IsPair ? 0f : -Side * (_railIn + _railOut) / 2f;
        internal float Side => _at < 0f ? -1f : 1f;
        private float Off => IsPair ? _at : Mathf.Abs(_at) - (_railIn + _railOut) / 2f;

        internal bool Follow(float railIn, float railOut, bool flat, float at)
        {
            if (_inTrack && _flat == flat && Mathf.Abs(railIn - _railIn) + Mathf.Abs(railOut - _railOut) + Mathf.Abs(at - _at) < Same) return false;
            _railIn = railIn;
            _railOut = railOut;
            _flat = flat;
            _at = at;
            _inTrack = true;
            return true;
        }

        // The Churchill bogie sizes and places it, at the bogie's own scale.
        internal bool Wear(BogieData bogie)
        {
            bool changed = Mathf.Abs(_fitted - bogie.WheelRadius) + Mathf.Abs(_scale - bogie.Size) > 1e-4f;
            _fitted = bogie.WheelRadius;
            _scale = bogie.Size;
            return Follow(bogie.RailIn, bogie.RailOut, bogie.RollRadius > bogie.WheelRadius + Same, 0f) || changed;
        }

        internal bool TakeOff()
        {
            if (!Fitted) return false;
            _fitted = 0f;
            _scale = 1f;
            Leave();
            return true;
        }

        internal bool Leave()
        {
            if (!_inTrack) return false;
            _inTrack = _flat = false;
            _railIn = BogieData.ModelRailIn;
            _railOut = BogieData.ModelRailOut;
            _at = 0f;
            return true;
        }

        // kg
        internal float Weight
        {
            get
            {
                float size = Radius / BogieShape.Churchill.TreadRadius;
                return BogieShape.Churchill.WheelMass * (0.55f * size + 0.45f * size * size) * (IsPair ? 1f : 0.5f) * _scale * _scale * _scale;
            }
        }

        // The stock wheel counts its own rubber; this makes up the rest. The game counts in units of 100 kg.
        protected override float CalculateMass() { return Mathf.Max(0f, Weight * 0.01f - (Part?.GetModifier<JWheelData>()?.Mass ?? 0f)); }

        public override XElement GenerateStateXml()
        {
            XElement state = base.GenerateStateXml();
            state.SetAttributeValue("diameter", _diameter);
            state.SetAttributeValue("wheels", _wheels);
            if (_inTrack) state.SetAttributeValue("rails", string.Join(" ", new[] { _railIn, _railOut, _at }.Select(v => v.ToString("0.#####", CultureInfo.InvariantCulture))));
            if (_inTrack && _flat) state.SetAttributeValue("flat", true);
            if (Fitted) state.SetAttributeValue("bogie", _fitted.ToString("0.#####", CultureInfo.InvariantCulture) + " " + _scale.ToString("0.#####", CultureInfo.InvariantCulture));
            return state;
        }

        public override void RestoreFromState(XElement stateElement, int craftXmlVersion)
        {
            base.RestoreFromState(stateElement, craftXmlVersion);
            float saved = (float?)stateElement.Attribute("diameter") ?? StandardDiameter;
            _diameter = float.IsNaN(saved) ? StandardDiameter : Mathf.Clamp(saved, MinDiameter, MaxDiameter);
            _wheels = (string)stateElement.Attribute("wheels") == Single ? Single : Pair;
            TakeOff();
            Leave();
            float[] on = Numbers(stateElement, "bogie", MostRail);
            if (on.Length == 2 && on[0] > 0.05f && on[1] > 0.05f)
            {
                _fitted = on[0];
                _scale = on[1];
            }
            float[] v = Numbers(stateElement, "rails", MostRail);
            if (v.Length == 3 && v[0] > 0f && v[1] > v[0]) Follow(v[0], v[1], (string)stateElement.Attribute("flat") == "true", v[2]);
        }

        private static float[] Numbers(XElement state, string name, float most)
        {
            return ((string)state.Attribute(name) ?? "").Split(' ').Select(p => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) && Mathf.Abs(n) <= most ? n : 0f).ToArray();
        }

        public override PartModifierScript Initialize(GameObject parentGameObject, PartData.PartCreationInfo partCreationInfo, AircraftScript aircraftScript)
        {
            Script = parentGameObject.AddComponent<FlangedWheelScript>();
            Script.Data = this;
            return Script;
        }

        // A wheel scaled in the craft file is that much bigger across.
        internal void TakeScale(float round) { _diameter = Mathf.Clamp(_diameter * round, MinDiameter, MaxDiameter); }

        // On a Churchill bogie the bogie decides that.
        public override Func<bool> GetGenericDesignerPropertyVisibilityCallback(IConfigurableProperty property)
        {
            if (property.Member.Name == nameof(_wheels)) return () => !Fitted;
            return base.GetGenericDesignerPropertyVisibilityCallback(property);
        }

        public override string GetGenericDesignerPropertySliderValueLabel(string propertyName, float sliderValue)
        {
            if (propertyName == nameof(_diameter) && Script != null && Script.Bogie != null) sliderValue = Script.Bogie.Tread(sliderValue / 2f) * 2f * Script.Bogie.Size;
            return propertyName == nameof(_diameter) ? (sliderValue * 100f).ToString("0.#") + " cm" : base.GetGenericDesignerPropertySliderValueLabel(propertyName, sliderValue);
        }

        public override void OnGenericDesignerPropertyChanged(string propertyName, string value)
        {
            base.OnGenericDesignerPropertyChanged(propertyName, value);
            Script?.Refit();
        }

        // Where a point of the pair's model goes, from the middle of the stock wheel along its axle. The rim keeps its thickness, and the hub grows less than the wheel.
        internal static Vector3 Place(Vector3 point, float radius, float railIn, float railOut, bool pair, float side, float middle, float width)
        {
            const float hubTo = 0.060f, rimFrom = 0.090f, tread = 0.129f, hubFace = 0.082f, hubRound = 0.046f;
            float round = Mathf.Sqrt(point.y * point.y + point.z * point.z), hub = Mathf.Sqrt(radius / BogieShape.Churchill.TreadRadius), rim = radius - BogieShape.Churchill.TreadRadius;
            float to = round <= hubTo ? round * hub : round >= rimFrom ? round + rim : Mathf.Lerp(hubTo * hub, rimFrom + rim, (round - hubTo) / (rimFrom - hubTo));
            float grown = round > 1e-5f ? to / round : 1f, away = Mathf.Abs(point.x);
            float x = away + (away > tread ? railOut - BogieData.ModelRailOut : railIn - BogieData.ModelRailIn);
            if (pair) return new Vector3(Mathf.Sign(point.x) * x + middle, point.y * grown, point.z * grown);
            // A single wheel's hub reaches in to what holds it. The other side's wheel is the same one turned round.
            float along = side * middle + x;
            if (away < hubFace && round < hubRound) along = Mathf.Min(along, -width / 2f);
            return new Vector3(along * side, point.y * grown, point.z * grown * side);
        }
    }

    // Shows the flanged wheels where the stock wheel rolls, and fits both to the track.
    public class FlangedWheelScript : PartModifierScript
    {
        private const float BigFrom = 0.22f;        // m, tread radius
        private const int Patience = 5;             // frames
        private static readonly int[] Paint = { 0, 1 };      // the stock wheel's slots for the disc and the axle

        internal static readonly List<FlangedWheelScript> All = new List<FlangedWheelScript>();

        public FlangedWheelData Data { get; internal set; }

        private JWheelScript _wheel;
        private Transform _model;
        private PartMaterialScript.RendererMaterialMap _map;
        private Mesh _mesh;
        private bool _big, _single;
        private SprocketScript _leader;
        private int _led, _alone;

        protected override void RegisterUpdateMethods(in PartModifierUpdateRegistrar registrar)
        {
            registrar.RegisterUpdate(OnDesignerUpdate, CraftUpdateFlags.DesignerDefault);
            registrar.RegisterLateUpdate(OnLateUpdate, CraftUpdateFlags.Default, 150);       // after the wheels have moved
        }

        private void Awake() { All.Add(this); }

        private void OnDestroy()
        {
            All.Remove(this);
            if (_mesh != null) Destroy(_mesh);
        }

        internal JWheelScript Wheel => _wheel != null ? _wheel : _wheel = PartScript != null ? PartScript.GetModifier<JWheelScript>() : null;

        // The Churchill bogie it is on, which then sizes and places it.
        internal BogieData Bogie { get; private set; }

        private void FindBogie()
        {
            BogieData bogie = BogieData.Under(PartScript.Part);
            Bogie = bogie != null && bogie.Shape.Flanged ? bogie : null;
        }

        // From the sprocket whose track runs under it: every frame in the designer.
        internal void Lead(SprocketScript sprocket)
        {
            if (_leader != null && _leader != sprocket && Time.frameCount - _led <= Patience) return;
            _leader = sprocket;
            _led = Time.frameCount;
        }

        // Its place in that track.
        internal bool Take(SprocketScript sprocket)
        {
            if (Bogie == null && _model == null) FindBogie();
            if (Bogie != null) return Data.Wear(Bogie);
            Vector3 along = sprocket.transform.right;
            if (Wheel == null || Mathf.Abs(Vector3.Dot(along, transform.right)) < 0.99f) return false;
            TrackSize size = sprocket.Data.Size;
            return Data.Follow(size.RailIn, size.RailOut, !size.HasRails, Vector3.Dot(Track.Hub(Wheel) - sprocket.transform.position, transform.right));
        }

        private void OnDesignerUpdate(in CraftUpdateFrameData frame)
        {
            if (UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true) return;
            FindBogie();
            if (Wheel == null) return;
            if (Bogie != null)
            {
                if (Data.Wear(Bogie)) Refit();
                return;
            }
            bool changed = Data.TakeOff();
            PartData part = PartScript.Part;
            if (part.PartScale.HasValue)
            {
                Data.TakeScale(FlangedWheel.Scale(part).y);
                changed = true;
            }
            if (_leader != null && Time.frameCount - _led <= Patience)
            {
                _alone = 0;
                changed |= Take(_leader);
            }
            else if (++_alone > Patience) changed |= Data.Leave();
            if (changed) Refit();
            else FlangedWheel.Fit(Wheel, Data.RollRadius, Data.Width);
        }

        // After a setting or its track has changed.
        internal void Refit()
        {
            if (Wheel == null || PartScript == null) return;
            if (Bogie == null) FlangedWheel.Fit(Wheel, Data.RollRadius, Data.Width);
            Shape();
            Data.RecalculateMass(true);
            if (Designer.Instance != null) Designer.Instance.SetAircraftStructureChanged();
        }

        private Mesh Source => Assets.Model(Data.Radius > BigFrom ? "flanged_wheels_big" : "flanged_wheels");

        internal void Shape()
        {
            if (_model == null) return;
            PartMaterialScript paint = PartScript.PartMaterialScript;
            if (_map != null && (_big != Data.Radius > BigFrom || _single == Data.IsPair))
            {
                paint.RemoveRenderer(_map.Renderer, true);
                Destroy(_model.gameObject);
                _model = null;
                _map = null;
                _mesh = null;           // the game has freed it
                Build();
                return;
            }
            Place(_mesh, Source);
            paint.OnMeshChanged();
        }

        private void Place(Mesh mesh, Mesh source)
        {
            Vector3[] points = source.vertices, normals = source.normals;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = FlangedWheelData.Place(points[i], Data.Radius, Data.RailIn, Data.RailOut, Data.IsPair, Data.Side, Data.Middle, Data.Width);
                if (!Data.IsPair && Data.Side < 0f) normals[i] = new Vector3(-normals[i].x, normals[i].y, -normals[i].z);
            }
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        // Of a pair's triangles those of the wheel on the outer side.
        internal static int[] Half(int[] triangles, Vector3[] points)
        {
            List<int> kept = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
                if (points[triangles[i]].x > 0f && points[triangles[i + 1]].x > 0f && points[triangles[i + 2]].x > 0f) kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            return kept.ToArray();
        }

        private void Build()
        {
            _big = Data.Radius > BigFrom;
            _single = !Data.IsPair;
            Mesh source = Source;
            _mesh = Instantiate(source);
            _mesh.name = source.name;
            if (_single) for (int i = 0; i < source.subMeshCount; i++) _mesh.SetTriangles(Half(source.GetTriangles(i), source.vertices), i);
            Place(_mesh, source);
            _model = new GameObject("FlangedWheels") { layer = 21 }.transform;
            _model.SetParent(transform, false);
            _model.gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = _model.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new Material[source.subMeshCount];
            PartMaterialScript paint = PartScript.PartMaterialScript;
            _map = paint.AddRenderer(renderer, null, null, (int[])Paint.Clone(), true, true);
            _map.MeshIsUnique = true;       // the game uses, and later destroys, this mesh instead of a copy
            paint.InitializeMaterial(_map);
            if (LoadContext == CraftLoadContext.Flight) paint.BakeMeshData();
            else paint.OnMeshChanged();
        }

        private void OnLateUpdate(in CraftUpdateFrameData frame)
        {
            if (Wheel == null) return;
            if (_model == null)
            {
                FindBogie();
                if (Bogie != null) Data.Wear(Bogie);
                Build();
            }
            _model.localScale = Vector3.one * Data.Scale;
            FlangedWheel.Hide(Wheel);
            WheelController controller = Wheel.WheelCollider;
            if (controller == null || PartScript.Culled) return;
            bool reversed = Vector3.Dot(controller.transform.right, transform.right) < 0f;
            Quaternion turned = controller.transform.rotation * (reversed ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
            float angle = LoadContext == CraftLoadContext.Flight && controller.wheel != null ? controller.wheel.axleAngle * (reversed ? -1f : 1f) : 0f;
            _model.SetPositionAndRotation(Track.Hub(Wheel), turned * Quaternion.Euler(angle, 0f, 0f));
        }
    }

    // The stock wheel's settings that don't show, or that its track decides.
    [HarmonyPatch(typeof(JWheelData), nameof(JWheelData.GetGenericDesignerPropertyVisibilityCallback))]
    internal static class FlangedSettingsPatch
    {
        private static readonly string[] Ours = { "_size", "_width", "_duals", "_rimOffset", "_rim", "_tireStyle", "_tireTread" };

        private static void Postfix(JWheelData __instance, IConfigurableProperty property, ref Func<bool> __result)
        {
            if (Array.IndexOf(Ours, property.Member.Name) < 0) return;
            Func<bool> before = __result;
            __result = () => FlangedPart.Of(__instance.Part) == null && (before == null || before());
        }
    }
}
