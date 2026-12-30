#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Studio;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Started only by <c>-film out.mp4</c>: paints a valley, walks, flies and lives in it, records
    /// that and quits. The day runs fast: morning while painting, night in the cabin, dawn at the end.
    /// </summary>
    internal sealed class Film : MonoBehaviour
    {
        private const float Dt = 1f / 60f;
        private static readonly Vector3 Start = new Vector3(-35, 0, -49);

        private StudioScreen studio;
        private Camera view;
        private Recorder record;
        private float veil;
        private Cabin cabin;
        private float floor;

        public static void Begin(StudioScreen studio, Camera view, string path)
        {
            var film = studio.gameObject.AddComponent<Film>();
            film.studio = studio;
            film.view = view;
            film.StartCoroutine(film.Play(path));
        }

        private IEnumerator Play(string path)
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Scripted.TakeOver();
            studio.Quiet = true;
            record = new Recorder(path, view);

            // First, the finished valley in its best light; it is wiped and painted again after.
            studio.World.Seed = 19;
            DemoWorld.Paint(studio.World);
            studio.ShowWorld();
            cabin = studio.World.Cabins[0];
            floor = CabinPlan.Base(studio.World, cabin);
            Hour(17.6f);
            studio.StepIn(true);
            var from = new Vector3(-1f, floor + 2.6f, -15f);
            var to = new Vector3(-5.5f, floor + 1.7f, -7f);
            for (int i = 0; i < 240; i++)
            {
                Aim(from, cabin.X, floor + 2.4f, cabin.Z, true);
                yield return null;
            }
            record.Begin();
            yield return Frames(3.2f, t => Aim(Vector3.Lerp(from, to, t), cabin.X, floor + 2.2f, cabin.Z, true));
            yield return Fade(0f, 1f, .4f);

            // An empty land in the early morning, painted in.
            studio.Wipe();
            studio.Orbit.Place(-14, 40, 128, Vector3.zero);
            Hour(6.6f);
            yield return Settle();
            yield return Fade(1f, 0f, .5f);
            int stroke = 0;
            float[] seconds = { 1.5f, 1.2f, 2.4f, 1.6f, 1.3f, 1.2f, 1.2f, .6f };
            foreach (var s in DemoWorld.Strokes)
            {
                int n = stroke++;
                yield return Draw(s.tool, s.radius, s.path, seconds[n], n);
            }
            yield return Draw(Tool.Cabin, 8f, new[] { DemoWorld.Cabin }, .9f, 8);
            cabin = studio.World.Cabins[0];
            floor = CabinPlan.Base(studio.World, cabin);

            // Down into it.
            studio.Hand = new Vector3(Start.x, studio.World.Height(Start.x, Start.z), Start.z);
            studio.Orbit.Turn(Vector2.zero);
            yield return null;
            studio.StepIn(true);
            studio.Hand = null;
            yield return Frames(2.2f, t => Hour(Mathf.Lerp(7.6f, 8f, t)));

            // Through the trees, to where a deer grazes.
            Put(Start.x, Start.z, 38f, -1f);
            studio.Herd.Animals.Clear();
            var deer = new Vector3(-9, 0, -16);
            studio.Drive = default(Controls);
            yield return Frames(5.2f, t =>
            {
                Hour(Mathf.Lerp(8f, 8.5f, t));
                Walk(deer, -1f, true);
            });
            studio.Herd.Add(Kind.Deer, deer.x, deer.z);
            studio.Herd.Add(Kind.Deer, deer.x + 4f, deer.z + 5f);
            yield return Frames(3.2f, t =>
            {
                Walk(deer, -3f, Vector3.Distance(studio.Walker.Position, deer) > 15f);
            });

            // A super jump, and at the top of it, flight up the river while the day goes by.
            studio.Drive = new Controls { Space = true, SpacePressed = true, Shift = true };
            yield return Frames(Dt, t => { });
            studio.Drive = new Controls { Space = true, Shift = true };
            yield return Frames(1.1f, t => Hour(Mathf.Lerp(8.5f, 11f, t)));
            studio.Drive = new Controls { Fly = true };
            yield return Frames(Dt, t => { });
            studio.Birds(new Vector3(20, 27, 6), 20f);
            yield return Frames(4.2f, t =>
            {
                Hour(Mathf.Lerp(11f, 14f, t));
                Fly(new Vector3(22, 0, -4), 17f, 9f);
            });
            yield return Frames(5.4f, t =>
            {
                Hour(Mathf.Lerp(14f, 17.6f, t));
                Fly(new Vector3(20, 0, 60), 16f, 6f);
            });

            // Up to paint a little more, and back to the very same spot.
            studio.Drive = default(Controls);
            studio.StepOut();
            yield return Frames(1.5f, t => { });
            yield return Draw(Tool.Meadow, 9f, new[] { new Vector2(2, 20), new Vector2(8, 34), new Vector2(2, 44) }, 1.6f, 9);
            studio.StepIn(false);
            yield return Frames(2.6f, t => Hour(Mathf.Lerp(17.6f, 18.6f, t)));
            yield return Fade(0f, 1f, .4f);

            // Home: up the porch, and the door opens.
            studio.Walker.Put(World(0f, -8.6f), cabin.Yaw, -3f, false);
            studio.Herd.Animals.Clear();
            Hour(19.3f);
            studio.Drive = default(Controls);
            yield return Settle();
            yield return Fade(1f, 0f, .4f);
            yield return Frames(4.4f, t =>
            {
                Hour(Mathf.Lerp(19.3f, 20.3f, t));
                var here = CabinPlan.ToLocal(cabin, studio.Walker.Position.x, studio.Walker.Position.z);
                // Wait on the porch for the door to swing.
                bool wait = here.z > -3.4f && here.z < -2.6f && studio.Life.Of(cabin).Door.Open < .9f;
                Vector3 goal = World(0f, -.7f);
                Walk(goal, 1f, !wait && here.z < -.9f);
            });
            yield return Fade(0f, 1f, .35f);

            // Night inside: the room, the fire, a seat by it.
            Hour(22.4f);
            Inside(.55f, CabinPlan.Floor, -.9f, 62f, 8f);
            yield return Settle();
            yield return Fade(1f, 0f, .4f);
            yield return Frames(4.4f, t => Inside(.55f, CabinPlan.Floor, -.9f, Mathf.Lerp(62f, -62f, t), Mathf.Lerp(8f, 12f, t)));
            var chair = CabinPlan.Spots[1];
            float yaw = Mathf.Atan2(chair.X - -.55f, chair.Z - .7f) * Mathf.Rad2Deg;
            Inside(-.55f, CabinPlan.Floor, .7f, yaw, 14f);
            studio.Life.Of(cabin).Fire = 1f;
            studio.Walker.Act();
            studio.Drive = default(Controls);
            yield return Frames(4.6f, t => Hour(Mathf.Lerp(22.4f, 22.9f, t)));
            yield return Fade(0f, 1f, .35f);

            // Upstairs, the night at the window.
            Inside(.2f, CabinPlan.Loft, -.1f, 214f, 8f);
            yield return Settle();
            yield return Fade(1f, 0f, .35f);
            yield return Frames(4.2f, t => Inside(.2f, CabinPlan.Loft, -.1f - .5f * t, Mathf.Lerp(214f, 180f, t), Mathf.Lerp(8f, 0f, t)));
            yield return Fade(0f, 1f, .5f);

            // Dawn, and away over the whole valley.
            Hour(5.9f);
            var low = new Vector3(-10f, floor + 2.4f, -12f);
            var high = new Vector3(0f, floor + 22f, -52f);
            Aim(low, cabin.X, floor + 2f, cabin.Z, true);
            studio.Drive = default(Controls);
            yield return Settle();
            yield return Fade(1f, 0f, .5f);
            yield return Frames(6.2f, t =>
            {
                Hour(Mathf.Lerp(5.9f, 6.5f, t));
                Aim(Vector3.Lerp(low, high, t), cabin.X + 6f * t, floor + 2f + 3f * t, cabin.Z + 14f * t, true);
            });
            yield return Fade(0f, 1f, .8f);

            record.Finish();
            Debug.Log($"film: {record.Frames} frames, {record.Frames / 60f:F1} s");
            Application.Quit();
        }

        private void Hour(float hour)
        {
            studio.World.Hour = hour;
            studio.World.Stopped = true;
        }

        private Vector3 World(float x, float z)
        {
            var at = CabinPlan.ToWorld(cabin, x, z);
            return new Vector3(at.x, studio.World.Height(at.x, at.z), at.z);
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, studio.World.Height(x, z), z), yaw, pitch, false);

        /// <summary>Stand in the cabin, in its own measures.</summary>
        private void Inside(float x, float y, float z, float yaw, float pitch)
        {
            var at = CabinPlan.ToWorld(cabin, x, z);
            studio.Walker.Put(new Vector3(at.x, floor + y, at.z), yaw + cabin.Yaw, pitch, false);
        }

        /// <summary>The eye at this point, looking at that one.</summary>
        private void Aim(Vector3 eye, float x, float y, float z, bool flying)
        {
            var to = new Vector3(x, y, z) - eye;
            studio.Walker.Put(eye - Vector3.up * Explorer.EyeHeight, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, flying);
        }

        /// <summary>Turn gently towards a heading and a pitch.</summary>
        private Controls Look(float yaw, float pitch)
        {
            Explorer walker = studio.Walker;
            float turn = Mathf.Clamp(Mathf.DeltaAngle(walker.Yaw, yaw) * .045f, -1.3f, 1.3f);
            float nod = Mathf.Clamp((pitch - walker.Pitch) * .04f, -.5f, .5f);
            return new Controls { Look = new Vector2(turn / .12f, -nod / .1f) };
        }

        private void Walk(Vector3 goal, float pitch, bool go)
        {
            Vector3 to = goal - studio.Walker.Position;
            Controls controls = Look(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, pitch);
            if (go && new Vector2(to.x, to.z).magnitude > .4f) controls.Stick = Vector2.up;
            studio.Drive = controls;
        }

        private void Fly(Vector3 goal, float height, float pitch)
        {
            Explorer walker = studio.Walker;
            Vector3 to = goal - walker.Position;
            Controls controls = Look(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, pitch);
            controls.Stick = Vector2.up;
            float above = walker.Position.y - studio.World.Height(walker.Position.x, walker.Position.z);
            controls.Space = above < height - 1.5f;
            controls.Sink = above > height + 1.5f;
            studio.Drive = controls;
        }

        /// <summary>One stroke, drawn as a hand would, while the view swings slowly round.</summary>
        private IEnumerator Draw(Tool tool, float radius, Vector2[] path, float time, int number)
        {
            int last = -1;
            yield return Frames(time, t =>
            {
                float along = t * (path.Length - 1);
                int i = Mathf.Min((int)along, Mathf.Max(path.Length - 2, 0));
                Vector2 p = path.Length == 1 ? path[0] : Vector2.Lerp(path[i], path[i + 1], along - i);
                if (last < 0) studio.Draw(tool, radius, p, true);
                else if (tool != Tool.Cabin) studio.Draw(tool, radius, p, false);
                last = i;
                if (number > 8) return;
                studio.Orbit.Place(-14f + 2.4f * (number + t), 40f - 1.2f * number, 128f - 4.5f * number, Vector3.zero);
                Hour(6.6f + .1f * (number + t));
            });
            studio.Lift();
        }

        /// <summary>Run for some seconds, recording; <paramref name="each"/> gets the eased progress, 0 to 1.</summary>
        private IEnumerator Frames(float seconds, Action<float> each)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * 60));
            for (int i = 1; i <= count; i++)
            {
                each(Mathf.SmoothStep(0, 1, i / (float)count));
                yield return new WaitForEndOfFrame();
                record.Take(Mathf.Max(veil, studio.Veil));
                yield return null;
            }
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            yield return Frames(seconds, t => veil = Mathf.Lerp(from, to, t));
            veil = to;
        }

        /// <summary>A few dark frames at a new place, with all the land there built at once.</summary>
        private IEnumerator Settle()
        {
            veil = 1f;
            yield return Frames(Dt, t => { });
            Vector3 at = studio.Walker != null ? studio.Walker.Position : studio.Orbit.Target;
            studio.View.Finish(at, view, studio.Walker != null);
            yield return Frames(.12f, t => { });
        }
    }
}
#endif
