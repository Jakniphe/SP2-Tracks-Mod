using Assets.Scripts.Craft.Parts;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // In the designer a bogie is clicked by the shape one sees: each of its pieces, the return roller too, has a collider of its own mesh.
    // They only serve the mouse. Bounds, drag and collisions still go by the simplified outline.
    internal static class BogieClick
    {
        private const string Name = "ClickShape";
        private const int Craft = 21, Unseen = 2;       // the game's layers for craft parts, and for what the mouse passes through

        public static void Keep(PartScript part, BogieData data)
        {
            GameObject outline = part.transform.Find(BogieModel.ColliderName).gameObject;
            if (outline.layer == Craft) outline.layer = Unseen;
            Transform first = part.transform.Find(BogieModel.RootName).Find(data.Shape.Pieces[0].Name);
            if (first.Find(Name) == null) Fit(part, data);
        }

        public static void Fit(PartScript part, BogieData data)
        {
            Transform model = part.transform.Find(BogieModel.RootName);
            foreach (var (name, _) in data.Shape.Pieces)
            {
                Transform piece = model.Find(name), shape = piece.Find(Name);
                if (shape == null)
                {
                    shape = new GameObject(Name) { layer = Craft }.transform;
                    shape.SetParent(piece, false);
                    shape.gameObject.AddComponent<MeshCollider>();
                }
                MeshCollider collider = shape.GetComponent<MeshCollider>();
                collider.enabled = piece.localScale.y > 0.01f;      // a piece that isn't shown is tiny
                if (!collider.enabled) continue;
                collider.sharedMesh = null;     // makes it read a changed mesh again
                collider.sharedMesh = Seen(part, piece);
            }
        }

        private static Mesh Seen(PartScript part, Transform piece)
        {
            SkinnedMeshRenderer bent = piece.GetComponent<SkinnedMeshRenderer>();
            if (bent == null)
            {
                PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.RendererMaps.Find(m => m.Renderer != null && m.Renderer.transform == piece);
                return map != null && map.Mesh != null ? map.Mesh : piece.GetComponent<MeshFilter>().sharedMesh;
            }
            if (!piece.TryGetComponent(out BentShape kept)) kept = piece.gameObject.AddComponent<BentShape>();
            if (kept.Mesh == null) kept.Mesh = new Mesh { name = Name };
            bent.BakeMesh(kept.Mesh, true);
            return kept.Mesh;
        }

        internal static bool Is(Collider collider) { return collider != null && collider.name == Name; }
    }

    // Holds the bent spring's shape and frees it with the part.
    internal class BentShape : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }

    [HarmonyPatch(typeof(Assembly), nameof(Assembly.CreateEditorCollidersForPartScript))]
    internal static class ClickShapePatch
    {
        private static void Postfix(PartScript partScript) { partScript.EditorColliders.RemoveAll(c => BogieClick.Is(c.Collider)); }
    }
}
