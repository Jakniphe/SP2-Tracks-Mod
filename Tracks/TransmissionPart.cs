using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain;
using Assets.Scripts.Craft.Parts.Modifiers.Powertrain.Tree;
using Assets.Scripts.Design;
using HarmonyLib;
using NWH.VehiclePhysics2.Powertrain;
using UnityEngine;

namespace Tracks
{
    // The Tank Transmission part type: the game's transmission by another name, bigger and heavier, with our settings and shifting.
    internal static class TransmissionPart
    {
        public const string PartTypeId = "Tracks-Transmission-1", Name = "Tank Transmission";
        public const string ShiftInput = "shift", BandInput = "band";
        public const float Bigger = 1.35f;      // than a regular transmission on the same engine
        private const string GamePart = "JTransmission-1";

        public static bool Is(PartType type) { return type != null && type.PartTypeId == PartTypeId; }

        // From the game's own list of part types, so it has the same model and connection points.
        public static XElement PartTypeXml(string gameTypes)
        {
            XElement game = XDocument.Parse(gameTypes).Root.Elements("PartType").FirstOrDefault(p => (string)p.Attribute("id") == GamePart);
            if (game == null) return null;
            XElement type = new XElement(game);
            type.SetAttributeValue("id", PartTypeId);
            type.SetAttributeValue("name", Name);
            type.SetAttributeValue("redirectedPartTypes", null);
            // Saved inputs are matched by order: new ones go last.
            type.Element("Modifiers").Add(new XElement("InputController", new XAttribute("name", BandInput), new XAttribute("propertyEditorDesc", "Driving Band (-1 pull, 1 low revs)"),
                new XAttribute("defaultInput", "Disabled"), new XAttribute("defaultMin", "-1"), new XAttribute("defaultMax", "1"), new XAttribute("defaultActivationGroup", "0"), new XAttribute("zeroOnDeactivate", "true")));
            return type;
        }

        public static DesignerPart ListEntry()
        {
            return new DesignerPart
            {
                Name = Name,
                Icon = "Transmission",
                Category = "Engines",
                Mass = 96f,
                Description = "A transmission for tanks. Pick a top speed and it works out the gears from the engine, the sprocket and the weight, then shifts by itself. Connect it to an engine or a gas turbine, and pick it as Magic Engine on the sprockets. (Tracks mod: a craft with this part only loads with the mod installed.)",
                StudioScale = 1f,
                AssemblyElement = new XElement("Assembly", new XElement("Parts", new XElement("Part",
                    new XAttribute("id", "1"), new XAttribute("partType", PartTypeId), new XAttribute("position", "0,0,0"), new XAttribute("rotation", "0,0,0")))),
            };
        }
    }

    [HarmonyPatch(typeof(JTransmissionData), "get_Size")]
    internal static class TransmissionSizePatch
    {
        private static void Postfix(JTransmissionData __instance, ref float __result)
        {
            if (TransmissionPart.Is(__instance.Part?.PartType)) __result *= TransmissionPart.Bigger;
        }
    }

    // The game's transmission weighs by its size to the power 2.4.
    [HarmonyPatch(typeof(JTransmissionData), "CalculateMass")]
    internal static class TransmissionMassPatch
    {
        private static void Postfix(JTransmissionData __instance, ref float __result)
        {
            if (TransmissionPart.Is(__instance.Part?.PartType)) __result *= Mathf.Pow(TransmissionPart.Bigger, 2.4f);
        }
    }

    // The game builds the clutch and the gears; then ours take them over.
    [HarmonyPatch(typeof(JTransmissionScript), nameof(JTransmissionScript.CreatePowertrainNode))]
    internal static class TransmissionNodePatch
    {
        private static void Postfix(JTransmissionScript __instance, PowertrainNode __result)
        {
            TransmissionData data = TransmissionData.Of(__instance.Data);
            if (data == null || __result?.InitializePowertrain == null) return;
            Func<IPowertrain, PowertrainComponent, PowertrainComponent> build = __result.InitializePowertrain;
            __result.InitializePowertrain = (powertrain, input) =>
            {
                PowertrainComponent built = build(powertrain, input);
                try { TankGearbox.Fit(powertrain, __instance, data); }
                catch (Exception e) { TracksPlugin.Log.LogError("Couldn't set up the Tank Transmission: " + e); }
                return built;
            };
        }
    }

    // The game lets go of the engine and brakes with this when the pilot asks for the other direction.
    [HarmonyPatch(typeof(JTransmissionScript), "get_ShiftGuardBrake")]
    internal static class TransmissionGuardPatch
    {
        private static void Postfix(JTransmissionScript __instance, ref float __result)
        {
            if (TankGearbox.TryGet(__instance, out TankGearbox gearbox)) __result = Mathf.Max(__result, gearbox.Guard);
        }
    }
}
