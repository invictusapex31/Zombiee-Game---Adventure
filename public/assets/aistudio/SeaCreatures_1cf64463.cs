using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery.Room;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The sea's animals as meshes: a gull in pieces (body, wings of two joints, legs for sitting) in the way of
    /// <see cref="Creatures"/>, and the fish strip that <see cref="Wildbrush.Wildlife.SeaLifeView"/> fills with every fish.
    /// Forward is +z. Our own shapes; the fish strip follows the brush mark of Shadeland (MIT), props/fish.js.
    /// </summary>
    public static class SeaCreatures
    {
        /// <summary>Segments along a fish; 13 columns of vertices, two rows across.</summary>
        public const int FishSegments = 12;

        private const int Paint = RoomPaint.Mottle, Feather = RoomPaint.Cloth;

        private static Color C(float r, float g, float b) => new Color(r, g, b);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static Mesh Make(System.Action<RoomMesh> parts)
        {
            var m = new RoomMesh();
            parts(m);
            return m.Build();
        }

        /// <summary>The gull's body: a rounded body, head, tail, and the short beak. White below, grey-violet on the back.</summary>
        public static Mesh GullBody()
        {
            Color back = C(.66f, .66f, .74f), white = C(.95f, .95f, .96f), beak = C(.86f, .66f, .34f);
            return Make(m =>
            {
                m.Ball(V(0, .072f, 0), V(.085f, .082f, .2f), white, 3, Quaternion.Euler(-4, 0, 0));
                m.Ball(V(0, .086f, .03f), V(.082f, .09f, .13f), back, 3, Quaternion.Euler(-4, 0, 0));
                m.Ball(V(0, .1f, .15f), V(.058f, .06f, .07f), white, 3);
                m.Ball(V(0, .064f, -.2f), V(.05f, .02f, .09f), back, 3, Quaternion.Euler(10, 0, 0));
                m.Rod(V(0, .098f, .18f), V(0, .094f, .25f), .011f, beak, Paint, 5);
                for (int side = -1; side <= 1; side += 2)
                    m.Ball(V(side * .036f, .09f, .1f), V(.02f, .02f, .02f), C(.05f, .04f, .06f), 2);
            });
        }

        /// <summary>One wing reaching out along +x from the shoulder, in two joints: the inner one grey-violet, the outer
        /// one darker towards the dark tip. Call with <paramref name="outer"/> false for the inner joint.</summary>
        public static Mesh GullWing(bool outer)
        {
            return outer
                ? Creatures.Wing(.22f, .06f, C(.5f, .5f, .6f), C(.04f, .03f, .08f))
                : Creatures.Wing(.2f, .085f, C(.86f, .86f, .9f), C(.6f, .6f, .68f));
        }

        /// <summary>The legs, shown only while the gull sits: two thin rods and the feet.</summary>
        public static Mesh GullLegs()
        {
            Color leg = C(.84f, .6f, .4f);
            return Make(m =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Rod(V(side * .03f, .06f, 0), V(side * .032f, .0f, .01f), .006f, leg, Paint, 5);
                    m.Rod(V(side * .032f, .0f, .01f), V(side * .032f, 0, .045f), .004f, leg, Paint, 4);
                }
            });
        }

        /// <summary>The strip of one fish, for drawing many at once: vertices are laid out fish after fish, 26 each, with the
        /// along-body coordinate in the vertex x (0 nose to 1 tail, 0..1 across the strip in y). Use with
        /// <see cref="FishIndices"/>.</summary>
        public static List<Vector3> FishStripVertices()
        {
            var v = new List<Vector3>(2 * (FishSegments + 1));
            for (int i = 0; i <= FishSegments; i++)
            {
                float u = i / (float)FishSegments;
                v.Add(new Vector3(u, 0f, 0f));
                v.Add(new Vector3(u, 1f, 0f));
            }
            return v;
        }

        /// <summary>Triangles for <paramref name="fish"/> strips laid out as <see cref="FishStripVertices"/>, one after another.</summary>
        public static int[] FishIndices(int fish)
        {
            int per = 2 * (FishSegments + 1);
            var index = new int[fish * FishSegments * 6];
            int o = 0;
            for (int f = 0; f < fish; f++)
                for (int i = 0; i < FishSegments; i++)
                {
                    int a = f * per + i * 2;
                    index[o++] = a;
                    index[o++] = a + 1;
                    index[o++] = a + 2;
                    index[o++] = a + 1;
                    index[o++] = a + 3;
                    index[o++] = a + 2;
                }
            return index;
        }

        /// <summary>Vertices per fish strip.</summary>
        public static int FishVertices => 2 * (FishSegments + 1);
    }
}
