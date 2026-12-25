using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace Tracks
{
    [BepInPlugin("com.jakniphe.tracks", "Tracks", Version)]
    public class TracksPlugin : BaseUnityPlugin
    {
        public const string Version = "0.31.8";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            new Harmony("com.jakniphe.tracks").PatchAll(typeof(TracksPlugin).Assembly);
            gameObject.AddComponent<DrawTest>();
            Log.LogInfo("Tracks " + Version + " loaded");
        }
    }
}
