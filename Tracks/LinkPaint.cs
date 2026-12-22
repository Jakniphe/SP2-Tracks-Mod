using System.Collections.Generic;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Design.Tools;
using HarmonyLib;

namespace Tracks
{
    // The paint tool finds the slot under the mouse among the renderers a part has registered. The links join them only while it looks,
    // so the rest of the game keeps handling two pieces a track and not hundreds.
    [HarmonyPatch(typeof(ColorToolAutoPaint), nameof(ColorToolAutoPaint.GetPartAndMaterialLevelAtScreenPosition))]
    internal static class LinkPaintPatch
    {
        private static readonly List<(List<PartMaterialScript.RendererMaterialMap> Maps, int Count)> Extended = new List<(List<PartMaterialScript.RendererMaterialMap>, int)>();

        private static void Prefix(AircraftScript aircraft)
        {
            foreach (PartData part in aircraft.Parts)
            {
                if (!SprocketPart.Is(part.PartType) || part.PartScript == null) continue;
                Track track = part.PartScript.GetModifier<SprocketScript>()?.Track;
                if (track == null) continue;
                List<PartMaterialScript.RendererMaterialMap> maps = part.PartScript.PartMaterialScript.RendererMaps;
                Extended.Add((maps, maps.Count));
                track.AddPaintable(maps);
            }
        }

        private static void Finalizer()
        {
            foreach (var (maps, count) in Extended) maps.RemoveRange(count, maps.Count - count);
            Extended.Clear();
        }
    }
}
