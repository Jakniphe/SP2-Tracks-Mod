using System;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Design;
using Assets.Scripts.Design.UI;
using Assets.Scripts.Design.UI.PartProperties;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // The Track Sprocket part type: its definition, its object and its place in the designer's part list.
    // Part axes: the axle is X, the outer face looks to +X, forward is Z.
    internal static class SprocketPart
    {
        public const string PartTypeId = "Tracks-Sprocket-1";
        public const string Name = "Track Sprocket";
        public const string Icon = "TrackSprocket";
        public const string SpinningName = "SprocketModel";
        public const string EngineName = "PowertrainInput";
        internal const string ColliderName = "Collider";

        public const float StandardMass = 157.7f;      // kg, as in the part type; other sizes add their difference

        public const int MountPoint = 0, EnginePoint = 1;

        public static bool Is(PartType type) { return type != null && type.PartTypeId == PartTypeId; }

        public static XElement PartTypeXml()
        {
            return XElement.Parse(
                "<PartType id='" + PartTypeId + "' name='" + Name + "' mass='157.7' sharesRigidBody='true' damageDisconnect='true' " +
                "defaultMaterials='6,4,4,6,4,4' combineMeshes='false' underwaterDragScalar='1' mirrorRotationOffset='0,180,0' " +
                "explodeForce='120' disconnectForce='100' performanceCost='23.8'>" +
                "<Modifiers>" +
                "<InputController name='Brake' propertyEditorDesc='Brake' defaultInput='Brake' defaultMin='-1' defaultMax='1' defaultActivationGroup='0' zeroOnDeactivate='true' />" +
                // Saved inputs are matched by order: new ones go last.
                "<InputController name='Turn' propertyEditorDesc='Turn' defaultInput='Roll' defaultMin='-1' defaultMax='1' defaultActivationGroup='0' zeroOnDeactivate='true' />" +
                "</Modifiers>" +
                "<AttachPoints>" +
                // Mount
                "<AttachPoint position='-0.2115,0,0' normal='-1,0,0' adaptiveIgnore='true' seekType='Normal' receiveType='Normal' mirrorId='0' display='true' />" +
                // Engine
                "<AttachPoint position='0.128,0,0' normal='-1,0,0' adaptiveIgnore='true' seekType='PowertrainOutput' receiveType='PowertrainInput' mirrorId='1' display='true' />" +
                "</AttachPoints></PartType>");
        }

        public static DesignerPart ListEntry()
        {
            return new DesignerPart
            {
                Name = Name,
                Icon = Icon,
                Category = "Wheels",
                Header = "Tracks",
                Description = "A tank's drive sprocket. Mount it by its inner end, pick a transmission, gearbox or engine as its Magic Engine or run a drive shaft to the point on its hub, then use Edit Track to pick the wheels its track runs round. (Tracks mod: a craft with this part needs the mod to open.)",
                Mass = StandardMass,
                StudioScale = 1f,
                AssemblyElement = new XElement("Assembly", new XElement("Parts", new XElement("Part",
                    new XAttribute("id", "1"), new XAttribute("partType", PartTypeId),
                    new XAttribute("position", "0,0,0"), new XAttribute("rotation", "0,0,0")))),
            };
        }

        // The part's object: a fixed collider and engine point, and the model that turns.
        public static GameObject Build(Transform parent, PartData part, TrackSize size)
        {
            GameObject root = new GameObject(Name);
            root.transform.SetParent(parent, false);

            GameObject model = Child(root, SpinningName);
            model.AddComponent<MeshFilter>().sharedMesh = Model(size);
            // One material per paint slot; the game puts the craft's own paint material in each.
            MeshRenderer renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new Material[3];

            GameObject body = Child(root, ColliderName);
            MeshCollider collider = body.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = Cylinder();   // sized by its transform
            PartColliderScript.AddAsPrimary(body);

            // The game draws the drive shaft to this point.
            GameObject engine = Child(root, EngineName);
            engine.transform.localRotation = Quaternion.LookRotation(Vector3.left);
            Fit(root.transform, part, size);
            return root;
        }

        // Puts the collider and the two connection points where this size has them.
        private static void Fit(Transform root, PartData part, TrackSize size)
        {
            root.Find(ColliderName).localScale = new Vector3(size.RingHalfWidth, size.TipRadius, size.TipRadius);
            root.Find(EngineName).localPosition = new Vector3(size.EngineX, 0f, 0f);
            part.AttachPoints[MountPoint].Position = new Vector3(size.MountX, 0f, 0f);
            part.AttachPoints[EnginePoint].Position = new Vector3(size.EngineX, 0f, 0f);
        }

        // In flight the track lies round the teeth, so the ground meets that, and slides along it.
        public static void CoverWithTrack(Transform root, TrackSize size)
        {
            Transform body = root.Find(ColliderName);
            if (body == null) return;
            float outer = size.PinRadius + size.Thickness - size.WheelSide;
            body.localScale = new Vector3(size.HalfWidth, outer, outer);
            MeshCollider collider = body.GetComponent<MeshCollider>();
            if (collider != null) collider.material = new PhysicsMaterial("Track") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
        }

        // Changes a sprocket already in the designer.
        public static void Resize(PartScript part, TrackSize size)
        {
            Fit(part.transform, part.Part, size);
            for (int i = 0; i < part.AttachPointScripts.Count; i++) part.AttachPointScripts[i].transform.localPosition = part.Part.AttachPoints[i].Position;

            Transform model = part.transform.Find(SpinningName);
            PartMaterialScript paint = part.PartMaterialScript;
            PartMaterialScript.RendererMaterialMap map = paint.RendererMaps.Find(m => m.Renderer != null && m.Renderer.transform == model);
            if (map == null) return;
            Mesh mesh = map.Mesh, source = Assets.Model(size.SprocketModel);   // the part's own copy
            Vector3[] points = size.SizeSprocket(source.vertices);
            bool rebuilt = mesh.vertexCount != points.Length || !mesh.name.Contains(source.name);
            Vector3[] normals = size.SizeSprocketNormals(source.normals);
            if (rebuilt) Copy(source, mesh, points, normals);
            else
            {
                mesh.vertices = points;
                mesh.normals = normals;
            }
            mesh.RecalculateBounds();
            if (rebuilt) paint.InitializeMaterial(map);                        // paint is stored in the mesh
            paint.OnMeshChanged();
        }

        private static void Copy(Mesh source, Mesh mesh, Vector3[] points, Vector3[] normals)
        {
            mesh.Clear();
            mesh.name = source.name;
            mesh.indexFormat = source.indexFormat;
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = new Vector2[points.Length];
            mesh.subMeshCount = source.subMeshCount;
            for (int i = 0; i < source.subMeshCount; i++) mesh.SetTriangles(source.GetTriangles(i), i);
        }

        private static readonly Dictionary<TrackSize, Mesh> models = new Dictionary<TrackSize, Mesh>();

        // Kept per size, for parts being loaded; the game gives each part its own copy.
        private static Mesh Model(TrackSize size)
        {
            if (models.TryGetValue(size, out Mesh mesh) && mesh != null) return mesh;
            Mesh source = Assets.Model(size.SprocketModel);
            mesh = new Mesh { name = source.name, hideFlags = HideFlags.HideAndDontSave };
            Copy(source, mesh, size.SizeSprocket(source.vertices), size.SizeSprocketNormals(source.normals));
            mesh.RecalculateBounds();
            return models[size] = mesh;
        }

        private static GameObject Child(GameObject root, string name)
        {
            GameObject child = new GameObject(name) { layer = 21 };   // the game's layer for craft parts
            child.transform.SetParent(root.transform, false);
            return child;
        }

        private static Mesh cylinder;

        // Radius 1, from X -1 to 1.
        private static Mesh Cylinder()
        {
            if (cylinder != null) return cylinder;
            const int sides = 26;
            Vector3[] points = new Vector3[sides * 2];
            List<int> triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                float y = Mathf.Cos(angle), z = Mathf.Sin(angle);
                points[i] = new Vector3(-1f, y, z);
                points[i + sides] = new Vector3(1f, y, z);
                int next = (i + 1) % sides;
                triangles.AddRange(new[] { i, next, i + sides, next, next + sides, i + sides });
                if (i > 0 && i < sides - 1) triangles.AddRange(new[] { 0, i + 1, i, sides, sides + i, sides + i + 1 });
            }
            cylinder = new Mesh { name = "SprocketCollider", hideFlags = HideFlags.HideAndDontSave, vertices = points };
            cylinder.SetTriangles(triangles, 0);
            return cylinder;
        }
    }

    [HarmonyPatch(typeof(PartTypeList), "LoadXml")]
    internal static class PartTypePatch
    {
        private static void Postfix(PartTypeList __instance, string xml)
        {
            try
            {
                __instance.LoadModPart(SprocketPart.PartTypeXml(), null);
                foreach (BogieShape shape in BogieShape.All) __instance.LoadModPart(BogiePart.PartTypeXml(shape), null);
                XElement transmission = TransmissionPart.PartTypeXml(xml);
                if (transmission != null) __instance.LoadModPart(transmission, null);
                else TracksPlugin.Log.LogError("The game's transmission wasn't found, so there is no " + TransmissionPart.Name);
                TracksPlugin.Log.LogInfo(SprocketPart.Name + " and " + BogieShape.All.Length + " bogies added to the game's part types");
            }
            catch (Exception e) { TracksPlugin.Log.LogError("Couldn't add the part type: " + e); }
        }
    }

    // The designer makes a settings panel for each type in this list.
    [HarmonyPatch(typeof(PartTypeList), nameof(PartTypeList.GetDistinctModModifierTypes))]
    internal static class SettingsPanelPatch
    {
        private static void Postfix(List<Type> __result)
        {
            foreach (Type ours in new[] { typeof(SprocketData), typeof(BogieData), typeof(TransmissionData), typeof(FlangedWheelData) })
                if (!__result.Contains(ours)) __result.Add(ours);
        }
    }

    // The sections of the sprocket and the transmission go above the first input section (Brake).
    [HarmonyPatch(typeof(PartPropertiesPanelScript), nameof(PartPropertiesPanelScript.InitializeDesignerPanel))]
    internal static class PanelOrderPatch
    {
        private static void Postfix(List<GenericPartPropertiesScript> ____partProperties)
        {
            foreach (Type type in new[] { typeof(SprocketData), typeof(TransmissionData) })
            {
                int ours = ____partProperties.FindIndex(p => p.ModifierType == type);
                int input = ____partProperties.FindIndex(p => p.ModifierType == typeof(InputControllerData));
                if (input < 0 || ours < input) continue;
                GenericPartPropertiesScript section = ____partProperties[ours];
                section.transform.SetSiblingIndex(____partProperties[input].transform.GetSiblingIndex());
                ____partProperties.RemoveAt(ours);
                ____partProperties.Insert(input, section);
            }
        }
    }

    // Our settings and script join the ones the part type names.
    [HarmonyPatch(typeof(PartType), nameof(PartType.CreateModifiers))]
    internal static class ModifiersPatch
    {
        private static void Postfix(PartType __instance, PartData part, XElement partElement, int aircraftXmlVersion, List<PartModifierData> modifiers)
        {
            BogieShape bogie = BogiePart.ShapeOf(__instance);
            PartModifierData data = SprocketPart.Is(__instance) ? new SprocketData { Part = part } : bogie != null ? new BogieData(bogie) { Part = part } :
                TransmissionPart.Is(__instance) ? new TransmissionData { Part = part } : FlangedPart.Wants(__instance, partElement) ? new FlangedWheelData { Part = part } : (PartModifierData)null;
            if (data == null) return;
            modifiers.Add(data);
            XElement state = partElement.Element(data.StateElementName);
            if (state != null) data.RestoreFromState(state, aircraftXmlVersion);
            (data as TransmissionData)?.Lead(modifiers);
        }
    }

    // The game makes a part from a prefab in its files; ours is built here.
    [HarmonyPatch(typeof(PartData), "CreateGameObject", typeof(GameObject), typeof(AircraftScript), typeof(PartData.PartCreationInfo))]
    internal static class ObjectPatch
    {
        private static void Prefix(PartData __instance, ref GameObject instantiatedPrefab, AircraftScript aircraftScript)
        {
            if (instantiatedPrefab != null) return;
            if (BogiePart.ShapeOf(__instance.PartType) != null) instantiatedPrefab = BogieModel.Build(aircraftScript.Children, __instance, __instance.GetModifier<BogieData>());
            else if (SprocketPart.Is(__instance.PartType))
                instantiatedPrefab = SprocketPart.Build(aircraftScript.Children, __instance, __instance.GetModifier<SprocketData>().Size);
        }
    }

    // After the last wheel: the next entry (Double Wishbone) names its own header.
    [HarmonyPatch(typeof(DesignerPartList), "Load")]
    internal static class PartListPatch
    {
        private static void Postfix(DesignerPartList __instance)
        {
            try
            {
                int after = -1, transmission = -1;
                for (int i = 0; i < __instance.Parts.Count; i++)
                {
                    if (__instance.Parts[i].Name == SprocketPart.Name) return;
                    if (__instance.Parts[i].Name == "Offroad Wheel") after = i;
                    if (__instance.Parts[i].Name == "Transmission") transmission = i;
                }
                DesignerPart below = transmission >= 0 ? __instance.Parts[transmission] : null;
                __instance.Parts.InsertRange(after >= 0 ? after + 1 : __instance.Parts.Count, new[] { SprocketPart.ListEntry() }.Concat(BogieShape.All.Select(BogiePart.ListEntry)).Append(FlangedPart.ListEntry()));
                __instance.Parts.Insert(below != null ? __instance.Parts.IndexOf(below) + 1 : __instance.Parts.Count, TransmissionPart.ListEntry());
            }
            catch (Exception e) { TracksPlugin.Log.LogError("Couldn't add to the part list: " + e); }
        }
    }

    [HarmonyPatch(typeof(PartButtonScript), nameof(PartButtonScript.Initialize), typeof(PartListPanelScript), typeof(string), typeof(DesignerPart), typeof(string), typeof(Texture2D))]
    internal static class PicturePatch
    {
        private static void Prefix(DesignerPart part, ref Texture2D texture)
        {
            if (part == null || (part.Icon != SprocketPart.Icon && part.Icon != FlangedPart.Icon && Array.TrueForAll(BogieShape.All, s => s.Icon != part.Icon))) return;
            try { texture = Assets.Picture(part.Icon); }
            catch (Exception e) { TracksPlugin.Log.LogError("Couldn't load the part's picture: " + e); }
        }
    }
}
