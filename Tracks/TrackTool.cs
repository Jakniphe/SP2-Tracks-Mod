using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Design;
using Assets.Scripts.Design.Tools;
using Assets.Scripts.Design.UI;
using Assets.Scripts.Input.Events;
using Shapes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tracks
{
    // Designer mode that picks a track's wheels. Clicking a wheel puts it in the track or takes it out; clicking one of the four
    // points on its rim makes the track touch it there. The track itself is drawn as it changes.
    internal sealed class TrackTool : DesignerTool
    {
        private const float PickPixels = 16f, LeastPixels = 6f, PickPart = 0.3f;     // round a rim point; on a wheel that looks small, this part of its radius
        private static readonly Color InTrack = new Color(0.25f, 0.7f, 1f), NotInTrack = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color Touching = new Color(1f, 0.6f, 0.1f), Pointed = Color.white;

        private sealed class Marker
        {
            public JWheelScript Wheel;
            public Disc Ring;
            public readonly Disc[] Points = new Disc[4];
        }

        private readonly SprocketScript sprocket;
        private readonly List<Marker> markers = new List<Marker>();
        private List<TrackWheel> before;
        private GameObject container;
        private Marker pointedMarker;
        private int pointedSide = -1;
        private bool changed;

        public TrackTool(Designer designer, SprocketScript sprocket) : base(designer, designer.CameraController)
        {
            this.sprocket = sprocket;
            AllowPartSelection = false;
            AllowFingerAid = false;
        }

        public override void Start()
        {
            base.Start();
            before = sprocket.Data.Wheels.ToList();
            container = new GameObject("TrackMarkers");
            foreach (PartData part in Designer.Aircraft.Aircraft.Assembly.Parts)
            {
                JWheelScript wheel = part.PartScript.GetModifier<JWheelScript>();
                if (Track.LinesUp(sprocket, wheel)) markers.Add(MakeMarker(wheel));
                else if (part.PartScript.GetModifier<SprocketScript>() == null && !Wears(part.PartScript)) part.PartScript.PartMaterialScript.IsHidden = true;
            }

            Designer.IncludeHiddenPartsInRaycast = false;
            Designer.PartSelectionFilter = part => markers.Exists(m => Is(m, part));
            Designer.DisableMovePart = true;
            Designer.InvalidatePartPicker();
            DesignerUIScript ui = Designer.DesignerScript.DesignerUI;
            ui.ShowEditPanel(true, false);
            ui.EditPanelDoneClicked += Close;
            ui.EditPanelCancelClicked += Cancel;
            ShowCount();
            Designer.ShowMessage(markers.Count == 0
                ? "No wheels line up with this sprocket. Use Racing, Street or Offroad wheels, with their middles under the track."
                : "Click the wheels this track runs round. Wheels on one axle go together. Click a point on a wheel's rim to make the track touch it there.", 15f);
        }

        public override void Stop()
        {
            base.Stop();
            Designer.IncludeHiddenPartsInRaycast = true;
            Designer.PartSelectionFilter = null;
            Designer.DisableMovePart = false;
            Designer.HighlightedPart = null;
            DesignerUIScript ui = Designer.DesignerScript.DesignerUI;
            ui.EditPanelDoneClicked -= Close;
            ui.EditPanelCancelClicked -= Cancel;
            ui.ShowEditPanel(false, false);
            foreach (PartData part in Designer.Aircraft.Aircraft.Assembly.Parts)
                if (part.PartScript != null && part.PartScript.PartMaterialScript != null) part.PartScript.PartMaterialScript.IsHidden = false;
            if (container != null) Object.Destroy(container);
            markers.Clear();
            Designer.ShowMessage(string.Empty);
            if (!changed || sprocket == null) return;
            Designer.SetAircraftStructureChanged();
            Designer.CreateUndoStepForSelectedPart("Edit Track");
        }

        private void Close() { Designer.Tools.SelectMovePartTool(); }

        private void Cancel()
        {
            if (changed && sprocket != null)
            {
                sprocket.Data.SetWheels(before);
                sprocket.Data.UpdateMirrored();
                changed = false;
            }
            Close();
        }

        public override void HandleInput(InputEvent e)
        {
            if (e.InputState == InputState.End && e.InputButton == InputButton.Primary && e.DeltaPositionSinceBegin.magnitude < 5f)
            {
                Point(e.Position);
                if (pointedMarker != null) Click(pointedMarker.Wheel.PartScript.Part.Id, pointedSide);
            }
            base.HandleInput(e);
        }

        public override void MouseHover(Vector3? screenPosition)
        {
            if (screenPosition.HasValue) Point(screenPosition.Value);
            else { pointedMarker = null; pointedSide = -1; }
            Designer.HighlightedPart = pointedMarker != null ? Seen(pointedMarker) : null;
        }

        // A Churchill bogie with wheels of its own shows those, so it stands for its wheel here.
        private static bool Wears(PartScript part) { return part.GetModifier<BogieScript>()?.Data.OwnWheels == true; }

        private static PartScript Seen(Marker marker)
        {
            BogieData bogie = BogieData.Under(marker.Wheel.PartScript.Part);
            return bogie != null && bogie.OwnWheels ? bogie.Script.PartScript : marker.Wheel.PartScript;
        }

        private static bool Is(Marker marker, PartScript part) { return marker.Wheel != null && (marker.Wheel.PartScript == part || Seen(marker) == part); }

        // Rim points come before the wheels: they are small, and lie on top of them.
        private void Point(Vector2 screen)
        {
            pointedMarker = null;
            pointedSide = -1;
            Camera camera = CameraController.Camera;
            float nearest = float.PositiveInfinity;
            foreach (Marker marker in markers)
            {
                if (marker.Wheel == null) continue;
                float reach = Reach(camera, marker);
                for (int side = 0; side < 4; side++)
                {
                    Vector3 at = camera.WorldToScreenPoint(marker.Points[side].transform.position);
                    float distance = Vector2.Distance(at, screen);
                    if (at.z <= 0f || distance >= reach || distance >= nearest) continue;
                    nearest = distance;
                    pointedMarker = marker;
                    pointedSide = side;
                }
            }
            if (pointedMarker != null) return;
            PartScript part = Designer.GetPartAtScreenPosition(screen)?.Part;
            if (part != null) pointedMarker = markers.Find(m => Is(m, part));
            if (part == null) pointedMarker = OnFace(camera.ScreenPointToRay(screen));
        }

        // Pixels round a rim point that belong to it.
        private static float Reach(Camera camera, Marker marker)
        {
            Vector2 up = camera.WorldToScreenPoint(marker.Points[0].transform.position), front = camera.WorldToScreenPoint(marker.Points[1].transform.position), hub = camera.WorldToScreenPoint(marker.Ring.transform.position);
            return Mathf.Clamp(PickPart * Mathf.Max((up - hub).magnitude, (front - hub).magnitude), LeastPixels, PickPixels);
        }

        // The nearest wheel whose ring the mouse is in, for the places where the game finds no part: its shape for the mouse is narrower than a wheel.
        private Marker OnFace(Ray ray)
        {
            Marker found = null;
            float nearest = float.PositiveInfinity;
            foreach (Marker marker in markers)
            {
                if (marker.Wheel == null) continue;
                Vector3 hub = marker.Ring.transform.position;
                if (!new Plane(marker.Ring.transform.forward, hub).Raycast(ray, out float at) || at >= nearest || (ray.GetPoint(at) - hub).magnitude > marker.Ring.Radius) continue;
                nearest = at;
                found = marker;
            }
            return found;
        }

        // Both under the track, on one axle: as on a bogie with a wheel on each side.
        private bool SameAxle(int a, int b)
        {
            Marker one = markers.Find(m => m.Wheel != null && m.Wheel.PartScript.Part.Id == a), other = markers.Find(m => m.Wheel != null && m.Wheel.PartScript.Part.Id == b);
            return one != null && other != null && Track.SameAxle(sprocket.transform.InverseTransformDirection(Track.Hub(one.Wheel) - Track.Hub(other.Wheel)));
        }

        // Side below 0: the wheel itself.
        private void Click(int id, int side)
        {
            List<TrackWheel> wheels = sprocket.Data.Wheels.ToList();
            WheelPick.Click(wheels, id, side, SameAxle);
            sprocket.Data.SetWheels(wheels);
            sprocket.Data.UpdateMirrored();
            changed = true;
            ShowCount();
        }

        private string problem;

        // What keeps a flanged bogie in this track off its rails.
        private string Problem()
        {
            foreach (TrackWheel wheel in sprocket.Data.Wheels)
            {
                string misfit = BogieData.Under(sprocket.PartScript.Aircraft.Aircraft.Assembly.GetPartById(wheel.Id))?.Misfit;
                if (misfit != null) return misfit;
            }
            return null;
        }

        // Of the wheel under the mouse: how far its middle is from the track's, out from the hull above 0.
        private string Place()
        {
            if (pointedMarker?.Wheel == null) return "";
            JWheelScript wheel = pointedMarker.Wheel;
            float at = sprocket.transform.InverseTransformPoint(Track.Hub(wheel)).x;
            float width = wheel.Wheel.TotalWidth * FlangedWheel.Scale(wheel.PartScript.Part).x;
            BogieData bogie = BogieData.Under(wheel.PartScript.Part);
            string said = Described(at);
            if (!(bogie != null && bogie.Shape.Flanged) && FlangedPart.Of(wheel.PartScript.Part) == null && TrackSize.OnGuides(sprocket.Data.GuideRows, at, width, wheel.Wheel.Duals)) said += ", runs into the guides";
            if (Mathf.Abs(at) + width / 2f > sprocket.Data.Size.HalfWidth + 0.003f) said += ", over the edge of the track";
            if (bogie != null && bogie.Short > 0f) said += "; Inside needs " + Mathf.CeilToInt(bogie.Short * 100f) + " cm more Stand-off on the sprocket";
            else if (bogie != null && bogie.Cramped) said += "; the arm is in the way, more Stand-off on the sprocket makes room";
            return said;
        }

        internal static string Described(float at)
        {
            return Mathf.Abs(at) < 0.0025f ? "in the middle" : Mathf.Abs(at * 100f).ToString("0.#") + (at < 0f ? " cm inside the middle" : " cm outside the middle");
        }

        private string place = "";

        private void ShowCount()
        {
            place = Place();
            int count = markers.Count(m => m.Wheel != null && WheelPick.Find(sprocket.Data.Wheels, m.Wheel.PartScript.Part.Id, SameAxle) >= 0);
            problem = Problem();
            Designer.DesignerScript.DesignerUI.SetEditPanelPart(sprocket.PartScript.Part, count + (count == 1 ? " wheel" : " wheels") + (problem != null ? ": " + problem : "") + (place != "" ? "; this one " + place : ""));
        }

        public override void Update()
        {
            base.Update();
            if (sprocket == null) { Close(); return; }   // the craft was reloaded, by Undo for one
            if (Problem() != problem || Place() != place) ShowCount();
            Transform frame = sprocket.transform;
            foreach (Marker marker in markers)
            {
                if (marker.Wheel == null) { marker.Ring.gameObject.SetActive(false); continue; }
                Vector3 hub = Track.Hub(marker.Wheel);
                float radius = Track.Radius(marker.Wheel);
                int at = WheelPick.Find(sprocket.Data.Wheels, marker.Wheel.PartScript.Part.Id, SameAxle);
                marker.Ring.transform.SetPositionAndRotation(hub, Quaternion.LookRotation(frame.right, frame.up));
                marker.Ring.Radius = radius;
                marker.Ring.Color = at >= 0 ? InTrack : NotInTrack;
                for (int side = 0; side < 4; side++)
                {
                    Vector2 way = TrackPath.Out(side * Mathf.PI / 2f);
                    bool pointed = marker == pointedMarker && side == pointedSide;
                    bool touching = at >= 0 && ((int)sprocket.Data.Wheels[at].Touch & (1 << side)) != 0;
                    marker.Points[side].transform.position = hub + frame.TransformDirection(new Vector3(0f, way.y, way.x)) * radius;
                    marker.Points[side].Radius = pointed ? 9f : 6f;
                    marker.Points[side].Color = touching ? Touching : pointed ? Pointed : marker.Ring.Color;
                }
            }
        }

        private Marker MakeMarker(JWheelScript wheel)
        {
            Marker marker = new Marker { Wheel = wheel, Ring = MakeDisc(container.transform) };
            marker.Ring.Type = DiscType.Ring;
            marker.Ring.ThicknessSpace = ThicknessSpace.Pixels;
            marker.Ring.Thickness = 3f;
            DrawOnTop(marker.Ring);
            for (int side = 0; side < 4; side++)
            {
                Disc point = marker.Points[side] = MakeDisc(marker.Ring.transform);
                point.Type = DiscType.Disc;
                point.Geometry = DiscGeometry.Billboard;
                point.RadiusSpace = ThicknessSpace.Pixels;
                point.SortingOrder = 1;
                DrawOnTop(point);
            }
            return marker;
        }

        // Seen through the hull and the track. Must be the last material setting and set once: from here on the disc has its own material,
        // and another change (Type, ZTest) would swap in the one all discs in the game share, which is then destroyed with this disc.
        private static void DrawOnTop(Disc disc) { disc.ZTest = CompareFunction.Always; }

        private static Disc MakeDisc(Transform parent)
        {
            GameObject disc = new GameObject("Marker");
            disc.transform.SetParent(parent, false);
            disc.AddComponent<MeshFilter>();
            disc.AddComponent<MeshRenderer>();
            return disc.AddComponent<Disc>();
        }
    }
}
