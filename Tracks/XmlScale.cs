using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Design.UI;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // The designer's XML panel shows a part's scale. For sprockets and bogies that is their Scale or Size setting: the panel shows it, and a scale typed there sets it.
    internal static class XmlScale
    {
        private const string Attribute = "scale", Sprocket = "TrackSprocket.State", Bogie = "TrackBogie.State";
        private const float Same = 1e-3f;

        internal static int Showing;        // above 0 while the panel reads a part

        private static XElement State(XElement part, out string setting, out string width)
        {
            XElement state = part.Element(Sprocket);
            setting = state != null ? "scale" : "size";
            width = state != null ? "width" : "trackWidth";
            return state ?? part.Element(Bogie);
        }

        internal static void Show(XElement part)
        {
            XElement state = State(part, out string setting, out _);
            float scale = (float?)state?.Attribute(setting) ?? 1f;
            if (state == null || Mathf.Abs(scale - 1f) < Same) return;
            string number = Number(scale);
            part.SetAttributeValue(Attribute, number + "," + number + "," + number);
        }

        // Moves a scale that was typed in the panel to the setting. When only the setting was changed there, that one counts.
        internal static void Take(XElement part, XElement shown)
        {
            TakeScale(part, shown);
            // An offset that is typed there counts, whatever place the wheel had.
            XElement bogie = part.Element(Bogie), before = shown?.Element(Bogie);
            if (bogie != null && before != null && (string)bogie.Attribute("offset") != (string)before.Attribute("offset") && (string)bogie.Attribute("wheelPosition") == (string)before.Attribute("wheelPosition"))
                bogie.SetAttributeValue("wheelPosition", WheelPlace.Free);
            if (part.Element(Sprocket) != null) SprocketData.KeepLine(shown?.Element(Sprocket), part.Element(Sprocket));
        }

        private static void TakeScale(XElement part, XElement shown)
        {
            XElement state = State(part, out string setting, out string width);
            if (state == null) return;
            Vector3? typed = Read(part), before = shown != null ? Read(shown) ?? Vector3.one : (Vector3?)null;
            part.SetAttributeValue(Attribute, null);
            if (!typed.HasValue || before.HasValue && (typed.Value - before.Value).magnitude < Same) return;
            float across = Mathf.Abs(typed.Value.x), round = (Mathf.Abs(typed.Value.y) + Mathf.Abs(typed.Value.z)) / 2f;
            if (!(across > 0.01f && round > 0.01f)) return;
            state.SetAttributeValue(setting, Number(round));
            if (Mathf.Abs(across / round - 1f) > Same && state.Attribute(width) != null) state.SetAttributeValue(width, Number((float)state.Attribute(width) * across / round));
        }

        // Where the plate on the hull is, in the part's own measure, with these settings.
        internal static Vector3? Plate(XElement part, PartType type)
        {
            if (part.Element(Sprocket) is XElement sprocket) return new Vector3(SprocketData.SizeIn(sprocket).MountX, 0f, 0f);
            BogieShape shape = BogiePart.ShapeOf(type);
            if (shape == null || !(part.Element(Bogie) is XElement bogie)) return null;
            BogieData data = new BogieData(shape);
            data.RestoreFromState(bogie, 27);
            return data.Point(0);
        }

        internal static Vector3? Read(XElement part, string name = Attribute)
        {
            string[] numbers = ((string)part.Attribute(name))?.Split(',');
            if (numbers == null || numbers.Length != 3) return null;
            float[] v = numbers.Select(n => float.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : float.NaN).ToArray();
            return v.Any(float.IsNaN) ? (Vector3?)null : new Vector3(v[0], v[1], v[2]);
        }

        private static string Number(float value) { return value.ToString("0.#####", CultureInfo.InvariantCulture); }

        internal static string Write(Vector3 v) { return string.Join(",", new[] { v.x, v.y, v.z }.Select(n => n.ToString("R", CultureInfo.InvariantCulture))); }
    }

    [HarmonyPatch(typeof(OverloadPanelScript), "GenerateXmlElementList")]
    internal static class XmlListPatch
    {
        private static void Prefix() { XmlScale.Showing++; }
        private static void Finalizer() { XmlScale.Showing--; }
    }

    [HarmonyPatch(typeof(OverloadPanelScript), "BuildMirroredXml")]
    internal static class XmlMirrorPatch
    {
        private static void Prefix() { XmlScale.Showing++; }
        private static void Finalizer() { XmlScale.Showing--; }

        // Now, as the panel shows the new scale by the time the mirrored part gets its own.
        private static void Postfix(XElement __result, XElement ____backupPartElement) { if (__result != null) XmlScale.Take(__result, ____backupPartElement); }
    }

    [HarmonyPatch(typeof(PartData), nameof(PartData.GenerateXml))]
    internal static class XmlShowPatch
    {
        private static void Postfix(XElement __result) { if (XmlScale.Showing > 0 && __result != null) XmlScale.Show(__result); }
    }

    [HarmonyPatch(typeof(OverloadPanelScript), "ApplyXML")]
    internal static class XmlApplyPatch
    {
        private const float Moved = 1e-3f;      // m

        private static void Prefix(XElement xml, PartData targetPart, PartData ____currentPart, XElement ____backupPartElement)
        {
            PartData part = targetPart ?? ____currentPart;
            if (xml == null || part == null || !part.PartType.PartTypeId.StartsWith("Tracks-")) return;
            try
            {
                XmlScale.Take(xml, ____backupPartElement);
                // The plate stays where it is on the hull, unless the part was moved there too.
                if (part.PartScript == null || part.AttachPoints.Count == 0) return;
                Transform placed = part.PartScript.transform;
                Vector3? position = XmlScale.Read(xml, "position"), rotation = XmlScale.Read(xml, "rotation"), plate = XmlScale.Plate(xml, part.PartType);
                if (!position.HasValue || !rotation.HasValue || !plate.HasValue) return;
                if ((position.Value - placed.position).magnitude > Moved || Quaternion.Angle(Quaternion.Euler(rotation.Value), placed.rotation) > 0.1f) return;
                Vector3 shift = part.AttachPoints[0].Position - plate.Value;
                if (shift.magnitude > Moved) xml.SetAttributeValue("position", XmlScale.Write(position.Value + placed.rotation * shift));
            }
            catch (Exception e) { TracksPlugin.Log.LogWarning("Could not read the scale in the XML panel: " + e.Message); }
        }
    }
}
