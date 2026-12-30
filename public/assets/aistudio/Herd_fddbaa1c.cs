using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Wildlife
{
    public enum Kind
    {
        Deer,
        Rabbit,
        Fox,
        Songbird,
        Duck,
        Squirrel,
        Owl,
        Butterfly,
        Firefly
    }

    public enum Mood
    {
        /// <summary>Grazing, pecking, dabbling.</summary>
        Feeding,
        /// <summary>Head up, watching.</summary>
        Looking,
        Going,
        /// <summary>Moving off from the walker.</summary>
        Leaving,
        Flying
    }

    public sealed class Animal
    {
        public Kind Kind;
        public Mood Mood;
        public Vector3 At, Velocity, Home, Goal;
        public float Yaw, Timer, Age, Seed;
        /// <summary>0 to 1 through a hop.</summary>
        public float Hop;
        public bool Gone;
    }

    /// <summary>
    /// The quiet animals round the walker: few, shy and never a danger. Where each kind lives follows
    /// what was painted. No scene access.
    /// </summary>
    public sealed class Herd
    {
        private const float Far = 80f;
        private static readonly (Kind kind, int most, float near, float far)[] Wanted =
        {
            (Kind.Deer, 3, 20f, 48f), (Kind.Rabbit, 3, 11f, 30f), (Kind.Fox, 1, 24f, 50f), (Kind.Songbird, 7, 8f, 28f),
            (Kind.Duck, 5, 9f, 45f), (Kind.Squirrel, 2, 8f, 26f), (Kind.Owl, 1, 10f, 32f), (Kind.Butterfly, 9, 4f, 22f),
            (Kind.Firefly, 28, 5f, 28f)
        };

        public readonly List<Animal> Animals = new List<Animal>();
        /// <summary>Songbirds have just flown up from here.</summary>
        public event Action<Vector3> Flushed;

        private readonly WorldData world;
        private readonly System.Random random;
        private readonly List<Plant> trees = new List<Plant>();
        private float lookFor;

        /// <summary>The time of day; below zero means everyone is about.</summary>
        public float Hour = -1f;

        /// <summary>Who is up and about at this hour.</summary>
        public static bool Awake(Kind kind, float hour)
        {
            if (hour < 0f) return true;
            switch (kind)
            {
                case Kind.Deer: return (hour >= 4.8f && hour < 8.8f) || (hour >= 16.5f && hour < 20.5f);
                case Kind.Songbird: return hour >= 4.8f && hour < 19.6f;
                case Kind.Butterfly: return hour >= 7.5f && hour < 18.8f;
                case Kind.Squirrel: return hour >= 5.5f && hour < 19.5f;
                case Kind.Owl: return hour >= 19.5f || hour < 5f;
                case Kind.Firefly: return hour >= 16.5f || hour < 4.8f;
                default: return true;
            }
        }

        public Herd(WorldData world, int seed)
        {
            this.world = world;
            random = new System.Random(seed);
        }

        private float Range(float a, float b) => a + (b - a) * (float)random.NextDouble();

        private float Ground(float x, float z) => world.Height(x, z);

        private bool NearCabin(float x, float z, float margin)
        {
            foreach (Cabin c in world.Cabins)
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < (margin + 4f) * (margin + 4f))
                    return true;
            return false;
        }

        private float Drawn(Kind kind, float x, float z) => world.Attraction((Draws)(1 << (int)kind), x, z);

        private float WoodsNear(float x, float z, float far)
        {
            float most = 0f;
            for (int i = 0; i < 8; i++)
                most = Mathf.Max(most, world.Cover(x + Mathf.Sin(i * .785f) * far, z + Mathf.Cos(i * .785f) * far));
            return most;
        }

        /// <summary>Would this kind be at home at this spot?</summary>
        public bool Suits(Kind kind, float x, float z)
        {
            if (x * x + z * z > WorldData.WalkRadius * WorldData.WalkRadius) return false;
            float height = Ground(x, z);
            if (kind == Kind.Duck) return height < WorldData.WaterLevel - .25f;
            if (height < WorldData.WaterLevel + .12f) return false;
            if (kind != Kind.Butterfly && kind != Kind.Firefly && NearCabin(x, z, 3f)) return false;
            float cover = world.Cover(x, z), drawn = Drawn(kind, x, z);
            switch (kind)
            {
                // Deer graze in clearings: open ground with the woods close by, or meadow.
                case Kind.Deer: return cover < .2f && (drawn > .4f || WoodsNear(x, z, 12f) > .5f);
                case Kind.Rabbit: return cover < .35f && (drawn > .35f || WoodsNear(x, z, 7f) > .5f);
                case Kind.Fox: return cover < .5f && (drawn > .5f || WoodsNear(x, z, 10f) > .5f);
                case Kind.Songbird: return cover < .3f && (drawn > .25f || WoodsNear(x, z, 8f) > .5f);
                case Kind.Butterfly: return drawn > .35f && cover < .4f;
                case Kind.Firefly: return drawn > .4f || world.Sample(Layer.Water, x, z) / 255f > .03f || WoodsNear(x, z, 5f) > .5f;
                default: return drawn > .4f; // squirrels and the owl keep to the trees
            }
        }

        /// <summary>A trunk near this spot, for those who live on one.</summary>
        private bool Trunk(float x, float z, out Plant tree)
        {
            trees.Clear();
            Scatter.Trees(world, x - 4f, z - 4f, 8f, trees);
            tree = trees.Count > 0 ? trees[random.Next(trees.Count)] : default;
            return trees.Count > 0;
        }

        public void Tick(Vector3 walker, float dt)
        {
            dt = Mathf.Min(dt, .05f);
            lookFor -= dt;
            if (lookFor <= 0f)
            {
                lookFor = .25f;
                Fill(walker);
            }
            for (int i = Animals.Count - 1; i >= 0; i--)
            {
                Animal a = Animals[i];
                a.Age += dt;
                Act(a, walker, dt);
                Vector2 gap = new Vector2(a.At.x - walker.x, a.At.z - walker.z);
                // Those whose hours are over go when one is not right beside them.
                bool over = !Awake(a.Kind, Hour) && (gap.sqrMagnitude > 225f || a.Kind == Kind.Butterfly || a.Kind == Kind.Firefly);
                if (a.Gone || over || gap.sqrMagnitude > Far * Far || !StillHome(a)) Animals.RemoveAt(i);
            }
        }

        /// <summary>Painting can take a home away.</summary>
        private bool StillHome(Animal a)
        {
            if (a.Kind == Kind.Duck) return Ground(a.At.x, a.At.z) < WorldData.WaterLevel;
            if (a.Kind == Kind.Butterfly || a.Kind == Kind.Firefly || a.Mood == Mood.Flying) return true;
            if (a.Kind == Kind.Squirrel || a.Kind == Kind.Owl) return Drawn(a.Kind, a.Home.x, a.Home.z) > .05f;
            return Ground(a.At.x, a.At.z) > WorldData.WaterLevel - .1f;
        }

        /// <summary>Fill the places of those who are gone, out of sight distance, one try each time.</summary>
        private void Fill(Vector3 walker)
        {
            foreach (var want in Wanted)
            {
                int have = 0;
                foreach (Animal a in Animals)
                    if (a.Kind == want.kind)
                        have++;
                for (int attempt = 0; attempt < 6 && have < want.most && Awake(want.kind, Hour); attempt++)
                {
                    float angle = Range(0, 6.2832f), far = Range(want.near, want.far);
                    float x = walker.x + Mathf.Sin(angle) * far, z = walker.z + Mathf.Cos(angle) * far;
                    if (!Suits(want.kind, x, z)) continue;
                    Animal added = Add(want.kind, x, z);
                    if (added == null) continue;
                    have++;
                    // Those on a trunk settle on the side where they can be seen.
                    if (want.kind == Kind.Owl || want.kind == Kind.Squirrel) Face(added, walker);
                }
            }
        }

        private static void Face(Animal a, Vector3 walker)
        {
            float side = new Vector2(a.At.x - a.Home.x, a.At.z - a.Home.z).magnitude;
            a.Yaw = Toward(new Vector3(walker.x - a.Home.x, 0, walker.z - a.Home.z)) + (a.Seed - .5f) * 80f;
            Vector3 to = a.Home + Quaternion.Euler(0, a.Yaw, 0) * Vector3.forward * side;
            a.At = a.Goal = new Vector3(to.x, a.At.y, to.z);
            a.Seed = a.Yaw / 360f; // where the owl looks when nobody is near
        }

        public Animal Add(Kind kind, float x, float z)
        {
            var a = new Animal { Kind = kind, Seed = Range(0, 1), Yaw = Range(0, 360), Timer = Range(1, 6) };
            a.At = a.Home = new Vector3(x, Mathf.Max(Ground(x, z), WorldData.WaterLevel), z);
            if (kind == Kind.Squirrel || kind == Kind.Owl)
            {
                if (!Trunk(x, z, out Plant tree)) return null;
                a.Home = new Vector3(tree.X, tree.Y, tree.Z);
                float side = .14f + tree.Height * .008f;
                a.At = a.Home + Quaternion.Euler(0, a.Yaw, 0) * Vector3.forward * side;
                a.At.y = kind == Kind.Owl ? Ground(tree.X, tree.Z) + Range(3.2f, 4.2f) : Ground(tree.X, tree.Z) + Range(.4f, 3f);
                a.Goal = a.At;
            }
            if (kind == Kind.Butterfly) a.At.y += .7f;
            if (kind == Kind.Firefly) a.At.y += Range(.4f, 1.8f);
            Animals.Add(a);
            return a;
        }

        private void Act(Animal a, Vector3 walker, float dt)
        {
            var away = new Vector3(a.At.x - walker.x, 0, a.At.z - walker.z);
            float near = away.magnitude;
            away = near > .01f ? away / near : Vector3.forward;
            a.Timer -= dt;
            switch (a.Kind)
            {
                case Kind.Deer: Walker(a, away, near, dt, 17f, 11f, .75f, 2.3f); break;
                case Kind.Fox: Walker(a, away, near, dt, 19f, 14f, .9f, 2.6f); break;
                case Kind.Duck: Duck(a, away, near, dt); break;
                case Kind.Rabbit: Hopper(a, away, near, dt, 7f, .75f, .3f, .42f); break;
                case Kind.Songbird: Bird(a, away, near, dt); break;
                case Kind.Squirrel: Squirrel(a, near, dt); break;
                case Kind.Owl:
                    a.Yaw = Mathf.MoveTowardsAngle(a.Yaw, near < 14f ? Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg : a.Seed * 360f + Mathf.Sin(a.Age * .21f) * 70f, 60f * dt);
                    break;
                default: Flutter(a, dt); break;
            }
        }

        private static float Toward(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        /// <summary>Is the way clear for a few steps in this direction?</summary>
        private bool Open(Animal a, float yaw, float far)
        {
            Vector3 d = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float x = a.At.x + d.x * far, z = a.At.z + d.z * far;
            if (x * x + z * z > WorldData.WalkRadius * WorldData.WalkRadius) return false;
            if (a.Kind == Kind.Duck) return Ground(x, z) < WorldData.WaterLevel - .2f;
            return Ground(x, z) > WorldData.WaterLevel + .08f && !NearCabin(x, z, .5f);
        }

        /// <summary>The nearest open direction to the one wished for.</summary>
        private bool Steer(Animal a, float wish, float far, out float yaw)
        {
            for (int i = 0; i <= 6; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                yaw = wish + side * i * 30f;
                if (Open(a, yaw, far) && Open(a, yaw, far * .4f)) return true;
            }
            yaw = a.Yaw;
            return false;
        }

        private void Move(Animal a, float speed, float dt)
        {
            Vector3 wish = Quaternion.Euler(0, a.Yaw, 0) * Vector3.forward * speed;
            a.Velocity = Vector3.MoveTowards(a.Velocity, wish, 3f * dt);
            Vector3 next = a.At + a.Velocity * dt;
            float ground = Ground(next.x, next.z);
            bool water = ground < WorldData.WaterLevel + .02f;
            if (a.Kind == Kind.Duck ? !(ground < WorldData.WaterLevel - .15f) : water)
            {
                a.Velocity = Vector3.zero;
                return;
            }
            // Walk round trunks, not through them.
            trees.Clear();
            if (a.Kind != Kind.Duck) Scatter.Trees(world, next.x - 2f, next.z - 2f, 4f, trees);
            foreach (Plant tree in trees)
            {
                var off = new Vector2(next.x - tree.X, next.z - tree.Z);
                float keep = .5f + tree.Height * .012f;
                if (off.magnitude >= keep || off.magnitude < .001f) continue;
                off = off.normalized * keep;
                next.x = tree.X + off.x;
                next.z = tree.Z + off.y;
                a.Yaw += 90f * dt;
            }
            next.y = a.Kind == Kind.Duck ? WorldData.WaterLevel : Ground(next.x, next.z);
            a.At = next;
        }

        /// <summary>Deer and fox: feed, look up, stroll, and walk off when someone comes.</summary>
        private void Walker(Animal a, Vector3 away, float near, float dt, float notice, float shy, float stroll, float hurry)
        {
            float speed = 0f;
            if (near < shy && a.Mood != Mood.Leaving)
            {
                a.Mood = Mood.Leaving;
                a.Timer = Range(3f, 5f);
            }
            else if (near < notice && a.Mood == Mood.Feeding)
            {
                a.Mood = Mood.Looking;
                a.Timer = Range(3f, 6f);
            }
            if (a.Mood == Mood.Leaving)
            {
                if (Steer(a, Toward(away), 3f, out float yaw)) a.Yaw = Mathf.MoveTowardsAngle(a.Yaw, yaw, 110f * dt);
                speed = near < shy * .6f ? hurry : stroll * 1.5f;
                if (near > notice && a.Timer < 0f)
                {
                    a.Mood = Mood.Looking;
                    a.Timer = Range(2f, 5f);
                }
            }
            else if (a.Mood == Mood.Going)
            {
                if (Steer(a, a.Goal.x, 2.5f, out float yaw)) a.Yaw = Mathf.MoveTowardsAngle(a.Yaw, yaw, 50f * dt);
                speed = stroll;
                if (a.Timer < 0f)
                {
                    a.Mood = Mood.Feeding;
                    a.Timer = Range(5f, 12f);
                }
            }
            else if (a.Timer < 0f)
            {
                if (a.Mood == Mood.Looking && near < notice)
                    a.Timer = Range(2f, 4f);
                else if (a.Mood == Mood.Feeding && random.NextDouble() < .4)
                {
                    a.Mood = Mood.Looking;
                    a.Timer = Range(1.5f, 3.5f);
                }
                else
                {
                    a.Mood = Mood.Going;
                    a.Goal = new Vector3(Range(0, 360), 0, 0); // a heading to stroll along
                    a.Timer = Range(3f, 7f);
                }
            }
            Move(a, speed, dt);
        }

        private void Duck(Animal a, Vector3 away, float near, float dt)
        {
            if (near < 8f)
            {
                a.Mood = Mood.Leaving;
                a.Timer = 3f;
            }
            else if (a.Timer < 0f)
            {
                a.Mood = a.Mood == Mood.Going ? Mood.Feeding : Mood.Going;
                a.Goal = new Vector3(Range(0, 360), 0, 0);
                a.Timer = Range(3f, 8f);
            }
            float speed = 0f;
            if (a.Mood != Mood.Feeding)
            {
                if (Steer(a, a.Mood == Mood.Leaving ? Toward(away) : a.Goal.x, 1.6f, out float yaw))
                {
                    a.Yaw = Mathf.MoveTowardsAngle(a.Yaw, yaw, 70f * dt);
                    speed = a.Mood == Mood.Leaving ? .9f : .35f;
                }
            }
            Move(a, speed, dt);
            a.At.y = WorldData.WaterLevel;
            if (world.Coast.Any) a.At.y += SeaSurface.Height(world.Coast, a.At.x, a.At.z, Time.time);
        }

        /// <summary>Rabbits and birds on the ground move in hops: up, over and down, then sit.</summary>
        private void Hopper(Animal a, Vector3 away, float near, float dt, float shy, float length, float high, float takes)
        {
            bool fleeing = near < shy;
            if (a.Hop > 0f)
            {
                a.Hop += dt / takes;
                Vector3 p = Vector3.Lerp(a.Home, a.Goal, Mathf.Clamp01(a.Hop));
                p.y = Mathf.Lerp(a.Home.y, a.Goal.y, Mathf.Clamp01(a.Hop)) + Mathf.Sin(Mathf.Clamp01(a.Hop) * Mathf.PI) * high;
                a.At = p;
                if (a.Hop >= 1f)
                {
                    a.Hop = 0f;
                    a.At = a.Goal;
                    a.Timer = fleeing ? .04f : random.NextDouble() < .55 ? Range(.1f, .4f) : Range(1.2f, 5f);
                }
                return;
            }
            a.Mood = fleeing ? Mood.Leaving : a.Timer > 1f ? Mood.Feeding : Mood.Looking;
            if (fleeing) a.Timer = Mathf.Min(a.Timer, .08f);
            if (a.Timer > 0f) return;
            float wish = fleeing ? Toward(away) + Range(-35f, 35f) : a.Yaw + Range(-70f, 70f);
            float far = length * (fleeing ? 1.5f : Range(.5f, 1f));
            if (!Steer(a, wish, far, out float yaw))
            {
                a.Timer = .5f;
                return;
            }
            a.Yaw = yaw;
            a.Home = a.At;
            Vector3 to = a.At + Quaternion.Euler(0, yaw, 0) * Vector3.forward * far;
            to.y = Ground(to.x, to.z);
            a.Goal = to;
            a.Hop = .001f;
        }

        private void Bird(Animal a, Vector3 away, float near, float dt)
        {
            if (a.Mood != Mood.Flying)
            {
                if (near < 6.5f)
                {
                    a.Mood = Mood.Flying;
                    a.Timer = Range(3.5f, 5f);
                    a.Velocity = Quaternion.Euler(0, Range(-50f, 50f), 0) * away * Range(3f, 4.5f) + Vector3.up * Range(2f, 3.2f);
                    a.Hop = 0f;
                    Flushed?.Invoke(a.At);
                    return;
                }
                Hopper(a, away, near, dt, 0f, .28f, .09f, .2f);
                return;
            }
            a.Velocity.y = Mathf.MoveTowards(a.Velocity.y, .8f, 1.2f * dt);
            a.At += a.Velocity * dt;
            a.Yaw = Toward(a.Velocity);
            if (a.Timer < 0f) a.Gone = true; // into the trees
        }

        private void Squirrel(Animal a, float near, float dt)
        {
            float ground = Ground(a.Home.x, a.Home.z);
            if (near < 6f && a.Goal.y < ground + 5f) a.Goal.y = ground + Range(6f, 7.5f);
            else if (a.Timer < 0f)
            {
                a.Goal.y = ground + Range(.35f, 3.5f);
                a.Timer = Range(2f, 6f);
            }
            // Short dashes with stops between.
            bool dash = Mathf.Repeat(a.Age + a.Seed * 7f, 1.9f) < 1.1f;
            float was = a.At.y;
            if (dash) a.At.y = Mathf.MoveTowards(a.At.y, a.Goal.y, (near < 6f ? 2.6f : 1.1f) * dt);
            a.Mood = Mathf.Abs(a.At.y - was) > 1e-4f ? Mood.Going : Mood.Looking;
            a.Velocity = new Vector3(0, a.At.y - was, 0) / Mathf.Max(dt, 1e-4f);
        }

        /// <summary>Butterflies wander from flower to flower; fireflies drift where they are.</summary>
        private void Flutter(Animal a, float dt)
        {
            bool fly = a.Kind == Kind.Butterfly;
            float t = a.Age * (fly ? 1f : .35f) + a.Seed * 40f;
            var wander = new Vector3(Mathf.Sin(t * .9f) + .5f * Mathf.Sin(t * 2.3f), fly ? .5f * Mathf.Sin(t * 3.1f) : .45f * Mathf.Sin(t * 1.7f),
                Mathf.Cos(t * .7f) + .5f * Mathf.Cos(t * 1.9f));
            Vector3 home = a.Home + Vector3.up * (fly ? .7f : .9f + a.Seed);
            Vector3 next = Vector3.MoveTowards(a.At, home + wander * (fly ? 1.4f : 1f), (fly ? 1.1f : .4f) * dt);
            next.y = Mathf.Max(next.y, Ground(next.x, next.z) + .25f);
            Vector3 moved = next - a.At;
            if (new Vector2(moved.x, moved.z).sqrMagnitude > 1e-7f) a.Yaw = Toward(moved);
            a.At = next;
        }
    }
}
