using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tracks
{
    // The measurements of a sprocket and its track for one style, tooth count, width and scale, in metres.
    // Width stretches the link's blocks and the gaps between them, not its guides and tooth holes; then scale enlarges the whole.
    // The path is laid in pairs of elements: a shoe and a connector, or two links where one pin joins them.
    public sealed class TrackSize
    {
        public const int MinTeeth = 10, FewestRollers = 5, FewestLong = 8, MaxTeeth = 20, StandardTeeth = 13;
        public const float StandardWidth = 0.405f, SlimmestWidth = 0.15f;

        // A style's link and sprocket as modelled.
        private sealed class Shape
        {
            public string Link, Second, Sprocket;      // models; Second is every second link, where the knuckles of one fit between those of the other
            public float Shoe, Connector;              // pin spacings
            public bool OnePin;                        // each half of a pair is a whole link with a tooth of its own, and it has a front
            public float WheelSide, Thickness;         // pin line to the face the wheels run on, and from there to the ground face
            public float Width, Narrowest;
            public float Usual;                        // the width a new track gets, where it isn't the model's
            public bool HasFront;                      // for a link and its connector: the ground side points one way
            public float[] Grow;                       // where the link takes the extra width, from the middle: from, to and share of each stretch. The rest keeps its size.
            public float Tooth;                        // the tooth holes, which the toothed rings follow
            public float SprocketLine, OuterLine, InnerShare;    // where the wheel widens, from the middle, and the inner line's share of it
            public float Tip;                          // tooth tips, or the rims of a wheel with rollers, above the pin line at the tooth
            public float RingEdge, InnerEnd, HubFace;
            public float HullPipe;                     // how far inside the pin circle the pipe to the hull ends, where bolts stick out round it; 0 without bolts
            public int FewestTeeth;                    // fewer would bend the hinges too far
            public float Hang;                         // 1/m
            public float[] Tread;                      // where flanged wheels run, clear of the guides and the tooth holes: from here to here, from the middle
            public float[] Guides;                     // with two rows of guides, instead of that: each row from here to here
            public bool Rails;                         // it has rails there
        }

        private static readonly Dictionary<SprocketStyle, Shape> shapes = new Dictionary<SprocketStyle, Shape>
        {
            // One block on a core, the same on both sides. The guides are part of the end links and move out with them.
            [SprocketStyle.American] = new Shape
            {
                Link = "sherman_block", Second = "sherman_block_connector", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, WheelSide = 0.035f, Thickness = 0.070f,
                Width = StandardWidth, Narrowest = 0.385f, Tooth = 0.19f, Grow = new[] { 0.01f, 0.14f, 1f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Guides = new[] { 0.161f, 0.177f }
            },
            // The block in two halves, with the E8's guide between them.
            [SprocketStyle.AmericanSingle] = new Shape
            {
                Link = "sherman_block_half", Second = "sherman_e8_connector", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, WheelSide = 0.035f, Thickness = 0.070f,
                Width = StandardWidth, Narrowest = 0.385f, Tooth = 0.19f, Grow = new[] { 0.03f, 0.15f, 1f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Tread = new[] { 0.100f, 0.148f }
            },
            // The two plates of a link take all the extra width, the bends of their ridges included.
            [SprocketStyle.AmericanE8] = new Shape
            {
                Link = "sherman_e8", Second = "sherman_e8_connector", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, HasFront = true, WheelSide = 0.020f, Thickness = 0.058f,
                Width = StandardWidth, Narrowest = 0.385f, Usual = 0.585f, Tooth = 0.19f, Grow = new[] { 0.03f, 0.15f, 1f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Tread = new[] { 0.100f, 0.148f }
            },
            // The pads widen with the plates; their round corners keep their size.
            [SprocketStyle.AmericanE8Rubber] = new Shape
            {
                Link = "sherman_e8_rubber", Second = "sherman_e8_connector", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, WheelSide = 0.020f, Thickness = 0.058f,
                Width = StandardWidth, Narrowest = 0.385f, Usual = 0.585f, Tooth = 0.19f, Grow = new[] { 0.03f, 0.15f, 1f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Tread = new[] { 0.100f, 0.148f }
            },
            // The inner line is between the guide and the holes beside it. The outer line is inside the tooth slots, so the slots and the toothed rings move together.
            [SprocketStyle.Czechoslovak] = new Shape
            {
                Link = "steel_link", Sprocket = "steel_sprocket_", Shoe = 0.130f, Connector = 0.130f, OnePin = true, WheelSide = 0.025f, Thickness = 0.065f,
                Width = 0.500f, Narrowest = 0.450f, Tooth = 0.165f, Grow = new[] { 0.0199f, 0.0201f, 0.4f, 0.1349f, 0.1351f, 0.6f }, SprocketLine = 0.035f, OuterLine = 0.135f, InnerShare = 0.4f, Tip = 0.027f,
                RingEdge = 0.182f, InnerEnd = 0.262f, HubFace = 0.137f, FewestTeeth = 12, Hang = 0.8f, Tread = new[] { 0.090f, 0.132f }
            },
            // Each of the five blocks takes the same.
            [SprocketStyle.GermanLight] = new Shape
            {
                Link = "german_light", Sprocket = "german_light_sprocket_", Shoe = 0.120f, Connector = 0.120f, OnePin = true, WheelSide = 0.020f, Thickness = 0.056f,
                Width = 0.400f, Narrowest = 0.385f, Tooth = 0.132f, Grow = new[] { 0.01f, 0.031f, 1f, 0.0505f, 0.111f, 2f, 0.151f, 0.199f, 2f }, SprocketLine = 0.085f, Tip = 0.024f,
                RingEdge = 0.149f, InnerEnd = 0.212f, HubFace = 0.097f, FewestTeeth = 12, Hang = 0.85f, Tread = new[] { 0.055f, 0.099f }
            },
            // Each of the seven blocks takes the same, and so do the waffles between them. The bills keep their size.
            [SprocketStyle.GermanHeavy] = new Shape
            {
                Link = "german_heavy", Sprocket = "german_heavy_sprocket_", Shoe = 0.150f, Connector = 0.150f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.660f, Narrowest = 0.650f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.024f, 1f, 0.047f, 0.089f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.342f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Guides = new[] { 0.1135f, 0.1335f }
            },
            // The bar's bends spread with the middle knuckle.
            [SprocketStyle.FrenchLight] = new Shape
            {
                Link = "french_light", Sprocket = "french_light_sprocket_", Shoe = 0.105f, Connector = 0.105f, OnePin = true, WheelSide = 0.0145f, Thickness = 0.0485f,
                Width = 0.360f, Narrowest = 0.350f, Tooth = 0.108f, Grow = new[] { 0.01f, 0.094f, 0.55f, 0.122f, 0.167f, 0.45f }, SprocketLine = 0.060f, Tip = 0.023f,
                RingEdge = 0.116f, InnerEnd = 0.192f, HubFace = 0.085f, FewestTeeth = 12, Hang = 0.95f, Tread = new[] { 0.050f, 0.075f }
            },
            [SprocketStyle.FrenchHeavy] = new Shape
            {
                Link = "french_heavy", Sprocket = "french_heavy_sprocket_", Shoe = 0.150f, Connector = 0.150f, OnePin = true, WheelSide = 0.020f, Thickness = 0.067f,
                Width = 0.410f, Narrowest = 0.350f, Tooth = 0.122f, Grow = new[] { 0.002f, 0.079f, 0.6f, 0.1412f, 0.1435f, 0.4f }, SprocketLine = 0.030f, Tip = 0.0165f,
                RingEdge = 0.133f, InnerEnd = 0.212f, HubFace = 0.096f, FewestTeeth = 12, Hang = 0.7f, Guides = new[] { 0.08f, 0.096f }
            },
            [SprocketStyle.FrenchPostwar] = new Shape
            {
                Link = "french_postwar", Sprocket = "french_postwar_sprocket_", Shoe = 0.145f, Connector = 0.145f, OnePin = true, WheelSide = 0.019f, Thickness = 0.063f,
                Width = 0.400f, Narrowest = 0.350f, Tooth = 0.148f, Grow = new[] { 0.002f, 0.0945f, 0.6f, 0.1645f, 0.198f, 0.4f }, SprocketLine = 0.030f, Tip = 0.028f,
                RingEdge = 0.1575f, InnerEnd = 0.212f, HubFace = 0.120f, FewestTeeth = 12, Hang = 0.7f, Guides = new[] { 0.096f, 0.114f }
            },
            // The wheel has rollers, which push the guides. All knuckles grow alike; the sloping sides and the pin's ends keep their size.
            [SprocketStyle.RussianLight] = new Shape
            {
                Link = "russian_light", Sprocket = "russian_light_sprocket_", Shoe = 0.255f, Connector = 0.255f, OnePin = true, WheelSide = 0.0145f, Thickness = 0.029f,
                Width = 0.260f, Narrowest = 0.240f, Tooth = 0.052f, Grow = new[] { 0.0105f, 0.0145f, 1f, 0.0165f, 0.0455f, 2f, 0.0475f, 0.073f, 1.8f, 0.075f, 0.097f, 1.5f }, SprocketLine = 0.004f, Tip = -0.0165f,
                RingEdge = 0.084f, InnerEnd = 0.142f, HubFace = 0.018f, FewestTeeth = FewestRollers, Hang = 1.4f, Tread = new[] { 0.050f, 0.095f }
            },
            [SprocketStyle.RussianNotched] = new Shape
            {
                Link = "russian_light_teeth", Sprocket = "russian_light_teeth_sprocket_", Shoe = 0.172f, Connector = 0.172f, OnePin = true, WheelSide = 0.014f, Thickness = 0.028f,
                Width = 0.372f, Narrowest = 0.350f, Usual = 0.370f, Tooth = 0.16f, Grow = new[] { 0.0105f, 0.0245f, 1f, 0.0305f, 0.121f, 4f, 0.1296f, 0.1299f, 2f }, SprocketLine = 0.040f, Tip = 0.021f,
                RingEdge = 0.171f, InnerEnd = 0.198f, HubFace = 0.100f, FewestTeeth = MinTeeth, Hang = 2f, Tread = new[] { 0.075f, 0.127f }
            },
            // Ridges slant across these links, so one stretch reaches from the guide to the tooth holes.
            [SprocketStyle.RussianMedium] = new Shape
            {
                Link = "russian_medium", Second = "russian_medium_second", Sprocket = "russian_medium_sprocket_", Shoe = 0.172f, Connector = 0.172f, OnePin = true, WheelSide = 0.014f, Thickness = 0.040f,
                Width = 0.500f, Narrowest = 0.450f, Tooth = 0.16f, Grow = new[] { 0.0115f, 0.134f, 0.6f, 0.1812f, 0.1868f, 0.4f }, SprocketLine = 0.040f, Tip = 0.0255f,
                RingEdge = 0.171f, InnerEnd = 0.262f, HubFace = 0.100f, FewestTeeth = MinTeeth, Hang = 2f, Tread = new[] { 0.090f, 0.131f }
            },
            [SprocketStyle.RussianHeavy] = new Shape
            {
                Link = "russian_heavy", Sprocket = "russian_heavy_sprocket_", Shoe = 0.160f, Connector = 0.160f, OnePin = true, WheelSide = 0.022f, Thickness = 0.066f,
                Width = 0.650f, Narrowest = 0.650f, Tooth = 0.2f, Grow = new[] { 0.002f, 0.017f, 1f, 0.08f, 0.106f, 0.7f, 0.135f, 0.172f, 0.8f, 0.2225f, 0.232f, 1f }, SprocketLine = 0.040f, Tip = 0.042f,
                RingEdge = 0.213f, InnerEnd = 0.337f, HubFace = 0.130f, FewestTeeth = MinTeeth, Hang = 1.8f, Guides = new[] { 0.1105f, 0.1295f }
            },
            // One line runs through each of the openings between the ribs and takes half the width, so the ribs stay evenly spaced.
            [SprocketStyle.British] = new Shape
            {
                Link = "british_ribbed", Sprocket = "british_ribbed_sprocket_", Shoe = 0.122f, Connector = 0.122f, OnePin = true, WheelSide = 0.0175f, Thickness = 0.0605f,
                Width = 0.440f, Narrowest = 0.420f, Tooth = 0.114f, Grow = new[] { 0.0379f, 0.0381f, 0.5f, 0.0984f, 0.0986f, 0.5f }, SprocketLine = 0.055f, Tip = 0.025f,
                RingEdge = 0.1265f, InnerEnd = 0.232f, HubFace = 0.066f, FewestTeeth = MinTeeth, Hang = 2.5f, Tread = new[] { 0.050f, 0.081f }
            },
            // Each knuckle grows with its size; the wings keep theirs.
            [SprocketStyle.BritishInfantry] = new Shape
            {
                Link = "british_infantry", Sprocket = "british_infantry_sprocket_", Shoe = 0.211f, Connector = 0.211f, OnePin = true, WheelSide = 0.021f, Thickness = 0.085f,
                Width = 0.560f, Narrowest = 0.540f, Tooth = 0.132f, Grow = new[] { 0.019f, 0.0295f, 1f, 0.033f, 0.1055f, 4f, 0.1585f, 0.167f, 0.5f, 0.1705f, 0.182f, 1.9f }, SprocketLine = 0.070f, Tip = 0.029f,
                RingEdge = 0.1445f, InnerEnd = 0.292f, HubFace = 0.080f, FewestTeeth = FewestLong, Hang = 1.6f, Tread = new[] { 0.055f, 0.099f }
            },
            // The hinge bars and the plate's ends beside the rails grow; the rails and their bolts keep their size.
            [SprocketStyle.BritishWwi] = new Shape
            {
                Link = "british_wwi", Sprocket = "british_wwi_sprocket_", Shoe = 0.190f, Connector = 0.190f, OnePin = true, WheelSide = 0.029f, Thickness = 0.091f,
                Width = 0.520f, Narrowest = 0.460f, Tooth = 0.085f, Grow = new[] { 0.02f, 0.07f, 1f, 0.19f, 0.255f, 1f }, SprocketLine = 0.020f, Tip = 0.034f,
                RingEdge = 0.0975f, InnerEnd = 0.272f, HubFace = 0.033f, FewestTeeth = FewestLong, Hang = 0.7f, Rails = true, Tread = new[] { 0.104f, 0.154f }
            },
            // The ribbed link's ground side without knuckles, hung below two rails that carry the hinges. It widens as the ribbed one does.
            [SprocketStyle.BritishRail] = new Shape
            {
                Link = "british_rail", Sprocket = "british_rail_sprocket_", Shoe = 0.122f, Connector = 0.122f, OnePin = true, WheelSide = 0.029f, Thickness = 0.1095f,
                Width = 0.440f, Narrowest = 0.420f, Tooth = 0.114f, Grow = new[] { 0.0379f, 0.0381f, 0.5f, 0.0984f, 0.0986f, 0.5f }, SprocketLine = 0.055f, Tip = 0.0625f,
                RingEdge = 0.1265f, InnerEnd = 0.232f, HubFace = 0.066f, FewestTeeth = MinTeeth, Hang = 2.5f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The light and heavy French links' ground sides without knuckles, hung below rails as on the British one. The rails keep their size.
            [SprocketStyle.FrenchLightRail] = new Shape
            {
                Link = "french_light_rail", Sprocket = "french_light_rail_sprocket_", Shoe = 0.105f, Connector = 0.105f, OnePin = true, WheelSide = 0.029f, Thickness = 0.0975f,
                Width = 0.36f, Narrowest = 0.35f, Tooth = 0.108f, Grow = new[] { 0.01f, 0.036f, 0.55f, 0.122f, 0.167f, 0.45f }, SprocketLine = 0.06f, Tip = 0.0495f,
                RingEdge = 0.116f, InnerEnd = 0.192f, HubFace = 0.085f, FewestTeeth = 12, Hang = 2.2f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The hump widens between the rails and between the tooth holes and its sloping ends.
            [SprocketStyle.FrenchHeavyRail] = new Shape
            {
                Link = "french_heavy_rail", Sprocket = "french_heavy_rail_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.029f, Thickness = 0.116f,
                Width = 0.41f, Narrowest = 0.395f, Tooth = 0.122f, Grow = new[] { 0.002f, 0.056f, 0.6f, 0.1412f, 0.1435f, 0.4f }, SprocketLine = 0.03f, Tip = 0.0565f,
                RingEdge = 0.133f, InnerEnd = 0.212f, HubFace = 0.096f, FewestTeeth = 12, Hang = 2f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The Infantry link's shoe on rails. The wings keep their size.
            [SprocketStyle.BritishInfantryRail] = new Shape
            {
                Link = "british_infantry_rail", Sprocket = "british_infantry_rail_sprocket_", Shoe = 0.211f, Connector = 0.211f, OnePin = true, WheelSide = 0.029f, Thickness = 0.134f,
                Width = 0.56f, Narrowest = 0.54f, Tooth = 0.132f, Grow = new[] { 0.004f, 0.056f, 5f, 0.1585f, 0.182f, 2.4f }, SprocketLine = 0.07f, Tip = 0.07f,
                RingEdge = 0.1445f, InnerEnd = 0.292f, HubFace = 0.08f, FewestTeeth = FewestLong, Hang = 0.8f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // A flat plate with the notched link's sides, on rails.
            [SprocketStyle.RussianNotchedRail] = new Shape
            {
                Link = "russian_light_teeth_rail", Sprocket = "russian_light_teeth_rail_sprocket_", Shoe = 0.172f, Connector = 0.172f, OnePin = true, WheelSide = 0.029f, Thickness = 0.0705f,
                Width = 0.372f, Narrowest = 0.36f, Usual = 0.37f, Tooth = 0.16f, Grow = new[] { 0.004f, 0.056f, 5f, 0.1296f, 0.1299f, 2f }, SprocketLine = 0.04f, Tip = 0.055f,
                RingEdge = 0.171f, InnerEnd = 0.198f, HubFace = 0.1f, FewestTeeth = MinTeeth, Hang = 1.5f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The light Russian links with a row of guides on each side of the wheels. The roller wheel is wider, so that its rollers reach both rows; its rims run outside them.
            [SprocketStyle.RussianLightDouble] = new Shape
            {
                Link = "russian_light_double", Sprocket = "russian_light_double_sprocket_", Shoe = 0.255f, Connector = 0.255f, OnePin = true, WheelSide = 0.0145f, Thickness = 0.029f,
                Width = 0.26f, Narrowest = 0.24f, Tooth = 0.11f, Grow = new[] { 0.0105f, 0.0145f, 1f, 0.0165f, 0.0455f, 2f, 0.0475f, 0.073f, 1.8f, 0.075f, 0.0772f, 1.5f }, SprocketLine = 0.004f, Tip = -0.0165f,
                RingEdge = 0.121f, InnerEnd = 0.142f, HubFace = 0.066f, FewestTeeth = FewestRollers, Hang = 1.4f, Guides = new[] { 0.078f, 0.098f }
            },
            // The guides stand between the outer knuckles' openings and the notches.
            [SprocketStyle.RussianNotchedDouble] = new Shape
            {
                Link = "russian_light_teeth_double", Sprocket = "russian_light_teeth_sprocket_", Shoe = 0.172f, Connector = 0.172f, OnePin = true, WheelSide = 0.014f, Thickness = 0.028f,
                Width = 0.372f, Narrowest = 0.35f, Usual = 0.37f, Tooth = 0.16f, Grow = new[] { 0.0105f, 0.0245f, 1f, 0.0305f, 0.104f, 4f, 0.1296f, 0.1299f, 2f }, SprocketLine = 0.04f, Tip = 0.021f,
                RingEdge = 0.171f, InnerEnd = 0.198f, HubFace = 0.1f, FewestTeeth = MinTeeth, Hang = 2f, Guides = new[] { 0.105f, 0.125f }
            },
            // The heavy German link with one guide, which keeps its size.
            [SprocketStyle.GermanHeavySingle] = new Shape
            {
                Link = "german_heavy_single", Sprocket = "german_heavy_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.66f, Narrowest = 0.65f, Tooth = 0.185f, Grow = new[] { 0.012f, 0.024f, 1f, 0.047f, 0.089f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.342f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Tread = new[] { 0.05f, 0.15f }
            },
            // The heavy German link's plate and ridge on rails.
            [SprocketStyle.GermanHeavyRail] = new Shape
            {
                Link = "german_heavy_rail", Sprocket = "german_heavy_rail_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.029f, Thickness = 0.121f,
                Width = 0.66f, Narrowest = 0.65f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.024f, 1f, 0.0455f, 0.0565f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.062f,
                RingEdge = 0.204f, InnerEnd = 0.342f, HubFace = 0.136f, FewestTeeth = 12, Hang = 1.5f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The heavy German link without its bills.
            [SprocketStyle.JapaneseHeavy] = new Shape
            {
                Link = "japanese_heavy", Sprocket = "japanese_heavy_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.024f, 1f, 0.047f, 0.089f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Guides = new[] { 0.1135f, 0.1335f }
            },
            // The same with one guide.
            [SprocketStyle.JapaneseHeavySingle] = new Shape
            {
                Link = "japanese_heavy_single", Sprocket = "japanese_heavy_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.012f, 0.024f, 1f, 0.047f, 0.089f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Tread = new[] { 0.05f, 0.15f }
            },
            // Its plate and ridge on rails.
            [SprocketStyle.JapaneseHeavyRail] = new Shape
            {
                Link = "japanese_heavy_rail", Sprocket = "japanese_heavy_rail_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.029f, Thickness = 0.121f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.024f, 1f, 0.0455f, 0.0565f, 2f, 0.136f, 0.154f, 2f, 0.215f, 0.231f, 2f }, SprocketLine = 0.065f, Tip = 0.062f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 1.5f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The Japanese Medium link: each of its five blocks takes the same. It runs on the drive wheel of the Heavy one.
            [SprocketStyle.JapaneseMedium] = new Shape
            {
                Link = "japanese_medium", Sprocket = "japanese_heavy_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.024f, 0.5f, 0.029f, 0.043f, 0.5f, 0.064f, 0.110f, 1.5f, 0.136f, 0.1465f, 0.5f, 0.218f, 0.230f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Guides = new[] { 0.1135f, 0.1335f }
            },
            // The same with one guide.
            [SprocketStyle.JapaneseMediumSingle] = new Shape
            {
                Link = "japanese_medium_single", Sprocket = "japanese_heavy_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.026f, Thickness = 0.092f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.012f, 0.024f, 0.5f, 0.029f, 0.043f, 0.5f, 0.064f, 0.110f, 1.5f, 0.136f, 0.1465f, 0.5f, 0.218f, 0.230f, 2f }, SprocketLine = 0.065f, Tip = 0.036f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 0.7f, Tread = new[] { 0.05f, 0.15f }
            },
            // Its plate and ridge on rails.
            [SprocketStyle.JapaneseMediumRail] = new Shape
            {
                Link = "japanese_medium_rail", Sprocket = "japanese_heavy_rail_sprocket_", Shoe = 0.15f, Connector = 0.15f, OnePin = true, WheelSide = 0.029f, Thickness = 0.121f,
                Width = 0.532f, Narrowest = 0.51f, Usual = 0.53f, Tooth = 0.185f, Grow = new[] { 0.002f, 0.043f, 1f, 0.092f, 0.146f, 2f, 0.218f, 0.230f, 2f }, SprocketLine = 0.065f, Tip = 0.062f,
                RingEdge = 0.204f, InnerEnd = 0.278f, HubFace = 0.136f, FewestTeeth = 12, Hang = 1.5f, Rails = true, Tread = new[] { 0.058f, 0.088f }
            },
            // The E8 links with the American guides on their plates and a bare middle link.
            [SprocketStyle.AmericanE8Double] = new Shape
            {
                Link = "sherman_e8_double", Second = "sherman_e8_connector_double", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, HasFront = true, WheelSide = 0.020f, Thickness = 0.058f,
                Width = StandardWidth, Narrowest = 0.385f, Usual = 0.585f, Tooth = 0.19f, Grow = new[] { 0.03f, 0.096f, 0.6f, 0.1225f, 0.15f, 0.4f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Guides = new[] { 0.1f, 0.12f }
            },
            [SprocketStyle.AmericanE8RubberDouble] = new Shape
            {
                Link = "sherman_e8_rubber_double", Second = "sherman_e8_connector_double", Sprocket = "sherman_sprocket_", Shoe = 0.084f, Connector = 0.063f, WheelSide = 0.020f, Thickness = 0.058f,
                Width = StandardWidth, Narrowest = 0.385f, Usual = 0.585f, Tooth = 0.19f, Grow = new[] { 0.03f, 0.096f, 0.6f, 0.1225f, 0.15f, 0.4f }, SprocketLine = 0.124f, Tip = 0.0232f,
                RingEdge = 0.1975f, InnerEnd = 0.2115f, HubFace = 0.128f, HullPipe = 0.124f, FewestTeeth = MinTeeth, Hang = 4f, Guides = new[] { 0.1f, 0.12f }
            },
            // The other row of guides for the tracks below. The guides keep their size and move out with the tooth holes, or stand in the middle.
            [SprocketStyle.CzechoslovakDouble] = new Shape
            {
                Link = "steel_link_double", Sprocket = "steel_sprocket_", Shoe = 0.130f, Connector = 0.130f, OnePin = true, WheelSide = 0.025f, Thickness = 0.065f,
                Width = 0.500f, Narrowest = 0.450f, Tooth = 0.165f, Grow = new[] { 0.0199f, 0.0201f, 0.4f, 0.1209f, 0.1211f, 0.6f }, SprocketLine = 0.035f, OuterLine = 0.135f, InnerShare = 0.4f, Tip = 0.027f,
                RingEdge = 0.182f, InnerEnd = 0.262f, HubFace = 0.137f, FewestTeeth = 12, Hang = 0.8f, Guides = new[] { 0.1275f, 0.1475f }
            },
            [SprocketStyle.GermanLightDouble] = new Shape
            {
                Link = "german_light_double", Sprocket = "german_light_sprocket_", Shoe = 0.120f, Connector = 0.120f, OnePin = true, WheelSide = 0.020f, Thickness = 0.056f,
                Width = 0.400f, Narrowest = 0.385f, Tooth = 0.132f, Grow = new[] { 0.01f, 0.031f, 1f, 0.0505f, 0.0875f, 2f, 0.151f, 0.199f, 2f }, SprocketLine = 0.085f, Tip = 0.024f,
                RingEdge = 0.149f, InnerEnd = 0.212f, HubFace = 0.097f, FewestTeeth = 12, Hang = 0.85f, Guides = new[] { 0.0925f, 0.1075f }
            },
            [SprocketStyle.FrenchLightDouble] = new Shape
            {
                Link = "french_light_double", Sprocket = "french_light_sprocket_", Shoe = 0.105f, Connector = 0.105f, OnePin = true, WheelSide = 0.0145f, Thickness = 0.0485f,
                Width = 0.360f, Narrowest = 0.350f, Tooth = 0.108f, Grow = new[] { 0.01f, 0.074f, 0.55f, 0.122f, 0.167f, 0.45f }, SprocketLine = 0.060f, Tip = 0.023f,
                RingEdge = 0.116f, InnerEnd = 0.192f, HubFace = 0.085f, FewestTeeth = 12, Hang = 0.95f, Guides = new[] { 0.0755f, 0.0905f }
            },
            [SprocketStyle.FrenchHeavySingle] = new Shape
            {
                Link = "french_heavy_single", Sprocket = "french_heavy_sprocket_", Shoe = 0.150f, Connector = 0.150f, OnePin = true, WheelSide = 0.020f, Thickness = 0.067f,
                Width = 0.410f, Narrowest = 0.350f, Tooth = 0.122f, Grow = new[] { 0.01f, 0.079f, 0.6f, 0.1412f, 0.1435f, 0.4f }, SprocketLine = 0.030f, Tip = 0.0165f,
                RingEdge = 0.133f, InnerEnd = 0.212f, HubFace = 0.096f, FewestTeeth = 12, Hang = 0.7f, Tread = new[] { 0.05f, 0.1f }
            },
            [SprocketStyle.FrenchPostwarSingle] = new Shape
            {
                Link = "french_postwar_single", Sprocket = "french_postwar_sprocket_", Shoe = 0.145f, Connector = 0.145f, OnePin = true, WheelSide = 0.019f, Thickness = 0.063f,
                Width = 0.400f, Narrowest = 0.350f, Tooth = 0.148f, Grow = new[] { 0.011f, 0.0945f, 0.6f, 0.1645f, 0.198f, 0.4f }, SprocketLine = 0.030f, Tip = 0.028f,
                RingEdge = 0.1575f, InnerEnd = 0.212f, HubFace = 0.120f, FewestTeeth = 12, Hang = 0.7f, Tread = new[] { 0.055f, 0.13f }
            },
            [SprocketStyle.RussianMediumDouble] = new Shape
            {
                Link = "russian_medium_double", Second = "russian_medium_double_second", Sprocket = "russian_medium_sprocket_", Shoe = 0.172f, Connector = 0.172f, OnePin = true, WheelSide = 0.014f, Thickness = 0.040f,
                Width = 0.500f, Narrowest = 0.450f, Tooth = 0.16f, Grow = new[] { 0.0115f, 0.102f, 0.6f, 0.1812f, 0.1868f, 0.4f }, SprocketLine = 0.040f, Tip = 0.0255f,
                RingEdge = 0.171f, InnerEnd = 0.262f, HubFace = 0.100f, FewestTeeth = MinTeeth, Hang = 2f, Guides = new[] { 0.104f, 0.126f }
            },
            // The guide stands where the hole between the halves is.
            [SprocketStyle.RussianHeavySingle] = new Shape
            {
                Link = "russian_heavy_single", Sprocket = "russian_heavy_sprocket_", Shoe = 0.160f, Connector = 0.160f, OnePin = true, WheelSide = 0.022f, Thickness = 0.066f,
                Width = 0.650f, Narrowest = 0.650f, Tooth = 0.2f, Grow = new[] { 0.013f, 0.05f, 1f, 0.08f, 0.106f, 0.7f, 0.135f, 0.172f, 0.8f, 0.2225f, 0.232f, 1f }, SprocketLine = 0.040f, Tip = 0.042f,
                RingEdge = 0.213f, InnerEnd = 0.337f, HubFace = 0.130f, FewestTeeth = MinTeeth, Hang = 1.8f, Tread = new[] { 0.06f, 0.15f }
            },
            [SprocketStyle.BritishDouble] = new Shape
            {
                Link = "british_ribbed_double", Sprocket = "british_ribbed_sprocket_", Shoe = 0.122f, Connector = 0.122f, OnePin = true, WheelSide = 0.0175f, Thickness = 0.0605f,
                Width = 0.440f, Narrowest = 0.420f, Tooth = 0.114f, Grow = new[] { 0.0379f, 0.0381f, 0.5f, 0.0984f, 0.0986f, 0.5f }, SprocketLine = 0.055f, Tip = 0.025f,
                RingEdge = 0.1265f, InnerEnd = 0.232f, HubFace = 0.066f, FewestTeeth = MinTeeth, Hang = 2.5f, Guides = new[] { 0.066f, 0.086f }
            },
            [SprocketStyle.BritishInfantryDouble] = new Shape
            {
                Link = "british_infantry_double", Sprocket = "british_infantry_sprocket_", Shoe = 0.211f, Connector = 0.211f, OnePin = true, WheelSide = 0.021f, Thickness = 0.085f,
                Width = 0.560f, Narrowest = 0.540f, Tooth = 0.132f, Grow = new[] { 0.019f, 0.0295f, 1f, 0.033f, 0.074f, 4f, 0.1585f, 0.167f, 0.5f, 0.1705f, 0.182f, 1.9f }, SprocketLine = 0.070f, Tip = 0.029f,
                RingEdge = 0.1445f, InnerEnd = 0.292f, HubFace = 0.080f, FewestTeeth = FewestLong, Hang = 1.6f, Guides = new[] { 0.075f, 0.101f }
            }
        };

        private const float SteelDensity = 7850f;

        public readonly SprocketStyle Style;
        public readonly int Teeth;
        public readonly float Width, Scale;
        public readonly float StandOff;                // m, more room between the hull and the track; scale doesn't change it

        public readonly float Shoe, Connector;         // pin spacings
        public readonly float WheelSide, Thickness;    // pin line to the face the wheels run on, and from there to the ground face
        public readonly float HalfWidth;
        public readonly float ToothStep;               // radians for one pair of elements
        public readonly float SharpestHang;            // 1/m, how far the hanging track may curve back
        public readonly bool TwoWay;                   // the link's front and back are the same
        public readonly float PinRadius, TipRadius;
        public readonly float RingHalfWidth;           // outer faces of the two toothed rings
        public readonly float MountX, EngineX;         // the inner end, bolt heads included, and the hub's inner face, reached through the open drum

        public readonly float RailIn, RailOut;         // the rails for flanged wheels, or where such wheels run on a flat link, from the middle
        public bool HasRails => shape.Rails;

        private readonly Shape shape;
        private readonly float reach;                  // m, how much longer the drum is for it
        private readonly float slim;                   // below the narrowest width whose pattern has room, everything gets slimmer by this
        private readonly float side, inner, rings;     // what the width adds on each side, how much of it between the wheel's two lines, and how much at the toothed rings
        private float mass, inertia;
        internal readonly Dictionary<string, float> LinkMasses = new Dictionary<string, float>();     // kg, by model

        private static readonly Dictionary<(SprocketStyle, int, float, float, float), TrackSize> sizes = new Dictionary<(SprocketStyle, int, float, float, float), TrackSize>();

        // Sizes are shared: the same settings always give the same object.
        public static TrackSize Get(SprocketStyle style, int teeth, float width, float scale, float standOff = 0f)
        {
            Shape shape = shapes[style];
            width = Mathf.Max(width, SlimmestWidth);
            var key = (style, Mathf.Clamp(teeth, shape.FewestTeeth, MaxTeeth), Mathf.Round(width * 1000f) / 1000f, Mathf.Round(scale * 1000f) / 1000f, Mathf.Round(standOff * 1000f) / 1000f);
            if (!sizes.TryGetValue(key, out TrackSize size)) sizes[key] = size = new TrackSize(key.Item1, key.Item2, key.Item3, key.Item4, key.Item5);
            return size;
        }

        public static float UsualWidth(SprocketStyle style) { return shapes[style].Usual > 0f ? shapes[style].Usual : shapes[style].Width; }
        // Narrower than this, the whole link slims evenly.
        public static float NarrowestWidth(SprocketStyle style) { return shapes[style].Narrowest; }
        public static int FewestTeeth(SprocketStyle style) { return shapes[style].FewestTeeth; }

        private TrackSize(SprocketStyle style, int teeth, float width, float scale, float standOff)
        {
            Style = style;
            shape = shapes[style];
            TwoWay = !shape.OnePin && !shape.HasFront;
            Teeth = teeth;
            Width = width;
            Scale = scale;
            StandOff = standOff;
            slim = Mathf.Min(1f, width / shape.Narrowest);
            side = (Mathf.Max(width, shape.Narrowest) - shape.Width) / 2f;
            inner = side * shape.InnerShare;
            rings = Grown(shape.Tooth);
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
            RingHalfWidth = (shape.RingEdge + rings) * slim * scale;
            // The same room as on the bogies, so that both line up with the same settings.
            float room = HalfWidth + BogieShape.MountRoom;
            // On a narrow track with rails, the room that flanged wheels on them need, unless the rails are too close together for any.
            if (HasRails && Out(shape.Tread[0]) > BogieData.NarrowestRail - 0.0005f) room = Mathf.Max(room, BogieData.HullFrom(Out(shape.Tread[1])) * scale);
            float end = (shape.InnerEnd + side) * slim * scale;
            reach = Mathf.Max(0f, room + standOff - end);
            MountX = -end - reach;
            EngineX = (shape.HubFace + rings) * slim * scale;
            (RailIn, RailOut) = Treads(-MountX / scale);
            RailIn *= scale;
            RailOut *= scale;
        }

        // Where flanged wheels run, at 100% scale. Hull is how far away it is.
        private (float, float) Treads(float hull)
        {
            const float broad = 0.045f, slimmest = 0.018f, clear = 0.004f;
            float nearest = BogieData.NarrowestRail;
            bool narrow = nearest + slimmest + BogieData.FlangeOut > Width / 2f;      // no room for them at all: every bogie is too big
            if (shape.Guides == null)
            {
                float from = Out(shape.Tread[0]), to = Out(shape.Tread[1]);
                if (HasRails) return (from, to);
                if (narrow) return (0f, slimmest);
                // The bogie's bracket has to fit between them and the hull.
                to = Mathf.Max(nearest + slimmest, Mathf.Min(to, BogieData.Farthest(hull)));
                return (Mathf.Max(nearest, Mathf.Min(from, to - broad)), to);
            }
            // Between the two rows of guides, or outside them where that is too narrow. Where the track ends too soon for that, only a smaller bogie fits between them.
            if (narrow) return (0f, slimmest);
            float inner = Out(shape.Guides[0]) - BogieData.FlangeOut - clear, outer = Out(shape.Guides[1]) + clear;
            if (inner >= nearest + slimmest)
            {
                inner = Mathf.Max(nearest + slimmest, Mathf.Min(inner, BogieData.Farthest(hull)));
                return (Mathf.Max(nearest, inner - broad), inner);
            }
            if (outer + slimmest + BogieData.FlangeOut > Width / 2f) return (Mathf.Max(0f, inner - slimmest), Mathf.Max(slimmest, inner));
            return (outer, Mathf.Clamp(BogieData.Farthest(hull), outer + slimmest, outer + broad));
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
        public string SecondLinkModel => shape.Second ?? shape.Link;
        public string LinkModel => shape.Link;
        public bool RubberPads => HasPads(Style);
        public static bool HasPads(SprocketStyle style) { return style == SprocketStyle.American || style == SprocketStyle.AmericanSingle || style == SprocketStyle.AmericanE8Rubber || style == SprocketStyle.AmericanE8RubberDouble || style == SprocketStyle.FrenchPostwar || style == SprocketStyle.FrenchPostwarSingle; }
        public float LinkLength => shape.OnePin ? Shoe : Shoe + Connector;

        // The toothed rings stay on the link's tooth holes; the drum reaches on to the track's edge.
        public Vector3[] SizeSprocket(Vector3[] points)
        {
            Vector3[] sized = new Vector3[points.Length];
            float pipe = PinRadius / Scale - shape.HullPipe;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float away = Mathf.Abs(p.x);
                if (p.x < -shape.RingEdge - 0.005f && (shape.HullPipe == 0f || p.y * p.y + p.z * p.z < pipe * pipe)) p.x = (p.x - side) * slim - reach / Scale;
                else p.x = (away > shape.SprocketLine ? p.x + Mathf.Sign(p.x) * (away > shape.OuterLine ? rings : inner) : p.x) * slim;
                sized[i] = p * Scale;
            }
            return sized;
        }

        // Which way its faces look: slimmer, the sloping ones turn.
        public Vector3[] SizeSprocketNormals(Vector3[] normals) { return slim < 1f ? Array.ConvertAll(normals, n => new Vector3(n.x / slim, n.y, n.z).normalized) : normals; }

        // The rows of guides on a sized link, from its middle: one row reaches from -y to y, two rows are x to y on both sides. None: y is 0.
        internal Vector2 GuideRows(Vector3[] link)
        {
            float from = float.PositiveInfinity, to = 0f;
            foreach (Vector3 point in link)
            {
                if (point.y < WheelSide + 0.015f * Scale) continue;
                from = Mathf.Min(from, Mathf.Abs(point.x));
                to = Mathf.Max(to, Mathf.Abs(point.x));
            }
            return to <= 0f ? Vector2.zero : new Vector2(from < 0.02f * slim * Scale ? 0f : from, to);
        }

        // Whether a wheel this far from the middle runs into a row of guides. Two tyres side by side have a groove between them that takes one.
        internal static bool OnGuides(Vector2 rows, float at, float width, bool duals)
        {
            if (rows.y <= 0f) return false;
            bool Meets(float a, float b)
            {
                if (duals && Mathf.Abs((a + b) / 2f - at) < Groove) return false;
                return Mathf.Min(b, at + width / 2f) - Mathf.Max(a, at - width / 2f) > 0.003f;
            }
            return rows.x <= 0f ? Meets(-rows.y, rows.y) : Meets(rows.x, rows.y) || Meets(-rows.y, -rows.x);
        }

        private const float Groove = 0.015f;        // m, how far off its middle a guide may run

        public Vector3[] SizeLink(Vector3[] points)
        {
            Vector3[] sized = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++) sized[i] = Placed(points[i]) * Scale;
            return sized;
        }

        // Which way the faces of a sized link look: a sloping face that gets longer turns.
        public Vector3[] SizeLinkNormals(Vector3[] points, Vector3[] normals, int[] triangles)
        {
            float[] from = new float[points.Length], to = new float[points.Length];
            for (int i = 0; i < points.Length; i++) from[i] = to[i] = points[i].x;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                float a = points[triangles[i]].x, b = points[triangles[i + 1]].x, c = points[triangles[i + 2]].x;
                float low = Mathf.Min(a, Mathf.Min(b, c)), high = Mathf.Max(a, Mathf.Max(b, c));
                for (int k = i; k < i + 3; k++)
                {
                    from[triangles[k]] = Mathf.Min(from[triangles[k]], low);
                    to[triangles[k]] = Mathf.Max(to[triangles[k]], high);
                }
            }
            Vector3[] turned = new Vector3[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                Vector3 n = normals[i];
                float length = to[i] - from[i];
                if (length > 1e-5f && Mathf.Abs(n.x) < 0.999f) n.x *= length / (length + Moved(to[i]) - Moved(from[i]));
                n.x /= slim;
                turned[i] = n.normalized;
            }
            return turned;
        }

        private Vector3 Placed(Vector3 p) { return new Vector3((p.x + Moved(p.x)) * slim, p.y, p.z); }

        // Where the width puts something this far from the middle, at 100% scale.
        private float Out(float away) { return (away + Grown(away)) * slim; }

        private float Moved(float x) { return x < 0f ? -Grown(-x) : Grown(x); }

        // How far the width moves a part of the link that is this far from the middle. A narrower link loses it where there is most room.
        private float Grown(float away)
        {
            float share = 0f, all = 0f;
            for (int i = 0; i < shape.Grow.Length; i += 3)
            {
                float length = shape.Grow[i + 1] - shape.Grow[i], part = side < 0f ? length : shape.Grow[i + 2];
                share += part * Mathf.Clamp01((away - shape.Grow[i]) / length);
                all += part;
            }
            return side * share / all;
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
