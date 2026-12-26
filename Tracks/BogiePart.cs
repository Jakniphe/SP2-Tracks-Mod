using System.Xml.Linq;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Design;
using UnityEngine;

namespace Tracks
{
    // The bogies' part types and their places in the designer's part list. SprocketPart.cs has the patches that add all the mod's parts.
    internal static class BogiePart
    {
        public static BogieShape ShapeOf(PartType type) { return type == null ? null : System.Array.Find(BogieShape.All, s => s.PartTypeId == type.PartTypeId); }

        public static XElement PartTypeXml(BogieShape shape)
        {
            BogieData data = new BogieData(shape);
            XElement points = new XElement("AttachPoints");
            for (int i = 0; i < shape.FirstWheel + shape.Wheels; i++)
            {
                bool wheel = i >= shape.FirstWheel;
                // A mirrored bogie is turned round, so its front wheel is the other one's rear wheel.
                int mirror = !wheel || shape.Single ? i : shape.End(i) == 0 ? i + 1 : i - 1;
                string normal = i == 0 ? "-1,0,0" : !wheel ? "0,1,0" : shape.WheelSide(i) < 0f ? "-1,0,0" : "1,0,0", kind = wheel ? "Wheel" : "Normal";
                Vector3 place = data.Point(i);
                points.Add(new XElement("AttachPoint", new XAttribute("position", Number(place.x) + "," + Number(place.y) + "," + Number(place.z)), new XAttribute("normal", normal),
                    new XAttribute("adaptiveIgnore", "true"), new XAttribute("seekType", kind), new XAttribute("receiveType", kind), new XAttribute("mirrorId", mirror), new XAttribute("display", "true")));
            }
            XElement type = XElement.Parse(
                "<PartType id='" + shape.PartTypeId + "' name='" + shape.Name + "' mass='" + Number(shape.Mass) + "' sharesRigidBody='true' damageDisconnect='true' " +
                "defaultMaterials='" + shape.Paint + "' combineMeshes='false' underwaterDragScalar='1' mirrorRotationOffset='0,180,0' " +
                "explodeForce='120' disconnectForce='100' performanceCost='23.8'><Modifiers /></PartType>");
            type.Add(points);
            return type;
        }

        private static string Number(float value) { return value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); }

        public static DesignerPart ListEntry(BogieShape shape)
        {
            return new DesignerPart
            {
                Name = shape.Name,
                Icon = shape.Icon,
                Category = "Wheels",
                Description = shape.Description,
                Mass = shape.Mass + shape.RollerMass,
                StudioScale = 1f,
                AssemblyElement = shape.Flanged ? WithWheel(shape) : new XElement("Assembly", new XElement("Parts", Bogie(shape))),
            };
        }

        private static XElement Bogie(BogieShape shape)
        {
            return new XElement("Part", new XAttribute("id", "1"), new XAttribute("partType", shape.PartTypeId), new XAttribute("position", "0,0,0"), new XAttribute("rotation", "0,0,0"));
        }

        // The Churchill bogie comes with a stock wheel on its axle, which does the rolling. FlangedWheel.cs.
        private static XElement WithWheel(BogieShape shape)
        {
            BogieData data = new BogieData(shape);
            Vector3 place = data.Point(shape.FirstWheel);
            XElement wheel = XElement.Parse("<Part id='2' partType='JWheel-1' rotation='0,180,0' materials='4,0,4,10,1,4,4,4'>" +
                "<JWheel.State turningAngle='0' turningAngleDampening='0' reversed='true' size='" + Number(FlangedWheel.Size(data)) + "' width='" + Number(FlangedWheel.Width(data)) + "' tire='TireStreetLowProfileSmooth' " +
                "rim='RimOffRoad6' turningRate='150' brake='1' frictionPreset='Racing' tractionForward='1' tractionSideways='1' frictionForcePoint='0' duals='false' rimOffset='0.5' />" +
                "<InputController.State activationGroup='0' invert='false' min='-1' max='1' input='Roll' zeroOnDeactivate='false' />" +
                "<InputController.State activationGroup='0' invert='false' min='-1' max='1' input='Brake' zeroOnDeactivate='false' /></Part>");
            wheel.SetAttributeValue("position", Number(place.x) + "," + Number(place.y) + "," + Number(place.z));
            return new XElement("Assembly", new XElement("Parts", Bogie(shape), wheel), new XElement("Connections", new XElement("Connection",
                new XAttribute("partA", "1"), new XAttribute("partB", "2"), new XAttribute("attachPointsA", shape.FirstWheel), new XAttribute("attachPointsB", "0"))));
        }
    }
}
