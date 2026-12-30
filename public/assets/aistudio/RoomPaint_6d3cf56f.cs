using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Wildbrush.Core;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Scenery.Room
{
    /// <summary>The painted pictures of the inside: grain, stone, cloth, brush mottle and three landscapes.</summary>
    public static class RoomPaint
    {
        public const int Wood = 0, Stone = 1, Cloth = 2, Mottle = 3, Pictures = 4;
        private const int Size = 256;

        private static Color Grey(float v, float a = 1f) => new Color(v, v, v, a);

        private static Func<Canvas>[] Recipes() =>
            new Func<Canvas>[] { Planks, Stones, Weave, Dabs, () => Land(1), () => Land(2), () => Land(3) };

        public static Texture2DArray Paint()
        {
            var recipes = Recipes();
            var done = new Color32[recipes.Length][][];
            Parallel.For(0, recipes.Length, i => done[i] = recipes[i]().Mips(Size, Size, 0));
            return Assemble(done);
        }

        /// <summary>The same, one picture at a time, for where there are no threads.</summary>
        public static IEnumerable<float> PaintInTurn(Action<Texture2DArray> ready)
        {
            var recipes = Recipes();
            var done = new Color32[recipes.Length][][];
            for (int i = 0; i < recipes.Length; i++)
            {
                done[i] = recipes[i]().Mips(Size, Size, 0);
                yield return (i + 1f) / recipes.Length;
            }
            ready(Assemble(done));
        }

        private static Texture2DArray Assemble(Color32[][][] done)
        {
            var array = new Texture2DArray(Size, Size, done.Length, TextureFormat.RGBA32, true, false)
            {
                wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear
            };
            for (int i = 0; i < done.Length; i++)
            for (int mip = 0; mip < done[i].Length; mip++)
                array.SetPixels32(done[i][mip], i, mip);
            array.Apply(false, true);
            return array;
        }

        private static Canvas Base(float grey)
        {
            var x = new Canvas(Size, Size);
            x.Rect(0, 0, Size, Size, Grey(grey));
            return x;
        }

        /// <summary>A stroke that also appears on the far side, so the picture repeats without a seam.</summary>
        private static void Wrapped(Canvas x, Vector2 a, Vector2 b, float width, Color color)
        {
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                var o = new Vector2(i * Size, j * Size);
                x.Line(a + o, b + o, width, color);
            }
        }

        private static Canvas Planks()
        {
            Canvas x = Base(.60f);
            var r = new Lcg(31);
            for (int i = 0; i < 420; i++)
            {
                var from = new Vector2(r.Range(0, Size), r.Range(0, Size));
                var to = from + new Vector2(r.Range(20, 110), r.Range(-3, 3));
                Wrapped(x, from, to, r.Range(1f, 5f), Grey(r.Next() < .5f ? .36f : .78f, r.Range(.12f, .4f)));
            }
            for (int i = 0; i < 6; i++)
            {
                var at = new Vector2(r.Range(0, Size), r.Range(0, Size));
                Wrapped(x, at, at + new Vector2(r.Range(3, 9), 0), r.Range(5, 9), Grey(.3f, .55f));
            }
            return x;
        }

        private static Canvas Stones()
        {
            Canvas x = Base(.60f);
            var r = new Lcg(47);
            for (int i = 0; i < 700; i++)
            {
                var at = new Vector2(r.Range(0, Size), r.Range(0, Size));
                Wrapped(x, at, at + new Vector2(r.Range(-10, 10), r.Range(-6, 6)), r.Range(4, 18), Grey(r.Range(.3f, .9f), .2f));
            }
            return x;
        }

        private static Canvas Weave()
        {
            Canvas x = Base(.62f);
            var r = new Lcg(53);
            for (int i = 0; i < Size; i += 6)
            {
                Wrapped(x, new Vector2(0, i), new Vector2(Size, i + r.Range(-2, 2)), 2f, Grey(.45f, .28f));
                Wrapped(x, new Vector2(i, 0), new Vector2(i + r.Range(-2, 2), Size), 2f, Grey(.82f, .22f));
            }
            for (int i = 0; i < 500; i++)
            {
                var at = new Vector2(r.Range(0, Size), r.Range(0, Size));
                Wrapped(x, at, at + new Vector2(r.Range(2, 9), 0), r.Range(1, 3), Grey(r.Range(.35f, .85f), .35f));
            }
            return x;
        }

        private static Canvas Dabs()
        {
            Canvas x = Base(.60f);
            var r = new Lcg(61);
            for (int i = 0; i < 500; i++)
            {
                var at = new Vector2(r.Range(0, Size), r.Range(0, Size));
                Wrapped(x, at, at + new Vector2(r.Range(4, 22), r.Range(-8, 8)), r.Range(6, 20), Grey(r.Range(.4f, .82f), .16f));
            }
            return x;
        }

        /// <summary>A small picture for the wall: evening sky, hills, water, pines. Top of the canvas is up.</summary>
        private static Canvas Land(int seed)
        {
            var x = new Canvas(Size, Size);
            var r = new Lcg(seed * 71);
            Color high = seed == 2 ? Canvas.Rgb(86, 104, 150) : Canvas.Rgb(150, 120, 160), low = seed == 3 ? Canvas.Rgb(246, 214, 160) : Canvas.Rgb(240, 180, 150);
            x.Rect(0, 0, Size, Size, (u, v) => Color.Lerp(high, low, v / 170f));
            x.Ellipse(r.Range(60, 190), r.Range(70, 110), 22, 22, 0, Canvas.Rgb(255, 238, 200));
            for (int hill = 0; hill < 3; hill++)
            {
                var shape = new List<Vector2> { new Vector2(0, Size) };
                float level = 128 + hill * 34, phase = r.Range(0, 6);
                for (int i = 0; i <= 16; i++) shape.Add(new Vector2(i * 16, level + Mathf.Sin(i * .5f + phase) * 18));
                shape.Add(new Vector2(Size, Size));
                x.Polygon(shape, Color.Lerp(Canvas.Rgb(140, 140, 170), Canvas.Rgb(34, 66, 72), hill / 2f));
                for (int i = 0; i < 10 - hill * 2; i++)
                {
                    float at = r.Range(0, Size), foot = level + Mathf.Sin(at / 32f + phase) * 18 + 8, tall = 18 + hill * 16 + r.Range(0, 12);
                    x.Polygon(new[] { new Vector2(at - tall * .22f, foot), new Vector2(at, foot - tall), new Vector2(at + tall * .22f, foot) },
                        Color.Lerp(Canvas.Rgb(86, 100, 134), Canvas.Rgb(18, 40, 54), hill / 2f));
                }
            }
            if (seed != 3)
                x.Polygon(new[] { new Vector2(100, 190), new Vector2(150, 190), new Vector2(210, Size), new Vector2(40, Size) }, Canvas.Rgb(110, 150, 170));
            return x;
        }
    }
}
