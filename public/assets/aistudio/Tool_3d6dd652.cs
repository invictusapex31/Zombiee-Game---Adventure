using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    public enum ToolKind
    {
        Hills,
        Water,
        Grow,
        Cabin,
        Erase,
        Sea,
        Cliff,
        Thing,
        // Shaping the land.
        Raise,
        Lower,
        Push,
        Smooth,
        Flatten,
        Roughen,
        // Painting the ground.
        Sand,
        Grass,
        BareRock,
        Natural
    }

    /// <summary>What is in the painter's hand: a fixed tool, or a brush that grows things by its recipe.</summary>
    public readonly struct Tool : IEquatable<Tool>
    {
        public readonly ToolKind Kind;
        /// <summary>Set for a growing brush only.</summary>
        public readonly BrushRecipe Recipe;

        /// <summary>Set for the things tool only.</summary>
        public readonly ThingKind Thing;

        private Tool(ToolKind kind, BrushRecipe recipe = null, ThingKind thing = ThingKind.Pier)
        {
            Thing = thing;
            Kind = kind;
            Recipe = recipe;
        }

        public static readonly Tool Hills = new Tool(ToolKind.Hills);
        public static readonly Tool Water = new Tool(ToolKind.Water);
        public static readonly Tool Cabin = new Tool(ToolKind.Cabin);
        public static readonly Tool Erase = new Tool(ToolKind.Erase);

        public static readonly Tool Sea = new Tool(ToolKind.Sea);
        public static readonly Tool Cliff = new Tool(ToolKind.Cliff);
        public static readonly Tool Raise = new Tool(ToolKind.Raise);
        public static readonly Tool Lower = new Tool(ToolKind.Lower);
        public static readonly Tool Push = new Tool(ToolKind.Push);
        public static readonly Tool Smooth = new Tool(ToolKind.Smooth);
        public static readonly Tool Flatten = new Tool(ToolKind.Flatten);
        public static readonly Tool Roughen = new Tool(ToolKind.Roughen);
        public static readonly Tool Sand = new Tool(ToolKind.Sand);
        public static readonly Tool Grass = new Tool(ToolKind.Grass);
        public static readonly Tool BareRock = new Tool(ToolKind.BareRock);
        public static readonly Tool Natural = new Tool(ToolKind.Natural);
        public static Tool Place(ThingKind thing) => new Tool(ToolKind.Thing, null, thing);

        public static Tool Grow(BrushRecipe recipe) => new Tool(ToolKind.Grow, recipe);

        public static Tool Forest => Grow(BrushRecipe.Forest);
        public static Tool Meadow => Grow(BrushRecipe.Meadow);
        public static Tool Rocks => Grow(BrushRecipe.Rocks);

        /// <summary>The toolbar from left to right: hills, water, the shelf of brushes, cabin, sea,
        /// cliff, the things to place, erase. The number keys follow this order.</summary>
        public static IReadOnlyList<Tool> Bar { get; } = MakeBar();

        private static Tool[] MakeBar()
        {
            var bar = new List<Tool> { Hills, Water };
            foreach (BrushRecipe recipe in BrushRecipe.Shelf) bar.Add(Grow(recipe));
            bar.Add(Cabin);
            bar.Add(Sea);
            bar.Add(Cliff);
            bar.Add(Place(ThingKind.Pier));
            bar.Add(Erase);
            return bar.ToArray();
        }

        /// <summary>The things the toolbar's things button and its number key go round.</summary>
        public static IReadOnlyList<ThingKind> Built { get; } = new[] { ThingKind.Pier, ThingKind.Boat, ThingKind.Lighthouse };

        /// <summary>The further groups of tools: shape the land, paint the ground, place single things.
        /// Only finished tools are listed, and an empty group shows no button.</summary>
        public static IReadOnlyList<(string name, IReadOnlyList<Tool> tools)> Groups { get; } = MakeGroups();

        private static (string, IReadOnlyList<Tool>)[] MakeGroups()
        {
            var groups = new List<(string, IReadOnlyList<Tool>)>();
            void Group(string name, params Tool[] tools)
            {
                var ready = new List<Tool>();
                foreach (Tool tool in tools)
                    if (tool.Kind == ToolKind.Thing ? ThingRules.Of(tool.Thing).Ready : Brushes.Of(tool.Kind).Ready)
                        ready.Add(tool);
                if (ready.Count > 0) groups.Add((name, ready));
            }
            Group("shape", Raise, Lower, Push, Smooth, Flatten, Roughen);
            Group("ground", Sand, Grass, BareRock, Natural);
            Group("place", Place(ThingKind.Rock), Place(ThingKind.Boulder), Place(ThingKind.SeaStack), Place(ThingKind.Tree),
                Place(ThingKind.Bush), Place(ThingKind.Plant), Place(ThingKind.Shell), Place(ThingKind.Driftwood));
            return groups.ToArray();
        }

        /// <summary>The pier, boat and lighthouse are one button on the toolbar; the single things of the
        /// "place" group are another.</summary>
        public bool SameButton(Tool other) => Kind == other.Kind && Recipe?.Id == other.Recipe?.Id
            && (Kind != ToolKind.Thing || (Thing <= ThingKind.Lighthouse) == (other.Thing <= ThingKind.Lighthouse));
        public bool Equals(Tool other) => SameButton(other) && (Kind != ToolKind.Thing || Thing == other.Thing);
        public override bool Equals(object other) => other is Tool tool && Equals(tool);
        public override int GetHashCode() => (int)Kind * 397 ^ (Recipe?.Id.GetHashCode() ?? 0);
        public static bool operator ==(Tool a, Tool b) => a.Equals(b);
        public static bool operator !=(Tool a, Tool b) => !a.Equals(b);
        public override string ToString() => Kind == ToolKind.Grow ? Recipe.Name : Kind == ToolKind.Thing ? Thing.ToString() : Kind.ToString();
    }
}
