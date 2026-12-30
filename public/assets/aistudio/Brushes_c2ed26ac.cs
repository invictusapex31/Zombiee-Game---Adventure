using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// What one tool does to the world, one class per <see cref="ToolKind"/>. A brush holds no state: what
    /// a stroke has to remember is in the <see cref="Dab"/>. Painting keeps every change for undo.
    /// </summary>
    public abstract class Brush
    {
        public abstract ToolKind Kind { get; }
        /// <summary>Until this is true the tool is on no toolbar.</summary>
        public virtual bool Ready => true;
        /// <summary>False: one click does it all, dragging does nothing.</summary>
        public virtual bool Drags => true;
        /// <summary>The radius of the ring under the pointer, for the brush size chosen.</summary>
        public virtual float Ring(Tool tool, float radius) => radius;
        /// <summary>The press of the button. By default a first dab.</summary>
        public virtual Area Begin(Dab dab) => dab.Here();
        /// <summary>Once per dab, before the cells.</summary>
        public virtual void Prepare(Dab dab) { }
        /// <summary>Once for every cell under the dab.</summary>
        public virtual void Cell(Dab dab, int x, int z) { }
        /// <summary>Once per dab, after the cells.</summary>
        public virtual void After(Dab dab, ref Area area) { }
    }

    /// <summary>One dab of a stroke: where it is, and the only way for a brush to change the world.</summary>
    public sealed class Dab
    {
        private readonly Painting painting;
        public Dab(Painting painting) => this.painting = painting;

        public WorldData World => painting.World;
        public Painting Painting => painting;
        public Tool Tool;
        public float X, Z, Radius;
        /// <summary>Where the stroke began, and how far the pointer has come since the last dab.</summary>
        public float StartX, StartZ, MoveX, MoveZ;
        /// <summary>The cells the dab reaches.</summary>
        public int X0, Z0, X1, Z1;
        /// <summary>Of the cell in hand: distance from the middle, 0 to 1, and the soft edge, 1 to 0.</summary>
        public float D, Soft;
        /// <summary>Scratch for the whole stroke, by cell.</summary>
        public readonly Dictionary<int, float> Kept = new Dictionary<int, float>();
        /// <summary>Scratch for one dab, made in <see cref="Brush.Prepare"/>.</summary>
        public float[] Scratch;

        /// <summary>Paint this spot now.</summary>
        public Area Here() => painting.Paint(X, Z);

        /// <summary>Land in sixteenths of a metre.</summary>
        public int Land(int x, int z) => painting.Get(Painting.LandMap, x, z);
        public void SetLand(int x, int z, int value) => painting.Put(Painting.LandMap, x, z, value);

        public int Get(Layer layer, int x, int z) => painting.Get(Painting.Map(layer), x, z);
        public void Set(Layer layer, int x, int z, int value) => painting.Put(Painting.Map(layer), x, z, value);

        /// <summary>Paint a map up to at least this much.</summary>
        public void Raise(Layer layer, int x, int z, float to) => painting.Raise(Painting.Map(layer), x, z, to);
    }

    public static class Brushes
    {
        private static readonly Dictionary<ToolKind, Brush> all = Make();

        private static Dictionary<ToolKind, Brush> Make()
        {
            var found = new Dictionary<ToolKind, Brush>();
            foreach (Brush brush in new Brush[]
            {
                new HillsBrush(), new WaterBrush(), new GrowBrush(), new CabinBrush(), new EraseBrush(), new SeaBrush(),
                new PlateauBrush(), new ThingBrush(),
                new RaiseBrush(), new LowerBrush(), new PushBrush(), new SmoothBrush(), new FlattenBrush(), new RoughenBrush(),
                new SandBrush(), new GrassBrush(), new BareRockBrush(), new NaturalBrush()
            })
                found.Add(brush.Kind, brush);
            return found;
        }

        public static Brush Of(ToolKind kind) => all[kind];
    }

    internal sealed class HillsBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Hills;

        /// <summary>A rounded mound: a stroke raises each cell once, to the most any of its dabs asks.</summary>
        public override void Cell(Dab dab, int x, int z)
        {
            float d = dab.D;
            float ask = (1f - d * d) * (1f - d * d) * Math.Min(12f, dab.Radius * .55f) * 4f; // quarter metres
            int cell = WorldData.Cell(x, z);
            dab.Kept.TryGetValue(cell, out float had);
            if (ask <= had) return;
            dab.Kept[cell] = ask;
            int was = dab.Land(x, z);
            int more = ((int)(ask + .5f) - (int)(had + .5f)) * 4;
            dab.SetLand(x, z, Math.Min(Math.Max(was, WorldData.HillsTop), was + more));
        }
    }

    internal sealed class WaterBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Water;
        public override void Cell(Dab dab, int x, int z) => dab.Raise(Layer.Water, x, z, dab.Soft * 255f);
    }

    internal sealed class SeaBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Sea;
        public override void Cell(Dab dab, int x, int z) => dab.Raise(Layer.Sea, x, z, dab.Soft * 255f);
    }

    internal sealed class GrowBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Grow;

        public override Area Begin(Dab dab) => dab.Painting.Take(dab.Tool.Recipe) ? dab.Here() : new Area();
        public override void Cell(Dab dab, int x, int z) => dab.Painting.Grow(x, z, dab.Soft * 255f);
    }

    internal sealed class CabinBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Cabin;
        public override bool Drags => false;
        public override float Ring(Tool tool, float radius) => 3.5f;
        public override Area Begin(Dab dab) => dab.Painting.PlaceCabin(dab.X, dab.Z);
    }

    internal sealed class ThingBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Thing;
        /// <summary>Plants are strewn by dragging; everything else is one click, one thing.</summary>
        public override bool Drags => true;
        public override float Ring(Tool tool, float radius) => ThingRules.Of(tool.Thing).Ring;
        public override Area Begin(Dab dab) => dab.Painting.Place(dab.X, dab.Z);
        public override void Cell(Dab dab, int x, int z) { }

        public override void After(Dab dab, ref Area area)
        {
            // The area a dab starts with is the brush's; only what was planted changes.
            area = new Area();
            if (Planting.Is(dab.Tool.Thing)) Planting.Drag(dab, dab.Tool.Thing, ref area);
        }
    }

    internal sealed class EraseBrush : Brush
    {
        public override ToolKind Kind => ToolKind.Erase;

        /// <summary>The land as it was around each cell, before this dab touches any.</summary>
        public override void Prepare(Dab dab)
        {
            short[] land = dab.World.Land;
            int w = dab.X1 - dab.X0 + 1;
            dab.Scratch = new float[w * (dab.Z1 - dab.Z0 + 1)];
            for (int z = dab.Z0; z <= dab.Z1; z++)
            for (int x = dab.X0; x <= dab.X1; x++)
            {
                float sum = 0;
                int n = 0;
                for (int j = -2; j <= 2; j += 2)
                for (int i = -2; i <= 2; i += 2)
                {
                    int a = Math.Max(0, Math.Min(WorldData.Size - 1, x + i)), b = Math.Max(0, Math.Min(WorldData.Size - 1, z + j));
                    sum += land[WorldData.Cell(a, b)];
                    n++;
                }
                dab.Scratch[(z - dab.Z0) * w + x - dab.X0] = sum / n;
            }
        }

        public override void Cell(Dab dab, int x, int z)
        {
            float soft = dab.Soft;
            dab.Painting.Fade(x, z, soft);
            // In quarter metres where the land is in whole ones, as it was before version 6.
            int land = dab.Land(x, z), unit = (land & 3) == 0 ? 4 : 1;
            float high = land / (float)unit;
            float goal = dab.Scratch[(z - dab.Z0) * (dab.X1 - dab.X0 + 1) + x - dab.X0] / unit * (1f - soft * .25f);
            float next = high + (goal - high) * soft;
            // Towards the ground it was is rounded down, away from it to the nearest.
            float size = Math.Abs(next);
            int left = Math.Sign(next) * (size < Math.Abs(high) ? (int)size : (int)(size + .5f));
            dab.SetLand(x, z, unit == 1 ? Shaping.Mark(left) : left * unit);
        }

        /// <summary>Things and cabins under the brush go too.</summary>
        public override void After(Dab dab, ref Area area) => dab.Painting.TakeAway(dab.X, dab.Z, dab.Radius, ref area);
    }
}
