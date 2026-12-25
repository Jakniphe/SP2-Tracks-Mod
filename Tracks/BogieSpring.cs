using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Craft.Parts;
using UnityEngine;

namespace Tracks
{
    // The leaf spring bogie's spring: the leaves of the game's own leaf spring (SolidAxleLeafMesh), turned over so that the longest is at the bottom, with up to 15 leaves
    // and without the faces that lie against the next leaf. Bones along it bend it. Metres at 100% size.
    internal static class BogieSpring
    {
        public const int StandardLeaves = 7;
        private const float Width = 0.060f, Middle = -0.111f, Pitch = 0.010f, HalfLeaf = Pitch / 2f, Shortest = 0.3f, Round = 0.7f, Step = 0.18f;     // Middle: sideways, from the middle of the wheels
        private const float ClipInset = 0.03f, ClipHalf = 0.014f, ClipWall = 0.004f, Eye = 0.014f;
        private const int FullThickness = 10, Bones = 9, EyeSides = 12, Slot = 4;

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        // Compared with the game's leaves.
        public static float Thickness(float load) { return Mathf.Lerp(1.4f, 1.6f, load); }
        // More than ten leaves are thinner, so the stack never gets higher than ten make it.
        private static float Thinner(int leaves) { return Mathf.Min(1f, FullThickness / (float)leaves); }
        public static float Height(int leaves, float load) { return (leaves - 1) * Pitch * Thickness(load) * Thinner(leaves); }

        // Of a leaf, compared with the longest.
        private static float Length(int leaf, int leaves) { return Mathf.Lerp(1f, Mathf.Max(Shortest, 1f - Step * (leaves - 1)), leaf / (leaves - 1f)); }

        // kg
        public static float Mass(int leaves, float load, float spread)
        {
            float length = 0f;
            for (int i = 0; i < leaves; i++) length += Length(i, leaves) * 2f * (BogieMotion.LeafHalf + spread);
            return length * Width * 2f * HalfLeaf * Thickness(load) * Thinner(leaves) * 7850f;
        }

        public static void Build(Transform piece, BogieData data)
        {
            Transform[] bones = new Transform[Bones];
            for (int i = 0; i < Bones; i++)
            {
                bones[i] = new GameObject("Bone" + i).transform;
                bones[i].SetParent(piece, false);
            }
            SkinnedMeshRenderer renderer = piece.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.bones = bones;
            renderer.sharedMesh = Shape(data);
            renderer.sharedMaterials = new Material[data.Shape.Slots];
            renderer.localBounds = Room(data);
            // The game only paints a bending mesh that has this, which also says which paint slot each submesh has.
            PartRendererScript paint = piece.gameObject.AddComponent<PartRendererScript>();
            paint.ExcludeFromMeshCombine = true;
            paint.Materials = Enumerable.Range(0, data.Shape.Slots).Select(i => new PartRendererScript.PartRendererMaterialConfiguration { MaterialLevel = (PartRendererMaterialLevel)i }).ToArray();
        }

        // Around it in every pose.
        private static Bounds Room(BogieData data)
        {
            float half = BogieMotion.LeafHalf + data.Spread;
            return new Bounds(new Vector3(Middle - data.Widened, 0.1f, 0f), new Vector3(Width * 2f, 1f, half * 2.2f));
        }

        public static void Resize(PartMaterialScript materials, Transform piece, BogieData data)
        {
            SkinnedMeshRenderer renderer = piece.GetComponent<SkinnedMeshRenderer>();
            renderer.localBounds = Room(data);
            if (renderer.sharedMesh != null && renderer.sharedMesh.name.StartsWith(Name(data))) return;
            materials.RemoveRenderer(renderer, destroy: true);
            renderer.sharedMesh = Shape(data);
            materials.AddRenderer(renderer, excludeFromCombine: true);
            materials.InitializeMaterial();
            materials.BakeMeshData();
        }

        // Ends in the clamp's frame. Each half is a parabola, as in the game's leaf spring.
        public static void Bend(Transform piece, BogieData data, Vector3 front, Vector3 rear)
        {
            const float up = BogieMotion.LeafMiddle - BogieMotion.ClampPin;
            const int middle = (Bones - 1) / 2;
            for (int i = 0; i < Bones; i++)
            {
                Vector3 end = i > middle ? front : rear;
                float along = Mathf.Abs(i - middle) / (float)middle, drop = end.y - up;
                piece.Find("Bone" + i).SetLocalPositionAndRotation(new Vector3(Middle - data.Widened, up + drop * along * along, end.z * along),
                    Quaternion.LookRotation(new Vector3(0f, 2f * drop * along / end.z, 1f), Vector3.up));
            }
        }

        private static string Name(BogieData data)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "LeafSpring {0} {1:0.000} {2:0.000};", data.Leaves, data.Load, data.Spread);
        }

        // Kept per size; the game gives each part its own copy.
        private static Mesh Shape(BogieData data)
        {
            string name = Name(data);
            if (meshes.TryGetValue(name, out Mesh mesh) && mesh != null) return mesh;
            Builder made = new Builder(data.Leaves, Thickness(data.Load), 2f * (BogieMotion.LeafHalf + data.Spread));
            mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = made.Points.ToArray();
            mesh.normals = made.Normals.ToArray();
            mesh.uv = new Vector2[made.Points.Count];
            mesh.boneWeights = made.Places.Select(Weight).ToArray();
            mesh.bindposes = Enumerable.Range(0, Bones).Select(i => Matrix4x4.Translate(new Vector3(0f, 0f, -(i / (Bones - 1f) - 0.5f) * made.Whole))).ToArray();
            mesh.subMeshCount = data.Shape.Slots;
            mesh.SetTriangles(made.Triangles, Slot);
            mesh.RecalculateBounds();
            return meshes[name] = mesh;
        }

        private static BoneWeight Weight(float place)
        {
            float at = Mathf.Clamp01(place + 0.5f) * (Bones - 1);
            int bone = Mathf.Min((int)at, Bones - 2);
            return new BoneWeight { boneIndex0 = bone, weight0 = 1f - (at - bone), boneIndex1 = bone + 1, weight1 = at - bone };
        }

        // The straight spring. Places along it go from -0.5 to 0.5.
        internal sealed class Builder
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<float> Places = new List<float>();          // of each point, for the bones
            public readonly List<int> Triangles = new List<int>();
            public readonly float Whole;                                     // length

            public Builder(int leaves, float thickness, float whole)
            {
                Whole = whole;
                const float half = Width / 2f;
                float eye = Eye * thickness;
                thickness *= Thinner(leaves);
                for (int i = 0; i < leaves; i++)
                    Leaf(i * Pitch * thickness, HalfLeaf * thickness, half, Length(i, leaves) / 2f, i > 0 ? Width / 4f : 0f, i < leaves - 1 ? Length(i + 1, leaves) / 2f - Width / 4f / Whole : 0f, i == 0);
                int last = Mathf.Max((leaves - 1) / 2, 1);
                foreach (int leaf in last <= 2 ? new[] { last } : new[] { 1, last })
                {
                    float place = Length(leaf, leaves) / 2f - ClipInset;
                    int top = leaf;         // it goes round every leaf that reaches into it
                    while (top < leaves - 1 && Length(top + 1, leaves) / 2f > place - ClipHalf / Whole) top++;
                    foreach (int side in new[] { -1, 1 }) Clip(side * place, -0.009f * thickness, ((top + 0.5f) * Pitch + ClipWall) * thickness, half + ClipWall);
                }
                foreach (int side in new[] { -1, 1 }) End(side * 0.5f, eye, half + 0.0005f);
            }

            // Lies on the next one. Where two leaves touch, their edges have the same points, so no gap opens when they bend.
            // Its sides are shaded as if their edges were rounded, which tells the leaves apart; its top is only there where it isn't covered.
            private void Leaf(float height, float thick, float half, float length, float corner, float covered, bool lowest)
            {
                const float step = 1f / (Bones - 1);
                float cut = length - corner / Whole;        // the corners at its ends are cut off
                List<float> below = new List<float> { -length, length };
                for (float at = Mathf.Ceil((-length + 1e-4f) / step) * step; at < length - 1e-4f; at += step) below.Add(at);
                if (corner > 0f) below.AddRange(new[] { -cut, cut });
                List<float> above = new List<float>(below);
                if (covered > 0f) above.AddRange(new[] { -covered, covered });
                float Wide(float at) { return half - Mathf.Max(Mathf.Abs(at) - cut, 0f) * Whole; }
                float high = height + thick;
                float Low(float at) { return !lowest && Mathf.Abs(at) > length - 1e-5f ? height - 2f * thick : height - thick; }     // its tips sink into the next leaf
                foreach (var (a, b) in Steps(above))
                    if (Mathf.Abs(a + b) / 2f > covered) Face(Vector3.up, P(-Wide(a), high, a), P(Wide(a), high, a), P(Wide(b), high, b), P(-Wide(b), high, b));
                foreach (var (a, b) in Steps(below))
                {
                    float wa = Wide(a), wb = Wide(b);
                    if (lowest) Face(Vector3.down, P(-wa, Low(a), a), P(wa, Low(a), a), P(wb, Low(b), b), P(-wb, Low(b), b));
                    float end = covered * Mathf.Sign(a + b);        // of the next leaf, between these two
                    foreach (int side in new[] { -1, 1 })
                    {
                        List<Vector3> round = new List<Vector3> { P(side * wa, Low(a), a), P(side * wa, high, a) };
                        if (covered > 0f && end > a + 1e-4f && end < b - 1e-4f) round.Add(P(side * Wide(end), high, end));
                        round.AddRange(new[] { P(side * wb, high, b), P(side * wb, Low(b), b) });
                        Side(new Vector3(side * (b - a) * Whole, 0f, wa - wb).normalized, height, round);
                    }
                }
                float tip = half - corner;
                foreach (int side in new[] { -1, 1 })
                {
                    float at = side * length;
                    Side(Vector3.forward * side, height, new List<Vector3> { P(-tip, Low(at), at), P(-tip, high, at), P(tip, high, at), P(tip, Low(at), at) });
                }
            }

            private static IEnumerable<(float, float)> Steps(List<float> places)
            {
                places.Sort();
                for (int i = 1; i < places.Count; i++) if (places[i] - places[i - 1] >= 1e-4f) yield return (places[i - 1], places[i]);
            }

            private Vector3 P(float x, float y, float place) { return new Vector3(x, y, place * Whole); }

            // Corners in order round it.
            private void Side(Vector3 normal, float middle, List<Vector3> corners)
            {
                int first = Points.Count;
                foreach (Vector3 point in corners)
                {
                    Points.Add(point);
                    Normals.Add((normal + Vector3.up * (point.y > middle ? Round : -Round)).normalized);
                    Places.Add(point.z / Whole);
                }
                bool turned = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), normal) < 0f;
                for (int i = 1; i < corners.Count - 1; i++) Triangles.AddRange(turned ? new[] { first, first + i + 1, first + i } : new[] { first, first + i, first + i + 1 });
            }

            // Four corners in order round the face; each gets its own place on the spring, or all the same one.
            private void Face(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float place = float.NaN)
            {
                int first = Points.Count;
                foreach (Vector3 point in new[] { a, b, c, d })
                {
                    Points.Add(point);
                    Normals.Add(normal);
                    Places.Add(float.IsNaN(place) ? point.z / Whole : place);
                }
                bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                Triangles.AddRange(turned ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            private void Clip(float place, float low, float high, float half)
            {
                float z = place * Whole;
                Vector3 C(int x, int y, int side) { return new Vector3(x * half, y > 0 ? high : low, z + side * ClipHalf); }
                foreach (int s in new[] { -1, 1 })
                {
                    Face(Vector3.up * s, C(-1, s, -1), C(1, s, -1), C(1, s, 1), C(-1, s, 1), place);
                    Face(Vector3.right * s, C(s, -1, -1), C(s, 1, -1), C(s, 1, 1), C(s, -1, 1), place);
                    Face(Vector3.forward * s, C(-1, -1, s), C(1, -1, s), C(1, 1, s), C(-1, 1, s), place);
                }
            }

            // The rolled end, which lies on an arm.
            private void End(float place, float radius, float half)
            {
                int round = Points.Count;
                void Add(Vector3 way, float x, Vector3 normal) { Points.Add(new Vector3(x, way.y * radius, place * Whole + way.z * radius)); Normals.Add(normal); Places.Add(place); }
                Vector3 Way(int i) { float turn = 2f * Mathf.PI * i / EyeSides; return new Vector3(0f, Mathf.Sin(turn), Mathf.Cos(turn)); }
                for (int i = 0; i < EyeSides; i++) { Add(Way(i), -half, Way(i)); Add(Way(i), half, Way(i)); }
                for (int i = 0; i < EyeSides; i++)
                {
                    int a = round + 2 * i, b = round + 2 * ((i + 1) % EyeSides);
                    Triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
                foreach (int side in new[] { -1, 1 })
                {
                    int cap = Points.Count;
                    for (int i = 0; i < EyeSides; i++) Add(Way(i), side * half, Vector3.right * side);
                    for (int i = 1; i < EyeSides - 1; i++) Triangles.AddRange(side < 0 ? new[] { cap, cap + i, cap + i + 1 } : new[] { cap, cap + i + 1, cap + i });
                }
            }
        }
    }
}
