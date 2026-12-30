using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>The maps every world has. What brushes grow is in <see cref="WorldData.Painted"/>.</summary>
    public enum Layer
    {
        Water,
        Sea,
        Cliff,
        /// <summary>Painted ground, see <see cref="GroundPaint"/>.</summary>
        Ground
    }

    public enum GroundKind
    {
        Auto,
        Sand,
        Grass,
        Rock
    }

    /// <summary>One cell of painted ground: what, and how strongly, in one byte. 0 is untouched.</summary>
    public static class GroundPaint
    {
        public const int Strongest = 63;

        public static byte Pack(GroundKind kind, int strength)
        {
            strength = Math.Max(0, Math.Min(Strongest, strength));
            return kind == GroundKind.Auto || strength == 0 ? (byte)0 : (byte)(((int)kind << 6) | strength);
        }

        public static GroundKind Kind(byte cell) => (GroundKind)(cell >> 6);
        public static int Strength(byte cell) => cell & Strongest;
    }

    public struct Cabin
    {
        public float X, Z, Yaw; // yaw in degrees
    }

    /// <summary>Where and how the walker was when they last went back to painting.</summary>
    public struct Departure
    {
        public float X, Y, Z, Yaw, Pitch;
        public bool Flying;
        /// <summary>One more than the number of the thing one sat rowing in; 0 on foot.</summary>
        public int Boat;
    }

    /// <summary>
    /// The painted world: a grid of one metre cells, a list of cabins and a seed. No Unity types, so
    /// it can be tested and saved.
    /// </summary>
    public sealed class WorldData : ILand
    {
        public const int Size = 384;           // cells each way
        public const float Half = Size / 2f;   // the grid runs from -Half to +Half
        public const float WalkRadius = 165f;  // about two minutes on foot across
        public const float WaterLevel = -.78f, Bed = -1.7f;
        public const int Layers = 4;
        public const float CliffHeight = 6f;
        public const int MostPainted = 16;

        /// <summary>Land raised or lowered, in sixteenths of a metre. The hills brush stops at
        /// <see cref="HillsTop"/>; the other brushes may go as far down as up.</summary>
        public readonly short[] Land = new short[Size * Size];
        public const float LandStep = 1f / 16f;
        public const int HillsTop = 255 * 4;
        /// <summary>Water, sea and cliff 0 to 255; ground as <see cref="GroundPaint"/> packs it.</summary>
        public readonly byte[][] Maps = new byte[Layers][];
        /// <summary>Where the brushes that grow things were, in the order they were first used.</summary>
        public readonly List<PaintLayer> Painted = new List<PaintLayer>();
        public readonly List<Cabin> Cabins = new List<Cabin>();
        public readonly List<Thing> Things = new List<Thing>();
        /// <summary>How far each spot is from the sea's shore.</summary>
        public readonly Coast Coast;
        public int Seed;
        /// <summary>Not part of the painting: undo leaves it alone and <see cref="SameAs"/> ignores it.</summary>
        public Departure? Left;
        /// <summary>The time of day, 0 to 24, and whether the clock stands.</summary>
        public float Hour = DayClock.Start;
        public bool Stopped;

        public WorldData(int seed)
        {
            Seed = seed;
            Coast = new Coast(this);
            for (int i = 0; i < Layers; i++) Maps[i] = new byte[Size * Size];
        }

        public static int Cell(int x, int z) => z * Size + x;

        /// <summary>A layer at a point, blended between cells, 0 to 255.</summary>
        public float Sample(Layer layer, float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            byte[] map = Maps[(int)layer];
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : map[Cell(a, b)];
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }

        /// <summary>How far the land here was raised or lowered, in metres.</summary>
        public float LandAt(float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : Land[Cell(a, b)];
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return (near + (far - near) * fz) * LandStep;
        }

        /// <summary><see cref="LandAt"/> of the hand-shaped cells alone: those that are no whole quarter metres.</summary>
        internal float ShapedAt(float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size || (Land[Cell(a, b)] & 3) == 0 ? 0f : Land[Cell(a, b)];
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return (near + (far - near) * fz) * LandStep;
        }

        /// <summary>The painted ground of the cell under this point; 0 where none.</summary>
        public byte GroundCell(float x, float z)
        {
            int ix = (int)Math.Floor(x + Half), iz = (int)Math.Floor(z + Half);
            return ix < 0 || iz < 0 || ix >= Size || iz >= Size ? (byte)0 : Maps[(int)Layer.Ground][Cell(ix, iz)];
        }

        public PaintLayer Find(string id)
        {
            foreach (PaintLayer layer in Painted)
                if (layer.Id == id)
                    return layer;
            return null;
        }

        /// <summary>One brush's paint at a point, 0 to 255.</summary>
        public float Sample(string id, float x, float z) => Find(id)?.Sample(x, z) ?? 0f;

        /// <summary>The strongest paint here among the brushes that give cover, 0 to 1.</summary>
        public float Cover(float x, float z)
        {
            float most = 0f;
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && layer.Recipe.Woods)
                    most = Math.Max(most, layer.Sample(x, z) / 255f);
            return most;
        }

        /// <summary>The strongest paint here among the brushes that bring this animal, 0 to 1.</summary>
        public float Attraction(Draws animal, float x, float z)
        {
            float most = 0f;
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && (layer.Recipe.Attracts & animal) != 0)
                    most = Math.Max(most, layer.Sample(x, z) / 255f);
            return most;
        }

        /// <summary>Is stony ground painted here, however faintly?</summary>
        public bool Stony(float x, float z)
        {
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && layer.Recipe.Ground == GroundLook.Stones && layer.Sample(x, z) > .3f)
                    return true;
            return false;
        }

        /// <summary>Take away everything painted and built.</summary>
        public void Clear()
        {
            foreach (byte[] map in Maps) Array.Clear(map, 0, map.Length);
            Array.Clear(Land, 0, Land.Length);
            // The layers stay, so that undo still finds them.
            foreach (PaintLayer layer in Painted) Array.Clear(layer.Tiles, 0, layer.Tiles.Length);
            Cabins.Clear();
            Things.Clear();
            Coast.Dirty();
            CliffChanged();
        }

        /// <summary>The meadow before anyone painted on it: gentle, never below the water.</summary>
        public float Base(float x, float z)
        {
            float ox = (Seed % 97) * 13.1f, oz = (Seed % 89) * 7.7f;
            float h = .1f + Noise.Value(x * .045f + ox, z * .045f + oz) * 1.3f + Noise.Value(x * .13f + oz, z * .13f + ox) * .35f;
            float r = (float)Math.Sqrt(x * x + z * z);
            // Past the walking ground the land rises into wooded hills.
            h += Noise.Smooth(WalkRadius + 5, WalkRadius + 110, r) * (7f + 9f * Noise.Value(x * .02f + ox, z * .02f));
            return h;
        }

        /// <summary>Metres inland to sea: positive out at sea, far below zero when there is none.</summary>
        public float Shore(float x, float z) => Coast.At(x, z);

        /// <summary>How deep the sea is this far from its shore: a shallow shelf, then deeper.</summary>
        public static float SeaDepth(float out_) => .04f + .9f * Noise.Smooth(0f, 6f, out_) + 2.7f * Noise.Smooth(5f, 24f, out_);

        private bool cliffStale = true, anyCliff;

        public void CliffChanged() => cliffStale = true;

        /// <summary>Is there any cliff? Most worlds have none, and heights are asked for all the time.</summary>
        public bool AnyCliff
        {
            get
            {
                if (!cliffStale) return anyCliff;
                cliffStale = false;
                anyCliff = false;
                foreach (byte v in Maps[(int)Layer.Cliff])
                    if (v > 0)
                        return anyCliff = true;
                return false;
            }
        }

        /// <summary>The cliff brush's say at a point, 0 to 1, with a ragged edge.</summary>
        public float CliffAt(float x, float z)
        {
            if (!AnyCliff) return 0f;
            float wx = x + (Noise.Value(x * .3f, z * .3f) - .5f) * 3f + (Noise.Value(x * .11f + 7f, z * .11f) - .5f) * 4f;
            float wz = z + (Noise.Value(z * .3f + 40f, x * .3f) - .5f) * 3f + (Noise.Value(z * .11f + 2f, x * .11f) - .5f) * 4f;
            return Sample(Layer.Cliff, wx, wz) / 255f;
        }

        /// <summary>
        /// On the steep face of a cliff, where nothing grows: the painted band, or any steep slope of shaped land.
        /// Only shaped land is asked for its slope, so worlds from before keep every tree and blade.
        /// </summary>
        public bool OnWall(float x, float z)
        {
            float c = CliffAt(x, z);
            if (c > .3f && c < .72f) return true;
            if (ShapedAt(x, z) == 0f) return false;
            const float r = .75f;
            float gx = (Height(x + r, z) - Height(x - r, z)) / (2 * r), gz = (Height(x, z + r) - Height(x, z - r)) / (2 * r);
            // Steeper than any hill is (hills are Land too): the Hills brush reaches about .9.
            return gx * gx + gz * gz > 1.15f * 1.15f;
        }

        public float Height(float x, float z)
        {
            float h = Base(x, z) + LandAt(x, z);
            float shore = Coast.At(x, z);
            if (shore >= 0f) h = WaterLevel - SeaDepth(shore);
            else if (shore > -13f)
            {
                // The beach rises gently from the water, then gives way to the land behind it.
                float beach = WaterLevel - shore * .085f + (Noise.Value(x * .35f, z * .35f) - .5f) * .12f * Math.Min(1f, -shore * .4f);
                float inland = Noise.Smooth(6f, 13f, -shore);
                // The beach gives way to land shaped by hand, so that raising and digging show at once.
                h = beach + (h - beach) * inland + ShapedAt(x, z) * (1f - inland);
            }
            float cliff = CliffAt(x, z);
            if (cliff > .08f)
            {
                // Broad strength, so that ends come out round and tops fall away towards them.
                float broad = (cliff + CliffAt(x - 3.5f, z) + CliffAt(x + 3.5f, z) + CliffAt(x, z - 3.5f) + CliffAt(x, z + 3.5f)) * .2f;
                float top = Math.Max(h, WaterLevel) + CliffHeight * (.62f + .38f * Noise.Smooth(.45f, .92f, broad)) + Noise.Value(x * .09f, z * .09f) * 2f - .6f;
                // Scree sloping into the land, then the wall, then a rounded brow.
                float shape = Noise.Smooth(.08f, .44f, cliff) * .24f + Noise.Smooth(.42f, .58f, cliff) * .6f + Noise.Smooth(.55f, .95f, cliff) * .16f;
                h += (top - h) * shape;
            }
            // The banks wander a little, so a straight drag does not leave a ruled edge.
            float wx = x + (Noise.Value(x * .16f, z * .16f) - .5f) * 4.5f, wz = z + (Noise.Value(z * .16f + 40f, x * .16f) - .5f) * 4.5f;
            float water = Sample(Layer.Water, wx, wz) / 255f;
            if (water <= 0f) return h;
            float carved = h + (Bed - h) * Noise.Smooth(.12f, .75f, water);
            return shore > 0f ? Math.Min(h, carved) : carved;
        }

        public bool Underwater(float x, float z) => Height(x, z) < WaterLevel;

        public WorldData Clone()
        {
            var copy = new WorldData(Seed);
            for (int i = 0; i < Layers; i++) Array.Copy(Maps[i], copy.Maps[i], Maps[i].Length);
            Array.Copy(Land, copy.Land, Land.Length);
            foreach (PaintLayer layer in Painted) copy.Painted.Add(layer.Clone());
            copy.Cabins.AddRange(Cabins);
            copy.Things.AddRange(Things);
            copy.Left = Left;
            copy.Hour = Hour;
            copy.Stopped = Stopped;
            return copy;
        }

        public bool SameAs(WorldData other)
        {
            if (Seed != other.Seed || Cabins.Count != other.Cabins.Count) return false;
            for (int i = 0; i < Cabins.Count; i++)
                if (!Cabins[i].Equals(other.Cabins[i]))
                    return false;
            if (Things.Count != other.Things.Count) return false;
            for (int i = 0; i < Things.Count; i++)
                if (!Things[i].Equals(other.Things[i]))
                    return false;
            if (!((ReadOnlySpan<short>)Land).SequenceEqual(other.Land)) return false;
            for (int i = 0; i < Layers; i++)
                if (!((ReadOnlySpan<byte>)Maps[i]).SequenceEqual(other.Maps[i]))
                    return false;
            // A layer that was painted and wiped again is as good as none.
            foreach (PaintLayer layer in Painted)
                if (!layer.SamePaint(other.Find(layer.Id)))
                    return false;
            foreach (PaintLayer layer in other.Painted)
                if (Find(layer.Id) == null && !layer.Empty)
                    return false;
            return true;
        }
    }
}
