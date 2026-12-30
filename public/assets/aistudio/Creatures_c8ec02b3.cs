using UnityEngine;
using Wildbrush.Scenery.Room;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The animals' bodies, part by part, each round the point it turns on: soft rounded shapes in the
    /// same painted colours as everything else. Forward is +z.
    /// </summary>
    public static class Creatures
    {
        private const int Paint = RoomPaint.Mottle, Fur = RoomPaint.Cloth;

        private static Color C(float r, float g, float b) => new Color(r, g, b);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static Mesh Make(System.Action<RoomMesh> parts)
        {
            var m = new RoomMesh();
            parts(m);
            return m.Build();
        }

        private static void Ball(RoomMesh m, float x, float y, float z, float w, float h, float d, Color c, float pitch = 0f) =>
            m.Ball(V(x, y, z), V(w, h, d), c, Fur, Quaternion.Euler(pitch, 0, 0));

        /// <summary>A bone: thicker at the top, hanging down from its joint.</summary>
        public static Mesh Bone(float length, float top, float bottom, Color colour) => Make(m =>
        {
            m.Turned(Vector3.zero, colour, Fur, Quaternion.identity, 8,
                (0, -length - bottom * .6f), (bottom, -length), (bottom * 1.05f, -length * .8f), (Mathf.Lerp(top, bottom, .4f), -length * .45f),
                (top, -length * .1f), (top * .7f, top * .5f), (0, top * .7f));
        });

        public static Mesh Hoof(Color colour) => Make(m => Ball(m, 0, .025f, .012f, .065f, .06f, .085f, colour));

        public static Mesh DeerBody(Color coat, Color belly) => Make(m =>
        {
            Ball(m, 0, .02f, .24f, .42f, .52f, .56f, coat, -6);
            Ball(m, 0, .03f, -.02f, .4f, .44f, .72f, coat);
            Ball(m, 0, .05f, -.3f, .42f, .49f, .52f, coat, 8);
            Ball(m, 0, -.11f, .02f, .3f, .24f, .6f, belly);
            Ball(m, 0, .09f, -.52f, .26f, .3f, .14f, belly * 1.25f);
            Ball(m, 0, .2f, -.55f, .09f, .18f, .1f, coat * .85f, -30);
        });

        /// <summary>From the withers up to the poll.</summary>
        public static Mesh DeerNeck(Color coat, Color belly) => Make(m =>
        {
            m.Turned(Vector3.zero, coat, Fur, Quaternion.identity, 10,
                (0, -.14f), (.15f, -.04f), (.11f, .14f), (.075f, .36f), (.065f, .46f), (0, .5f));
            Ball(m, 0, .18f, .055f, .1f, .34f, .08f, belly);
        });

        public static Mesh DeerHead(Color coat, Color belly, bool antlers) => Make(m =>
        {
            Ball(m, 0, .03f, .07f, .16f, .17f, .22f, coat);
            Ball(m, 0, -.005f, .19f, .1f, .1f, .2f, coat, 8);
            Ball(m, 0, -.02f, .265f, .085f, .075f, .09f, belly);
            Ball(m, 0, 0f, .305f, .05f, .045f, .035f, C(.14f, .1f, .11f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .062f, .065f, .125f, .03f, .034f, .03f, C(.1f, .07f, .08f));
                m.Ball(V(side * .12f, .14f, .0f), V(.075f, .17f, .035f), coat, Fur, Quaternion.Euler(-12, 0, -side * 42));
                m.Ball(V(side * .122f, .14f, .012f), V(.045f, .12f, .02f), belly, Fur, Quaternion.Euler(-12, 0, -side * 42));
                if (!antlers) continue;
                Color horn = C(.62f, .5f, .36f);
                Vector3 a = V(side * .05f, .1f, .03f), b = V(side * .17f, .34f, -.03f), c = V(side * .2f, .52f, .05f);
                m.Rod(a, b, .02f, horn, Paint, 6);
                m.Rod(b, c, .015f, horn, Paint, 6);
                m.Rod(Vector3.Lerp(a, b, .45f), V(side * .11f, .3f, .1f), .012f, horn, Paint, 6);
                m.Rod(b, V(side * .29f, .46f, -.04f), .012f, horn, Paint, 6);
            }
        });

        public static Mesh FoxBody(Color coat, Color belly) => Make(m =>
        {
            Ball(m, 0, .01f, .15f, .23f, .25f, .34f, coat);
            Ball(m, 0, .01f, -.06f, .2f, .22f, .44f, coat);
            Ball(m, 0, .02f, -.19f, .22f, .24f, .28f, coat);
            Ball(m, 0, -.06f, .17f, .16f, .16f, .26f, belly);
        });

        public static Mesh FoxHead(Color coat, Color belly) => Make(m =>
        {
            Ball(m, 0, .03f, .04f, .17f, .15f, .16f, coat);
            Ball(m, 0, -.012f, .1f, .13f, .085f, .1f, belly);
            m.Turned(V(0, .005f, .1f), coat, Fur, Quaternion.Euler(90, 0, 0), 8, (.05f, 0), (.028f, .08f), (.012f, .13f), (0, .135f));
            Ball(m, 0, .008f, .235f, .032f, .03f, .03f, C(.1f, .07f, .08f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .045f, .055f, .105f, .022f, .022f, .02f, C(.12f, .07f, .05f));
                m.Turned(V(side * .055f, .08f, .02f), coat * .9f, Fur, Quaternion.Euler(-6, 0, -side * 18), 7, (.038f, 0), (.022f, .06f), (0, .12f));
                m.Turned(V(side * .056f, .09f, .036f), C(.2f, .1f, .09f), Fur, Quaternion.Euler(-6, 0, -side * 18), 6, (.018f, 0), (.008f, .05f), (0, .085f));
            }
        });

        public static Mesh FoxBrush(Color coat, Color tip) => Make(m =>
        {
            Ball(m, 0, 0, -.14f, .15f, .15f, .34f, coat);
            Ball(m, 0, .01f, -.31f, .14f, .14f, .26f, coat);
            Ball(m, 0, .02f, -.43f, .09f, .09f, .15f, tip);
        });

        public static Mesh RabbitBody(Color coat, Color belly) => Make(m =>
        {
            Ball(m, 0, .13f, -.04f, .2f, .22f, .27f, coat, -14);
            Ball(m, 0, .14f, .09f, .16f, .18f, .17f, coat);
            Ball(m, 0, .09f, .06f, .12f, .11f, .18f, belly);
            Ball(m, 0, .15f, -.17f, .09f, .09f, .08f, C(.96f, .92f, .86f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .078f, .045f, -.04f, .07f, .085f, .19f, coat);
                Ball(m, side * .045f, .025f, .13f, .048f, .06f, .09f, coat);
            }
        });

        public static Mesh RabbitHead(Color coat, Color belly) => Make(m =>
        {
            Ball(m, 0, .03f, .03f, .12f, .12f, .14f, coat);
            Ball(m, 0, .008f, .085f, .075f, .065f, .07f, belly);
            Ball(m, 0, .018f, .122f, .022f, .018f, .016f, C(.45f, .22f, .22f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .048f, .048f, .066f, .022f, .024f, .022f, C(.08f, .05f, .06f));
                m.Ball(V(side * .034f, .155f, -.012f), V(.045f, .17f, .026f), coat, Fur, Quaternion.Euler(-12, 0, -side * 9));
                m.Ball(V(side * .035f, .155f, .001f), V(.024f, .13f, .014f), C(.78f, .52f, .5f), Fur, Quaternion.Euler(-12, 0, -side * 9));
            }
        });

        public static Mesh BirdBody(Color back, Color breast) => Make(m =>
        {
            Ball(m, 0, .07f, 0, .085f, .085f, .13f, back, -18);
            Ball(m, 0, .062f, .022f, .072f, .068f, .085f, breast, -18);
            Ball(m, 0, .125f, .05f, .065f, .062f, .065f, back);
            m.Turned(V(0, .122f, .078f), C(.86f, .6f, .2f), Paint, Quaternion.Euler(94, 0, 0), 6, (.012f, 0), (0, .032f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .027f, .134f, .07f, .012f, .012f, .012f, C(.05f, .03f, .04f));
                m.Rod(V(side * .02f, .045f, 0), V(side * .022f, 0, .008f), .004f, C(.4f, .26f, .2f), Paint, 5);
            }
            m.Ball(V(0, .082f, -.085f), V(.045f, .014f, .11f), back * .8f, Fur, Quaternion.Euler(20, 0, 0));
        });

        /// <summary>One wing reaching towards +x from the shoulder.</summary>
        public static Mesh Wing(float span, float chord, Color colour, Color tip) => Make(m =>
            m.Sheet(6, 3, (u, v) => V(u * span, -u * u * span * .08f, (v - .62f) * chord * (1f - u * u * .75f) - u * u * chord * .3f),
                (u, v) => Color.Lerp(colour, tip, u * u), Fur, 1f));

        public static Mesh DuckBody(Color back, Color breast, Color wing) => Make(m =>
        {
            Ball(m, 0, .07f, -.02f, .2f, .17f, .34f, back);
            Ball(m, 0, .055f, .1f, .17f, .15f, .17f, breast);
            for (int side = -1; side <= 1; side += 2) Ball(m, side * .083f, .09f, -.04f, .05f, .1f, .23f, wing, -4);
            m.Turned(V(0, .1f, -.16f), back * .8f, Fur, Quaternion.Euler(-55, 0, 0), 7, (.045f, 0), (.02f, .07f), (0, .1f));
        });

        public static Mesh DuckHead(Color head) => Make(m =>
        {
            m.Turned(V(0, -.02f, -.01f), head, Fur, Quaternion.Euler(14, 0, 0), 8, (0, 0), (.042f, .02f), (.033f, .11f), (0, .13f));
            Ball(m, 0, .115f, .035f, .095f, .09f, .11f, head);
            Ball(m, 0, .1f, .11f, .052f, .026f, .08f, C(.92f, .66f, .16f));
            for (int side = -1; side <= 1; side += 2) Ball(m, side * .04f, .13f, .065f, .015f, .015f, .015f, C(.05f, .03f, .04f));
        });

        public static Mesh Squirrel(Color coat, Color belly) => Make(m =>
        {
            // Head up, belly to the trunk: +y is up the tree, -z is towards it.
            Ball(m, 0, 0, .03f, .1f, .17f, .09f, coat);
            Ball(m, 0, -.01f, .06f, .07f, .12f, .05f, belly);
            Ball(m, 0, .11f, .045f, .085f, .09f, .08f, coat);
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .03f, .17f, .04f, .025f, .055f, .02f, coat);
                Ball(m, side * .034f, .125f, .078f, .014f, .014f, .012f, C(.07f, .04f, .05f));
                Ball(m, side * .055f, -.065f, .005f, .045f, .07f, .045f, coat);
                Ball(m, side * .052f, .05f, 0, .032f, .05f, .035f, coat);
            }
            Ball(m, 0, -.11f, .05f, .08f, .13f, .07f, coat);
            Ball(m, 0, -.15f, .1f, .11f, .15f, .09f, coat * 1.08f);
            Ball(m, 0, -.08f, .14f, .12f, .17f, .09f, coat * 1.15f);
        });

        public static Mesh OwlBody() => Make(m =>
        {
            Color coat = C(.46f, .34f, .28f), breast = C(.78f, .66f, .5f);
            Ball(m, 0, .15f, 0, .23f, .32f, .2f, coat);
            Ball(m, 0, .13f, .05f, .17f, .25f, .14f, breast);
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .1f, .13f, -.01f, .075f, .26f, .15f, coat * .8f);
                Ball(m, side * .045f, .01f, .06f, .05f, .03f, .07f, C(.7f, .5f, .2f));
            }
            Ball(m, 0, .01f, -.08f, .1f, .12f, .05f, coat * .75f);
        });

        public static Mesh OwlHead() => Make(m =>
        {
            Color coat = C(.46f, .34f, .28f), face = C(.84f, .74f, .58f);
            Ball(m, 0, .07f, 0, .21f, .17f, .17f, coat);
            m.Turned(V(0, .06f, .09f), C(.8f, .55f, .15f), Paint, Quaternion.Euler(120, 0, 0), 6, (.016f, 0), (0, .04f));
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(m, side * .047f, .075f, .06f, .095f, .1f, .06f, face);
                Ball(m, side * .045f, .08f, .092f, .04f, .042f, .014f, C(.92f, .66f, .12f));
                Ball(m, side * .045f, .08f, .1f, .02f, .022f, .008f, C(.06f, .03f, .03f));
                m.Turned(V(side * .07f, .12f, 0), coat, Fur, Quaternion.Euler(0, 0, -side * 28), 6, (.025f, 0), (0, .08f));
            }
        });

        public static Mesh ButterflyWing(Color colour, Color edge) => Make(m =>
            m.Sheet(6, 6, (u, v) =>
                {
                    float z = (v - .5f) * 2f, reach = .07f * (z > 0 ? 1f : .72f) * Mathf.Sqrt(Mathf.Max(0f, 1f - z * z)) * (.75f + .25f * Mathf.Abs(Mathf.Cos(z * 3.1f)));
                    return V(.004f + u * reach, 0, z * .055f);
                },
                (u, v) => u > .82f ? edge : Color.Lerp(colour, Color.white, u < .25f ? 0f : .1f), Paint, 1f));
    }
}
