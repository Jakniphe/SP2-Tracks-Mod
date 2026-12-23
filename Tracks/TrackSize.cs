using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // The measurements of a sprocket and its track for one style, tooth count, width and scale, in metres.
    // Width moves everything outside one or two lines on each side outwards; then scale enlarges the whole.
    // The path is laid in pairs of elements: a shoe and a connector, or two links where one pin joins them.
    public sealed class TrackSize
    {
        public const int MinTeeth = 10, MaxTeeth = 20, StandardTeeth = 13;
        public const float StandardWidth = 0.405f;

        // A style's link and sprocket as modelled.
        private sealed class Shape
        {
            public string Link, Sprocket;              // models
            public float Shoe, Connector;              // pin spacings
            public bool OnePin;                        // each half of a pair is a whole link with a tooth of its own, and it has a front
            public float WheelSide, Thickness;         // pin line to the face the wheels run on, and from there to the ground face
            public float Width, Narrowest;
            public float LinkLine, SprocketLine, OuterLine, InnerShare;    // where the width is added, from the middle, and the inner lines' share of it
            public float Tip;                          // tooth tips above the pin line at the tooth
            public float RingEdge, InnerEnd, HubFace;
            public int FewestTeeth;                    // fewer would bend the hinges too far
            public float Hang;                         // 1/m
        }

        private static readonly Dictionary<SprocketStyle, Shape> shapes = new Dictionary<SprocketStyle, Shape>
        {
            [SprocketStyle.American] = new Shape
            {
                Link = "sherman_shoe", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.080f, WheelSide = 0.025f, Thickness = 0.070f,
                Width = StandardWidth, Narrowest = 0f, LinkLine = 0.155f, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, FewestTeeth = MinTeeth, Hang = 4f
            },
            // The inner line is between the guide and the holes beside it. The outer line is inside the tooth slots, so the slots and the toothed rings move together.
            [SprocketStyle.Czechoslovak] = new Shape
            {
                Link = "steel_link", Sprocket = "steel_sprocket_", Shoe = 0.130f, Connector = 0.130f, OnePin = true, WheelSide = 0.025f, Thickness = 0.065f,
                Width = 0.500f, Narrowest = 0.450f, LinkLine = 0.020f, SprocketLine = 0.035f, OuterLine = 0.135f, InnerShare = 0.4f, Tip = 0.017f,
                RingEdge = 0.182f, InnerEnd = 0.262f, HubFace = 0.137f, FewestTeeth = 12, Hang = 0.8f
            },
            // The line is between the guide and the tooth holes.
            [SprocketStyle.GermanLight] = new Shape
            {
                Link = "german_light", Sprocket = "german_light_sprocket_", Shoe = 0.120f, Connector = 0.120f, OnePin = true, WheelSide = 0.020f, Thickness = 0.056f,
                Width = 0.400f, Narrowest = 0.385f, LinkLine = 0.104f, SprocketLine = 0.085f, Tip = 0.013f,
                RingEdge = 0.149f, InnerEnd = 0.212f, HubFace = 0.097f, FewestTeeth = 12, Hang = 0.85f
            },
            // The line is inside the guides, so a wider track has more room between them.
            [SprocketStyle.GermanHeavy] = new Shape
            {
                Link = "german_heavy", Sprocket = "german_heavy_sprocket_", Shoe = 0.150f, Connector = 0.150f, OnePin = true, WheelSide = 0.026f, Thickness = 0.100f,
                Width = 0.660f, Narrowest = 0.650f, LinkLine = 0.065f, SprocketLine = 0.065f, Tip = 0.020f,
                RingEdge = 0.180f, InnerEnd = 0.342f, HubFace = 0.112f, FewestTeeth = 12, Hang = 0.7f
            }
        };

        private const float SteelDensity = 7850f;

        public readonly SprocketStyle Style;
        public readonly int Teeth;
        public readonly float Width, Scale;

        public readonly float Shoe, Connector;         // pin spacings
        public readonly float WheelSide, Thickness;    // pin line to the face the wheels run on, and from there to the ground face
        public readonly float HalfWidth;
        public readonly float ToothStep;               // radians for one pair of elements
        public readonly float SharpestHang;            // 1/m, how far the hanging track may curve back
        public readonly bool TwoWay;                   // the link's front and back are the same
        public readonly float PinRadius, TipRadius;
        public readonly float RingHalfWidth;           // outer faces of the two toothed rings
        public readonly float MountX, EngineX;         // the inner end, bolt heads included, and the hub's inner face, reached through the open drum

        private readonly Shape shape;
        private readonly float side, inner;            // what the width adds on each side, and how much of it between the inner and outer lines
        private float mass, inertia;

        private static readonly Dictionary<(SprocketStyle, int, float, float), TrackSize> sizes = new Dictionary<(SprocketStyle, int, float, float), TrackSize>();

        // Sizes are shared: the same settings always give the same object.
        public static TrackSize Get(SprocketStyle style, int teeth, float width, float scale)
        {
            Shape shape = shapes[style];
            width = Mathf.Max(width, shape.Narrowest);
            var key = (style, Mathf.Clamp(teeth, shape.FewestTeeth, MaxTeeth), Mathf.Round(width * 1000f) / 1000f, Mathf.Round(scale * 1000f) / 1000f);
            if (!sizes.TryGetValue(key, out TrackSize size)) sizes[key] = size = new TrackSize(key.Item1, key.Item2, key.Item3, key.Item4);
            return size;
        }

        public static float UsualWidth(SprocketStyle style) { return shapes[style].Width; }
        public static float NarrowestWidth(SprocketStyle style) { return shapes[style].Narrowest; }
        public static int FewestTeeth(SprocketStyle style) { return shapes[style].FewestTeeth; }

        private TrackSize(SprocketStyle style, int teeth, float width, float scale)
        {
            Style = style;
            shape = shapes[style];
            TwoWay = !shape.OnePin;
            Teeth = teeth;
            Width = width;
            Scale = scale;
            side = (width - shape.Width) / 2f;
            inner = side * shape.InnerShare;
            float perPair = shape.OnePin ? 2f : 1f;
            float pins = PinCircle(shape.Shoe, shape.Connector, teeth / perPair);
            Shoe = shape.Shoe * scale;
            Connector = shape.Connector * scale;
            WheelSide = shape.WheelSide * scale;
            Thickness = shape.Thickness * scale;
            SharpestHang = shape.Hang / scale;
            HalfWidth = width / 2f * scale;
            ToothStep = 2f * Mathf.PI / teeth * perPair;
            PinRadius = pins * scale;
            TipRadius = ((shape.OnePin ? Mathf.Sqrt(pins * pins - shape.Shoe * shape.Shoe / 4f) : pins) + shape.Tip) * scale;
            RingHalfWidth = (shape.RingEdge + side) * scale;
            MountX = -(shape.InnerEnd + side) * scale;
            EngineX = (shape.HubFace + side) * scale;
        }

        // The circle this many pairs of elements go round exactly.
        private static float PinCircle(float shoe, float connector, float pairs)
        {
            double low = 0.1, high = 2.0;
            for (int i = 0; i < 60; i++)
            {
                double middle = (low + high) / 2.0;
                if (Math.Asin(shoe / 2.0 / middle) + Math.Asin(connector / 2.0 / middle) > Math.PI / pairs) low = middle;
                else high = middle;
            }
            return (float)high;
        }

        public string SprocketModel => shape.Sprocket + Teeth;
        public string LinkModel => shape.Link;

        public Vector3[] SizeSprocket(Vector3[] points) { return Size(points, shape.SprocketLine, shape.OuterLine); }
        public Vector3[] SizeLink(Vector3[] points) { return Size(points, shape.LinkLine, shape.OuterLine); }

        private Vector3[] Size(Vector3[] points, float line, float outer)
        {
            Vector3[] sized = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float away = Mathf.Abs(p.x);
                if (away > line) p.x += Mathf.Sign(p.x) * (away > outer ? side : inner);
                sized[i] = p * Scale;
            }
            return sized;
        }

        // kg, and kg m2 about the axle.
        public float SprocketMass { get { Weigh(); return mass; } }
        public float SprocketInertia { get { Weigh(); return inertia; } }

        private void Weigh()
        {
            if (mass > 0f) return;
            Mesh model = Assets.Model(SprocketModel);
            var (volume, second) = Solid(SizeSprocket(model.vertices), model.triangles);
            mass = (float)(volume * SteelDensity);
            inertia = (float)(second * SteelDensity);
        }

        // Volume of a closed shape and its second moment about X, from the tetrahedra between the origin and each triangle.
        internal static (double Volume, double Second) Solid(Vector3[] p, int[] triangles)
        {
            double volume = 0, second = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = p[triangles[i]], b = p[triangles[i + 1]], c = p[triangles[i + 2]];
                double v = (a.x * ((double)b.y * c.z - (double)b.z * c.y) + a.y * ((double)b.z * c.x - (double)b.x * c.z) + a.z * ((double)b.x * c.y - (double)b.y * c.x)) / 6.0;
                volume += v;
                second += v / 10.0 * (Square(a.y, b.y, c.y) + Square(a.z, b.z, c.z));
            }
            return (volume, second);
        }

        private static double Square(double a, double b, double c) { return a * a + b * b + c * c + a * b + b * c + c * a; }
    }
}
