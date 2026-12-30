using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;
using Wildbrush.Scenery.Paint;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Scenery
{
    /// <summary>Paints every picture once, on all cores, and hands them to the graphics card.</summary>
    public sealed class Textures
    {
        public const int PineLooks = 10;
        /// <summary>The pines, and after them the birches.</summary>
        public const int TreeLooks = PineLooks + Planting.BirchLooks;
        public const int GrassLooks = 4;
        public const int BushLooks = 3; // red, green, gold
        public const int FernLooks = 2;
        public const int PlantSlots = GrassLooks + BushLooks + FernLooks + 1;

        public Texture2DArray Pines, Tops, Plants;
        public Texture2D Wood, Window, Soft, Ray;
        public readonly Texture2D[] Ridges = new Texture2D[3];

        /// <summary>Where a kind starts inside <see cref="Plants"/>.</summary>
        public static int Slot(PlantKind kind, int look)
        {
            switch (kind)
            {
                case PlantKind.Grass: return look % GrassLooks;
                case PlantKind.Bush: return GrassLooks + look % BushLooks;
                case PlantKind.Fern: return GrassLooks + BushLooks + look % FernLooks;
                default: return GrassLooks + BushLooks + FernLooks;
            }
        }

        private static List<(Func<Canvas> draw, int w, int h, float cut)> Recipes()
        {
            // The first five pines are the sketch's own; the rest vary them.
            var pines = new (int seed, float bare, float wide)[]
            {
                (11, .12f, 205), (57, .34f, 168), (93, .22f, 235), (131, .46f, 130), (171, .08f, 150),
                (211, .28f, 195), (257, .16f, 140), (303, .40f, 185), (359, .06f, 220), (411, .50f, 160)
            };
            var recipes = new List<(Func<Canvas> draw, int w, int h, float cut)>();
            foreach (var p in pines) recipes.Add((() => Painters.Pine(p.seed, p.bare, p.wide), 512, 1024, .42f));
            for (int i = 0; i < Planting.BirchLooks; i++)
            {
                int seed = 31 + i * 46;
                recipes.Add((() => Painters.Birch(seed), 512, 1024, .42f));
            }
            for (int i = 0; i < PineLooks; i++)
            {
                int seed = i;
                recipes.Add((() => Painters.PineTop(seed), 256, 256, .42f));
            }
            for (int i = 0; i < Planting.BirchLooks; i++)
            {
                int seed = 31 + i * 46;
                recipes.Add((() => Painters.BirchTop(seed), 256, 256, .42f));
            }
            foreach (int seed in new[] { 3, 19, 41, 77 }) recipes.Add((() => Painters.Clump(seed), 512, 384, .45f));
            recipes.Add((() => Painters.Bush(5, new Vector3(52, 18, 48), new Vector3(196, 82, 74)), 512, 384, .45f));
            recipes.Add((() => Painters.Bush(9, new Vector3(16, 44, 62), new Vector3(92, 146, 96)), 512, 384, .45f));
            recipes.Add((() => Painters.Bush(23, new Vector3(40, 40, 66), new Vector3(214, 166, 96)), 512, 384, .45f));
            recipes.Add((() => Painters.Fern(3), 512, 384, .45f));
            recipes.Add((() => Painters.Fern(8), 512, 384, .45f));
            recipes.Add((() => Painters.Flowers(6), 512, 384, .45f));
            int firstSingle = recipes.Count;
            recipes.Add((Painters.Wood, 1024, 128, 0));
            recipes.Add((Painters.WindowGlow, 128, 128, 0));
            recipes.Add((Painters.Soft, 128, 128, 0));
            recipes.Add((Painters.Ray, 256, 256, 0));
            foreach (int seed in new[] { 3, 8, 14 }) recipes.Add((() => Painters.Ridge(seed), 2048, 512, 0));
            return recipes;
        }

        public static Textures Paint()
        {
            var recipes = Recipes();
            var done = new Color32[recipes.Count][][];
            Parallel.For(0, recipes.Count, i => done[i] = recipes[i].draw().Mips(recipes[i].w, recipes[i].h, recipes[i].cut));
            return Assemble(done);
        }

        /// <summary>
        /// The same pictures one after another, for where there are no threads (the browser). Yields
        /// how far along it is, so a frame can be shown in between.
        /// </summary>
        public static IEnumerable<float> PaintInTurn(Action<Textures> ready)
        {
            var recipes = Recipes();
            var done = new Color32[recipes.Count][][];
            for (int i = 0; i < recipes.Count; i++)
            {
                done[i] = recipes[i].draw().Mips(recipes[i].w, recipes[i].h, recipes[i].cut);
                yield return (i + 1f) / recipes.Count;
            }
            ready(Assemble(done));
        }

        private static Textures Assemble(Color32[][][] done)
        {
            int firstSingle = TreeLooks * 2 + PlantSlots;
            var t = new Textures
            {
                Pines = Array(done, 0, TreeLooks, 512, 1024),
                Tops = Array(done, TreeLooks, TreeLooks, 256, 256),
                Plants = Array(done, TreeLooks * 2, PlantSlots, 512, 384),
                Wood = Single(done[firstSingle], 1024, 128, TextureWrapMode.Repeat),
                Window = Single(done[firstSingle + 1], 128, 128, TextureWrapMode.Clamp),
                Soft = Single(done[firstSingle + 2], 128, 128, TextureWrapMode.Clamp),
                Ray = Single(done[firstSingle + 3], 256, 256, TextureWrapMode.Clamp)
            };
            for (int i = 0; i < 3; i++) t.Ridges[i] = Single(done[firstSingle + 4 + i], 2048, 512, TextureWrapMode.Repeat);
            t.Ridges[0].wrapModeV = t.Ridges[1].wrapModeV = t.Ridges[2].wrapModeV = TextureWrapMode.Clamp;
            return t;
        }

        private static Texture2DArray Array(Color32[][][] done, int from, int count, int w, int h)
        {
            var array = new Texture2DArray(w, h, count, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, filterMode = FilterMode.Trilinear
            };
            for (int i = 0; i < count; i++)
            for (int mip = 0; mip < done[from + i].Length; mip++)
                array.SetPixels32(done[from + i][mip], i, mip);
            array.Apply(false, true);
            return array;
        }

        private static Texture2D Single(Color32[][] mips, int w, int h, TextureWrapMode wrap)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                wrapMode = wrap, anisoLevel = 4, filterMode = FilterMode.Trilinear
            };
            for (int mip = 0; mip < mips.Length; mip++) texture.SetPixels32(mips[mip], mip);
            texture.Apply(false, true);
            return texture;
        }
    }
}
