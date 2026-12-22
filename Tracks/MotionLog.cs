using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Tracks
{
    // Writes how a track moves to the log around every change of game speed: the two seconds before it and the six after.
    internal sealed class MotionLog
    {
        private const float Window = 2f;            // real seconds
        private const int WindowsAfterChange = 3;

        private struct Range
        {
            public float Low, High;
            private bool any;

            public void Add(float value)
            {
                Low = any ? Mathf.Min(Low, value) : value;
                High = any ? Mathf.Max(High, value) : value;
                any = true;
            }

            public string Text(float scale, string format)
            {
                return (Low * scale).ToString(format, CultureInfo.InvariantCulture) + ".." + (High * scale).ToString(format, CultureInfo.InvariantCulture);
            }
        }

        private sealed class WheelRecord
        {
            public Range Spring, Load, Pull;
            public int Lifts;
            public bool Touched;
        }

        private readonly int id;
        private WheelRecord[] wheels;
        private Range belt, speed, rise, turn, pitch, link;
        private int steps, frames, left;
        private float started, gameSpeed = -1f;
        private Vector2 lastPin;
        private string last;

        public MotionLog(int id) { this.id = id; }

        // Every physics step, of the hull.
        public void Step(float beltSpeed, Rigidbody body, Transform axle, int count)
        {
            if (gameSpeed != Time.timeScale || wheels == null || wheels.Length != count)
            {
                if (gameSpeed > 0f && gameSpeed != Time.timeScale)
                {
                    if (last != null) TracksPlugin.Log.LogInfo("Before the change of game speed: " + last);
                    left = WindowsAfterChange;
                }
                gameSpeed = Time.timeScale;
                Restart(count);
            }
            else if (Time.unscaledTime - started >= Window)
            {
                last = Describe();
                if (left > 0) { left--; TracksPlugin.Log.LogInfo(last); }
                Restart(count);
            }
            steps++;
            belt.Add(beltSpeed);
            if (body == null) return;
            Vector3 velocity = body.linearVelocity, turning = body.angularVelocity;
            speed.Add(new Vector2(velocity.x, velocity.z).magnitude);
            rise.Add(velocity.y);
            turn.Add(turning.y);
            pitch.Add(Vector3.Dot(turning, axle.right));
        }

        public void Wheel(int i, bool touching, float spring, float load, float pull)
        {
            if (wheels == null || i >= wheels.Length) return;
            WheelRecord record = wheels[i];
            if (record.Touched && !touching) record.Lifts++;
            record.Touched = touching;
            record.Spring.Add(spring);
            record.Load.Add(load);
            record.Pull.Add(pull);
        }

        // Every drawn frame: how far a link halfway round has moved since the last one.
        public void Frame(List<Vector2> pins, int shoes)
        {
            // Pins change places in the list with every tooth, so the link is found by where it was.
            int nearest = shoes / 2 * 2;
            for (int i = 0; frames > 0 && i < shoes * 2; i += 2) if ((pins[i] - lastPin).sqrMagnitude < (pins[nearest] - lastPin).sqrMagnitude) nearest = i;
            if (frames++ > 0) link.Add((pins[nearest] - lastPin).magnitude);
            lastPin = pins[nearest];
        }

        private void Restart(int count)
        {
            started = Time.unscaledTime;
            steps = frames = 0;
            belt = speed = rise = turn = pitch = link = default;
            WheelRecord[] old = wheels;
            wheels = new WheelRecord[count];
            for (int i = 0; i < count; i++) wheels[i] = new WheelRecord { Touched = old != null && i < old.Length && old[i].Touched };
        }

        private string Describe()
        {
            StringBuilder text = new StringBuilder();
            text.Append("Track #").Append(id).Append(" at game speed ").Append(gameSpeed.ToString("0.###", CultureInfo.InvariantCulture));
            text.Append(": ").Append(steps).Append(" steps of ").Append((Time.fixedDeltaTime * 1000f).ToString("0.##", CultureInfo.InvariantCulture)).Append(" ms, ").Append(frames).Append(" frames");
            text.Append("; belt ").Append(belt.Text(1000f, "0.0")).Append(" mm/s, tank ").Append(speed.Text(1000f, "0.0")).Append(" mm/s, up ").Append(rise.Text(1000f, "0.0"));
            text.Append(" mm/s, turning ").Append(turn.Text(57.3f, "0.00")).Append(" deg/s, pitching ").Append(pitch.Text(57.3f, "0.00")).Append(" deg/s, link ").Append(link.Text(1000f, "0.0")).Append(" mm a frame");
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelRecord record = wheels[i];
                text.Append("\n    wheel ").Append(i + 1).Append(": spring ").Append(record.Spring.Text(1000f, "0.0")).Append(" mm, load ").Append(record.Load.Text(1f, "0"));
                text.Append(" N, pull ").Append(record.Pull.Text(1f, "0")).Append(" N, lifted ").Append(record.Lifts).Append(" times");
            }
            return text.ToString();
        }
    }
}
