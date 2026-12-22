namespace BirdGame.Content.Models
{
    /// <summary>
    /// Detail level of the realistic builder (species with a BirdHeadProfile). Every level has the same parts, pivots, anatomy and wing fold
    /// levels; levels only change how finely the surfaces are cut and how many (larger) feather cards cover them.
    /// </summary>
    public sealed class BirdDetail
    {
        public string Name;
        /// <summary>Head grid: rings along the head and columns per side for crown, face and throat.</summary>
        public int HeadRings = 20, CrownCols = 4, FaceCols = 3, ThroatCols = 4;
        public int BillU = 10, BillV = 10, EyeSectors = 16;
        /// <summary>Card size factor for head/neck and body (the number of cards falls with the square).</summary>
        public float FaceCards = 1f, BodyCards = 1f;
        public int HackleSegs = 2, ContourSegs = 1;
        public int BodyU = 10, BodyV = 12, NeckU = 4, NeckV = 10;
        /// <summary>Flight feathers: segments along, vane columns; covert rows and their density.</summary>
        public int FlightSegs = 3, FlightCols = 2, CovertRows = 4;
        public float CovertCards = 1f, FlightCount = 1f;
        public int LegSides = 6, ToeSegs = 4, ClawSegs = 2;
        /// <summary>False: no contour cards (middle distance).</summary>
        public bool Cards = true;
        /// <summary>Wing fold variants. Must be equal in all levels: the animator of the full model also poses the middle one.</summary>
        public const int FoldLevels = 8;

        public static readonly BirdDetail Mid = new BirdDetail
        {
            Name = "mid", HeadRings = 11, CrownCols = 2, FaceCols = 2, ThroatCols = 2, BillU = 5, BillV = 6, EyeSectors = 7, FaceCards = 3.5f, BodyCards = 3.4f, HackleSegs = 1,
            BodyU = 7, BodyV = 8, NeckU = 2, NeckV = 7, FlightSegs = 2, FlightCols = 1, CovertRows = 3, CovertCards = 1.5f, FlightCount = 0.7f, LegSides = 4, ToeSegs = 2, ClawSegs = 1,
        };
        public static readonly BirdDetail Low = new BirdDetail
        {
            Name = "low", HeadRings = 16, CrownCols = 3, FaceCols = 3, ThroatCols = 3, BillU = 8, BillV = 8, EyeSectors = 16, FaceCards = 2.0f, BodyCards = 1.9f, HackleSegs = 1,
            BodyU = 8, BodyV = 10, NeckU = 3, NeckV = 8, FlightSegs = 2, FlightCols = 2, CovertRows = 3, CovertCards = 1.3f, FlightCount = 0.85f, LegSides = 5, ToeSegs = 3, ClawSegs = 2,
        };
        public static readonly BirdDetail Medium = new BirdDetail
        {
            Name = "medium", HeadRings = 22, CrownCols = 4, FaceCols = 4, ThroatCols = 4, BillU = 12, BillV = 10, EyeSectors = 18, FaceCards = 1.56f, BodyCards = 1.45f, HackleSegs = 2,
        };
        public static readonly BirdDetail High = new BirdDetail
        {
            Name = "high", HeadRings = 26, CrownCols = 4, FaceCols = 5, ThroatCols = 4, BillU = 16, BillV = 14, EyeSectors = 24, FaceCards = 1.25f, BodyCards = 1.25f, HackleSegs = 2, ContourSegs = 2,
            BodyU = 12, BodyV = 14, NeckU = 5, NeckV = 12, FlightSegs = 4, CovertRows = 5, CovertCards = 0.95f, LegSides = 7, ToeSegs = 5, ClawSegs = 3,
        };
        public static readonly BirdDetail Top = new BirdDetail
        {
            Name = "top", HeadRings = 36, CrownCols = 6, FaceCols = 7, ThroatCols = 6, BillU = 22, BillV = 18, EyeSectors = 32, FaceCards = 0.84f, BodyCards = 0.95f, HackleSegs = 2, ContourSegs = 2,
            BodyU = 14, BodyV = 16, NeckU = 6, NeckV = 14, FlightSegs = 5, CovertRows = 6, CovertCards = 0.8f, LegSides = 9, ToeSegs = 5, ClawSegs = 4,
        };
    }
}
