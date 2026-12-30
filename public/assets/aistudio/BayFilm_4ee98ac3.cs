#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Studio;
using Wildbrush.World;
using Plan = Wildbrush.World.LighthousePlan;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-bay -film out.mp4 [-filmsize 1920x1080]</c>: a short film of Lighthouse Bay with the game's sound. The sea and
    /// cliffs are painted and the lighthouse placed, then a walk, a flight, the tower's stairs and the balcony at
    /// dusk. A size taller than wide is framed for itself: a wider lens and its own aims.
    /// </summary>
    internal sealed class BayFilm : MonoBehaviour
    {
        private const int Fps = 30;
        private const float Eye = 1.62f;
        private const float Painted = 17.1f;

        private StudioScreen studio;
        private Camera view;
        private Recorder record;
        private float veil;
        private bool upright;
        private Thing tower;
        private float low;

        public static void Begin(StudioScreen studio, Camera view, string path, string size)
        {
            var film = studio.gameObject.AddComponent<BayFilm>();
            film.studio = studio;
            film.view = view;
            film.StartCoroutine(film.Play(path, size));
        }

        private float Lens => upright ? 80f : 55f;

        private IEnumerator Play(string path, string size)
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps; // no faster than the film: the PC stays cooler
            Scripted.TakeOver();
            studio.Quiet = true;
            string[] sides = (size ?? "1920x1080").Split('x');
            int width = int.Parse(sides[0]), height = int.Parse(sides[1]);
            upright = height > width;
            record = new Recorder(path, view, width, height, Fps);

            // The finished bay is put aside: the film starts on its bare land and paints the sea again.
            studio.StepOut();
            WorldData world = studio.World;
            byte[] sea = world.Maps[(int)Layer.Sea];
            var wholeSea = (byte[])sea.Clone();
            var things = new List<Thing>(world.Things);
            Departure start = world.Left ?? new Departure { X = Bay.StandX, Z = Bay.StandZ, Yaw = Bay.StandYaw, Pitch = Bay.StandPitch };
            start = new Departure
            {
                X = Bay.StandX, Y = world.Height(Bay.StandX, Bay.StandZ), Z = Bay.StandZ, Yaw = Bay.StandYaw, Pitch = Bay.StandPitch
            };
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = 0; cx < WorldData.Size; cx++)
                if (cx + .5f - WorldData.Half < ShoreX(cz + .5f - WorldData.Half) + 110f)
                    sea[WorldData.Cell(cx, cz)] = 0; // only the far sea stays
            world.Coast.Dirty();
            world.Things.Clear();
            Hour(Painted);
            Above(0f);
            studio.ShowWorld();
            for (int i = 0; i < 90; i++) yield return null;
            Above(0f);

            // 1. From above: sea and shore, cliffs, the lighthouse.
            record.Begin();
            veil = 1f;
            studio.Take(Tool.Sea);
            yield return Stroke(Tool.Sea, 28f, 1.3f, 0f, Along(-60f, 110f, 22f), .4f);
            yield return Stroke(Tool.Sea, 28f, .8f, .2f, Along(110f, -60f, 58f), 0f);
            yield return Stroke(Tool.Sea, 28f, .6f, .35f, Along(-60f, 110f, 94f), 0f);
            Shaping.CliffHeight = 13f;
            yield return Stroke(Tool.Cliff, 10f, 1.7f, .5f,
                new[] { new Vector2(-17, 42), new Vector2(-22, 54), new Vector2(-30, 66), new Vector2(-40, 77) }, 0f);
            studio.Draw(Tool.Place(ThingKind.Lighthouse), 8f, new Vector2(12f, 56f), true);
            studio.Lift();
            yield return Frames(1f, t => Above(Mathf.Lerp(.75f, 1f, t)));
            yield return Fade(0f, 1f, .35f, () => Above(1f));

            // The bay exactly as the game has it, behind the dark: the cliffs painted just now stay.
            Array.Copy(wholeSea, sea, sea.Length);
            world.Coast.Dirty();
            world.Things.Clear();
            world.Things.AddRange(things);
            foreach (Thing t in things)
                if (t.Kind == ThingKind.Lighthouse) tower = t;
            low = Plan.Base(world, tower);
            // The boat lies beyond the pier here: close up its shallow hull seems to hang over the water.
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing boat = world.Things[i];
                if (boat.Kind != ThingKind.Boat || !Things.Afloat(world, 7f, 22f, boat.Yaw, 10f, out float bx, out float bz)) continue;
                boat.X = bx;
                boat.Z = bz;
                world.Things[i] = boat;
            }
            world.Left = start;
            studio.Take(Tool.Forest);
            Hour(17.3f);
            studio.Orbit.Place(start.Yaw, 30f, 45f, new Vector3(start.X, 0f, start.Z));
            studio.ShowWorld();
            for (int i = 0; i < 30; i++) yield return null;

            // 2. Step in, and along the beach to where the waves reach the sand.
            studio.StepIn(false);
            var stand = new Vector2(start.X, start.Z);
            var shore = new Vector2(5.6f, -1.2f);
            int glide = 0;
            while (studio.Moving)
            {
                yield return Frames(1f / Fps, t =>
                {
                    veil = Mathf.Clamp01(1f - glide / (.35f * Fps));
                    view.fieldOfView = Mathf.Lerp(OrbitCamera.Field, Lens, glide / (1.6f * Fps));
                });
                glide++;
            }
            veil = 0f;
            studio.Drive = default(Controls);
            yield return Frames(3.8f, t =>
            {
                Vector2 at = Vector2.Lerp(stand, shore, t);
                float yaw = Mathf.Lerp(start.Yaw, upright ? 20f : 23f, t);
                float pitch = Mathf.Lerp(start.Pitch, upright ? 12f : 9f, t);
                Stand(at, yaw, pitch, Mathf.Lerp(upright ? Lens : 55f, Lens, t));
            });
            yield return Fade(0f, 1f, .35f, () => Stand(shore, upright ? 20f : 23f, upright ? 12f : 9f, Lens));

            // 3. Low over the water to the lighthouse, with the gulls.
            Hour(17.9f);
            var from = new Vector3(26f, 3.2f, upright ? -6f : 2f);
            var to = new Vector3(upright ? 19f : 24f, 6f, upright ? 30f : 36f);
            var aim = new Vector3(tower.X, low + 8.5f, tower.Z);
            var toAim = upright ? aim : new Vector3(tower.X - 3f, low + 8f, tower.Z);
            Air(from, aim, Lens);
            yield return Settle();
            studio.Birds(new Vector3(8f, 17f, 44f), 210f);
            yield return Fade(1f, 0f, .35f, () => Air(from, aim, Lens));
            yield return Frames(4.4f, t => Air(Vector3.Lerp(from, to, t), Vector3.Lerp(aim, toAim, t), Lens));
            yield return Fade(0f, 1f, .35f, () => Air(to, toAim, Lens));

            // 4. The door, the round stairs, the keeper's room.
            Hour(18.3f);
            Outside(-5.6f);
            yield return Settle();
            yield return Fade(1f, 0f, .3f, () => Outside(-5.6f));
            yield return Frames(1.2f, t => Outside(Mathf.Lerp(-5.6f, -4.6f, t)));
            yield return Frames(.2f, t => Outside(-4.6f));
            yield return Frames(1.2f, t => Outside(Mathf.Lerp(-4.6f, -1.8f, t)));
            yield return Fade(0f, 1f, .25f, () => Outside(-1.8f));

            const float firstStep = 530f;
            Stairs(firstStep);
            yield return Settle();
            yield return Fade(1f, 0f, .25f, () => Stairs(firstStep));
            yield return Even(2.6f, t => Stairs(Mathf.Lerp(firstStep, Plan.Stair1Turn, t)));
            yield return Frames(1.8f, t => Room(t));
            yield return Fade(0f, 1f, .35f, () => Room(1f));

            // 5. The lamp room, the great light, and out on the balcony over the bay.
            Hour(18.7f);
            LighthouseState state = LighthouseLife.Of(world, tower);
            Lamp(0f);
            yield return Settle();
            state.Set = false;
            yield return Fade(1f, 0f, .3f, () => Lamp(0f));
            yield return Frames(.4f, t => Lamp(0f));
            state.Set = true;
            yield return Frames(.9f, t => Lamp(t * .3f));
            yield return Frames(.9f, t => Lamp(Mathf.Lerp(.3f, 1f, t)));
            yield return Frames(.9f, t => Out(Mathf.Lerp(0f, 1f, t)));
            yield return Fade(0f, 1f, .25f, () => Out(1f));

            Balcony(0f);
            yield return Settle();
            yield return Fade(1f, 0f, .3f, () => Balcony(0f));
            yield return Even(2.8f, t =>
            {
                Hour(Mathf.Lerp(18.7f, 18.95f, t));
                Balcony(Mathf.Sin(t * Mathf.PI * .5f));
            });
            yield return Frames(.9f, t => Balcony(1f));
            yield return Fade(0f, 1f, .7f, () => Balcony(1f));

            record.Finish();
            Debug.Log($"film: {record.Frames} frames, {record.Frames / (float)Fps:F1} s");
            Application.Quit();
        }

        /// <summary>Where the bay's sea begins, going east (as Bay draws it).</summary>
        private static float ShoreX(float z)
        {
            (float z, float x)[] line =
                { (-160f, 40f), (-40f, 17f), (-6f, 8.5f), (6f, 5.5f), (14f, 3f), (30f, -1f), (48f, -8f), (70f, -22f), (100f, -48f), (160f, -105f) };
            for (int i = 1; i < line.Length; i++)
                if (z <= line[i].z)
                    return line[i - 1].x + (line[i].x - line[i - 1].x) * (z - line[i - 1].z) / (line[i].z - line[i - 1].z);
            return line[line.Length - 1].x;
        }

        /// <summary>A brush path this far out from the shore.</summary>
        private static Vector2[] Along(float fromZ, float toZ, float outward)
        {
            var path = new Vector2[9];
            for (int i = 0; i < path.Length; i++)
            {
                float z = Mathf.Lerp(fromZ, toZ, i / 8f);
                path[i] = new Vector2(ShoreX(z) + outward, z);
            }
            return path;
        }

        private void Hour(float hour)
        {
            studio.World.Hour = hour;
            studio.World.Stopped = true;
        }

        /// <summary>The painter's view of the first shot, turning a little.</summary>
        private void Above(float t)
        {
            var target = new Vector3(upright ? 2f : -6f, 0f, upright ? 42f : 40f);
            studio.Orbit.Place(Mathf.Lerp(-32f, -18f, t), Mathf.Lerp(36f, 29f, t), upright ? 104f : 86f, target);
            studio.Orbit.Pose(out Vector3 position, out Quaternion look);
            view.transform.SetPositionAndRotation(position, look);
            view.fieldOfView = upright ? 70f : OrbitCamera.Field;
        }

        /// <summary>One brush stroke as a hand draws it; <paramref name="turned"/> is how far the view has swung.</summary>
        private IEnumerator Stroke(Tool tool, float radius, float seconds, float turned, Vector2[] path, float dark)
        {
            bool began = false;
            int step = 0, count = Mathf.RoundToInt(seconds * Fps);
            yield return Even(seconds, t =>
            {
                float along = t * (path.Length - 1);
                int i = Mathf.Min((int)along, path.Length - 2);
                Vector2 p = Vector2.Lerp(path[i], path[i + 1], along - i);
                studio.Draw(tool, radius, p, !began);
                began = true;
                Above(turned + .25f * t);
                veil = dark * Mathf.Clamp01(1f - ++step / (.4f * Fps));
            });
            studio.Lift();
        }

        /// <summary>The camera anywhere, the walker carried along so that sound and light are of that place.</summary>
        private void Pose(Vector3 eye, Vector3 at, float lens, bool afoot)
        {
            Vector3 to = at - eye;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            studio.Walker.Put(eye - Vector3.up * Explorer.EyeHeight, yaw, pitch, !afoot);
            view.transform.SetPositionAndRotation(eye, Quaternion.Euler(pitch, yaw, 0f));
            view.fieldOfView = lens;
        }

        private void Air(Vector3 eye, Vector3 at, float lens) => Pose(eye, at, lens, false);

        private void Stand(Vector2 at, float yaw, float pitch, float lens)
        {
            float ground = Mathf.Max(studio.World.Height(at.x, at.y), WorldData.WaterLevel);
            var eye = new Vector3(at.x, ground + Explorer.EyeHeight, at.y);
            Pose(eye, eye + Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * 10f, lens, true);
        }

        /// <summary>A point of the tower's own space.</summary>
        private Vector3 Local(float x, float y, float z)
        {
            (float wx, float wz) = Plan.ToWorld(tower, x, z);
            return new Vector3(wx, low + y, wz);
        }

        private Vector3 Ring(float angle, float out_, float y)
        {
            var at = Plan.At(angle, out_);
            return Local(at.x, y, at.z);
        }

        /// <summary>Up the stone steps and in at the door; <paramref name="z"/> is how near.</summary>
        private void Outside(float z)
        {
            float floor = z > -2.7f ? Plan.Ground : Plan.Approach(0f, z);
            Vector3 eye = Local(0f, floor + Eye, z);
            float near = Mathf.InverseLerp(-5.6f, -3f, z);
            Pose(eye, Local(0f, Mathf.Lerp(Plan.Ground + (upright ? 2.6f : 1.8f), Plan.Ground + 1.3f, near), Mathf.Max(-2.6f, z + 3f)), Lens + 5f, true);
        }

        private void Stairs(float turned)
        {
            float angle = Plan.Stair1From + turned;
            Vector3 eye = Ring(angle, Plan.Walkline, Plan.Stair1Y(turned) + Eye);
            Pose(eye, Ring(angle + 62f, Plan.Walkline - .15f, Plan.Stair1Y(turned) + 2.05f), Lens + 12f, true);
        }

        /// <summary>Off the top step into the round room, turning to the desk and the bed.</summary>
        private void Room(float t)
        {
            float top = Plan.Stair1From + Plan.Stair1Turn;
            var first = Plan.At(top, Plan.Walkline);
            var last = Plan.At(360f + 8f, .95f);
            Vector3 eye = Local(Mathf.Lerp(first.x, last.x, t), Plan.Room + Eye, Mathf.Lerp(first.z, last.z, t));
            Vector3 stair = Ring(top + 62f, Plan.Walkline - .15f, Plan.Room + 1.75f);
            float turn = Mathf.SmoothStep(0f, 1f, t);
            Pose(eye, Vector3.Lerp(stair, Ring(Mathf.Lerp(105f, 140f, t), 1.9f, Plan.Room + .65f), turn), Lens + 12f, true);
        }

        /// <summary>In the lamp room, round the great light to the balcony door.</summary>
        private void Lamp(float t)
        {
            Vector3 eye = Ring(Mathf.Lerp(72f, 120f, t), 1.75f, Plan.Top + Eye);
            Vector3 light = Ring(0f, 0f, Plan.LampY - (upright ? .1f : .2f));
            Vector3 door = Ring(120f, 6f, Plan.Top + 1.1f);
            Pose(eye, Vector3.Lerp(light, door, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, t))), Lens + 10f, true);
        }

        /// <summary>Out at the balcony door.</summary>
        private void Out(float t)
        {
            Vector3 eye = Ring(120f, Mathf.Lerp(1.75f, 2.9f, t), Plan.Top + Eye);
            Pose(eye, Ring(120f, 40f, Mathf.Lerp(Plan.Top + 1.1f, Plan.Top - 3f, t)), Lens + 10f, true);
        }

        /// <summary>Along the balcony's front until the whole bay lies below.</summary>
        private void Balcony(float t)
        {
            Vector3 eye = Ring(Mathf.Lerp(46f, 12f, t), 2.95f, Plan.Top + Eye);
            Vector3 far = Ring(Mathf.Lerp(20f, upright ? -4f : 6f, t), 40f, Mathf.Lerp(5f, 1f, t));
            Pose(eye, far, Lens + 6f, true);
        }

        /// <summary>Run for some seconds, recording; <paramref name="each"/> gets the eased progress, 0 to 1.</summary>
        private IEnumerator Frames(float seconds, Action<float> each) => Run(seconds, each, true);

        /// <summary>The same at an even pace, for what goes on into the next.</summary>
        private IEnumerator Even(float seconds, Action<float> each) => Run(seconds, each, false);

        private IEnumerator Run(float seconds, Action<float> each, bool eased)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
            for (int i = 1; i <= count; i++)
            {
                float t = i / (float)count;
                each?.Invoke(eased ? Mathf.SmoothStep(0, 1, t) : t);
                yield return new WaitForEndOfFrame();
                record.Take(Mathf.Max(veil, studio.Veil));
                yield return null;
            }
        }

        private IEnumerator Fade(float from, float to, float seconds, Action hold)
        {
            if (seconds > 0f)
                yield return Frames(seconds, t =>
                {
                    veil = Mathf.Lerp(from, to, t);
                    hold?.Invoke();
                });
            veil = to;
        }

        /// <summary>At a new place behind the dark, with everything there built: nothing may pop in.</summary>
        private IEnumerator Settle()
        {
            veil = 1f;
            Vector3 at = view.transform.position;
            studio.View.Finish(at, view, true);
            studio.View.Light(studio.Walker.Position);
            for (int i = 0; i < 20; i++) yield return null;
        }
    }
}
#endif
