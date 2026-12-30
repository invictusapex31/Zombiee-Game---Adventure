using System;
using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The places new tools and things plug into, and what the shore tells the water.</summary>
    public sealed class PlugInTests
    {
        [Test]
        public void EveryToolAndThingHasItsClass()
        {
            foreach (ToolKind kind in Enum.GetValues(typeof(ToolKind))) Assert.AreEqual(kind, Brushes.Of(kind).Kind);
            foreach (ThingKind kind in Enum.GetValues(typeof(ThingKind))) Assert.AreEqual(kind, ThingRules.Of(kind).Kind);
        }

        /// <summary>The toolbar keeps all it had, keys 1 to 9 and erase; unfinished tools are on no list.</summary>
        [Test]
        public void NothingUnfinishedShows()
        {
            Assert.AreEqual(10, Tool.Bar.Count);
            Assert.AreEqual(3, Tool.Built.Count);
            foreach (Tool tool in Tool.Groups.SelectMany(g => g.tools))
                Assert.IsTrue(tool.Kind == ToolKind.Thing ? ThingRules.Of(tool.Thing).Ready : Brushes.Of(tool.Kind).Ready);
        }

        [Test]
        public void TheOpenSeaIsOpenAndAPondIsNot()
        {
            var world = new WorldData(5);
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 0; x < WorldData.Size; x++)
            {
                bool open = x > 292; // east of x = 100
                bool pond = Math.Abs(x - 100) < 4 && Math.Abs(z - 192) < 4;
                if (open || pond) sea[WorldData.Cell(x, z)] = 255;
            }
            world.Coast.Dirty();
            Assert.IsTrue(world.Coast.Seaward(96f, 0f, out float dx, out _));
            Assert.Greater(dx, .5f, "out to sea is east");
            Assert.Greater(world.Coast.Openness(100f, 0f), .6f);
            Assert.Less(world.Coast.Openness(-87f, 0f), .3f);
        }
    }
}
