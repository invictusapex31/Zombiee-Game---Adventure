using System;

namespace Wildbrush.World
{
    /// <summary>
    /// Lighthouse Bay, the ready-made world: beach, cabin, pine wood, pier, boat and lighthouse, seen in
    /// the evening from the spot where one starts. Made with the same maps and brushes a player has.
    /// </summary>
    public static class Bay
    {
        public const string Name = "lighthouse-bay";
        public const float Hour = 17.1f;
        public const float StandX = -1f, StandZ = -3f, StandYaw = 6f, StandPitch = -3f;

        /// <summary>Where the sea begins, going east, this far north.</summary>
        private static float ShoreX(float z)
        {
            (float z, float x)[] line =
                { (-160f, 40f), (-40f, 17f), (-6f, 8.5f), (6f, 5.5f), (14f, 3f), (30f, -1f), (48f, -8f), (70f, -22f), (100f, -48f), (160f, -105f) };
            for (int i = 1; i < line.Length; i++)
                if (z <= line[i].z)
                    return line[i - 1].x + (line[i].x - line[i - 1].x) * (z - line[i - 1].z) / (line[i].z - line[i - 1].z);
            return line[line.Length - 1].x;
        }

        /// <summary>The thick, flowery grass of the dunes in front of the cabin: a recipe like any other.</summary>
        private static readonly BrushRecipe Dunes = new BrushRecipe
        {
            Id = "bay-dunes", Name = "Dune flowers", Maker = "Wildbrush", Icon = "flower", Ground = GroundLook.Meadow,
            Voice = NoteVoice.Chime, Step = 15, Volume = .12f,
            Attracts = Draws.Rabbit | Draws.Songbird | Draws.Butterfly,
            Grows = new[]
            {
                new Growth(GrowKind.Flower, .34f) { Clump = .5f }, new Growth(GrowKind.Grass, .85f) { Taller = .2f },
                new Growth(GrowKind.Bush, .04f) { Gold = .6f }
            }
        };

        public static WorldData Make()
        {
            var world = new WorldData(4711) { Hour = Hour };
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = 0; cx < WorldData.Size; cx++)
            {
                float x = cx + .5f - WorldData.Half, z = cz + .5f - WorldData.Half;
                int cell = WorldData.Cell(cx, cz);
                if (x > ShoreX(z) && x * x + z * z < 185f * 185f) sea[cell] = 255;
                // A low dune to stand on, and rising ground behind the wood.
                float dune = Math.Max(0f, 1f - ((x + 5f) * (x + 5f) + (z + 3f) * (z + 3f)) / 144f);
                float back = Math.Max(0f, Math.Min(1f, (-x - 34f) / 40f));
                world.Land[cell] = (short)((int)(dune * dune * 4.5f + back * 24f) * 4); // whole quarter metres
            }
            world.Coast.Dirty();

            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 11f, -34f, -34f, -30f, -6f, -30f, 22f, -28f, 40f, -40f, 62f, -62f, 82f);
            Stroke(brush, Tool.Forest, 13f, -50f, -20f, -46f, 14f, -48f, 44f, -66f, 66f);
            Stroke(brush, Tool.Meadow, 7f, -10f, -1f, -13f, 8f, -18f, 16f, -22f, 30f);
            Stroke(brush, Tool.Grow(Dunes), 8f, -6f, 1f, -8f, 9f, -13f, 13f);
            Stroke(brush, Tool.Grow(Dunes), 6f, -3.5f, -2f, -4.5f, 5f, -4.5f, 12f);

            world.Cabins.Add(new Cabin { X = -13.5f, Z = 19f, Yaw = -26f });
            world.Things.Add(new Thing { Kind = ThingKind.Pier, X = -.2f, Z = 11.5f, Yaw = 64f, Length = 17f });
            Things.Afloat(world, 4.6f, 8f, 40f, 5f, out float bx, out float bz);
            world.Things.Add(new Thing { Kind = ThingKind.Boat, X = bx, Z = bz, Yaw = 40f });
            world.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = 12f, Z = 56f, Yaw = 20f });

            world.Left = new Departure
            {
                X = StandX, Y = world.Height(StandX, StandZ), Z = StandZ, Yaw = StandYaw, Pitch = StandPitch
            };
            return world;
        }

        private static void Stroke(Painting brush, Tool tool, float radius, params float[] path)
        {
            brush.Begin(tool, radius, path[0], path[1]);
            for (int i = 2; i < path.Length; i += 2)
                brush.Extend(path[i], path[i + 1]);
            brush.End();
        }
    }
}
