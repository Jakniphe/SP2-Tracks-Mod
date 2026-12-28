using UnityEngine;

namespace Tracks
{
    public enum BogieStyle { Vvss, Hvss, Leaf, Churchill, Torsion }

    // The measures of each kind of bogie, in metres at 100% size and degrees below level. Same as in tools/scripts/vvss.py, hvss.py, leaf.py and churchill.py.
    internal sealed class BogieShape
    {
        public const float MountRoom = 0.012f;          // from the edge of the track to the hull, as on the sprocket

        public BogieStyle Style;
        public string PartTypeId, Name, Icon, Description, Paint;
        public int Slots;
        public (string Name, string Model)[] Pieces;
        public float Gudgeon;                           // of each arm, ahead of and behind the middle
        public float Arm;                               // from there to the axle
        public float Droop, Up;                         // an arm with nothing under its wheel, and all the way up
        public float TrackWidth;                        // that the model's mount is made for
        public float NearestMount;                      // from the middle of the wheels to the hull
        public float MountFrom;                         // what lies further in than this belongs to the mount
        public float MountHeight;
        public bool TopPoint, Pairs;                    // a connection point on top; two wheels on each axle, one on each side of the arm
        public float PairGap;                           // room between those two
        public bool Adjustable;                         // has Wheel Spacing and Wheel Gap
        public float LoadMass;                          // kg more at full Load, without the leaves
        public float Mass, WidthMass, ArmMass, MountMass, WeightHeight;      // kg, and kg for each metre more
        public float RollerHeight, RollerRadius, RollerHalf, RollerMass;     // the return roller on top: its axle, half its width, and kg with its mount; radius 0 for none
        public Vector2[] Side, Outer;                   // for the collider: outline at the hull and at the outer face (z, y)
        public float OuterFace;

        public float TreadRadius, WheelMass;            // of its own wheels; kg for the pair at that size

        public bool Leaf => Style == BogieStyle.Leaf;   // one spring for both wheels
        public bool Flanged => Style == BogieStyle.Churchill;   // for flanged wheels
        public bool Torsion => Style == BogieStyle.Torsion;     // an arm on a bar through the hull
        public bool Single => Flanged || Torsion;       // one axle
        public int FirstWheel => TopPoint ? 2 : 1;
        public int Wheels => Single ? 1 : Pairs ? 4 : 2;
        public float Mount => TrackWidth / 2f + MountRoom;
        public int End(int point) { return Single ? 1 : (point - FirstWheel) % 2; }                 // 0 front, 1 rear
        public int Across(int point) { return !Pairs || point < FirstWheel ? -1 : FirstWheel + (point - FirstWheel + 2) % 4; }     // the point on the other side of the same arm
        public float WheelSide(int point) { return !Pairs ? 0f : point - FirstWheel < 2 ? 1f : -1f; }   // outside or inside of the arm

        private static readonly Vector2[] VvssOutline =
        {
            new Vector2(-.175f, .412f), new Vector2(.175f, .412f), new Vector2(.175f, .275f), new Vector2(.125f, -.025f), new Vector2(.075f, -.065f),
            new Vector2(-.075f, -.065f), new Vector2(-.125f, -.025f), new Vector2(-.175f, .275f)
        };

        // The leg, a little wider at the top for the housing's cut corners.
        private static readonly Vector2[] VvssLeg =
        {
            new Vector2(-.150f, .412f), new Vector2(.150f, .412f), new Vector2(.140f, .255f), new Vector2(.110f, -.025f), new Vector2(.075f, -.062f),
            new Vector2(-.075f, -.062f), new Vector2(-.110f, -.025f), new Vector2(-.140f, .255f)
        };

        public static readonly BogieShape Vvss = new BogieShape
        {
            Style = BogieStyle.Vvss, PartTypeId = "Tracks-Bogie-1", Name = "VVSS Bogie", Icon = "VvssBogie", Slots = 5, Paint = "6,6,4,4,4",
            Description = "A tank suspension for two wheels, as on the M4 Sherman. Bolt its inner side to the hull and put a wheel on each axle, between the arms. (Tracks mod: a craft with this part needs the mod to open.)",
            Pieces = new[]
            {
                ("Bracket", "vvss_bracket"), ("ArmFront", "vvss_arm"), ("ArmRear", "vvss_arm_rear"), ("LeverFront", "vvss_lever"), ("LeverRear", "vvss_lever_rear"),
                ("Seat", "vvss_seat"), ("SpringFront", "vvss_spring"), ("SpringRear", "vvss_spring"), (BogieModel.RollerMount, "vvss_roller_mount"), (BogieModel.Roller, "vvss_roller"), (BogieModel.RollerLid, "vvss_roller_lid")
            },
            Gudgeon = 0.065f, Arm = 0.33f, Droop = 35f, Up = 0f, TrackWidth = 0.405f, NearestMount = 0.195f, MountFrom = 0.1905f, MountHeight = 0.25f,
            TopPoint = true, Adjustable = true, Mass = 314.5f, WidthMass = 62.8f, ArmMass = 113.2f, MountMass = 953.8f, WeightHeight = 0.165f,
            RollerHeight = 0.455f, RollerRadius = 0.08f, RollerHalf = 0.064f, RollerMass = 17.1f,
            Side = VvssOutline, Outer = VvssLeg, OuterFace = 0.19f
        };

        public static readonly BogieShape Hvss = new BogieShape
        {
            Style = BogieStyle.Hvss, PartTypeId = "Tracks-Bogie-2", Name = "HVSS Bogie", Icon = "HvssBogie", Slots = 7, Paint = "6,6,6,4,4,4,4",
            Description = "A tank suspension for two pairs of wheels, as on the M4A3E8. Bolt its inner side to the hull and put a wheel on each side of both arms. The track's guides run between them. (Tracks mod: a craft with this part needs the mod to open.)",
            Pieces = new[]
            {
                ("Bracket", "hvss_bracket"), ("ArmFront", "hvss_arm"), ("ArmRear", "hvss_arm"), ("SeatFront", "hvss_seat"), ("SeatRear", "hvss_seat"),
                ("SleeveOuter", "hvss_sleeve"), ("SleeveInner", "hvss_sleeve"), ("Tube", "hvss_tube"), ("Rod", "hvss_rod")
            },
            Gudgeon = 0.075f, Arm = 0.38160f, Droop = 40f, Up = 10f, TrackWidth = 0.585f, NearestMount = 0.272f, MountFrom = 0.24f, MountHeight = 0.2f,
            Pairs = true, PairGap = 0.07f, Mass = 339.4f, MountMass = 281.8f, WeightHeight = 0.102f,
            Side = new[]
            {
                new Vector2(-.140f, .420f), new Vector2(.140f, .420f), new Vector2(.165f, .395f), new Vector2(.165f, -.085f), new Vector2(.140f, -.110f),
                new Vector2(-.140f, -.110f), new Vector2(-.165f, -.085f), new Vector2(-.165f, .395f)
            },
            Outer = new[]
            {
                new Vector2(-.120f, .055f), new Vector2(.120f, .055f), new Vector2(.145f, .030f), new Vector2(.145f, -.030f), new Vector2(.120f, -.055f),
                new Vector2(-.120f, -.055f), new Vector2(-.145f, -.030f), new Vector2(-.145f, .030f)
            },
            OuterFace = 0.09f
        };

        public static readonly BogieShape LeafSpring = new BogieShape
        {
            Style = BogieStyle.Leaf, PartTypeId = "Tracks-Bogie-3", Name = "Leaf Spring Bogie", Icon = "LeafBogie", Slots = 6, Paint = "6,6,6,4,4,4",
            Description = "A tank suspension for two big wheels that share one leaf spring, as on the Panzer 38(t). Bolt its inner side to the hull and put a wheel on each axle. (Tracks mod: a craft with this part needs the mod to open.)",
            Pieces = new[]
            {
                ("Bracket", "leaf_bracket"), ("ArmFront", "leaf_arm"), ("ArmRear", "leaf_arm_rear"), ("Clamp", "leaf_clamp"), (BogieModel.Leaves, "")
            },
            Gudgeon = 0.085f, Arm = 0.352f, Droop = 30f, Up = 2f, TrackWidth = 0.30f, NearestMount = 0.162f, MountFrom = 0.1505f, MountHeight = 0.1f,
            Mass = 76.9f, WidthMass = -254.4f, ArmMass = 60.8f, MountMass = 291.1f, LoadMass = 19.6f, WeightHeight = 0.06f,
            Side = new[]
            {
                new Vector2(-.185f, .250f), new Vector2(.185f, .250f), new Vector2(.215f, .090f), new Vector2(.150f, -.030f), new Vector2(.100f, -.075f),
                new Vector2(-.100f, -.075f), new Vector2(-.150f, -.030f), new Vector2(-.215f, .090f)
            },
            Outer = new[]
            {
                new Vector2(-.052f, .180f), new Vector2(.052f, .180f), new Vector2(.130f, .040f), new Vector2(.125f, -.030f), new Vector2(.100f, -.046f),
                new Vector2(-.100f, -.046f), new Vector2(-.125f, -.030f), new Vector2(-.130f, .040f)
            },
            OuterFace = -0.068f
        };

        // The gudgeon is the arm's shaft, ahead of the axle; the origin lies over the axle as it stands under load.
        public static readonly BogieShape Churchill = new BogieShape
        {
            Style = BogieStyle.Churchill, PartTypeId = "Tracks-Bogie-4", Name = "Churchill Bogie", Icon = "ChurchillBogie", Slots = 5, Paint = "6,6,4,4,4",
            Description = "A tank suspension for one axle, as on the Churchill, with coil springs over it. Bolt its inner side to the hull and put a Flanged Wheel on its axle: it runs on the rails of the British WWI track, or of any track with Rail guides, and fits itself to them. (Tracks mod: a craft with this part needs the mod to open.)",
            Pieces = new[] { ("Bracket", "churchill_bracket"), ("Arm", "churchill_arm"), ("Wheels", "churchill_wheels"), ("Springs", "churchill_springs") },
            Gudgeon = -0.200f, Arm = 0.21732f, Droop = 38.41f, Up = 5.28f, TrackWidth = 0.52f, NearestMount = 0.242f, MountFrom = 0.170f, MountHeight = 0.12f,
            TopPoint = true, Mass = 172f, MountMass = 130f, WeightHeight = 0.05f, TreadRadius = 0.130f, WheelMass = 61f,
            Side = new[]
            {
                new Vector2(-.176f, .252f), new Vector2(-.158f, .270f), new Vector2(.262f, .270f), new Vector2(.280f, .252f), new Vector2(.280f, .003f), new Vector2(.252f, -.025f),
                new Vector2(-.158f, -.025f), new Vector2(-.176f, .003f)
            },
            Outer = new[]
            {
                new Vector2(-.176f, .200f), new Vector2(-.158f, .224f), new Vector2(.262f, .224f), new Vector2(.280f, .200f), new Vector2(.262f, .100f), new Vector2(.225f, -.045f),
                new Vector2(.165f, -.045f), new Vector2(-.176f, .160f)
            },
            OuterFace = 0.106f
        };

        // The bar runs on into the hull, where it can't be seen; its weight counts.
        public static readonly BogieShape TorsionBar = new BogieShape
        {
            Style = BogieStyle.Torsion, PartTypeId = "Tracks-Bogie-5", Name = "Torsion Bar", Icon = "TorsionBar", Slots = 4, Paint = "6,6,4,4",
            Description = "A tank suspension for one wheel, as on most tanks since the Second World War: a swinging arm on a bar that twists inside the hull. Bolt its plate to the hull and put a wheel on the axle. (Tracks mod: a craft with this part needs the mod to open.)",
            Pieces = new[] { ("Bracket", "torsion_bracket"), ("Arm", "torsion_arm") },
            Gudgeon = 0f, Arm = 0.36f, Droop = 42f, Up = -10f, TrackWidth = 0.405f, NearestMount = 0.160f, MountFrom = 0.10f, MountHeight = 0f,
            Mass = 57.8f, ArmMass = 16f, MountMass = 35.6f, WeightHeight = 0f,
            Side = Octagon(0.105f), Outer = Octagon(0.062f), OuterFace = -0.1225f
        };

        private static Vector2[] Octagon(float radius)
        {
            Vector2[] corners = new Vector2[8];
            for (int i = 0; i < corners.Length; i++) corners[i] = new Vector2(-Mathf.Cos((i + 0.5f) * Mathf.PI / 4f), Mathf.Sin((i + 0.5f) * Mathf.PI / 4f)) * radius;
            return corners;
        }

        public static readonly BogieShape[] All = { Vvss, Hvss, LeafSpring, Churchill, TorsionBar };
    }
}
