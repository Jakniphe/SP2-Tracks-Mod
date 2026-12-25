using System;
using Assets.Scripts.Scenes.MainMenu;
using HarmonyLib;
using UnityEngine;

namespace Tracks
{
    // Stands the craft behind the main menu on its tracks: the game places it by the parts' outlines, which leave the tracks out.
    internal sealed class MenuStand : MonoBehaviour
    {
        private const float GiveUp = 10f;       // s

        private SprocketScript[] sprockets;
        private float waited;

        private void LateUpdate()
        {
            try
            {
                if (sprockets == null) sprockets = GetComponentsInChildren<SprocketScript>();
                waited += Time.deltaTime;
                float lowest = float.PositiveInfinity;
                bool laid = true;
                foreach (SprocketScript sprocket in sprockets)
                {
                    if (sprocket.Data.Wheels.Count == 0) continue;
                    if (sprocket.Lowest(transform.parent, out float height)) lowest = Mathf.Min(lowest, height);
                    else laid = false;
                }
                if (!laid && waited < GiveUp) return;
                if (lowest < 0f)
                {
                    transform.localPosition += Vector3.up * -lowest;
                    TracksPlugin.Log.LogInfo("The craft in the menu stands " + (-lowest * 100f).ToString("0") + " cm higher, on its tracks");
                }
            }
            catch (Exception e) { TracksPlugin.Log.LogWarning("Couldn't stand the menu's craft on its tracks: " + e); }
            Destroy(this);
        }
    }

    [HarmonyPatch(typeof(MainMenuEnvironmentScript), "LoadAircraft")]
    internal static class MenuStandPatch
    {
        private static void Postfix(Transform ____craftContainer)
        {
            if (____craftContainer == null || ____craftContainer.childCount == 0) return;
            GameObject craft = ____craftContainer.GetChild(____craftContainer.childCount - 1).gameObject;
            if (craft.GetComponentInChildren<SprocketScript>() != null && craft.GetComponent<MenuStand>() == null) craft.AddComponent<MenuStand>();
        }
    }
}
