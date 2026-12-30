using UnityEngine;

namespace Wildbrush.Wildlife
{
    /// <summary>
    /// Four feet that stay where they are put. While a foot is down it does not move at all; it is
    /// lifted and carried to where the body will be when it comes down again. So nothing ever slides.
    /// </summary>
    public sealed class Gait
    {
        private const float Planted = .64f; // share of a cycle each foot is on the ground
        private static readonly float[] WalkPhase = { .25f, .75f, 0f, .5f }; // fore left, fore right, hind left, hind right

        private readonly Vector3[] home;
        private readonly float stride, lift;
        private readonly Vector3[] foot = new Vector3[4], from = new Vector3[4];
        private readonly bool[] down = new bool[4];
        private float cycle;
        private bool placed;

        public Gait(Vector3[] home, float stride, float lift)
        {
            this.home = home;
            this.stride = stride;
            this.lift = lift;
        }

        public Vector3 Foot(int i) => foot[i];
        public bool Down(int i) => down[i];

        /// <summary>
        /// One step of time for a body here, moving this fast. <paramref name="ground"/> gives the height
        /// underfoot.
        /// </summary>
        public void Tick(Vector3 body, Quaternion turn, Vector3 velocity, float dt, System.Func<float, float, float> ground)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (!placed)
            {
                placed = true;
                for (int i = 0; i < 4; i++)
                {
                    foot[i] = from[i] = Under(body + turn * home[i], ground);
                    down[i] = true;
                }
            }
            // The cycle runs with the distance covered; standing, the last steps are finished.
            bool moving = speed > .05f;
            bool unsettled = false;
            if (!moving)
                for (int i = 0; i < 4; i++)
                    unsettled |= !down[i] || Flat(foot[i] - (body + turn * home[i])) > stride * .35f;
            if (moving || unsettled) cycle = Mathf.Repeat(cycle + Mathf.Max(speed / stride, .9f) * dt, 1f);

            float period = stride / Mathf.Max(speed, stride * .9f);
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(cycle + WalkPhase[i], 1f);
                Vector3 rest = body + turn * home[i];
                if (t < Planted || (!moving && !unsettled))
                {
                    if (!down[i])
                    {
                        down[i] = true;
                        foot[i] = Under(foot[i], ground);
                    }
                    from[i] = foot[i];
                    continue;
                }
                down[i] = false;
                float s = (t - Planted) / (1f - Planted);
                // Where the body will be when this foot is half way through standing on it.
                Vector3 to = rest + velocity * period * ((1f - s) * (1f - Planted) + Planted * .5f);
                Vector3 p = Vector3.Lerp(from[i], Under(to, ground), Mathf.SmoothStep(0f, 1f, s));
                p.y += Mathf.Sin(s * Mathf.PI) * lift;
                foot[i] = p;
            }
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static Vector3 Under(Vector3 p, System.Func<float, float, float> ground) => new Vector3(p.x, ground(p.x, p.z), p.z);

        /// <summary>
        /// Where the middle joint goes for a leg of two bones from <paramref name="hip"/> to the foot,
        /// bent towards <paramref name="bend"/>.
        /// </summary>
        public static Vector3 Knee(Vector3 hip, Vector3 toward, float upper, float lower, Vector3 bend)
        {
            Vector3 along = toward - hip;
            float far = Mathf.Clamp(along.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            along = along.normalized;
            float a = (upper * upper - lower * lower + far * far) / (2f * far);
            float out2 = Mathf.Sqrt(Mathf.Max(0f, upper * upper - a * a));
            Vector3 side = (bend - along * Vector3.Dot(bend, along)).normalized;
            return hip + along * a + side * out2;
        }
    }
}
