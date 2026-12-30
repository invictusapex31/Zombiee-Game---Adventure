using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Wildlife
{
    /// <summary>The animals on stage: bodies for those the herd holds, moved part by part.</summary>
    public sealed class WildlifeView
    {
        private const int FlockBirds = 11;

        private readonly Kit kit;
        private readonly Herd herd;
        private readonly WorldData world;
        private readonly Transform root;
        private readonly Dictionary<Animal, Body> bodies = new Dictionary<Animal, Body>();
        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private readonly List<Animal> gone = new List<Animal>();
        private readonly (Transform at, Transform left, Transform right)[] flock = new (Transform, Transform, Transform)[FlockBirds];
        private readonly Transform flockRoot;
        private readonly System.Func<float, float, float> ground;
        private Vector3 flockAt;
        private float flockYaw = 70f, clock;

        public WildlifeView(Kit kit, WorldData world, Herd herd)
        {
            this.kit = kit;
            this.world = world;
            this.herd = herd;
            ground = world.Height;
            root = new GameObject("Wildlife").transform;
            flockRoot = new GameObject("Flock").transform;
            flockRoot.SetParent(root, false);
            var dark = new Color(.2f, .18f, .26f);
            for (int i = 0; i < FlockBirds; i++)
            {
                Transform bird = Node(flockRoot, "Bird", Mesh("flockbody", () => Creatures.BirdBody(dark, dark)), Vector3.zero);
                bird.localScale = Vector3.one * 2.6f;
                Transform left = Node(bird, "Wing", Mesh("flockwing", () => Creatures.Wing(.24f, .09f, dark, dark)), new Vector3(-.02f, .08f, 0));
                Transform right = Node(bird, "Wing", Mesh("flockwing", null), new Vector3(.02f, .08f, 0));
                left.localScale = new Vector3(-1, 1, 1);
                flock[i] = (bird, left, right);
            }
        }

        public void Show(bool on)
        {
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        }

        private Mesh Mesh(string name, System.Func<Mesh> make)
        {
            if (!meshes.TryGetValue(name, out Mesh mesh)) meshes[name] = mesh = make();
            return mesh;
        }

        private Transform Node(Transform parent, string name, Mesh mesh, Vector3 at)
        {
            GameObject go = mesh != null ? Kit.Show(parent, name, mesh, kit.Creature) : new GameObject(name);
            if (mesh == null) go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            return go.transform;
        }

        public void Tick(Vector3 walker, float dt)
        {
            clock += dt;
            foreach (Animal a in herd.Animals)
            {
                if (!bodies.TryGetValue(a, out Body body)) bodies[a] = body = Make(a);
                body.Pose(a, dt);
            }
            gone.Clear();
            foreach (var pair in bodies)
                if (!herd.Animals.Contains(pair.Key))
                    gone.Add(pair.Key);
            foreach (Animal a in gone)
            {
                Object.Destroy(bodies[a].Root.gameObject);
                bodies.Remove(a);
            }
            Flock(walker, dt);
        }

        public void Send(Vector3 at, float yaw)
        {
            flockAt = at;
            flockYaw = yaw;
        }

        /// <summary>A slow skein high up, crossing now and then.</summary>
        private void Flock(Vector3 walker, float dt)
        {
            Vector3 forward = Quaternion.Euler(0, flockYaw, 0) * Vector3.forward;
            var flat = new Vector2(flockAt.x - walker.x, flockAt.z - walker.z);
            if (flockAt == default || flat.magnitude > 190f)
            {
                flockYaw += 140f;
                forward = Quaternion.Euler(0, flockYaw, 0) * Vector3.forward;
                flockAt = new Vector3(walker.x, 0, walker.z) - forward * 130f + Quaternion.Euler(0, flockYaw, 0) * Vector3.right * 25f;
                flockAt.y = 34f;
            }
            flockYaw += Mathf.Sin(clock * .07f) * 3f * dt;
            flockAt += forward * (6.5f * dt);
            bool up = herd.Hour < 0f || (herd.Hour > 5.2f && herd.Hour < 20.2f);
            if (flockRoot.gameObject.activeSelf != up) flockRoot.gameObject.SetActive(up);
            Quaternion turn = Quaternion.Euler(0, flockYaw, 0);
            for (int i = 0; i < FlockBirds; i++)
            {
                int rank = (i + 1) / 2, side = i % 2 == 0 ? 1 : -1;
                var offset = new Vector3(side * rank * 1.7f + Mathf.Sin(clock * .5f + i) * .3f, Mathf.Sin(clock * .7f + i * 2f) * .4f,
                    -rank * 1.5f + Mathf.Sin(clock * .4f + i * 3f) * .3f);
                flock[i].at.SetPositionAndRotation(flockAt + turn * offset, turn);
                // A few strokes, then a glide.
                float phase = clock * 8f + i * 1.3f;
                float effort = Mathf.SmoothStep(0f, 1f, Mathf.Sin(clock * .9f + i) * 1.6f + .7f);
                float beat = Mathf.Lerp(8f, Mathf.Sin(phase) * 42f, effort);
                flock[i].right.localRotation = Quaternion.Euler(0, 0, beat);
                flock[i].left.localRotation = Quaternion.Euler(0, 0, -beat);
            }
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b);

        private Body Make(Animal a)
        {
            var at = new GameObject(a.Kind.ToString()).transform;
            at.SetParent(root, false);
            switch (a.Kind)
            {
                case Kind.Deer: return Quadruped(at, a, false);
                case Kind.Fox: return Quadruped(at, a, true);
                case Kind.Rabbit: return Rabbit(at, a);
                case Kind.Songbird: return Songbird(at, a);
                case Kind.Duck: return Duck(at, a);
                case Kind.Squirrel: return Squirrel(at);
                case Kind.Owl: return Owl(at);
                case Kind.Butterfly: return Butterfly(at, a);
                default: return Firefly(at, a);
            }
        }

        private sealed class Body
        {
            public Transform Root;
            public System.Action<Animal, float> Pose;
        }

        private Body Quadruped(Transform at, Animal a, bool fox)
        {
            bool stag = !fox && a.Seed > .66f;
            Color coat = fox ? C(.86f, .42f, .16f) : Color.Lerp(C(.62f, .4f, .26f), C(.52f, .34f, .26f), a.Seed);
            Color belly = fox ? C(.95f, .88f, .8f) : C(.82f, .68f, .52f), shank = fox ? C(.2f, .12f, .11f) : coat * .75f;
            float size = fox ? 1f : .92f + a.Seed * .18f;
            string key = fox ? "fox" : "deer" + (stag ? "stag" : "") + Mathf.RoundToInt(a.Seed * 2);
            float hipY = fox ? .34f : .9f, upper = fox ? .18f : .46f, lower = fox ? .19f : .48f;
            float halfX = fox ? .075f : .13f, foreZ = fox ? .17f : .3f, hindZ = fox ? -.19f : -.32f;

            at.localScale = Vector3.one * size;
            Transform torso = Node(at, "Body", Mesh(key + "body", () => fox ? Creatures.FoxBody(coat, belly) : Creatures.DeerBody(coat, belly)), new Vector3(0, hipY + (fox ? .03f : .04f), 0));
            Transform neck, head, tail = null;
            if (fox)
            {
                neck = Node(torso, "Neck", null, new Vector3(0, .07f, .26f));
                head = Node(neck, "Head", Mesh(key + "head", () => Creatures.FoxHead(coat, belly)), new Vector3(0, .07f, .05f));
                tail = Node(torso, "Tail", Mesh(key + "tail", () => Creatures.FoxBrush(coat, belly)), new Vector3(0, .02f, -.27f));
            }
            else
            {
                neck = Node(torso, "Neck", Mesh(key + "neck", () => Creatures.DeerNeck(coat, belly)), new Vector3(0, .12f, .42f));
                head = Node(neck, "Head", Mesh(key + "head", () => Creatures.DeerHead(coat, belly, stag)), new Vector3(0, .46f, 0));
            }

            var legs = new (Transform thigh, Transform shin, Transform hoof)[4];
            var hips = new Vector3[4];
            var home = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                bool fore = i < 2;
                float x = i % 2 == 0 ? -halfX : halfX, z = fore ? foreZ : hindZ;
                hips[i] = new Vector3(x, hipY, z);
                home[i] = new Vector3(x, 0, z + (fore ? .02f : -.04f)) * size;
                float thick = fox ? .045f : fore ? .07f : .095f, thin = fox ? .022f : .034f;
                legs[i] = (Node(at.parent, "Thigh", Mesh(key + "thigh" + fore, () => Creatures.Bone(upper, thick, thin * 1.2f, coat)), Vector3.zero),
                    Node(at.parent, "Shin", Mesh(key + "shin", () => Creatures.Bone(lower, thin * 1.15f, thin * .75f, shank)), Vector3.zero),
                    Node(at.parent, "Hoof", Mesh(key + "hoof", () => Creatures.Hoof(fox ? shank : C(.2f, .14f, .13f))), Vector3.zero));
                legs[i].thigh.SetParent(at, true);
                legs[i].shin.SetParent(at, true);
                legs[i].hoof.SetParent(at, true);
                legs[i].thigh.localScale = legs[i].shin.localScale = legs[i].hoof.localScale = fox ? new Vector3(1, 1, 1) : Vector3.one;
                if (fox) legs[i].hoof.localScale = Vector3.one * .65f;
            }
            var gait = new Gait(home, (fox ? .42f : .95f) * size, (fox ? .06f : .11f) * size);
            float graze = 0f;

            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    Quaternion turn = Quaternion.Euler(0, animal.Yaw, 0);
                    at.SetPositionAndRotation(animal.At, turn);
                    gait.Tick(animal.At, turn, animal.Velocity, dt, ground);
                    float speed = animal.Velocity.magnitude;
                    float bob = Mathf.Sin(animal.Age * (fox ? 11f : 6.5f)) * Mathf.Min(speed, 1.5f) * (fox ? .006f : .012f);
                    torso.localPosition = new Vector3(0, hipY + (fox ? .03f : .04f) + bob + Mathf.Sin(animal.Age * 1.7f) * .004f, 0);
                    graze = Mathf.MoveTowards(graze, animal.Mood == Mood.Feeding ? 1f : 0f, dt * .7f);
                    float ease = Mathf.SmoothStep(0f, 1f, graze);
                    if (fox)
                    {
                        neck.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 58f, ease), Mathf.Sin(animal.Age * .6f) * 12f * (1f - ease), 0);
                        head.localRotation = Quaternion.Euler(ease * 6f, 0, 0);
                        tail.localRotation = Quaternion.Euler(-12f + speed * 6f + Mathf.Sin(animal.Age * 1.3f) * 4f, Mathf.Sin(animal.Age * 2.1f) * 9f, 0);
                    }
                    else
                    {
                        // Down to the grass with the whole neck; the head stays level with the ground.
                        float reach = Mathf.Lerp(30f, 142f, ease) + (animal.Mood == Mood.Going ? 14f * (1f - ease) : 0f) + Mathf.Sin(animal.Age * 3f) * 2f * ease;
                        neck.localRotation = Quaternion.Euler(reach, 0, 0);
                        float glance = animal.Mood == Mood.Looking ? Mathf.Sin(animal.Age * .8f + animal.Seed * 9f) * 28f : 0f;
                        head.localRotation = Quaternion.Euler(-reach + Mathf.Lerp(8f, 62f, ease), glance, 0);
                    }
                    Vector3 side = turn * Vector3.forward;
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 hip = at.TransformPoint(hips[i] + new Vector3(0, bob, 0));
                        Vector3 foot = gait.Foot(i);
                        Vector3 ankle = foot + Vector3.up * (.04f * size);
                        // Fore legs bend forward at the knee, hind legs back at the hock.
                        Vector3 knee = Gait.Knee(hip, ankle, upper * size, lower * size, i < 2 ? side : -side);
                        legs[i].thigh.SetPositionAndRotation(hip, Quaternion.FromToRotation(Vector3.down, knee - hip) * turn);
                        legs[i].shin.SetPositionAndRotation(knee, Quaternion.FromToRotation(Vector3.down, ankle - knee) * turn);
                        legs[i].hoof.SetPositionAndRotation(foot, turn);
                    }
                }
            };
        }

        private Body Rabbit(Transform at, Animal a)
        {
            Color coat = Color.Lerp(C(.6f, .46f, .36f), C(.5f, .43f, .42f), a.Seed), belly = C(.86f, .78f, .68f);
            string key = "rabbit" + (a.Seed > .5f ? 1 : 0);
            Transform body = Node(at, "Body", Mesh(key, () => Creatures.RabbitBody(coat, belly)), Vector3.zero);
            Transform head = Node(body, "Head", Mesh(key + "head", () => Creatures.RabbitHead(coat, belly)), new Vector3(0, .2f, .12f));
            at.localScale = Vector3.one * (.95f + a.Seed * .25f);
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    at.SetPositionAndRotation(animal.At, Quaternion.Euler(0, animal.Yaw, 0));
                    float stretch = Mathf.Sin(animal.Hop * Mathf.PI);
                    body.localScale = new Vector3(1f, 1f - stretch * .12f, 1f + stretch * .3f);
                    body.localRotation = Quaternion.Euler(Mathf.Sin(animal.Hop * Mathf.PI * 2f) * -18f, 0, 0);
                    bool feeding = animal.Mood == Mood.Feeding && animal.Hop == 0f;
                    Quaternion want = Quaternion.Euler(feeding ? 34f + Mathf.Sin(animal.Age * 14f) * 3f : -6f, feeding ? 0f : Mathf.Sin(animal.Age * .9f) * 25f, 0);
                    head.localRotation = Quaternion.Slerp(head.localRotation, want, 1f - Mathf.Exp(-8f * dt));
                }
            };
        }

        private Body Songbird(Transform at, Animal a)
        {
            int look = (int)(a.Seed * 2.999f);
            Color back = look == 0 ? C(.34f, .46f, .7f) : look == 1 ? C(.5f, .36f, .28f) : C(.4f, .42f, .4f);
            Color breast = look == 0 ? C(.94f, .8f, .4f) : look == 1 ? C(.9f, .44f, .24f) : C(.9f, .86f, .78f);
            Transform body = Node(at, "Body", Mesh("bird" + look, () => Creatures.BirdBody(back, breast)), Vector3.zero);
            Transform left = Node(body, "Wing", Mesh("birdwing" + look, () => Creatures.Wing(.14f, .08f, back, back * .6f)), new Vector3(-.035f, .085f, 0));
            Transform right = Node(body, "Wing", Mesh("birdwing" + look, null), new Vector3(.035f, .085f, 0));
            at.localScale = Vector3.one * 1.25f;
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    bool flying = animal.Mood == Mood.Flying;
                    at.SetPositionAndRotation(animal.At, Quaternion.Euler(0, animal.Yaw, 0));
                    bool peck = !flying && animal.Hop == 0f && animal.Mood == Mood.Feeding && Mathf.Repeat(animal.Age + animal.Seed * 3f, 1.4f) < .28f;
                    body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(peck ? 42f : flying ? 12f : 0f, 0, 0), 1f - Mathf.Exp(-18f * dt));
                    float beat = flying ? Mathf.Sin(animal.Age * 26f) * 62f : 0f;
                    // Folded along the sides when not flying.
                    right.localRotation = flying ? Quaternion.Euler(0, 0, beat) : Quaternion.Euler(0, 82f, -62f);
                    left.localRotation = flying ? Quaternion.Euler(0, 0, -beat) : Quaternion.Euler(0, -82f, 62f);
                    left.localScale = new Vector3(-1, 1, 1);
                    // Mirrored by scale, so the angles of the left wing run the other way.
                    if (!flying) left.localRotation = Quaternion.Euler(0, -82f, 62f);
                }
            };
        }

        private Body Duck(Transform at, Animal a)
        {
            bool drake = a.Seed > .45f;
            Color back = drake ? C(.56f, .54f, .54f) : C(.52f, .38f, .26f), breast = drake ? C(.46f, .24f, .2f) : C(.64f, .5f, .36f);
            Color wing = drake ? C(.34f, .32f, .4f) : C(.4f, .3f, .24f), crown = drake ? C(.12f, .42f, .3f) : C(.56f, .42f, .28f);
            string key = "duck" + drake;
            Transform body = Node(at, "Body", Mesh(key, () => Creatures.DuckBody(back, breast, wing)), Vector3.zero);
            Transform head = Node(body, "Head", Mesh(key + "head", () => Creatures.DuckHead(crown)), new Vector3(0, .11f, .13f));
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    float speed = animal.Velocity.magnitude;
                    float bob = Mathf.Sin(animal.Age * 2.2f + animal.Seed * 9f) * .012f;
                    at.SetPositionAndRotation(animal.At + Vector3.up * (bob - .025f), Quaternion.Euler(0, animal.Yaw, 0));
                    body.localRotation = Quaternion.Euler(Mathf.Sin(animal.Age * 1.7f) * 2f, 0, Mathf.Sin(animal.Age * 5f) * speed * 4f);
                    // Dabbling now and then.
                    bool dip = animal.Mood == Mood.Feeding && Mathf.Repeat(animal.Age + animal.Seed * 8f, 6f) < 1.6f;
                    Quaternion want = Quaternion.Euler(dip ? 95f : 0f, dip ? 0f : Mathf.Sin(animal.Age * .7f) * 30f, 0);
                    head.localRotation = Quaternion.Slerp(head.localRotation, want, 1f - Mathf.Exp(-5f * dt));
                }
            };
        }

        private Body Squirrel(Transform at)
        {
            Node(at, "Body", Mesh("squirrel", () => Creatures.Squirrel(C(.72f, .34f, .16f), C(.92f, .8f, .64f))), Vector3.zero);
            float heading = 1f;
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    if (Mathf.Abs(animal.Velocity.y) > .2f) heading = Mathf.MoveTowards(heading, Mathf.Sign(animal.Velocity.y), dt * 9f);
                    // Belly to the bark, head the way it is going.
                    at.SetPositionAndRotation(animal.At, Quaternion.Euler(0, animal.Yaw, 0) * Quaternion.Euler(0, 0, heading >= 0 ? 0f : 180f));
                }
            };
        }

        private Body Owl(Transform at)
        {
            Node(at, "Body", Mesh("owl", Creatures.OwlBody), Vector3.zero);
            Transform head = Node(at, "Head", Mesh("owlhead", Creatures.OwlHead), new Vector3(0, .26f, 0));
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    var away = new Vector3(animal.At.x - animal.Home.x, 0, animal.At.z - animal.Home.z);
                    float out2 = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                    at.SetPositionAndRotation(animal.At + away.normalized * .08f, Quaternion.Euler(0, out2, 0));
                    head.localRotation = Quaternion.Euler(0, Mathf.Clamp(Mathf.DeltaAngle(out2, animal.Yaw), -140f, 140f), 0);
                }
            };
        }

        private Body Butterfly(Transform at, Animal a)
        {
            int look = (int)(a.Seed * 2.999f);
            Color colour = look == 0 ? C(.95f, .6f, .18f) : look == 1 ? C(.5f, .62f, .95f) : C(.96f, .92f, .7f);
            Mesh wing = Mesh("butterfly" + look, () => Creatures.ButterflyWing(colour, C(.2f, .12f, .14f)));
            Transform left = Node(at, "Wing", wing, Vector3.zero), right = Node(at, "Wing", wing, Vector3.zero);
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    at.SetPositionAndRotation(animal.At, Quaternion.Euler(-12f, animal.Yaw, 0));
                    float beat = 28f + Mathf.Sin(animal.Age * 17f + animal.Seed * 20f) * 52f;
                    right.localRotation = Quaternion.Euler(0, 0, beat);
                    left.localRotation = Quaternion.Euler(0, 0, 180f - beat);
                }
            };
        }

        private Body Firefly(Transform at, Animal a)
        {
            Mesh glow = Mesh("firefly", () => Meshes.Wisps(new[]
            {
                new Wisp { Width = .2f, Height = .2f, R = .8f, G = 1f, B = .45f, A = .5f },
                new Wisp { Width = .04f, Height = .04f, R = 1f, G = 1f, B = .8f, A = 1f }
            }));
            GameObject light = Kit.Show(at, "Light", glow, kit.Glow);
            return new Body
            {
                Root = at,
                Pose = (animal, dt) =>
                {
                    at.position = animal.At;
                    // Slow breathing light, each on its own time.
                    float on = Mathf.Clamp01(Mathf.Sin(animal.Age * 1.6f + animal.Seed * 40f) * 1.5f + .4f);
                    light.transform.localScale = Vector3.one * (.25f + .75f * on);
                }
            };
        }
    }
}
