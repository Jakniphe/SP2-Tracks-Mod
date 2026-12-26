using System.Collections.Generic;
using Assets.Scripts.Craft.Parts;
using UnityEngine;

namespace Tracks
{
    // A bogie's object: a fixed bracket, and arms, springs and what joins them, which move with the wheels.
    // Part axes: forward is Z, the outer face looks to +X. The origin is midway between the arms' gudgeons, in the middle of the track.
    internal static class BogieModel
    {
        public const string RootName = "BogieModel", ColliderName = "Collider", RollerMount = "RollerMount", Roller = "Roller", RollerLid = "RollerLid", Leaves = "Leaves", Wheels = "Wheels";
        private const float Fixed = 0.09f, ArmFrom = 0.26f;     // what the VVSS bogie's gap and arm length leave alone

        private static readonly Dictionary<(string, float, float, float, float, float, int), Mesh> models = new Dictionary<(string, float, float, float, float, float, int), Mesh>();

        public static GameObject Build(Transform parent, PartData part, BogieData data)
        {
            GameObject root = new GameObject(data.Shape.Name);
            root.transform.SetParent(parent, false);
            Transform model = Child(root.transform, RootName);
            foreach (var (name, source) in data.Shape.Pieces)
            {
                Transform piece = Child(model, name);
                if (name == Leaves) { BogieSpring.Build(piece, data); continue; }
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = Model(source, data);
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new Material[data.Shape.Slots];
            }
            Transform body = Child(root.transform, ColliderName);
            MeshCollider collider = body.gameObject.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = Outline(data);
            PartColliderScript.AddAsPrimary(body.gameObject).IgnoreDesignerCollisions = true;      // big wheels reach over the bracket's corners
            Fit(root.transform, part, data);
            Pose(root.transform, data, data.Shape.Droop, data.Shape.Droop);
            return root;
        }

        private static void Fit(Transform root, PartData part, BogieData data)
        {
            root.Find(RootName).localScale = new Vector3(1f, 1f, data.Facing) * data.Size;
            root.Find(ColliderName).localScale = Vector3.one * data.Size;
            for (int i = 0; i < part.AttachPoints.Count; i++) part.AttachPoints[i].Position = data.Point(i);
            if (data.Shape.RollerRadius <= 0f) return;
            Transform roller = root.Find(RootName).Find(Roller);
            roller.localPosition = new Vector3(0f, data.Shape.RollerHeight, 0f);
            Show(roller, data.HasRoller);
            Show(root.Find(RootName).Find(RollerMount), data.HasRoller);
            Show(root.Find(RootName).Find(RollerLid), !data.HasRoller);     // over the hole it sits in
        }

        // Too small to see rather than switched off: the game gives no paint to objects that are off.
        internal static void Show(Transform piece, bool shown) { piece.localScale = Vector3.one * (shown ? 1f : 1e-4f); }

        // Front to back, on a copy whose settings have just been turned round.
        public static void Turn(PartScript part, BogieData data)
        {
            Fit(part.transform, part.Part, data);
            part.transform.Find(ColliderName).GetComponent<MeshCollider>().sharedMesh = Outline(data);
            for (int i = 0; i < part.AttachPointScripts.Count; i++) part.AttachPointScripts[i].transform.localPosition = part.Part.AttachPoints[i].Position;
        }

        // Changes a bogie already in the designer.
        public static void Resize(PartScript part, BogieData data)
        {
            Fit(part.transform, part.Part, data);
            part.transform.Find(ColliderName).GetComponent<MeshCollider>().sharedMesh = Outline(data);
            for (int i = 0; i < part.AttachPointScripts.Count; i++) part.AttachPointScripts[i].transform.localPosition = part.Part.AttachPoints[i].Position;
            Transform model = part.transform.Find(RootName);
            foreach (var (name, source) in data.Shape.Pieces)
            {
                Transform piece = model.Find(name);
                if (name == Leaves) { BogieSpring.Resize(part.PartMaterialScript, piece, data); continue; }
                PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.RendererMaps.Find(m => m.Renderer != null && m.Renderer.transform == piece);
                if (map == null) continue;
                map.Mesh.vertices = Stretch(source, data);     // the part's own copy
                if (data.Shape.Leaf) map.Mesh.normals = Normals(source, data);
                map.Mesh.RecalculateBounds();
            }
            if (data.Shape.Leaf) Pose(part.transform, data, data.Shape.Droop, data.Shape.Droop);
            part.PartMaterialScript.OnMeshChanged();
            BogieClick.Fit(part, data);
        }

        // Only the shapes, in flight.
        public static void Reshape(PartScript part, BogieData data)
        {
            Transform model = part.transform.Find(RootName);
            foreach (var (name, source) in data.Shape.Pieces)
            {
                Transform piece = model.Find(name);
                PartMaterialScript.RendererMaterialMap map = part.PartMaterialScript.RendererMaps.Find(m => m.Renderer != null && m.Renderer.transform == piece);
                if (map == null) continue;
                map.Mesh.vertices = Stretch(source, data);
                map.Mesh.RecalculateBounds();
            }
        }

        // Slopes of the two arms, degrees below level.
        public static void Pose(Transform root, BogieData data, float front, float rear)
        {
            Transform model = root.Find(RootName);
            BogieShape shape = data.Shape;
            if (shape.Leaf) PoseLeaf(model, data, front, rear);
            else if (shape.Torsion) Set(model, "Arm", Vector3.zero, -front);       // modelled level, pointing back
            else if (shape.Flanged) PoseChurchill(model, shape, front);
            else if (shape.Style == BogieStyle.Hvss) PoseHvss(model, front, rear);
            else PoseVvss(model, front, rear);
        }

        // The clamp rocks with the spring in it until the ends lie on both arms.
        private static void PoseLeaf(Transform model, BogieData data, float front, float rear)
        {
            float gudgeon = data.Shape.Gudgeon + data.Spread;
            Set(model, "ArmFront", new Vector3(0f, 0f, gudgeon), front);
            Set(model, "ArmRear", new Vector3(0f, 0f, -gudgeon), -rear);
            Vector2 ahead = BogieMotion.SpringEnd(data.Load, data.Spread, front), behind = BogieMotion.SpringEnd(data.Load, data.Spread, rear);
            Quaternion rock = Quaternion.Euler(-Mathf.Atan2(ahead.y - behind.y, ahead.x + behind.x) * Mathf.Rad2Deg, 0f, 0f), back = Quaternion.Inverse(rock);
            Vector3 pin = new Vector3(0f, BogieMotion.ClampPin, 0f);
            Set(model, "Clamp", pin, rock);
            BogieSpring.Bend(Set(model, Leaves, pin, rock), data, back * (new Vector3(0f, ahead.y, ahead.x) - pin), back * (new Vector3(0f, behind.y, -behind.x) - pin));
        }

        private static void PoseVvss(Transform model, float front, float rear)
        {
            float gudgeon = BogieShape.Vvss.Gudgeon;
            float frontTurn = BogieMotion.Lever(front, out float frontRise), rearTurn = BogieMotion.Lever(rear, out float rearRise);
            Set(model, "ArmFront", new Vector3(0f, 0f, gudgeon), front);
            Set(model, "ArmRear", new Vector3(0f, 0f, -gudgeon), -rear);
            Set(model, "LeverFront", new Vector3(0f, BogieMotion.PinHeight, 0f), -frontTurn);
            Set(model, "LeverRear", new Vector3(0f, BogieMotion.PinHeight, 0f), rearTurn);
            float middle = (frontRise + rearRise) / 2f, slant = (frontRise - rearRise) / (2f * BogieMotion.SeatFoot);
            Set(model, "Seat", new Vector3(0f, BogieMotion.SeatHeight + middle, 0f), -Mathf.Atan(slant) * Mathf.Rad2Deg);
            const float free = BogieMotion.SpringTop - BogieMotion.SpringFoot;
            foreach (int end in new[] { 1, -1 })
            {
                Transform spring = Set(model, end > 0 ? "SpringFront" : "SpringRear", new Vector3(0f, BogieMotion.SpringTop, end * BogieMotion.SpringPlace), 0f);
                spring.localScale = new Vector3(1f, (free - middle - end * slant * BogieMotion.SpringPlace) / free, 1f);
            }
        }

        // The Churchill bogie as modelled: the arm's slope, the ridge on it that the springs stand on, from the shaft, their upper end, and their length.
        private const float ChurchillRest = 23.025f, SpringLength = 0.160f;
        private static readonly Vector3 Ridge = new Vector3(0f, -0.027f, -0.200f), SpringHead = new Vector3(0f, 0.200f, 0.0013f);

        private static void PoseChurchill(Transform model, BogieShape shape, float slope)
        {
            Vector3 shaft = new Vector3(0f, 0f, -shape.Gudgeon);
            Transform arm = Set(model, "Arm", shaft, ChurchillRest - slope);
            Vector2 axle = BogieMotion.Axle(shape, shape.Arm, slope);
            model.Find(Wheels).localPosition = new Vector3(0f, axle.y, -axle.x);
            Vector3 foot = shaft + arm.localRotation * Ridge, along = SpringHead - foot;
            Set(model, "Springs", foot, Mathf.Atan2(along.z, along.y) * Mathf.Rad2Deg).localScale = new Vector3(1f, along.magnitude / SpringLength, 1f);
        }

        // The HVSS arm's spring seat and damper pin from its gudgeon, as modelled at this slope; the sleeves stand beside the arms between the seats' plates.
        private const float HvssRest = 31.6075f, SleeveSide = 0.142f, SeatPlate = 0.043f, SleeveLength = 0.454f;
        private static readonly Vector2 SeatPin = new Vector2(0.195f, 0.200f), DamperPin = new Vector2(0.365f, 0.330f);
        private static readonly Quaternion Round = Quaternion.Euler(0f, 180f, 0f);

        // Where a point of the arm is, from the middle of the bogie.
        private static Vector3 OnArm(Vector2 point, float slope, float end)
        {
            float turn = (HvssRest - slope) * Mathf.Deg2Rad, c = Mathf.Cos(turn), s = Mathf.Sin(turn);
            return new Vector3(0f, point.x * s + point.y * c, end * (BogieShape.Hvss.Gudgeon + point.x * c - point.y * s));
        }

        private static void PoseHvss(Transform model, float front, float rear)
        {
            float gudgeon = BogieShape.Hvss.Gudgeon;
            Set(model, "ArmFront", new Vector3(0f, 0f, gudgeon), Quaternion.Euler(front - HvssRest, 0f, 0f));
            Set(model, "ArmRear", new Vector3(0f, 0f, -gudgeon), Round * Quaternion.Euler(rear - HvssRest, 0f, 0f));

            Vector3 ahead = OnArm(SeatPin, front, 1f), behind = OnArm(SeatPin, rear, -1f), way = ahead - behind;
            Quaternion along = Quaternion.LookRotation(way, Vector3.up), back = along * Round;
            Set(model, "SeatFront", ahead, along);
            Set(model, "SeatRear", behind, back);
            Vector3 beside = new Vector3(SleeveSide, 0f, SeatPlate), length = new Vector3(1f, 1f, (way.magnitude - 2f * SeatPlate) / SleeveLength);
            Set(model, "SleeveOuter", behind + along * beside, along).localScale = length;
            Set(model, "SleeveInner", ahead + back * beside, back).localScale = length;

            ahead = OnArm(DamperPin, front, 1f);
            behind = OnArm(DamperPin, rear, -1f);
            along = Quaternion.LookRotation(ahead - behind, Vector3.up);
            Set(model, "Tube", behind, along);
            Set(model, "Rod", ahead, along * Round);
        }

        private static Transform Set(Transform model, string name, Vector3 place, float turn) { return Set(model, name, place, Quaternion.Euler(turn, 0f, 0f)); }

        private static Transform Set(Transform model, string name, Vector3 place, Quaternion turn)
        {
            Transform piece = model.Find(name);
            piece.SetLocalPositionAndRotation(place, turn);
            return piece;
        }

        // The hull end of the bracket reaches to the mount; on the VVSS bogie the sides move apart for a wider wheel and the arms get longer.
        internal static Vector3[] Stretch(string source, BogieData data)
        {
            if (data.Shape.Leaf) return StretchLeaf(source, data);
            if (data.Shape.Torsion) return StretchTorsion(source, data);
            Vector3[] points = Assets.Model(source).vertices;
            BogieShape shape = data.Shape;
            bool arm = source.StartsWith("vvss_arm"), bracket = source.EndsWith("_bracket");
            for (int i = 0; i < points.Length; i++)
            {
                if (shape.Flanged && !bracket) { }
                else if (bracket && points[i].x < -shape.MountFrom) points[i].x -= data.Mount - shape.Mount;
                else if (shape.Adjustable && Mathf.Abs(points[i].x) > Fixed) points[i].x += Mathf.Sign(points[i].x) * data.Widened;
                if (shape.Flanged) points[i] = Churchill(source, points[i], data);
                if (arm && Mathf.Abs(points[i].z) > ArmFrom) points[i].z += Mathf.Sign(points[i].z) * data.Lengthened;
            }
            return points;
        }

        private const string FlangedWheels = "churchill_wheels";
        private const float HubTo = 0.060f, RimFrom = 0.090f, WheelMiddle = 0.129f, CheekFrom = 0.070f, SlimBy = 0.140f, ShaftEnd = -0.080f;

        // The wheels stand on the rails; what is between them gets slimmer where they are close together, and the cheeks that hold the shaft go outside them.
        private static Vector3 Churchill(string source, Vector3 point, BogieData data)
        {
            float away = Mathf.Abs(point.x), side = Mathf.Sign(point.x);
            switch (source)
            {
                case FlangedWheels: return Flanged(point, data);
                case "churchill_springs": return new Vector3(point.x * data.SpringShare, point.y, point.z * data.SpringShare);
                case "churchill_bracket":
                    if (away > CheekFrom && point.x > -data.Shape.MountFrom) point.x += side * data.CheekShift;
                    return point;
                default:        // the arm, from its shaft
                    if (away > CheekFrom && point.z > ShaftEnd) point.x += side * data.CheekShift;
                    else point.x *= Mathf.Lerp((1f + data.ArmShare) / 2f, data.ArmShare, -point.z / SlimBy);
                    return point;
            }
        }

        // Each tread is as wide as its rail, the flange stands close beside it, and the rim grows outside the hub.
        private static Vector3 Flanged(Vector3 point, BogieData data)
        {
            float round = new Vector2(point.y, point.z).magnitude;
            float grown = 1f + (data.WheelRadius - data.Shape.TreadRadius) * Mathf.Clamp01((round - HubTo) / (RimFrom - HubTo)) / Mathf.Max(round, 1e-4f);
            return new Vector3(point.x + Mathf.Sign(point.x) * (Mathf.Abs(point.x) > WheelMiddle ? data.RailOut - BogieData.ModelRailOut : data.RailIn - BogieData.ModelRailIn), point.y * grown, point.z * grown);
        }

        private const float EyeFrom = -0.2f, ShortestAxle = -0.095f;

        // The arm stays beside the plate on the hull, and its axle reaches out to the wheel. The axle's eye moves for a longer arm.
        private static Vector3[] StretchTorsion(string source, BogieData data)
        {
            Vector3[] points = Assets.Model(source).vertices;
            bool arm = source == "torsion_arm";
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].x < -data.Shape.MountFrom) points[i].x -= data.Mount - data.Shape.Mount;
                else points[i].x = Mathf.Max(points[i].x + data.Offset / data.Size, ShortestAxle - data.Mount + data.Shape.Mount);
                if (arm && points[i].z < EyeFrom) points[i].z -= data.Lengthened;
            }
            return points;
        }

        private const float AxleFrom = -0.0675f, HalfFrom = 0.030f, BoltsAbove = 0.14f, BoltsWithin = -0.14f, ClampTop = 0.07f;

        // Between the light and the heavy model by Load. The hull's side of the bracket reaches to the mount, all but the axles moves in for a wider wheel,
        // the bracket's halves move apart, and the clamp is as high as its leaves.
        private static Vector3[] StretchLeaf(string source, BogieData data)
        {
            Vector3[] points = Assets.Model(source).vertices, heavy = Assets.Model(source + "_heavy").vertices;
            bool arm = source.StartsWith("leaf_arm"), bracket = source == "leaf_bracket", clamp = source == "leaf_clamp";
            float higher = BogieSpring.Height(data.Leaves, data.Load) - BogieSpring.Height(BogieSpring.StandardLeaves, data.Load);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 light = points[i], point = Vector3.Lerp(light, heavy[i], data.Load);
                if (bracket)
                {
                    bool hull = light.x < -data.Shape.MountFrom || (light.y > BoltsAbove && light.x < BoltsWithin);
                    point.x -= hull ? data.Mount - data.Shape.Mount : data.Widened;
                    if (Mathf.Abs(light.z) > HalfFrom) point.z += Mathf.Sign(light.z) * data.Spread;
                }
                else if (!arm || light.x < AxleFrom) point.x -= data.Widened;
                if (clamp && light.y > ClampTop) point.y += higher;
                points[i] = point;
            }
            return points;
        }

        private static Vector3[] Normals(string source, BogieData data)
        {
            Vector3[] normals = Assets.Model(source).normals, heavy = Assets.Model(source + "_heavy").normals;
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.Lerp(normals[i], heavy[i], data.Load).normalized;
            return normals;
        }

        // Kept per size, for parts being loaded; the game gives each part its own copy.
        private static Mesh Model(string source, BogieData data)
        {
            var key = (data.Shape.Flanged ? source + data.WheelRadius + "/" + data.RailIn + "/" + data.RailOut : source, data.Widened, data.Lengthened, source.EndsWith("_bracket") || data.Shape.Torsion ? data.Mount + 100f * data.Offset / data.Size : 0f, data.Load, data.Spread, data.Leaves);
            if (models.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            mesh = Object.Instantiate(Assets.Model(source));
            mesh.name = source;
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.vertices = Stretch(source, data);
            if (data.Shape.Leaf) mesh.normals = Normals(source, data);
            mesh.RecalculateBounds();
            return models[key] = mesh;
        }

        private static Transform Child(Transform parent, string name)
        {
            GameObject child = new GameObject(name) { layer = 21 };     // the game's layer for craft parts
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        // The bracket, simplified, from the hull to its outer face.
        private static Mesh Outline(BogieData data)
        {
            Vector2[] inner = data.Shape.Side, outer = data.Shape.Outer;
            int n = inner.Length;
            Vector3[] points = new Vector3[n * 2];
            List<int> triangles = new List<int>();
            for (int i = 0; i < n; i++)
            {
                points[i] = new Vector3(-data.Mount, inner[i].y, (inner[i].x + Mathf.Sign(inner[i].x) * data.Spread) * data.Facing);
                points[i + n] = new Vector3(data.Shape.OuterFace + (data.Shape.Torsion ? data.Shape.Mount - data.Mount : data.Shape.Leaf ? -data.Widened : data.Widened) + data.CheekShift, outer[i].y, (outer[i].x + Mathf.Sign(outer[i].x) * data.Spread) * data.Facing);
                int next = (i + 1) % n;
                triangles.AddRange(new[] { i, i + n, next, next, i + n, next + n });
                if (i > 0 && i < n - 1) triangles.AddRange(new[] { 0, i, i + 1, n, n + i + 1, n + i });
            }
            Mesh outline = new Mesh { name = "BogieCollider", vertices = points };
            outline.SetTriangles(triangles, 0);
            return outline;
        }
    }
}
