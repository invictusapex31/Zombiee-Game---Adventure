using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    public enum GrowKind
    {
        Pine,
        Bush,
        Fern,
        Flower,
        Grass,
        Rock
    }

    /// <summary>Which of the painted grounds lies under a brush.</summary>
    public enum GroundLook
    {
        None,
        Woods,
        Meadow,
        Stones
    }

    public enum NoteVoice
    {
        Piano,
        Chime,
        Plop,
        Bell
    }

    /// <summary>Animals a brush brings. Bit by bit in the order of the wildlife's kinds.</summary>
    [Flags]
    public enum Draws
    {
        None = 0,
        Deer = 1,
        Rabbit = 2,
        Fox = 4,
        Songbird = 8,
        Duck = 16,
        Squirrel = 32,
        Owl = 64,
        Butterfly = 128,
        Firefly = 256
    }

    /// <summary>What every plant or rock of one kind has in common, whatever the recipe.</summary>
    public sealed class KindRules
    {
        /// <summary>The number the kind's own grid of spots is hashed with.</summary>
        public readonly int Grid;
        public readonly int Looks;
        public readonly float Spacing, LeastSpacing;
        /// <summary>Height or width in metres: what a recipe gets by default, and the most it may ask.</summary>
        public readonly float SizeMin, SizeMax, SmallestSize, LargestSize;
        /// <summary>The least metres above the water and from a cabin's walls.</summary>
        public readonly float AboveWater, FromCabin;
        /// <summary>The chance of growing where nothing is painted.</summary>
        public readonly float Wild;

        private KindRules(int grid, int looks, float spacing, float leastSpacing, float sizeMin, float sizeMax,
            float smallest, float largest, float aboveWater, float fromCabin, float wild)
        {
            Grid = grid;
            Looks = looks;
            Spacing = spacing;
            LeastSpacing = leastSpacing;
            SizeMin = sizeMin;
            SizeMax = sizeMax;
            SmallestSize = smallest;
            LargestSize = largest;
            AboveWater = aboveWater;
            FromCabin = fromCabin;
            Wild = wild;
        }

        public const float BigRockMin = 1.6f, BigRockMax = 3f;

        private static readonly KindRules[] All =
        {
            new KindRules(1, 10, 3.3f, 2f, 9f, 20f, 1f, 24f, .3f, 2.5f, 0f),      // pine
            new KindRules(2, 3, 2.6f, 1.5f, 1.2f, 2.9f, .3f, 4f, .25f, 1.2f, .006f), // bush
            new KindRules(3, 2, 1.7f, 1f, .5f, 1.05f, .2f, 2f, .12f, .5f, .008f),  // fern
            new KindRules(4, 1, 1.15f, .8f, .45f, .8f, .2f, 1.5f, .12f, .2f, 0f),  // flower
            new KindRules(5, 4, .62f, .62f, 0f, 0f, 0f, 0f, .08f, .3f, 0f),        // grass
            new KindRules(6, 1, 2.8f, 1.5f, .4f, 1.2f, .1f, 4f, -2f, 1.5f, 0f)     // rock
        };

        public static KindRules Of(GrowKind kind) => All[(int)kind];
    }

    /// <summary>One thing that grows where a brush was.</summary>
    public sealed class Growth
    {
        public const float Never = 1000f;

        public GrowKind Kind;
        /// <summary>Which of the painted pictures may be used.</summary>
        public int[] Looks;
        public float Spacing;
        /// <summary>Chance for each spot at full strength. For grass it may be below zero: it thins.</summary>
        public float Density;
        /// <summary>More chance in drifts, so that they gather.</summary>
        public float Clump;
        /// <summary>Bushes: more golden ones. Grass: taller, in metres.</summary>
        public float Gold, Taller;
        public float SizeMin, SizeMax, BigMin = KindRules.BigRockMin, BigMax = KindRules.BigRockMax;
        /// <summary>Metres above the water, rise for each metre, and metres to water and to a cabin.</summary>
        public float HeightMin, HeightMax = Never, SlopeMin, SlopeMax = Never, WaterMin, WaterMax = Never, CabinMin, CabinMax = Never;

        public Growth()
        {
        }

        public Growth(GrowKind kind, float density)
        {
            KindRules rules = KindRules.Of(kind);
            Kind = kind;
            Density = density;
            Looks = new int[rules.Looks];
            for (int i = 0; i < Looks.Length; i++) Looks[i] = i;
            Spacing = rules.Spacing;
            SizeMin = rules.SizeMin;
            SizeMax = rules.SizeMax;
            HeightMin = rules.AboveWater;
            CabinMin = rules.FromCabin;
        }
    }

    /// <summary>A brush that grows things, as plain data: built in, or read from a small file.</summary>
    public sealed class BrushRecipe
    {
        public string Id, Name, Maker = "", Icon;
        public GroundLook Ground;
        /// <summary>How strongly the ground takes its look, 0 to 1.</summary>
        public float Cover = 1f;
        public NoteVoice Voice;
        /// <summary>Which note of the music's scale.</summary>
        public int Step;
        public float Volume;
        /// <summary>Gives cover: shy animals keep to its edge.</summary>
        public bool Woods;
        public Draws Attracts;
        public Growth[] Grows = Array.Empty<Growth>();

        public static readonly BrushRecipe Forest = new BrushRecipe
        {
            Id = "forest", Name = "Forest", Maker = "Wildbrush", Icon = "tree", Ground = GroundLook.Woods,
            Voice = NoteVoice.Chime, Step = 11, Volume = .17f, Woods = true,
            Attracts = Draws.Squirrel | Draws.Owl | Draws.Firefly,
            Grows = new[]
            {
                new Growth(GrowKind.Pine, .92f), new Growth(GrowKind.Bush, .16f), new Growth(GrowKind.Fern, .34f),
                new Growth(GrowKind.Grass, -.35f)
            }
        };

        public static readonly BrushRecipe Meadow = new BrushRecipe
        {
            Id = "meadow", Name = "Flowers", Maker = "Wildbrush", Icon = "flower", Ground = GroundLook.Meadow,
            Voice = NoteVoice.Chime, Step = 15, Volume = .12f,
            Attracts = Draws.Deer | Draws.Rabbit | Draws.Songbird | Draws.Butterfly,
            Grows = new[]
            {
                new Growth(GrowKind.Bush, .10f) { Gold = .45f }, new Growth(GrowKind.Fern, .06f),
                new Growth(GrowKind.Flower, .12f) { Clump = .75f }, new Growth(GrowKind.Grass, .4f) { Taller = .18f }
            }
        };

        public static readonly BrushRecipe Rocks = new BrushRecipe
        {
            Id = "rocks", Name = "Rocks", Maker = "Wildbrush", Icon = "stones", Ground = GroundLook.Stones,
            Voice = NoteVoice.Plop, Step = 5, Volume = .32f,
            Grows = new[] { new Growth(GrowKind.Rock, .55f) }
        };

        /// <summary>The brushes a player has, in the order of the toolbar.</summary>
        public static readonly IReadOnlyList<BrushRecipe> Shelf = new[] { Forest, Meadow, Rocks };
    }
}
