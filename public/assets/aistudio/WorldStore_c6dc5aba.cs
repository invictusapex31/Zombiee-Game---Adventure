using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Wildbrush.World
{
    /// <summary>One world in one small file.</summary>
    public static class WorldStore
    {
        private const int Magic = 0x57494c44; // "WILD"
        // 2 added where the walker left, 3 the time of day, 4 brushes as recipes, kept tile by tile,
        // 5 the sea, cliffs and placed things, 6 land in sixteenths up and down, painted ground, more
        // kinds of things, each with a size and a seed
        private const int Version = 6;
        private const int MostThings = Things.Most;
        private const int LongestRecipe = BrushFile.LongestText * 4; // bytes
        private const int MostCabins = 4096;

        public static void Save(WorldData world, string path)
        {
            string fresh = path + ".new";
            using (var file = File.Create(fresh))
            using (var zip = new GZipStream(file, CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(Magic);
                to.Write(Version);
                to.Write(WorldData.Size);
                to.Write(world.Seed);
                var land = new byte[world.Land.Length * 2];
                for (int i = 0; i < world.Land.Length; i++)
                {
                    land[i * 2] = (byte)world.Land[i];
                    land[i * 2 + 1] = (byte)(world.Land[i] >> 8);
                }
                to.Write(land);
                foreach (byte[] map in world.Maps) to.Write(map);
                WritePainted(to, world);
                to.Write(world.Cabins.Count);
                foreach (Cabin c in world.Cabins)
                {
                    to.Write(c.X);
                    to.Write(c.Z);
                    to.Write(c.Yaw);
                }
                to.Write(world.Left.HasValue);
                if (world.Left.HasValue)
                {
                    Departure d = world.Left.Value;
                    to.Write(d.X);
                    to.Write(d.Y);
                    to.Write(d.Z);
                    to.Write(d.Yaw);
                    to.Write(d.Pitch);
                    to.Write(d.Flying);
                }
                to.Write(world.Hour);
                to.Write(world.Stopped);
                to.Write(world.Things.Count);
                foreach (Thing t in world.Things)
                {
                    to.Write((byte)t.Kind);
                    to.Write(t.X);
                    to.Write(t.Z);
                    to.Write(t.Yaw);
                    to.Write(t.Length);
                    to.Write(t.Size);
                    to.Write(t.Seed);
                }
                to.Write(world.Left.HasValue ? world.Left.Value.Boat : 0);
            }
            // Only a whole file replaces the old one.
            // Not File.Replace: the browser's file system does not have it.
            if (File.Exists(path))
            {
                string old = path + ".old";
                File.Delete(old);
                File.Move(path, old);
                File.Move(fresh, path);
                File.Delete(old);
            }
            else File.Move(fresh, path);
        }

        /// <summary>Was this file written by a later game than this one?</summary>
        public static bool IsNewer(string path)
        {
            using (var file = File.OpenRead(path))
            using (var zip = new GZipStream(file, CompressionMode.Decompress))
            using (var from = new BinaryReader(zip))
                return from.ReadInt32() == Magic && from.ReadInt32() > Version;
        }

        /// <summary>Null if there is no file. Throws <see cref="InvalidDataException"/> if it is not a world.</summary>
        public static WorldData Load(string path)
        {
            if (!File.Exists(path)) return null;
            using (var file = File.OpenRead(path))
            using (var zip = new GZipStream(file, CompressionMode.Decompress))
            using (var from = new BinaryReader(zip))
            {
                try
                {
                    int magic = from.ReadInt32(), version = from.ReadInt32();
                    if (magic != Magic || version < 1 || version > Version || from.ReadInt32() != WorldData.Size)
                        throw new InvalidDataException("Not a world of this version: " + path);
                    var world = new WorldData(from.ReadInt32());
                    ReadMaps(from, world, version, path);
                    if (version >= 4) ReadPainted(from, world, path);
                    else
                        // Before recipes, the three brushes had a whole map each, in this order.
                        foreach (BrushRecipe recipe in new[] { BrushRecipe.Forest, BrushRecipe.Meadow, BrushRecipe.Rocks })
                            ReadWholeMap(from, world, recipe, path);
                    int cabins = from.ReadInt32();
                    if (cabins < 0 || cabins > MostCabins) throw new InvalidDataException("Bad cabin count: " + path);
                    for (int i = 0; i < cabins; i++)
                        world.Cabins.Add(new Cabin { X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle() });
                    if (version >= 2 && from.ReadBoolean())
                        world.Left = new Departure
                        {
                            X = from.ReadSingle(), Y = from.ReadSingle(), Z = from.ReadSingle(),
                            Yaw = from.ReadSingle(), Pitch = from.ReadSingle(), Flying = from.ReadBoolean()
                        };
                    if (version >= 3)
                    {
                        float hour = from.ReadSingle();
                        world.Hour = hour >= 0f && hour < 24f ? hour : DayClock.Start;
                        world.Stopped = from.ReadBoolean();
                    }
                    if (version >= 5) ReadThings(from, world, version, path);
                    return world;
                }
                // Mono reports a broken or cut off stream as a plain IOException.
                catch (IOException e) when (!(e is FileNotFoundException))
                {
                    throw new InvalidDataException("World file is broken: " + path, e);
                }
            }
        }

        private static void ReadMaps(BinaryReader from, WorldData world, int version, string path)
        {
            const int cells = WorldData.Size * WorldData.Size;
            if (version >= 6)
            {
                byte[] land = Bytes(from, cells * 2, path);
                for (int i = 0; i < cells; i++) world.Land[i] = (short)(land[i * 2] | land[i * 2 + 1] << 8);
                foreach (byte[] map in world.Maps) Bytes(from, cells, path).CopyTo(map, 0);
                return;
            }
            // Before version 6 the land only rose, in quarter metres.
            byte[] raise = Bytes(from, cells, path);
            for (int i = 0; i < cells; i++) world.Land[i] = (short)(raise[i] * 4);
            // Before the sea there were two maps, height and rivers.
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Water], 0);
            if (version < 5) return;
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Sea], 0);
            Bytes(from, cells, path).CopyTo(world.Maps[(int)Layer.Cliff], 0);
        }

        private static void ReadThings(BinaryReader from, WorldData world, int version, string path)
        {
            int things = from.ReadInt32();
            if (things < 0 || things > MostThings) throw new InvalidDataException("Bad thing count: " + path);
            for (int i = 0; i < things; i++)
            {
                int kind = from.ReadByte();
                if (kind >= (version >= 6 ? Things.Kinds : (int)ThingKind.Lighthouse + 1)) throw new InvalidDataException("Unknown thing: " + path);
                var t = new Thing
                {
                    Kind = (ThingKind)kind, X = from.ReadSingle(), Z = from.ReadSingle(), Yaw = from.ReadSingle(), Length = from.ReadSingle()
                };
                if (version >= 6)
                {
                    t.Size = from.ReadSingle();
                    t.Seed = from.ReadInt32();
                }
                if (!(Math.Abs(t.X) <= WorldData.Half && Math.Abs(t.Z) <= WorldData.Half && t.Length >= 0f && t.Length <= Things.LongestPier + 1f
                      && Math.Abs(t.Yaw) < 100000f && t.Size >= Things.SmallestSize && t.Size <= Things.LargestSize))
                    throw new InvalidDataException("A thing is out of the world: " + path);
                world.Things.Add(t);
            }
            int rowing = from.ReadInt32();
            if (world.Left.HasValue && rowing > 0 && rowing <= world.Things.Count && world.Things[rowing - 1].Kind == ThingKind.Boat)
            {
                Departure left = world.Left.Value;
                left.Boat = rowing;
                world.Left = left;
            }
        }

        private static byte[] Bytes(BinaryReader from, int count, string path)
        {
            byte[] read = from.ReadBytes(count);
            if (read.Length != count) throw new InvalidDataException("World file is cut short: " + path);
            return read;
        }

        private static void WriteText(BinaryWriter to, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            to.Write(bytes.Length);
            to.Write(bytes);
        }

        private static string ReadText(BinaryReader from, string path)
        {
            int length = from.ReadInt32();
            if (length < 0 || length > LongestRecipe) throw new InvalidDataException("Bad text length: " + path);
            return Encoding.UTF8.GetString(Bytes(from, length, path));
        }

        /// <summary>Each brush that has paint: its name, its recipe, and only the tiles it touched.</summary>
        private static void WritePainted(BinaryWriter to, WorldData world)
        {
            var painted = new List<PaintLayer>();
            foreach (PaintLayer layer in world.Painted)
                if (!layer.Empty)
                    painted.Add(layer);
            to.Write(painted.Count);
            foreach (PaintLayer layer in painted)
            {
                WriteText(to, layer.Id);
                WriteText(to, layer.Text);
                var tiles = new List<int>();
                for (int i = 0; i < layer.Tiles.Length; i++)
                    if (!PaintLayer.Blank(layer.Tiles[i]))
                        tiles.Add(i);
                to.Write(tiles.Count);
                foreach (int i in tiles)
                {
                    to.Write((byte)i);
                    to.Write(layer.Tiles[i]);
                }
            }
        }

        private static void ReadPainted(BinaryReader from, WorldData world, string path)
        {
            int layers = from.ReadInt32();
            if (layers < 0 || layers > WorldData.MostPainted) throw new InvalidDataException("Bad brush count: " + path);
            for (int n = 0; n < layers; n++)
            {
                string id = ReadText(from, path), text = ReadText(from, path);
                if (world.Find(id) != null) throw new InvalidDataException("A brush is there twice: " + path);
                var layer = new PaintLayer(id, text);
                int tiles = from.ReadInt32();
                if (tiles < 0 || tiles > layer.Tiles.Length) throw new InvalidDataException("Bad tile count: " + path);
                for (int i = 0; i < tiles; i++)
                {
                    int at = from.ReadByte();
                    if (at >= layer.Tiles.Length) throw new InvalidDataException("Bad tile: " + path);
                    layer.Tiles[at] = Bytes(from, PaintLayer.TileCells, path);
                }
                world.Painted.Add(layer);
            }
        }

        private static void ReadWholeMap(BinaryReader from, WorldData world, BrushRecipe recipe, string path)
        {
            byte[] map = Bytes(from, WorldData.Size * WorldData.Size, path);
            var layer = new PaintLayer(recipe);
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 0; x < WorldData.Size; x++)
                layer.Set(x, z, map[WorldData.Cell(x, z)]);
            if (!layer.Empty) world.Painted.Add(layer);
        }
    }
}
