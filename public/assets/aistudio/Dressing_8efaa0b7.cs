using System.Collections.Generic;

namespace Wildbrush.Core
{
    /// <summary>Which painted picture a standing card shows.</summary>
    public enum PlantKind
    {
        Pine,
        Grass,
        Bush,
        Fern,
        Flower
    }

    /// <summary>One painted card standing on the ground.</summary>
    public struct Plant
    {
        public PlantKind Kind;
        /// <summary>Which of the painted pictures of this kind.</summary>
        public int Look;
        public float X, Y, Z, Width, Height, Yaw, R, G, B;
        /// <summary>Stable name of this plant, so that a plant already there does not grow in twice.</summary>
        public long Id;

        public static Plant At(PlantKind kind, int look, float x, float y, float z, float width, float height) =>
            new Plant { Kind = kind, Look = look, X = x, Y = y, Z = z, Width = width, Height = height, R = 1, G = 1, B = 1 };
    }

    public struct Rock
    {
        public float X, Y, Z, Sx, Sy, Sz, R, G, B, Turn;
    }

    /// <summary>A soft puff, speck or glow hanging in the air.</summary>
    public struct Wisp
    {
        public float X, Y, Z, Width, Height, R, G, B, A;
    }

    /// <summary>The ground the scenery is laid on.</summary>
    public interface ILand
    {
        float Height(float x, float z);
    }
}
