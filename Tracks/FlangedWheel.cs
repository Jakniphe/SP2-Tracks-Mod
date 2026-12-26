using System;
using System.Reflection;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers.Car;
using Assets.Scripts.Craft.Parts.Modifiers.Wheel;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // The Churchill bogie's wheels. A stock wheel as wide as the pair does the rolling, springing and braking, and isn't seen; the bogie's own model shows the flanged wheels.
    internal static class FlangedWheel
    {
        private const float RadiusPart = 0.25f, WidthPart = 0.2f;       // of the game's Tire Diameter and Width settings
        private const float Hidden = 1e-4f;
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly FieldInfo SizeField = typeof(BaseWheelData).GetField("_size", Own), WidthField = typeof(BaseWheelData).GetField("_width", Own);
        private static readonly FieldInfo DualsField = typeof(JWheelData).GetField("_duals", Own);
        private static readonly FieldInfo Shape = typeof(JWheelScript).GetField("_wheelScaleRoot", Own), Caliper = typeof(JWheelScript).GetField("_brakeCaliper", Own);

        // The settings of the stock wheel.
        public static float Size(BogieData bogie) { return bogie.RollRadius * bogie.Size / RadiusPart; }
        public static float Width(BogieData bogie) { return (bogie.RailOut + 0.003f) * 2f * bogie.Size / (Size(bogie) * WidthPart); }

        public static void Fit(JWheelScript wheel, BogieData bogie)
        {
            JWheelData data = wheel.Wheel;
            float size = Size(bogie), width = Width(bogie);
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
            if (wheel == null) return;
            foreach (FieldInfo field in new[] { Shape, Caliper })
                if (field.GetValue(wheel) is Transform piece && piece != null && piece.localScale.y > Hidden * 2f) piece.localScale = Vector3.one * Hidden;
        }

        public static void Restore(JWheelScript wheel) { if (wheel.Wheel != null) Rebuild(wheel); }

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

    // Wheels on the bogies get dampers for the weight they carry. The game also rates a wheel by its own weight; the flanged wheels' weight is the bogie's, so theirs would be far too low for a tank.
    [HarmonyPatch(typeof(BaseWheelScript), "UpdateWheelColliderSettings")]
    internal static class RatingPatch
    {
        private static void Postfix(BaseWheelScript __instance)
        {
            BogieData bogie = __instance is JWheelScript ? BogieData.Under(__instance.PartScript.Part) : null;
            if (bogie == null || __instance.WheelCollider == null || __instance.WheelCollider.SpringMaxLength <= 0f) return;
            __instance.WheelCollider.SpringMaxForce *= TankWeight.Correct(__instance);
            bogie.Part.PartScript.GetModifier<BogieScript>()?.Fitted(__instance);
            float weight = TankWeight.AtRest(__instance);
            if (bogie.Shape.Flanged) __instance.WheelCollider.MaxLoad = 2f * weight;
            __instance.WheelCollider.DamperBumpRate = __instance.WheelCollider.DamperReboundRate = bogie.Damper * BogieMotion.DamperRate(weight, __instance.WheelCollider.SpringMaxForce, __instance.WheelCollider.SpringMaxLength);
        }
    }
}
