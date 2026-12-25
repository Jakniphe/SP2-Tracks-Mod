using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Design.Tools;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // The designer's grid also rounds how far out from the hull a dropped part is, which can leave a gap behind it or sink it in.
    // The mod's parts keep the grid along the hull, but their back plates lie on it.
    [HarmonyPatch(typeof(MovePartTool), "FindBestAttachPointPair")]
    internal static class FlushMountPatch
    {
        private const float Above = 0.5f;       // m, more than the grid is off

        private static void Postfix(AttachPointScript closestAttachPoint, AttachPointScript selectedAttachPoint, ref Vector3 closestAttachPointPosition, Vector3 hitPosition, Vector3 closestAttachPointNormal)
        {
            if (closestAttachPoint == null || selectedAttachPoint == null || !closestAttachPoint.AttachPoint.IsSurfaceAttachPoint) return;
            if (!selectedAttachPoint.PartScript.Part.PartType.PartTypeId.StartsWith("Tracks-")) return;
            Vector3 away = closestAttachPointNormal, place = closestAttachPointPosition;
            place += away * Vector3.Dot(hitPosition - place, away);
            // Where the hull slopes, it is further in or out here than under the mouse.
            if (closestAttachPoint.TryGetComponent(out Collider hull) && hull.Raycast(new Ray(place + away * Above, -away), out RaycastHit hit, 2f * Above)) place = hit.point;
            closestAttachPointPosition = place;
        }
    }
}
