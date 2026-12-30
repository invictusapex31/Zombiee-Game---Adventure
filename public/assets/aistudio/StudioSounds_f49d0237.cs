using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.World;
using Random = System.Random;

namespace Wildbrush.Studio
{
    /// <summary>
    /// What the painted world sounds like, on top of the shared mixer (music, wind, steps): the forest
    /// bed with birds that sing from the trees, water that grows louder near it, the cabin's fire, door
    /// and creaking wood, wings, night voices, and the soft notes of the brush.
    /// </summary>
    internal sealed class StudioSounds
    {
        /// <summary>The mixer's stride is made for a small walker; this is a grown one's.</summary>
        private const float StrideScale = .42f / .85f;

        private readonly WorldData world;
        private readonly Soundscape mix;
        private readonly Random random = new Random(7);
        private readonly AudioSource forest, river, fire, crickets, balcony;
        private readonly AudioLowPassFilter forestTone, riverTone, fireTone;
        private readonly AudioSource sea;
        private readonly AudioLowPassFilter seaTone;
        private readonly AudioClip[] birds, creaks, gulls, oars, waves;
        private float waved;
        private float seaFar = 100f, nextGull = 4f, lastStroke;
        private Vector3 seaWay;
        private readonly AudioClip doorOpen, doorClose, wings, owl, dig, stone, bigSwitch;
        private readonly Dictionary<(float, float), bool?> lights = new Dictionary<(float, float), bool?>();
        private float dug;
        private readonly Dictionary<int, AudioClip> notes = new Dictionary<int, AudioClip>();
        private readonly List<Plant> trees = new List<Plant>();
        private readonly Dictionary<(float, float), bool> doors = new Dictionary<(float, float), bool>();
        private float nextBird = 2f, nextCreak = 3f, nextOwl = 6f, lookAt, painted, flapped;
        private float waterFar = 100f, woods, indoors;
        private Vector3 waterWay, last;
        private string ground = "";

        public StudioSounds(WorldData world, bool remember)
        {
            this.world = world;
            mix = Soundscape.Open(remember, 11);
            forest = Loop("forest_loop", out forestTone);
            river = Loop("river_loop", out riverTone);
            sea = Loop("sea_loop", out seaTone);
            gulls = Clips("gull_1", "gull_2", "gull_3");
            oars = Clips("oar_1", "oar_2");
            waves = Clips("waves_rock_1", "waves_rock_2", "waves_rock_3");
            fire = Loop("fire_loop", out fireTone);
            crickets = Loop("crickets_loop", out _);
            birds = Clips("bird_1", "bird_2", "bird_3", "bird_4");
            creaks = Clips("creak1", "creak2", "creak3");
            doorOpen = Resources.Load<AudioClip>("Sound/door_open");
            doorClose = Resources.Load<AudioClip>("Sound/door_close");
            wings = Flaps();
            owl = Hoot();
            balcony = Loop("wind_balcony", out _);
            dig = Resources.Load<AudioClip>("Sound/dig_soft");
            stone = Resources.Load<AudioClip>("Sound/stone_put");
            bigSwitch = Resources.Load<AudioClip>("Sound/switch_big");
        }

        private static AudioClip[] Clips(params string[] names) =>
            System.Array.ConvertAll(names, n => Resources.Load<AudioClip>("Sound/" + n));

        private AudioSource Loop(string name, out AudioLowPassFilter tone)
        {
            var go = new GameObject(name);
            go.transform.SetParent(mix.transform, false);
            var source = go.AddComponent<AudioSource>();
            tone = go.AddComponent<AudioLowPassFilter>();
            tone.cutoffFrequency = 22000f;
            source.clip = Resources.Load<AudioClip>("Sound/" + name);
            source.loop = true;
            source.volume = 0f;
            source.Play();
            return source;
        }

        private float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);

        private static float Side(Vector3 to, float yaw) =>
            Vector3.Dot(new Vector3(to.x, 0, to.z).normalized, Quaternion.Euler(0, yaw, 0) * Vector3.right);

        /// <summary>
        /// Once a frame. <paramref name="at"/> is the walker, or where the painter looks;
        /// <paramref name="night"/> runs from 0 by day to 1.
        /// </summary>
        public void Tick(float dt, Vector3 at, float yaw, Explorer walker, CabinLife life, float night)
        {
            if (dt <= 0f) return;
            bool down = walker != null;
            bool inside = down && walker.Indoors;
            indoors = Mathf.MoveTowards(indoors, inside ? 1f : 0f, dt / .8f);
            mix.Fade(Soundscape.Layer.Nature, inside ? .3f : down ? 1f : .7f, .8f);
            Walking(dt, at, walker);

            lookAt -= dt;
            if (lookAt <= 0f)
            {
                lookAt = .4f;
                Listen(at);
            }

            float ease = 1f - Mathf.Exp(-2f * dt), outside = Mathf.Lerp(1f, .22f, indoors);
            float muffle = Mathf.Lerp(22000f, 750f, indoors);
            forestTone.cutoffFrequency = riverTone.cutoffFrequency = seaTone.cutoffFrequency = muffle;
            float height = Mathf.Clamp01((at.y - world.Height(at.x, at.z) - 6f) / 30f);
            forest.volume = Mathf.Lerp(forest.volume,
                (.25f + .55f * woods) * outside * (down ? 1f - .6f * height : .5f) * (1f - .5f * night), ease);
            float near = Mathf.Clamp01(1f - waterFar / 34f);
            river.volume = Mathf.Lerp(river.volume, near * near * .75f * outside * (down ? 1f - .7f * height : .25f), ease);
            river.panStereo = Mathf.Lerp(river.panStereo, waterFar > 2f ? Side(waterWay, yaw) * .6f : 0f, ease);
            // The waves are loudest where they break, softer out on the water and far inland.
            float surf = Mathf.Clamp01(1f - seaFar / 55f);
            sea.volume = Mathf.Lerp(sea.volume, surf * surf * .62f * outside * (down ? 1f - .6f * height : .3f), ease);
            sea.panStereo = Mathf.Lerp(sea.panStereo, seaFar > 3f && seaFar < 60f ? Side(seaWay, yaw) * .5f : 0f, ease);
            Gulls(dt, at, yaw, night, down);
            Oars(walker);
            crickets.volume = Mathf.Lerp(crickets.volume, night * .45f * outside, ease);

            balcony.volume = Mathf.Lerp(balcony.volume, down && walker.OnBalcony ? .45f : 0f, ease);
            Lights(at, down);
            Cabins(dt, at, yaw, down, life);
            if (down) Voices(dt, at, yaw, night);
        }

        /// <summary>A gull that calls, from where it flies.</summary>
        public void Gull(Vector3 from, Vector3 at, float yaw)
        {
            Vector3 to = from - at;
            float far = Mathf.Clamp01(to.magnitude / 50f);
            mix.Play(gulls[random.Next(gulls.Length)], Mathf.Lerp(.24f, .06f, far), Between(.92f, 1.08f), Side(to, yaw) * .8f,
                Soundscape.Layer.Nature, Mathf.Max(far * .6f, indoors * .9f));
        }

        /// <summary>A wave that has just struck rock, heard if it is near; strength 0 to 1.</summary>
        public void Wave(Vector3 from, float strength, Vector3 at, float yaw)
        {
            Vector3 to = from - at;
            float far = Mathf.Clamp01(to.magnitude / 45f);
            if (far >= 1f || Time.time - waved < 1.4f) return;
            waved = Time.time;
            mix.Play(waves[random.Next(waves.Length)], Mathf.Lerp(.3f, .03f, far) * (.4f + .6f * strength),
                Between(.92f, 1.08f), Side(to, yaw) * .7f, Soundscape.Layer.Nature, Mathf.Max(far * .7f, indoors * .9f));
        }

        /// <summary>The big switch of a great light nearby, when it is thrown by hand.</summary>
        private void Lights(Vector3 at, bool down)
        {
            foreach (Thing t in world.Things)
            {
                if (t.Kind != ThingKind.Lighthouse) continue;
                bool? set = LighthouseLife.Of(world, t).Set;
                if (down && set.HasValue && lights.TryGetValue((t.X, t.Z), out bool? was) && was != set
                    && new Vector2(at.x - t.X, at.z - t.Z).magnitude < 8f)
                    mix.Play(bigSwitch, .4f, 1f);
                lights[(t.X, t.Z)] = set;
            }
        }

        /// <summary>Seagulls, far off, by day.</summary>
        private void Gulls(float dt, Vector3 at, float yaw, float night, bool down)
        {
            nextGull -= dt;
            if (nextGull > 0f) return;
            nextGull = Between(5f, 14f);
            if (!down || seaFar > 60f || night > .5f) return;
            mix.Play(gulls[random.Next(gulls.Length)], Between(.07f, .17f) * (1f - night), Between(.9f, 1.08f), Between(-.8f, .8f),
                Soundscape.Layer.Nature, Mathf.Max(Between(.35f, .7f), indoors * .9f));
        }

        private void Oars(Explorer walker)
        {
            if (walker == null || walker.Rowing == 0 || walker.Pull < .3f)
            {
                lastStroke = 0f;
                return;
            }
            // The blades dip once in each stroke.
            float stroke = walker.Stroke;
            if (lastStroke < .08f && stroke >= .08f)
                mix.Play(oars[random.Next(oars.Length)], Between(.22f, .32f), Between(.82f, 1f), Between(-.25f, .25f), Soundscape.Layer.Nature);
            lastStroke = stroke;
        }

        private void Walking(float dt, Vector3 at, Explorer walker)
        {
            if (walker == null)
            {
                mix.Move(0f, .5f, false, 0f);
                last = at;
                return;
            }
            float moved = new Vector2(at.x - last.x, at.z - last.z).magnitude;
            last = at;
            if (moved > 2f) moved = 0f; // put down somewhere else
            bool step = walker.Grounded && !walker.Seated && walker.Rowing == 0 && moved > .0005f;
            if (step)
            {
                string under = walker.Enclosed ? "stairs" : Underfoot(at);
                if (under != ground)
                {
                    ground = under;
                    mix.StepOn(under);
                }
            }
            bool windy = walker.OnBalcony;
            mix.Move(windy ? 6f : moved / dt, (at.y - world.Height(at.x, at.z)) / 30f, walker.Flying || windy, step ? moved * StrideScale : 0f);
        }

        private string Underfoot(Vector3 at)
        {
            foreach (Cabin cabin in world.Cabins)
            {
                var here = CabinPlan.ToLocal(cabin, at.x, at.z);
                if (Mathf.Abs(here.x) < 3.35f && here.z > -6.15f && here.z < 2.3f
                    && at.y > CabinPlan.Base(world, cabin) - .6f && at.y > world.Height(at.x, at.z) + .03f) return "wood";
            }
            foreach (Thing t in world.Things)
                if (at.y > Things.DeckHeight - .08f && Things.OnDeck(t, at.x, at.z)) return "wood";
            if (at.y < WorldData.WaterLevel + .08f && world.Height(at.x, at.z) < WorldData.WaterLevel) return "mud";
            string painted = Shaping.StepSound(world, at.x, at.z);
            // Painted sand has its own steps; "stone0" keeps the recording of a stone put down out of them.
            if (painted == "gravel") return "sand";
            if (painted == "stone") return "stone0";
            return painted ?? (world.Stony(at.x, at.z) ? "gravel" : "leaves");
        }

        /// <summary>How far the water is and which way, and how much wood stands around.</summary>
        private void Listen(Vector3 at)
        {
            seaFar = 100f;
            if (world.Coast.Any)
            {
                float shore = world.Shore(at.x, at.z);
                // Out on the water the surf is behind: farther from the shore is quieter, not silent.
                seaFar = shore > 0f ? shore * .6f : -shore;
                // Towards the water is where the distance to the shore grows.
                seaWay = new Vector3(world.Shore(at.x + 3f, at.z) - world.Shore(at.x - 3f, at.z), 0,
                    world.Shore(at.x, at.z + 3f) - world.Shore(at.x, at.z - 3f));
                if (shore > 0f) seaWay = -seaWay;
            }
            waterFar = 100f;
            for (float far = 0f; far <= 34f && waterFar > 99f; far += 2f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    var way = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * far;
                    // The sea has a sound of its own.
                    if (!world.Underwater(at.x + way.x, at.z + way.z) || world.Shore(at.x + way.x, at.z + way.z) > -2f) continue;
                    waterFar = far;
                    waterWay = way;
                    break;
                }
            trees.Clear();
            Scatter.Trees(world, at.x - 24f, at.z - 24f, 48f, trees);
            woods = Mathf.Clamp01(trees.Count / 60f);
        }

        private void Voices(float dt, Vector3 at, float yaw, float night)
        {
            nextBird -= dt;
            if (nextBird <= 0f)
            {
                nextBird = Between(1.6f, 5f);
                if (trees.Count > 0 && night < .5f)
                {
                    Plant tree = trees[random.Next(trees.Count)];
                    var to = new Vector3(tree.X - at.x, 0, tree.Z - at.z);
                    float far = Mathf.Clamp01(to.magnitude / 34f);
                    mix.Play(birds[random.Next(birds.Length)], Mathf.Lerp(.5f, .12f, far) * (1f - night),
                        Between(.93f, 1.08f), Side(to, yaw) * .85f, Soundscape.Layer.Nature, Mathf.Max(far * .7f, indoors * .9f));
                }
            }
            nextOwl -= dt;
            if (nextOwl <= 0f)
            {
                nextOwl = Between(14f, 28f);
                if (night > .7f && trees.Count > 0)
                    mix.Play(owl, .22f, Between(.95f, 1.03f), Between(-.7f, .7f), Soundscape.Layer.Nature,
                        .35f + .5f * indoors);
            }
        }

        private void Cabins(float dt, Vector3 at, float yaw, bool down, CabinLife life)
        {
            float best = 30f;
            Vector3 hearth = default;
            float flare = 0f;
            foreach (Cabin cabin in world.Cabins)
            {
                var place = CabinPlan.ToWorld(cabin, -2.5f, .75f);
                var spot = new Vector3(place.x, CabinPlan.Base(world, cabin) + .75f, place.z);
                float far = Vector3.Distance(spot, at);
                if (far < best)
                {
                    best = far;
                    hearth = spot;
                    flare = life.Of(cabin).Fire;
                }
                bool wanted = life.Of(cabin).Door.Wanted;
                if (down && doors.TryGetValue((cabin.X, cabin.Z), out bool was) && was != wanted && far < 12f)
                    mix.Play(wanted ? doorOpen : doorClose, .42f * Mathf.Clamp01(1.2f - far / 10f), 1f,
                        Side(spot - at, yaw) * .3f);
                doors[(cabin.X, cabin.Z)] = wanted;
            }
            float loud = down && best < 30f
                ? Mathf.Lerp(.3f * Mathf.Clamp01(1f - best / 11f), .45f + .45f * Mathf.Clamp01(1f - best / 6f), indoors)
                : 0f;
            fire.volume = Mathf.Lerp(fire.volume, loud * (1f + .4f * flare), 1f - Mathf.Exp(-3f * dt));
            fire.panStereo = down && best < 30f ? Side(hearth - at, yaw) * .5f : 0f;
            fireTone.cutoffFrequency = Mathf.Lerp(1300f, 22000f, indoors);

            nextCreak -= dt;
            if (nextCreak > 0f || indoors < .9f) return;
            nextCreak = Between(4f, 9f);
            mix.Play(creaks[random.Next(creaks.Length)], Between(.07f, .14f), Between(.8f, 1.05f), Between(-.6f, .6f));
        }

        /// <summary>A brush stroke going over the land: one soft note now and then, in the music's key.</summary>
        public void Painted(Tool tool, bool began)
        {
            float now = Time.time;
            if (Shaping.Shapes(tool.Kind) && now - dug > 2.5f)
            {
                dug = now;
                mix.Play(dig, .14f, Between(.9f, 1.1f), Between(-.25f, .25f));
            }
            if (began && tool.Kind == ToolKind.Thing
                && (tool.Thing == ThingKind.Rock || tool.Thing == ThingKind.Boulder || tool.Thing == ThingKind.SeaStack))
                mix.Play(stone, .3f, Between(.92f, 1.06f));
            if (now - painted < (began ? .15f : .55f)) return;
            painted = now;
            int up = random.Next(5);
            switch (tool.Kind)
            {
                case ToolKind.Hills: Note(100 + up, () => Synth.Piano(5 + up), .22f); break;
                case ToolKind.Water: Note(200 + up, () => Synth.Plop(Synth.Note(10 + up)), .3f); break;
                case ToolKind.Grow: Brush(tool.Recipe, up); break;
                case ToolKind.Sea: Note(800 + up, () => Synth.Plop(Synth.Note(5 + up)), .3f); break;
                case ToolKind.Cliff: Note(900 + up, () => Synth.Piano(2 + up), .22f); break;
                case ToolKind.Thing: Note(950 + up, () => Synth.Bell(6 + up), .2f); break;
                case ToolKind.Cabin: Note(600 + up, () => Synth.Bell(8 + up), .2f); break;
                case ToolKind.Erase: Note(700, () => Synth.Plop(Synth.Note(2)), .18f); break;
                // The land and ground brushes, until they have voices of their own.
                default: Note(100 + up, () => Synth.Piano(5 + up), .22f); break;
            }
        }

        /// <summary>A growing brush's own note.</summary>
        private void Brush(BrushRecipe recipe, int up)
        {
            int degree = recipe.Step + up;
            Note(1000 * (1 + (int)recipe.Voice) + degree, () =>
            {
                switch (recipe.Voice)
                {
                    case NoteVoice.Piano: return Synth.Piano(degree);
                    case NoteVoice.Chime: return Synth.Chime(degree);
                    case NoteVoice.Bell: return Synth.Bell(degree);
                    default: return Synth.Plop(Synth.Note(degree));
                }
            }, recipe.Volume);
        }

        private void Note(int key, System.Func<AudioClip> make, float volume)
        {
            if (!notes.TryGetValue(key, out AudioClip clip)) notes[key] = clip = make();
            mix.Play(clip, volume, 1f, Between(-.25f, .25f));
        }

        /// <summary>Small birds taking off.</summary>
        public void Flew(Vector3 from, Vector3 at, float yaw)
        {
            if (Time.time - flapped < .5f) return;
            flapped = Time.time;
            Vector3 to = from - at;
            mix.Play(wings, .5f * Mathf.Clamp01(1f - to.magnitude / 26f), Between(.95f, 1.15f), Side(to, yaw) * .7f,
                Soundscape.Layer.Nature);
        }

        /// <summary>A quick run of soft wing beats: puffs of dull noise.</summary>
        private static AudioClip Flaps()
        {
            var random = new Random(3);
            var data = new float[(int)(Synth.Rate * .9f)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                low += ((float)(random.NextDouble() * 2 - 1) - low) * .22f;
                float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 14f * Mathf.PI * 2f)), 3f);
                data[i] = low * beat * Mathf.Min(1f, t / .03f) * Mathf.Clamp01(1f - t / .9f);
            }
            return Made("wings", data);
        }

        /// <summary>A far owl: hoo, hoo-hoo.</summary>
        private static AudioClip Hoot()
        {
            var data = new float[(int)(Synth.Rate * 2.2f)];
            foreach ((float start, float length) in new[] { (0f, .55f), (.85f, .28f), (1.2f, .7f) })
            {
                double phase = 0;
                for (int i = 0; i < (int)(length * Synth.Rate); i++)
                {
                    float a = i / (length * Synth.Rate), swell = Mathf.Sin(Mathf.PI * a);
                    phase += 2 * System.Math.PI * (370f - 30f * a) / Synth.Rate;
                    data[(int)(start * Synth.Rate) + i] =
                        ((float)System.Math.Sin(phase) + .12f * (float)System.Math.Sin(2 * phase)) * swell * swell;
                }
            }
            return Made("owl", data);
        }

        private static AudioClip Made(string name, float[] data)
        {
            float top = 0f;
            foreach (float v in data) top = Mathf.Max(top, Mathf.Abs(v));
            for (int i = 0; i < data.Length; i++) data[i] *= .5f / top;
            var clip = AudioClip.Create(name, data.Length, 1, Synth.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
