using UnityEngine;

namespace Tracks
{
    // How a bogie's arms move with its wheels, and how a VVSS bogie's levers and spring seat follow: each arm turns about its gudgeon,
    // lifts the lever lying on it, and the lever lifts its end of the seat. Metres at 100% size. Same measures as tools/scripts/vvss.py.
    internal static class BogieMotion
    {
        private const float Gudgeon = 0.065f, Droop = 35f;      // the VVSS bogie's
        public const float PinHeight = 0.075f;                  // the line both levers turn about
        public const float SeatHeight = 0.115f, SeatFoot = 0.085f;
        public const float SpringPlace = 0.073f, SpringTop = 0.325f, SpringFoot = 0.137f;
        public const float StandardGap = 0.21f;

        private const float Rest = -25f, Plate = 0.060f, PlateFrom = -0.040f, PlateTo = 0.032f, PlateMiddle = 0.235f;
        private const float LeverTop = 0.100f, FootWidth = 0.022f, FootDepth = 0.015f;
        private const float Lowest = -10f, Step = 1f;

        private static Vector2[] table;                         // lever turn (radians) and rise of the seat's foot, by arm slope

        // The leaf spring bogie's: the clamp's pin, the longest leaf's middle in the clamp, half its length, how far its ends hang below its middle with no load, and the slope at which the arms' pads lie level.
        public const float ClampPin = 0.050f, LeafMiddle = 0.098f, LeafHalf = 0.370f;
        private const float Camber = 0.110f, PadLevel = 20f, Eye = 0.014f;

        // Of the longest leaf, from its middle to an end that lies this far out and below.
        private static float Arc(float span, float drop)
        {
            float k = 2f * Mathf.Abs(drop) / span;
            if (k < 1e-3f) return span * (1f + k * k / 6f);
            float root = Mathf.Sqrt(1f + k * k);
            return span * (root / 2f + Mathf.Log(k + root) / (2f * k));
        }

        private static float Span(float half, float drop)
        {
            float span = half;
            for (int i = 0; i < 5; i++) span += half - Arc(span, drop);
            return span;
        }

        private static Vector2 Turn(Vector2 point, float degrees)
        {
            float c = Cos(degrees), s = Sin(degrees);
            return new Vector2(point.x * c - point.y * s, point.x * s + point.y * c);
        }

        // Where the leaf spring's end is with its arm at this slope: x out from the middle of the bogie, y up. The end's eye lies on the arm's pad and slides along it.
        public static Vector2 SpringEnd(float load, float spread, float slope)
        {
            float eye = Eye * BogieSpring.Thickness(load), gudgeon = BogieShape.LeafSpring.Gudgeon, droop = BogieShape.LeafSpring.Droop;
            Vector2 pad = Turn(new Vector2(Span(LeafHalf, Camber) - gudgeon, LeafMiddle - Camber - eye), droop - slope);
            float tilt = PadLevel - slope, k = Sin(tilt) / Cos(tilt), x = pad.x + gudgeon + spread, y = 0f;
            for (int i = 0; i < 6; i++)
            {
                y = pad.y + k * (x - spread - gudgeon - pad.x) + eye / Cos(tilt);
                x = Span(LeafHalf + spread, LeafMiddle - y);
            }
            return new Vector2(x, y);
        }

        // What the leaf spring moves from the front wheel to the rear one, N, so that both carry the same. It can't take more than a wheel has.
        public static float Shared(float front, float rear)
        {
            float least = Mathf.Min(front, rear);
            return Mathf.Clamp((front - rear) / 2f, -least, least);
        }

        // The game's springs hold four times the weight on a wheel when fully squeezed. These hold less, so the wheels rest near the middle of their travel and follow the ground both ways.
        public const float Softness = 0.6f;
        private const float Damped = 0.25f, FastShare = 0.6f;       // of what would stop all bouncing; the part of its rate that the game's damper has at speed

        // What the game's damper needs for that, by the weight on the wheel (N), the spring's most (N) and its length (m). The game's own rate is too weak for heavy tanks.
        public static float DamperRate(float weight, float springForce, float springLength)
        {
            if (weight <= 0f || springForce <= 0f || springLength <= 0f) return 0f;
            return Damped / FastShare * 2f * Mathf.Sqrt(springForce / springLength * weight / 9.81f);
        }

        private static float Sin(float degrees) { return Mathf.Sin(degrees * Mathf.Deg2Rad); }
        private static float Cos(float degrees) { return Mathf.Cos(degrees * Mathf.Deg2Rad); }

        public static float Travel(BogieShape shape, float arm) { return arm * (Sin(shape.Droop) - Sin(shape.Up)); }

        // Degrees below level, for a wheel whose spring has this length left.
        public static float Slope(BogieShape shape, float arm, float springLength) { return Mathf.Asin(Mathf.Clamp(Sin(shape.Up) + springLength / arm, Sin(shape.Up), Sin(shape.Droop))) * Mathf.Rad2Deg; }

        // The axle, from the middle of the bogie: x ahead (of the front wheel), y up.
        public static Vector2 Axle(BogieShape shape, float arm, float slope) { return new Vector2(shape.Gudgeon + arm * Cos(slope), -arm * Sin(slope)); }

        // How far the lever has turned up from its place at rest (degrees), and how far it has lifted the seat's foot.
        public static float Lever(float slope, out float rise)
        {
            if (table == null)
            {
                table = new Vector2[Mathf.RoundToInt((Droop + 5f - Lowest) / Step) + 1];
                for (int i = 0; i < table.Length; i++) table[i] = Follow(Lowest + i * Step);
            }
            float at = Mathf.Clamp((slope - Lowest) / Step, 0f, table.Length - 1.001f);
            Vector2 found = Vector2.Lerp(table[(int)at], table[(int)at + 1], at - (int)at);
            rise = found.y;
            return found.x * Mathf.Rad2Deg;
        }

        private static Vector2 Turned(Vector2 point, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians), y = point.y - PinHeight;
            return new Vector2(point.x * c - y * s, PinHeight + point.x * s + y * c);
        }

        // The turn at which the lever's plate just lies on the arm's.
        private static Vector2 Follow(float slope)
        {
            Vector2 along = new Vector2(Cos(Rest), Sin(Rest)), out_ = new Vector2(-along.y, along.x), gudgeon = new Vector2(Gudgeon, 0f), up = new Vector2(Sin(slope), Cos(slope));
            Vector2 plate = gudgeon + out_ * Plate;
            plate += along * ((PlateMiddle - plate.x) / along.x);
            float low = -0.6f, high = 0.8f;
            for (int i = 0; i < 40; i++)
            {
                float turn = (low + high) / 2f;
                float room = Mathf.Min(Vector2.Dot(Turned(plate + along * PlateFrom, turn) - gudgeon, up), Vector2.Dot(Turned(plate + along * PlateTo, turn) - gudgeon, up)) - Plate;
                if (room < 0f) low = turn; else high = turn;
            }
            Vector2 floor = Turned(new Vector2(SeatFoot, LeverTop), high);
            float slant = Mathf.Tan(high), foot = Mathf.Sqrt(FootWidth * slant * FootWidth * slant + FootDepth * FootDepth) - FootDepth;
            return new Vector2(high, floor.y + slant * (SeatFoot - floor.x) + foot - LeverTop);
        }
    }
}
