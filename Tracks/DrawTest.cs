using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tracks
{
    // Ctrl+Shift+T in flight measures what the tracks cost: hides and shows them in turn for 12 seconds and logs the frame times.
    internal sealed class DrawTest : MonoBehaviour
    {
        private const float Turn = 2f, Settle = 0.4f;   // s
        private const int Turns = 6;

        public static bool Hidden { get; private set; }
        public static readonly Stopwatch Working = new Stopwatch();     // the track's own work each frame

        private float started = -1f;
        private readonly double[] time = new double[2];
        private readonly int[] frames = new int[2];
        private double work;

        private void Update()
        {
            Cost.Frame();
            Keyboard keys = Keyboard.current;
            if (started < 0f)
            {
                Working.Reset();
                if (keys == null || !keys.ctrlKey.isPressed || !keys.shiftKey.isPressed || !keys.tKey.wasPressedThisFrame) return;
                started = Time.unscaledTime;
                time[0] = time[1] = work = 0;
                frames[0] = frames[1] = 0;
                TracksPlugin.Log.LogInfo("Measuring the tracks for " + Turn * Turns + " s");
                return;
            }
            float since = Time.unscaledTime - started;
            int turn = (int)(since / Turn);
            if (since - turn * Turn > Settle && turn < Turns)
            {
                int which = Hidden ? 1 : 0;
                time[which] += Time.unscaledDeltaTime;
                frames[which]++;
                if (!Hidden) work += Working.Elapsed.TotalSeconds;
            }
            Working.Reset();
            Hidden = turn < Turns && turn % 2 == 1;
            if (turn < Turns) return;
            started = -1f;
            double shown = 1000 * time[0] / Mathf.Max(1, frames[0]), hidden = 1000 * time[1] / Mathf.Max(1, frames[1]);
            TracksPlugin.Log.LogInfo("Frames take " + shown.ToString("0.0") + " ms with tracks and " + hidden.ToString("0.0") + " ms without; placing the links takes " +
                (1000 * work / Mathf.Max(1, frames[0])).ToString("0.00") + " ms of that. Vertical sync " + QualitySettings.vSyncCount + ", frame limit " + Application.targetFrameRate);
        }
    }

    // Destroys a mesh together with the object that draws it.
    internal sealed class MeshOwner : MonoBehaviour
    {
        public Mesh Mesh;

        private void OnDestroy() { Destroy(Mesh); }
    }
}
