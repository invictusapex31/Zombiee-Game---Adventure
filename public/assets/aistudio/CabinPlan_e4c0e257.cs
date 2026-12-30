using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>An upright box in a cabin's own space (metres, the front faces -z).</summary>
    public readonly struct Box
    {
        public readonly float X0, X1, Y0, Y1, Z0, Z1;

        public Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            X0 = x0;
            X1 = x1;
            Y0 = y0;
            Y1 = y1;
            Z0 = z0;
            Z1 = z1;
        }

        public bool Over(float x, float z, float r)
        {
            float dx = x - Math.Max(X0, Math.Min(X1, x)), dz = z - Math.Max(Z0, Math.Min(Z1, z));
            return dx * dx + dz * dz < r * r || (x > X0 && x < X1 && z > Z0 && z < Z1);
        }
    }

    public enum Use
    {
        Door,
        Armchair,
        Bed,
        Lamp,
        Fire
    }

    /// <summary>Something to do with E, and where it is.</summary>
    public readonly struct Spot
    {
        public readonly Use Use;
        public readonly float X, Y, Z, Reach;
        public readonly int Which;

        public Spot(Use use, float x, float y, float z, float reach, int which = 0)
        {
            Use = use;
            X = x;
            Y = y;
            Z = z;
            Reach = reach;
            Which = which;
        }
    }

    /// <summary>
    /// The walls, floors and furniture of every cabin as plain rules: what holds you up, what is in
    /// the way, and where things are. Heights are above the cabin's base.
    /// </summary>
    public static class CabinPlan
    {
        public const float Floor = .17f, Loft = 2.7f, LoftUnder = 2.5f, LoftEdge = .1f;
        /// <summary>The inner faces of the walls.</summary>
        public const float InX = 2.78f, InZ = 1.86f;
        public const float DoorHalf = .58f, DoorTop = 2.25f, DoorZ = -2.17f;
        public const float StairX0 = 1.45f, StairX1 = 2.2f, StairFoot = 1.5f;
        /// <summary>What a walker can step up without jumping.</summary>
        public const float Step = .42f;
        /// <summary>How tall a walker is when it comes to fitting under things (they duck).</summary>
        public const float Body = 1.15f;
        /// <summary>Nothing of a cabin is farther than this from its middle.</summary>
        public const float Reach = 7f;

        public static readonly Box Fireplace = new Box(-InX, -2.25f, Floor, 6f, .05f, 1.45f);
        public static readonly Box Firewood = new Box(-InX, -2.35f, Floor, .7f, -.45f, 0f);
        public static readonly Box Armchair = new Box(-1.55f, -.82f, Floor, 1.1f, .95f, 1.68f);
        public static readonly Box Bookshelf = new Box(-.72f, .08f, Floor, 2.1f, 1.55f, InZ);
        public static readonly Box Table = new Box(.02f, .78f, Floor, .92f, .62f, 1.3f);
        public static readonly Box ChairSide = new Box(-.42f, -.06f, Floor, .66f, .76f, 1.12f);
        public static readonly Box ChairBack = new Box(.22f, .58f, Floor, .66f, 1.4f, 1.76f);
        public static readonly Box Stove = new Box(2.15f, InX, Floor, 1.08f, -InZ, -1.22f);
        public static readonly Box Counter = new Box(2.28f, InX, Floor, 1.05f, -1.22f, -.3f);
        public static readonly Box Shelves = new Box(2.34f, InX, Floor, 1.3f, .45f, InZ);
        public static readonly Box Bench = new Box(-2.6f, -1.5f, Floor, .62f, -InZ, -1.52f);
        public static readonly Box Bed = new Box(-1.95f, -1.0f, Loft, Loft + .48f, -1.75f, .0f);
        public static readonly Box Crate = new Box(-.88f, -.56f, Loft, Loft + .45f, -InZ, -1.54f);
        public static readonly Box Chest = new Box(.75f, 1.35f, Loft, Loft + .45f, -InZ, -1.45f);

        private static readonly Box[] Furniture =
        {
            Fireplace, Firewood, Armchair, Bookshelf, Table, ChairSide, ChairBack, Stove, Counter, Shelves, Bench,
            Bed, Crate, Chest
        };

        /// <summary>The lamps one can switch: on the table and in the loft.</summary>
        public static readonly (float X, float Y, float Z)[] Lamps = { (.3f, 1.22f, .98f), (-.72f, Loft + .72f, -1.7f) };

        public static readonly Spot[] Spots =
        {
            new Spot(Use.Door, 0f, 1.2f, DoorZ, 1.9f),
            new Spot(Use.Armchair, -1.18f, .7f, 1.3f, 1.25f),
            new Spot(Use.Bed, -1.45f, Loft + .5f, -.85f, 1.3f),
            new Spot(Use.Lamp, .3f, 1.1f, .98f, 1.25f, 0),
            new Spot(Use.Lamp, -.72f, Loft + .6f, -1.7f, 1.4f, 1),
            new Spot(Use.Fire, -2.3f, .6f, .75f, 1.5f)
        };

        /// <summary>Walls, posts and rails: in the way whatever the door does.</summary>
        private static readonly Box[] Walls = BuildWalls();

        private static Box[] BuildWalls()
        {
            const float low = -3f, top = 3f;
            var walls = new List<Box>
            {
                // Sides and back.
                new Box(-3.18f, -InX, low, top, -2.28f, 2.28f), new Box(InX, 3.18f, low, top, -2.28f, 2.28f),
                new Box(-3.18f, 3.18f, low, top, InZ, 2.28f),
                // The front, with the doorway left open. Windows are glass: nothing passes them.
                new Box(-3.18f, -DoorHalf, low, top, -2.28f, -InZ), new Box(DoorHalf, 3.18f, low, top, -2.28f, -InZ),
                new Box(-DoorHalf, DoorHalf, DoorTop, top, -2.28f, -InZ),
                // Porch posts, rails and the porch roof.
                new Box(-3.18f, -3.02f, Floor, 2.7f, -4.03f, -3.87f), new Box(-1.23f, -1.07f, Floor, 2.7f, -4.03f, -3.87f),
                new Box(1.07f, 1.23f, Floor, 2.7f, -4.03f, -3.87f), new Box(3.02f, 3.18f, Floor, 2.7f, -4.03f, -3.87f),
                new Box(-3.1f, -1.15f, Floor, 1.02f, -4.0f, -3.9f), new Box(1.15f, 3.1f, Floor, 1.02f, -4.0f, -3.9f),
                new Box(-3.6f, 3.6f, 2.65f, 2.85f, -4.25f, -3.4f), new Box(-3.6f, 3.6f, 2.85f, 3.1f, -3.4f, -2.3f),
                // The chimney above the roof.
                new Box(-2.35f, -1.45f, 4.1f, 6.9f, -1.4f, -.6f),
                // The railing of the loft, open where the stairs arrive.
                new Box(-InX, StairX0 - .02f, Loft, Loft + .95f, LoftEdge - .08f, LoftEdge),
                new Box(StairX1, InX, Loft, Loft + .95f, LoftEdge - .08f, LoftEdge)
            };
            return walls.ToArray();
        }

        /// <summary>Things one can stand on, each solid from its top down.</summary>
        private static readonly Box[] Decks =
        {
            new Box(-3.18f, 3.18f, -3f, Floor, -2.28f, 2.28f),
            new Box(-3.32f, 3.32f, -3f, Floor, -4.12f, -2.28f),
            new Box(-.95f, .95f, -3f, .045f, -4.55f, -4.12f),
            new Box(-.95f, .95f, -3f, -.135f, -4.95f, -4.55f),
            new Box(-.95f, .95f, -3f, -.315f, -5.35f, -4.95f),
            new Box(-.95f, .95f, -3f, -.495f, -5.75f, -5.35f),
            new Box(-.95f, .95f, -3f, -.675f, -6.15f, -5.75f),
            new Box(-InX, InX, LoftUnder, Loft, -InZ, LoftEdge),
        };

        /// <summary>The top of the roof over this x.</summary>
        public static float RoofY(float x) => 2.72f + 3.05f * (1f - Math.Min(Math.Abs(x), 3.75f) / 3.75f);

        private static bool UnderRoof(float x, float z) => Math.Abs(x) < 3.75f && Math.Abs(z) < 3f;

        public static bool Indoors(float x, float y, float z) =>
            Math.Abs(x) < InX + .1f && Math.Abs(z) < InZ + .2f && y > -.5f && y < RoofY(x);

        private static float StairY(float z) =>
            Floor + (Loft - Floor) * Math.Max(0f, Math.Min(1f, (StairFoot - z) / (StairFoot - LoftEdge)));

        private static bool OnStair(float x, float z) => x > StairX0 && x < StairX1 && z > LoftEdge && z < StairFoot;

        /// <summary>
        /// The highest thing here that holds up someone whose feet are at <paramref name="feet"/>, or
        /// minus infinity.
        /// </summary>
        public static float Support(float x, float z, float feet)
        {
            float best = float.NegativeInfinity, reach = feet + Step;
            foreach (Box d in Decks)
                if (d.Y1 <= reach && d.Y1 > best && x >= d.X0 && x <= d.X1 && z >= d.Z0 && z <= d.Z1)
                    best = d.Y1;
            if (OnStair(x, z))
            {
                float y = StairY(z);
                if (y <= reach && y > best) best = y;
            }
            foreach (Box f in Furniture)
                if (f.Y1 <= reach && f.Y1 > best && x >= f.X0 && x <= f.X1 && z >= f.Z0 && z <= f.Z1)
                    best = f.Y1;
            if (UnderRoof(x, z))
            {
                float roof = RoofY(x);
                if (roof <= reach && roof > best) best = roof;
            }
            return best;
        }

        private static bool Spans(in Box b, float low, float high) => b.Y0 < high && b.Y1 > low;

        /// <summary>Would a walker of this girth, feet here, be inside something?</summary>
        public static bool Blocked(float x, float feet, float z, float radius, bool doorOpen)
        {
            if (x * x + z * z > Reach * Reach) return false;
            float low = feet + Step, high = feet + Body;
            foreach (Box b in Walls)
                if (Spans(b, low, high) && b.Over(x, z, radius))
                    return true;
            foreach (Box b in Decks)
                if (Spans(b, low, high) && b.Over(x, z, radius * .5f))
                    return true;
            foreach (Box b in Furniture)
                if (Spans(b, low, high) && b.Over(x, z, radius))
                    return true;
            if (!doorOpen && low < DoorTop && high > Floor && new Box(-DoorHalf, DoorHalf, Floor, DoorTop, -2.25f, -2.09f).Over(x, z, radius))
                return true;
            // The stairs are solid underneath.
            if (x > StairX0 - radius * .4f && x < StairX1 + radius * .4f && z > LoftEdge && z < StairFoot && StairY(z) > low && feet + Body > Floor)
                return true;
            // The roof, its two gable walls included: a skin that is in the way from either side.
            if (UnderRoof(x, z))
            {
                float inner = RoofY(Math.Abs(x) + radius) - .14f, outer = RoofY(Math.Max(0f, Math.Abs(x) - radius));
                if (high > inner && low < outer) return true;
                bool gable = Math.Abs(z) + radius > InZ && Math.Abs(z) - radius < 2.28f && Math.Abs(x) < InX + radius;
                if (gable && high > 3f && low < outer) return true;
            }
            return false;
        }

        /// <summary>The lowest thing overhead, for someone inside: the loft's floor or the roof.</summary>
        public static float CeilingAt(float x, float feet, float z)
        {
            if (!Indoors(x, feet, z)) return float.PositiveInfinity;
            if (feet < LoftUnder - .6f && z < LoftEdge) return LoftUnder;
            return RoofY(x) - .14f;
        }

        public static (float x, float z) ToLocal(in Cabin cabin, float x, float z)
        {
            double turn = cabin.Yaw * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), dx = x - cabin.X, dz = z - cabin.Z;
            return (dx * cos - dz * sin, dx * sin + dz * cos);
        }

        public static (float x, float z) ToWorld(in Cabin cabin, float x, float z)
        {
            double turn = cabin.Yaw * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            return (cabin.X + x * cos + z * sin, cabin.Z - x * sin + z * cos);
        }

        /// <summary>
        /// The height a cabin stands at: high enough that no ground shows through its floor, and never
        /// under water.
        /// </summary>
        public static float Base(WorldData world, in Cabin cabin)
        {
            float high = WorldData.WaterLevel + .2f;
            for (float x = -3f; x <= 3f; x += .5f)
            for (float z = -2.1f; z <= 2.11f; z += .5f)
            {
                var at = ToWorld(cabin, x, z);
                high = Math.Max(high, world.Height(at.x, at.z) - .1f);
            }
            return high;
        }
    }
}
