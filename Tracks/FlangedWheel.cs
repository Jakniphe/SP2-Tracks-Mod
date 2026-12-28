using System;
using System.Reflection;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // The stock wheel under flanged wheels: as wide as the pair, it does the rolling, springing and braking, and isn't seen.
    internal static class FlangedWheel
    {
        internal const float RadiusPart = 0.25f, WidthPart = 0.2f;       // of the game's Tire Diameter and Width settings
        private const float Hidden = 1e-4f;
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly FieldInfo SizeField = typeof(BaseWheelData).GetField("_size", Own), WidthField = typeof(BaseWheelData).GetField("_width", Own);
        private static readonly FieldInfo DualsField = typeof(JWheelData).GetField("_duals", Own);
        private static readonly FieldInfo Rim = typeof(JWheelScript).GetField("_rimAssembly", Own), Caliper = typeof(JWheelScript).GetField("_brakeCaliper", Own), Tyre = typeof(JWheelScript).GetField("_tireRenderer", Own), RimMesh = typeof(JWheelScript).GetField("_rimRenderer", Own);

        // The settings of the stock wheel.
        public static float Size(BogieData bogie) { return bogie.RollRadius * bogie.Size / RadiusPart; }
        public static float Width(BogieData bogie) { return (bogie.RailOut + 0.003f) * 2f * bogie.Size / (Size(bogie) * WidthPart); }

        public static void Fit(JWheelScript wheel, BogieData bogie) { Set(wheel, Size(bogie), Width(bogie)); }

        // Radius and width in metres.
        public static void Fit(JWheelScript wheel, float radius, float width) { Set(wheel, radius / RadiusPart, width / (radius / RadiusPart * WidthPart)); }

        private static void Set(JWheelScript wheel, float size, float width)
        {
            JWheelData data = wheel.Wheel;
            PartData part = wheel.PartScript.Part;
            if (Mathf.Abs(data.Size - size) > 1e-4f || Mathf.Abs(data.WidthPercentage - width) > 1e-3f || data.Duals || part.PartScale.HasValue)
            {
                part.PartScale = null;
                wheel.PartScript.transform.localScale = Vector3.one;
                SizeField.SetValue(data, size);
                WidthField.SetValue(data, width);
                DualsField.SetValue(data, false);
                Rebuild(wheel);
                wheel.RaiseSizeOrWidthChanged();
            }
            Hide(wheel);
        }

        public static void Hide(JWheelScript wheel)
        {
            if (wheel == null || Off(Tyre.GetValue(wheel)) && Off(RimMesh.GetValue(wheel))) return;      // a rebuilt wheel has new ones
            Draw(wheel, false);
            foreach (Transform piece in new[] { Meshes(wheel), Caliper.GetValue(wheel) as Transform })
                if (piece != null && piece.localScale.y > Hidden * 2f) piece.localScale = Vector3.one * Hidden;
        }

        public static void Restore(JWheelScript wheel)
        {
            if (wheel.Wheel == null) return;
            Draw(wheel, true);
            Transform meshes = Meshes(wheel);
            if (meshes != null) meshes.localScale = Vector3.one;        // the game sizes the brake from them
            Rebuild(wheel);
        }

        private static bool Off(object renderer) { return renderer is Renderer r && r != null && r.forceRenderingOff; }

        private static void Draw(JWheelScript wheel, bool drawn)
        {
            foreach (Transform piece in new[] { Meshes(wheel), Caliper.GetValue(wheel) as Transform })
                if (piece != null) foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>(true)) renderer.forceRenderingOff = !drawn;
        }

        // The tyre and the rim, without the shape beside them that the mouse takes hold of in the designer.
        private static Transform Meshes(JWheelScript wheel) { return Rim.GetValue(wheel) is Transform rim && rim != null ? rim.parent : null; }

        private static void Rebuild(JWheelScript wheel) { wheel.Wheel.OnGenericDesignerPropertyChanged("_rimOffset", ""); }

        // How much bigger than its settings a wheel is that was scaled in the craft file: x along its axle, y across its tread.
        public static Vector2 Scale(PartData wheel)
        {
            if (wheel == null || !wheel.PartScale.HasValue) return Vector2.one;
            Vector3 scale = wheel.PartScale.Value;
            float round = (Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 2f;
            return round > 0.01f ? new Vector2(Mathf.Abs(scale.x), round) : Vector2.one;
        }

    }

    // Wheels on the bogies get dampers for the weight they carry. The game also rates a wheel by its own weight; that would be far too low for a tank.
    [HarmonyPatch(typeof(BaseWheelScript), "UpdateWheelColliderSettings")]
    internal static class RatingPatch
    {
        private static void Postfix(BaseWheelScript __instance)
        {
            BogieData bogie = __instance is JWheelScript ? BogieData.Under(__instance.PartScript.Part) : null;
            bool flanged = __instance is JWheelScript && FlangedPart.Of(__instance.PartScript.Part) != null;
            if (flanged && bogie == null && __instance.WheelCollider != null) __instance.WheelCollider.MaxLoad = Mathf.Max(__instance.WheelCollider.MaxLoad, 2f * TankWeight.AtRest(__instance));
            if (bogie == null || __instance.WheelCollider == null || __instance.WheelCollider.SpringMaxLength <= 0f) return;
            __instance.WheelCollider.SpringMaxForce *= TankWeight.Correct(__instance);
            bogie.Part.PartScript.GetModifier<BogieScript>()?.Fitted(__instance);
            float weight = TankWeight.AtRest(__instance);
            if (bogie.Shape.Flanged || flanged) __instance.WheelCollider.MaxLoad = 2f * weight;
            __instance.WheelCollider.DamperBumpRate = __instance.WheelCollider.DamperReboundRate = bogie.Damper * BogieMotion.DamperRate(weight, __instance.WheelCollider.SpringMaxForce, __instance.WheelCollider.SpringMaxLength);
        }
    }
}
