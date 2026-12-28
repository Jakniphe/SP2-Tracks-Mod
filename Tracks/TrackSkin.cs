using System.Collections.Generic;
using Assets.Scripts.Craft.Parts;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tracks
{
    // One kind of link piece that the game paints: a hidden original whose mesh and materials the drawn links use.
    internal sealed class LinkPiece
    {
        public readonly MeshRenderer Source;
        public readonly Mesh Mesh;

        private readonly Mesh model;

        public LinkPiece(PartScript part, Transform root, string modelName, TrackSize size, int[] paintSlots)
        {
            model = Assets.Model(modelName);
            Mesh = Object.Instantiate(model);
            Resize(size);
            GameObject hidden = new GameObject(modelName) { layer = 21 };
            hidden.SetActive(false);
            hidden.transform.SetParent(root, false);
            hidden.AddComponent<MeshFilter>().sharedMesh = Mesh;
            Source = hidden.AddComponent<MeshRenderer>();
            Source.sharedMaterials = new Material[paintSlots.Length];
            PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.AddRenderer(Source, null, null, paintSlots, true, true);
            map.MeshIsUnique = true;   // the game uses, and later destroys, this mesh instead of a copy
            part.PartMaterialScript.InitializeMaterial(map);
        }

        // Same points in new places, so the paint stored in the mesh stays.
        public void Resize(TrackSize size)
        {
            Vector3[] points = model.vertices;
            Mesh.vertices = size.SizeLink(points);
            Mesh.normals = size.SizeLinkNormals(points, model.normals, model.triangles);
            Mesh.RecalculateBounds();
        }
    }

    // A whole track in flight as one mesh, with a bone for every link: bones go shoe, connector, shoe, connector.
    internal sealed class TrackSkin
    {
        private const float PaintCheck = 1f;    // s

        private readonly LinkPiece[] pieces;
        private readonly SkinnedMeshRenderer renderer;
        private readonly Mesh mesh;
        private readonly Transform root;
        private readonly List<Material> materials = new List<Material>(), used = new List<Material>(), current = new List<Material>();
        private readonly List<Vector3> paint = new List<Vector3>(), paintNow = new List<Vector3>();
        private int links;
        private float checkedAt;

        public TrackSkin(Transform root, string name, params LinkPiece[] pieces)
        {
            this.root = root;
            this.pieces = pieces;
            GameObject drawn = new GameObject(name) { layer = 21 };
            drawn.transform.SetParent(root, false);
            drawn.AddComponent<PartRendererScript>().ExcludeFromPartMaterials = true;
            mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            drawn.AddComponent<MeshOwner>().Mesh = mesh;
            renderer = drawn.AddComponent<SkinnedMeshRenderer>();
            renderer.quality = SkinQuality.Bone1;
            renderer.updateWhenOffscreen = false;
            renderer.skinnedMotionVectors = false;
            renderer.rootBone = root;
        }

        public void Detail(bool drawn, ShadowCastingMode shadows)
        {
            renderer.forceRenderingOff = !drawn;
            renderer.shadowCastingMode = shadows;
        }

        // On screen, or its shadow is.
        public bool Visible => renderer.isVisible;

        public void Hide() { renderer.enabled = false; }

        // Bones holds a transform for each of the links; bounds is where they are, seen from the root.
        public void Update(Transform[] bones, int count, Bounds bounds)
        {
            if (count != links || Repainted()) Build(bones, count);
            renderer.localBounds = bounds;
            renderer.enabled = pieces[0].Source.enabled;
            renderer.probeAnchor = pieces[0].Source.probeAnchor;
        }

        private bool Repainted()
        {
            int at = 0;
            foreach (LinkPiece piece in pieces)
            {
                piece.Source.GetSharedMaterials(current);
                foreach (Material m in current) if (at >= materials.Count || materials[at++] != m) return true;
            }
            if (Time.time < checkedAt + PaintCheck) return false;
            checkedAt = Time.time;
            ReadPaint(paintNow);
            if (paintNow.Count != paint.Count) return true;
            for (int i = 0; i < paint.Count; i++) if (paint[i] != paintNow[i]) return true;
            return false;
        }

        // The game keeps the paint in the mesh's second set of coordinates.
        private void ReadPaint(List<Vector3> into)
        {
            into.Clear();
            List<Vector3> one = new List<Vector3>();
            foreach (LinkPiece piece in pieces)
            {
                piece.Mesh.GetUVs(1, one);
                into.AddRange(one);
            }
        }

        private void Build(Transform[] bones, int count)
        {
            links = count;
            checkedAt = Time.time;
            ReadPaint(paint);
            materials.Clear();
            used.Clear();
            foreach (LinkPiece piece in pieces)
            {
                piece.Source.GetSharedMaterials(current);
                materials.AddRange(current);
            }
            foreach (Material m in materials) if (!used.Contains(m)) used.Add(m);

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            Join(mesh, System.Array.ConvertAll(pieces, p => p.Mesh), materials.ConvertAll(m => used.IndexOf(m)), used.Count, count);
            Matrix4x4[] rest = new Matrix4x4[count];
            Transform[] own = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                rest[i] = Matrix4x4.identity;       // a link's points are measured from its own transform
                own[i] = bones[i];
            }
            mesh.bindposes = rest;
            renderer.sharedMesh = mesh;
            renderer.bones = own;
            renderer.SetSharedMaterials(used);
        }

        // Puts count links in one mesh, taking the pieces in turn. Submesh says which of the new submeshes each piece's submeshes go to.
        internal static void Join(Mesh into, Mesh[] pieces, List<int> submesh, int submeshes, int count)
        {
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), one = new List<Vector3>();
            List<BoneWeight> weights = new List<BoneWeight>();
            List<int>[] triangles = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) triangles[i] = new List<int>();
            for (int i = 0; i < count; i++)
            {
                int piece = i % pieces.Length, first = points.Count, slot = 0;
                for (int p = 0; p < piece; p++) slot += pieces[p].subMeshCount;
                Mesh from = pieces[piece];
                from.GetVertices(one);
                points.AddRange(one);
                from.GetNormals(one);
                normals.AddRange(one);
                for (int v = 0; v < from.vertexCount; v++) weights.Add(new BoneWeight { boneIndex0 = i, weight0 = 1f });
                for (int s = 0; s < from.subMeshCount; s++)
                    foreach (int index in from.GetTriangles(s)) triangles[submesh[slot + s]].Add(first + index);
            }
            into.SetVertices(points);
            into.SetNormals(normals);
            for (int channel = 0; channel < 4; channel++)
            {
                List<Vector3> all = new List<Vector3>(points.Count);
                bool any = false;
                for (int i = 0; i < count; i++)
                {
                    Mesh from = pieces[i % pieces.Length];
                    from.GetUVs(channel, one);
                    any |= one.Count > 0;
                    if (one.Count == 0) for (int v = 0; v < from.vertexCount; v++) all.Add(Vector3.zero);
                    else all.AddRange(one);
                }
                if (any) into.SetUVs(channel, all);
            }
            into.boneWeights = weights.ToArray();
            into.subMeshCount = submeshes;
            for (int i = 0; i < submeshes; i++) into.SetTriangles(triangles[i], i);
        }
    }

    // Close by, the fine models are drawn and the simple ones throw the shadows; further away the simple ones do both.
    internal static class TrackDetail
    {
        private const float Close = 18f, Far = 21f;     // m, for a 60 degree view; zooming in brings things closer

        public static bool IsClose(Vector3 place, bool was)
        {
            Camera camera = Camera.main;
            if (camera == null) return was;
            float distance = Vector3.Distance(camera.transform.position, place) * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) / 0.577f;
            return distance < (was ? Far : Close);
        }
    }

    // The sprocket's simple model, in flight.
    internal sealed class SprocketDetail
    {
        private readonly MeshRenderer near, far;

        public SprocketDetail(PartScript part, Transform model, TrackSize size)
        {
            near = model.GetComponent<MeshRenderer>();
            Mesh mesh = Object.Instantiate(Assets.Model(size.SprocketModel + "_far"));
            mesh.vertices = size.SizeSprocket(mesh.vertices);
            mesh.normals = size.SizeSprocketNormals(mesh.normals);
            mesh.RecalculateBounds();
            GameObject simple = new GameObject("Far") { layer = 21 };
            simple.transform.SetParent(model, false);
            simple.AddComponent<MeshFilter>().sharedMesh = mesh;
            far = simple.AddComponent<MeshRenderer>();
            far.sharedMaterials = new Material[3];
            PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.AddRenderer(far, null, null, Slots(part, near), true, true);
            map.MeshIsUnique = true;
            part.PartMaterialScript.InitializeMaterial(map);
            part.PartMaterialScript.BakeMeshData();
        }

        private static int[] Slots(PartScript part, Renderer near)
        {
            PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.RendererMaps.Find(m => m.Renderer == near);
            return map != null && map.SubmeshToLevelMap != null ? (int[])map.SubmeshToLevelMap.Clone() : new[] { 0, 1, 2 };
        }

        public void Show(bool close, bool hidden)
        {
            near.forceRenderingOff = !close || hidden;
            far.forceRenderingOff = hidden;
            near.shadowCastingMode = ShadowCastingMode.Off;
            far.shadowCastingMode = close ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
