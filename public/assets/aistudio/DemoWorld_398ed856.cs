#if !UNITY_WEBGL || UNITY_EDITOR
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>A small painted valley with a river, woods, meadow and a cabin, for scripted pictures.</summary>
    internal static class DemoWorld
    {
        public static readonly (Tool tool, float radius, Vector2[] path)[] Strokes =
        {
            (Tool.Hills, 16f, new[] { new Vector2(-66, 44), new Vector2(-36, 74), new Vector2(8, 82) }),
            (Tool.Hills, 14f, new[] { new Vector2(64, 40), new Vector2(72, 4), new Vector2(64, -34) }),
            (Tool.Water, 8f, new[] { new Vector2(36, 80), new Vector2(18, 38), new Vector2(20, 4), new Vector2(34, -44), new Vector2(26, -84) }),
            (Tool.Forest, 16f, new[] { new Vector2(-40, -6), new Vector2(-46, 40), new Vector2(-18, 54), new Vector2(4, 48) }),
            (Tool.Forest, 14f, new[] { new Vector2(48, -30), new Vector2(46, 18), new Vector2(50, 56), new Vector2(18, 70) }),
            (Tool.Forest, 12f, new[] { new Vector2(-44, -34), new Vector2(-18, -52), new Vector2(8, -54) }),
            (Tool.Meadow, 13f, new[] { new Vector2(-22, -20), new Vector2(2, -16), new Vector2(0, 14), new Vector2(-18, 22) }),
            (Tool.Rocks, 5f, new[] { new Vector2(9, 10), new Vector2(10, 16) }),
        };

        /// <summary>Where the cabin stands; its front faces -z.</summary>
        public static readonly Vector2 Cabin = new Vector2(-8, 8);

        public static void Paint(WorldData world)
        {
            var brush = new Painting(world);
            foreach (var stroke in Strokes)
            {
                brush.Begin(stroke.tool, stroke.radius, stroke.path[0].x, stroke.path[0].y);
                for (int i = 1; i < stroke.path.Length; i++)
                for (int k = 1; k <= 12; k++)
                {
                    Vector2 p = Vector2.Lerp(stroke.path[i - 1], stroke.path[i], k / 12f);
                    brush.Extend(p.x, p.y);
                }
                brush.End();
            }
            brush.Begin(Tool.Cabin, 8f, Cabin.x, Cabin.y);
            brush.End();
        }
    }
}
#endif
