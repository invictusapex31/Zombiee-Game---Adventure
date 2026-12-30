using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Scenery.Room;

namespace Wildbrush.Tests
{
    /// <summary>The browser has no threads, so the pictures are painted one after another there.</summary>
    public class PaintTests
    {
        [Test]
        public void PaintingInTurnMakesAllThePicturesStepByStep()
        {
            var watch = Stopwatch.StartNew();
            Textures pictures = null;
            Texture2DArray room = null;
            float last = 0f;
            int steps = 0;
            foreach (float done in Textures.PaintInTurn(t => pictures = t))
            {
                Assert.Greater(done, last);
                last = done;
                steps++;
            }
            Assert.AreEqual(1f, last, 1e-5f);
            foreach (float done in RoomPaint.PaintInTurn(t => room = t)) steps++;
            TestContext.WriteLine($"painted one after another in {watch.Elapsed.TotalSeconds:F1} s");
            UnityEngine.Debug.Log($"PAINT-TIME {watch.Elapsed.TotalSeconds:F1} s in {steps} steps");

            Textures whole = Textures.Paint();
            Assert.AreEqual(whole.Pines.depth, pictures.Pines.depth);
            Assert.AreEqual(whole.Plants.depth, pictures.Plants.depth);
            Assert.AreEqual(whole.Ridges[2].width, pictures.Ridges[2].width);
            Assert.AreEqual(RoomPaint.Paint().depth, room.depth);
        }
    }
}
