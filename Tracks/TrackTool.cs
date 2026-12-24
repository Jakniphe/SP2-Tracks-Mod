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
        private const float PickPixels = 16f;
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
                else if (part.PartScript.GetModifier<SprocketScript>() == null) part.PartScript.PartMaterialScript.IsHidden = true;
            }

            Designer.IncludeHiddenPartsInRaycast = false;
            Designer.PartSelectionFilter = part => markers.Exists(m => m.Wheel != null && m.Wheel.PartScript == part);
            Designer.DisableMovePart = true;
            Designer.InvalidatePartPicker();
            DesignerUIScript ui = Designer.DesignerScript.DesignerUI;
            ui.ShowEditPanel(true, false);
            ui.EditPanelDoneClicked += Close;
            ui.EditPanelCancelClicked += Cancel;
            ShowCount();
            Designer.ShowMessage(markers.Count == 0
                ? "No wheels line up with this sprocket. Use Racing, Street or Offroad wheels, with their middles under the track."
                : "Click the wheels this track runs round. Click a point on a wheel's rim to make the track touch it there.", 15f);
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
            Designer.HighlightedPart = pointedMarker != null && pointedSide < 0 ? pointedMarker.Wheel.PartScript : null;
        }

        // Rim points come before the wheels: they are small, and lie on top of them.
        private void Point(Vector2 screen)
        {
            pointedMarker = null;
            pointedSide = -1;
            Camera camera = CameraController.Camera;
            float nearest = PickPixels;
            foreach (Marker marker in markers)
            {
                if (marker.Wheel == null) continue;
                for (int side = 0; side < 4; side++)
                {
                    Vector3 at = camera.WorldToScreenPoint(marker.Points[side].transform.position);
                    float distance = Vector2.Distance(at, screen);
                    if (at.z <= 0f || distance >= nearest) continue;
                    nearest = distance;
                    pointedMarker = marker;
                    pointedSide = side;
                }
            }
            if (pointedMarker != null) return;
            PartScript part = Designer.GetPartAtScreenPosition(screen)?.Part;
            if (part != null) pointedMarker = markers.Find(m => m.Wheel != null && m.Wheel.PartScript == part);
        }

        // Side below 0: the wheel itself.
        private void Click(int id, int side)
        {
            List<TrackWheel> wheels = sprocket.Data.Wheels.ToList();
            int at = wheels.FindIndex(w => w.Id == id);
            if (side < 0)
            {
                if (at >= 0) wheels.RemoveAt(at);
                else wheels.Add(new TrackWheel { Id = id });
            }
            else
            {
                if (at < 0) { at = wheels.Count; wheels.Add(new TrackWheel { Id = id }); }
                TrackWheel wheel = wheels[at];
                wheel.Touch ^= (TrackPath.Sides)(1 << side);
                wheels[at] = wheel;
            }
            sprocket.Data.SetWheels(wheels);
            sprocket.Data.UpdateMirrored();
            changed = true;
            ShowCount();
        }

        private void ShowCount()
        {
            int count = sprocket.Data.Wheels.Count;
            Designer.DesignerScript.DesignerUI.SetEditPanelPart(sprocket.PartScript.Part, count + (count == 1 ? " wheel" : " wheels"));
        }

        public override void Update()
        {
            base.Update();
            if (sprocket == null) { Close(); return; }   // the craft was reloaded, by Undo for one
            Transform frame = sprocket.transform;
            foreach (Marker marker in markers)
            {
                if (marker.Wheel == null) { marker.Ring.gameObject.SetActive(false); continue; }
                Vector3 hub = Track.Hub(marker.Wheel);
                float radius = marker.Wheel.WheelRadius;
                int at = sprocket.Data.IndexOf(marker.Wheel.PartScript.Part.Id);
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
