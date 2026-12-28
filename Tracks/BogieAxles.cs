using System.Linq;
using Assets.Scripts.Craft.Parts;
using HarmonyLib;

namespace Tracks
{
    // The wheel points of bogies take wheels only. The game joins any two points for wheels, and so the ends of two bogies in a row, which leaves none for the wheels.
    internal static class BogieAxles
    {
        internal static bool IsAxle(string partTypeId, int point)
        {
            BogieShape shape = System.Array.Find(BogieShape.All, s => s.PartTypeId == partTypeId);
            return shape != null && point >= shape.FirstWheel;
        }

        internal static bool Refuses(string partTypeId, int point, string otherTypeId, int otherPoint) { return IsAxle(partTypeId, point) && IsAxle(otherTypeId, otherPoint); }

        internal static bool Refuses(AttachPointData point, AttachPointData other)
        {
            string TypeOf(AttachPointData p) { return PartOf(p)?.PartType.PartTypeId; }
            return Refuses(TypeOf(point), point.Id, TypeOf(other), other.Id) || Full(point, other) || Full(other, point);
        }

        // A flanged pair takes both sides of an arm.
        private static bool Full(AttachPointData point, AttachPointData wheel)
        {
            PartData bogie = PartOf(point);
            int across = (BogiePart.ShapeOf(bogie?.PartType)?.Across(point.Id)).GetValueOrDefault(-1);
            if (across < 0 || across >= bogie.AttachPoints.Count) return false;
            bool pair = FlangedPart.Of(PartOf(wheel))?.IsPair == true;
            foreach (PartConnection connection in bogie.AttachPoints[across].PartConnections)
            {
                PartData there = connection.GetOtherPart(bogie);
                if (there != null && there != PartOf(wheel) && (pair || FlangedPart.Of(there)?.IsPair == true)) return true;
            }
            return false;
        }

        private static PartData PartOf(AttachPointData point) { return point.AttachPointScript != null && point.AttachPointScript.PartScript != null ? point.AttachPointScript.PartScript.Part : null; }

        // Takes bogies apart that were joined at their axles. One that nothing else holds stays as it is.
        internal static void Separate(PartData bogie)
        {
            foreach (PartConnection connection in bogie.PartConnections.ToArray())
            {
                PartData other = connection.GetOtherPart(bogie);
                if (bogie.PartConnections.Count < 2 || other == null || other.PartConnections.Count < 2 || connection.AttachPointsA.Count == 0) continue;
                if (!connection.AttachPointsA.All(p => IsAxle(connection.PartA.PartType.PartTypeId, p.Id)) || !connection.AttachPointsB.All(p => IsAxle(connection.PartB.PartType.PartTypeId, p.Id))) continue;
                connection.DestroyConnection(false, false, true);
                TracksPlugin.Log.LogInfo(bogie.PartType.Name + " #" + bogie.Id + " was joined to #" + other.Id + " at an axle; both take wheels there again");
            }
        }
    }

    [HarmonyPatch(typeof(AttachPointData), nameof(AttachPointData.CanReceive))]
    internal static class AxlePatch
    {
        private static void Postfix(AttachPointData __instance, AttachPointData seekingAttachPoint, ref bool __result)
        {
            if (__result && BogieAxles.Refuses(__instance, seekingAttachPoint)) __result = false;
        }
    }
}
