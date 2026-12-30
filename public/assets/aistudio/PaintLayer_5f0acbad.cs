using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// Where one brush was, 0 to 255 for each cell, kept only for the tiles that have paint. The layer
    /// carries its recipe, so that the world opens elsewhere.
    /// </summary>
    public sealed class PaintLayer
    {
        public const int Tile = 32, Across = WorldData.Size / Tile, TileCells = Tile * Tile;

        public readonly string Id;
        /// <summary>Null if the text could not be understood: the layer is then kept, but not drawn.</summary>
        public readonly BrushRecipe Recipe;
        /// <summary>The recipe as the world's file has it, saved again just so.</summary>
        public readonly string Text;
        /// <summary>Null where nothing is painted.</summary>
        public readonly byte[][] Tiles = new byte[Across * Across][];

        public PaintLayer(BrushRecipe recipe)
        {
            Id = recipe.Id;
            Recipe = recipe;
            Text = BrushFile.Write(recipe);
        }

        public PaintLayer(string id, string text)
        {
            Id = id;
            Text = text;
            BrushRecipe read = BrushFile.Read(text, new List<string>());
            Recipe = read != null && read.Id == id ? read : null;
        }

        private PaintLayer(PaintLayer other)
        {
            Id = other.Id;
            Recipe = other.Recipe;
            Text = other.Text;
            for (int i = 0; i < Tiles.Length; i++) Tiles[i] = (byte[])other.Tiles[i]?.Clone();
        }

        public PaintLayer Clone() => new PaintLayer(this);

        public byte At(int x, int z)
        {
            byte[] tile = Tiles[z / Tile * Across + x / Tile];
            return tile == null ? (byte)0 : tile[z % Tile * Tile + x % Tile];
        }

        public void Set(int x, int z, byte value)
        {
            int t = z / Tile * Across + x / Tile;
            if (Tiles[t] == null)
            {
                if (value == 0) return;
                Tiles[t] = new byte[TileCells];
            }
            Tiles[t][z % Tile * Tile + x % Tile] = value;
        }

        /// <summary>The strength at a point in metres, blended between cells, 0 to 255.</summary>
        public float Sample(float x, float z)
        {
            float gx = x + WorldData.Half - .5f, gz = z + WorldData.Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float Read(int a, int b) => a < 0 || b < 0 || a >= WorldData.Size || b >= WorldData.Size ? 0f : At(a, b);
            float near = Read(ix, iz) + (Read(ix + 1, iz) - Read(ix, iz)) * fx;
            float far = Read(ix, iz + 1) + (Read(ix + 1, iz + 1) - Read(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }

        public static bool Blank(byte[] tile)
        {
            if (tile == null) return true;
            foreach (byte b in tile)
                if (b != 0)
                    return false;
            return true;
        }

        public bool Empty
        {
            get
            {
                foreach (byte[] tile in Tiles)
                    if (!Blank(tile))
                        return false;
                return true;
            }
        }

        /// <summary>Is there a tile with paint anywhere in this rectangle of metres?</summary>
        public bool Touches(float x0, float z0, float x1, float z1)
        {
            int Index(float v) => Math.Max(0, Math.Min(Across - 1, (int)Math.Floor((v + WorldData.Half) / Tile)));
            for (int z = Index(z0); z <= Index(z1); z++)
            for (int x = Index(x0); x <= Index(x1); x++)
                if (Tiles[z * Across + x] != null)
                    return true;
            return false;
        }

        public bool SamePaint(PaintLayer other)
        {
            for (int i = 0; i < Tiles.Length; i++)
            {
                byte[] a = Tiles[i], b = other?.Tiles[i];
                if (a == null ? !Blank(b) : b == null ? !Blank(a) : !((ReadOnlySpan<byte>)a).SequenceEqual(b)) return false;
            }
            return true;
        }
    }
}
