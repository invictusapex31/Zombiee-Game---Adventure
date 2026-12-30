#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// The same pictures of every build: <c>-shots folder</c> paints a fixed coast and takes eleven of
    /// them, with <c>-bay</c> it takes the one of Lighthouse Bay. Silent; never touches a saved world.
    /// Keep names, seeds and spots as they are, or builds can no longer be compared.
    /// With <c>-bay -tower</c> it takes pictures of the bay's toolbar and lighthouse instead, inside and out.
    /// </summary>
    internal sealed class Shots : MonoBehaviour
    {
        private const int Step = 30; // frames to a second, however fast the machine is
        private StudioScreen studio;
        private string folder;

        public static void Start(StudioScreen studio, string folder)
        {
            var shots = studio.gameObject.AddComponent<Shots>();
            shots.studio = studio;
            shots.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Step; // no more than needed: the PC is a live server and runs hot
            Time.captureDeltaTime = 1f / Step;
            Scripted.TakeOver();
            studio.Quiet = true;
            yield return Wait(2f);
            while (studio.Moving) yield return null;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tower") >= 0) yield return Tower();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-life") >= 0) yield return Life();
            else if (studio.World.Things.Count > 0)
            {
                studio.World.Stopped = true;
                studio.World.Hour = 17f;
                yield return Picture("08-bay");
            }
            else yield return Coast();
            Application.Quit();
        }

        private static IEnumerator Wait(float seconds)
        {
            for (int i = 0; i < seconds * Step; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            yield return Wait(1f);
            while (studio.View.Waiting > 0) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }

        private void Stroke(Tool tool, float radius, params float[] path)
        {
            studio.Draw(tool, radius, new Vector2(path[0], path[1]), true);
            for (int i = 2; i < path.Length; i += 2)
                studio.Draw(tool, radius, new Vector2(path[i], path[i + 1]), false);
            studio.Lift();
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel), z), yaw, pitch, false);

        /// <summary>The sliders, the single plants, a cliff from near and farther, and the high-water line.</summary>
        private IEnumerator Extra(float shore)
        {
            WorldData world = studio.World;
            studio.Hand = null;
            studio.Orbit.Place(0f, 45f, 60f, new Vector3(0, 0, -6));
            studio.Take(Tool.Raise);
            studio.Quiet = false;
            yield return Picture("extra-1-sliders-raise");
            studio.Quiet = true;

            foreach ((ThingKind kind, int sort, float x, float z) in new[]
                     {
                         (ThingKind.Tree, 1, -9f, 2f), (ThingKind.Tree, 2, -2f, 3f), (ThingKind.Bush, 0, 3f, -3f),
                         (ThingKind.Plant, 1, -1f, -6f)
                     })
            {
                Planting.SetSort(kind, sort);
                studio.Draw(Tool.Place(kind), 4f, new Vector2(x, z), true);
                studio.Lift();
            }
            studio.Take(Tool.Forest);
            studio.StepIn(true);
            yield return Wait(2.6f);
            Put(-2f, -14f, 0f, -8f);
            yield return Picture("extra-2-plants");
            Put(-4f, 50f, 0f, -12f);
            yield return Picture("extra-3-cliff-15m");
            Put(-4f, 61f, 0f, -18f);
            yield return Picture("extra-4-cliff-4m");
            yield return Cost("beside the cliff");
            // South along the beach: the river of this world runs into the sea just north of here.
            float line = shore - 6f;
            while (line < 100f && world.Shore(line, -16f) < -2.5f) line += .25f;
            Put(line, -16f, 172f, 14f);
            yield return Picture("extra-5-high-water");
        }

        /// <summary>Gulls, fish off the pier and spray on a sea stack, in the bay.</summary>
        private IEnumerator Life()
        {
            WorldData world = studio.World;
            world.Stopped = true;
            world.Hour = 17f;
            yield return Wait(6f); // the gulls come flying in
            yield return Picture("life-1-gulls-from-the-bay");
            studio.StepOut();
            yield return Wait(3f);
            studio.Orbit.Place(20f, 45f, 90f, new Vector3(0, 0, 20));
            yield return Picture("life-2-gulls-from-above");

            Thing pier = default;
            foreach (Thing thing in world.Things)
                if (thing.Kind == ThingKind.Pier) pier = thing;
            Things.Way(pier.Yaw, out float wx, out float wz);
            float endX = pier.X + wx * (pier.Length - .6f), endZ = pier.Z + wz * (pier.Length - .6f);

            // A sea stack in deep enough water off the end of the pier, to one side.
            float rockX = 0f, rockZ = 0f;
            bool stands = false;
            for (float out_ = 6f; out_ < 30f && !stands; out_ += 2f)
            for (float side = 8f; side < 24f && !stands; side += 4f)
            {
                rockX = endX + wx * out_ + wz * side;
                rockZ = endZ + wz * out_ - wx * side;
                int before = world.Things.Count;
                studio.Draw(Tool.Place(ThingKind.SeaStack), 4f, new Vector2(rockX, rockZ), true);
                studio.Lift();
                stands = world.Things.Count > before;
            }
            Debug.Log("shots: sea stack " + (stands ? "placed" : "found no place"));
            studio.Take(Tool.Forest);

            studio.StepIn(true);
            yield return Wait(2.6f);
            studio.Walker.Put(new Vector3(endX, Things.DeckHeight, endZ), pier.Yaw, 32f, false);
            yield return Wait(4f);
            yield return Picture("life-3-fish-from-the-pier");

            float towards = Mathf.Atan2(rockX - endX, rockZ - endZ) * Mathf.Rad2Deg;
            studio.Walker.Put(new Vector3(endX, Things.DeckHeight, endZ), towards, -2f, false);
            for (int i = 1; i <= 3; i++)
            {
                yield return Wait(.7f); // and a second in Picture: three stills over some 5 s
                yield return Picture("life-4-spray-" + i);
            }

            // What the spray costs, for two short stretches without the frame limit.
            GameObject spray = GameObject.Find("Spray");
            foreach (bool on in new[] { true, false })
            {
                if (spray != null) spray.SetActive(on);
                yield return Cost("spray " + (on ? "on" : "off"));
            }
        }

        /// <summary>Writes the time a frame takes here to the log: four seconds' worth of frames, unlimited.</summary>
        private IEnumerator Cost(string what)
        {
            Application.targetFrameRate = -1;
            yield return Wait(.5f);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            yield return Wait(4f);
            Debug.Log($"shots: {what}, {watch.Elapsed.TotalMilliseconds / (4f * Step):0.00} ms a frame");
            Application.targetFrameRate = Step;
        }

        private IEnumerator Tower()
        {
            WorldData world = studio.World;
            world.Stopped = true;
            world.Hour = 17f;
            // The bay opens on foot, and the toolbar is the painter's.
            studio.StepOut();
            yield return Wait(3f);
            yield return Picture("toolbar-0-closed");
            for (int g = 0; g < Tool.Groups.Count; g++)
            {
                studio.Take(Tool.Groups[g].tools[0]);
                yield return Picture("toolbar-" + (g + 1) + "-" + Tool.Groups[g].name);
            }
            studio.Take(Tool.Place(ThingKind.Lighthouse));
            yield return Picture("toolbar-4-built");
            studio.Take(Tool.Forest);

            studio.StepIn(true);
            yield return Wait(2.6f);
            Thing tower = default;
            foreach (Thing thing in world.Things)
                if (thing.Kind == ThingKind.Lighthouse) tower = thing;
            float low = LighthousePlan.Base(world, tower);

            var out_ = Local(330f, 24f, 0f);
            var spot = LighthousePlan.ToWorld(tower, out_.x, out_.z);
            float towards = Mathf.Atan2(tower.X - spot.x, tower.Z - spot.z) * Mathf.Rad2Deg;
            foreach ((string name, float hour) in new[] { ("tower-1-sea-evening", 19f), ("tower-2-sea-night", 23.5f) })
            {
                world.Hour = hour;
                studio.Walker.Put(new Vector3(spot.x, low + 2f, spot.z), towards, -14f, true);
                yield return Picture(name);
            }

            world.Hour = 17f;
            const float ground = LighthousePlan.Ground, room = LighthousePlan.Room, top = LighthousePlan.Top;
            float turned = 180f, step = LighthousePlan.Stair1Y(turned), round = LighthousePlan.Stair1From + turned;
            yield return Inside("tower-3-ground-room", tower, low, Local(0f, 1.5f, ground), Local(150f, 1.8f, ground + .7f));
            yield return Inside("tower-4-stairs", tower, low, Local(round, LighthousePlan.Walkline, step),
                Local(round + 70f, LighthousePlan.Walkline, step + 2f));
            yield return Inside("tower-5-round-room", tower, low, Local(10f, 1f, room), Local(140f, 1.8f, room + .7f));
            yield return Inside("tower-6-lamp-room", tower, low, Local(90f, 1.8f, top), Local(270f, .4f, top + 1.4f));
            yield return Inside("tower-7-balcony-bay", tower, low, Local(0f, 2.9f, top), Local(0f, 34f, 2f));
        }

        private static Vector3 Local(float angle, float out_, float y)
        {
            var at = LighthousePlan.At(angle, out_);
            return new Vector3(at.x, y, at.z);
        }

        /// <summary>Stand at one point of the tower, in its own space, and look at another.</summary>
        private IEnumerator Inside(string name, Thing tower, float low, Vector3 feet, Vector3 at)
        {
            var spot = LighthousePlan.ToWorld(tower, feet.x, feet.z);
            Vector3 way = at - (feet + Vector3.up * 1.6f);
            float yaw = tower.Yaw + Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            studio.Walker.Put(new Vector3(spot.x, low + feet.y, spot.z), yaw, pitch, false);
            yield return Picture(name);
        }

        private IEnumerator Coast()
        {
            WorldData world = studio.World;
            world.Seed = 4711;
            world.Hour = 16.5f;
            world.Stopped = true;
            studio.ShowWorld();
            Stroke(Tool.Sea, 30f, 75, -150, 62, -60, 48, -10, 46, 40, 30, 90, 10, 140);
            Stroke(Tool.Sea, 30f, 110, -100, 100, 0, 90, 60, 70, 110, 45, 150);
            Stroke(Tool.Sea, 30f, 140, -60, 140, 40, 110, 110);
            Stroke(Tool.Water, 6f, -70, 20, -30, 6, 0, 8, 34, 2);
            Stroke(Tool.Forest, 14f, -40, -30, -46, 20, -30, 50);
            Stroke(Tool.Meadow, 10f, -6, -28, -4, -6, -10, 30);
            Stroke(Tool.Cliff, 9f, -18, 66, -4, 74, 14, 78, 30, 84);
            Stroke(Tool.Cliff, 6f, -62, 2, -40, -4, -26, -6);
            Stroke(Tool.Rocks, 8f, 4, -30, 14, -36);
            float shore = -30f;
            while (shore < 100f && world.Shore(shore, -5f) < -3f) shore += .5f;
            studio.Draw(Tool.Place(ThingKind.Lighthouse), 8f, new Vector2(56f, 46f), true);
            studio.Lift();
            studio.ShowWorld();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-extra") >= 0)
            {
                yield return Extra(shore);
                yield break;
            }

            studio.Orbit.Place(20f, 40f, 90f, new Vector3(14, 0, 8));
            studio.Hand = null;
            yield return Picture("01-above");
            studio.Draw(Tool.Meadow, 10f, new Vector2(0f, -10f), true); // the ring and the brush in hand
            studio.Orbit.Place(0f, 45f, 60f, new Vector3(0, 0, -6));
            yield return Picture("02-painting");
            studio.Lift();
            studio.Orbit.Place(10f, 30f, 55f, new Vector3(4, 0, 76));
            yield return Picture("06-cliff-above");

            studio.StepIn(true);
            yield return Wait(2.6f);
            Put(shore, -5f, 40f, -3f);
            yield return Picture("03-beach");
            Put(shore, -5f, 95f, 26f);
            yield return Picture("04-waves");
            Put(-14, 44, -8f, -8f);
            yield return Picture("05-cliff-beach");
            Put(0, -38, 68f, 12f);
            yield return Picture("07-rocks");
            // Out over the water, so held in the air: on foot one would sink to the bed.
            studio.Walker.Put(new Vector3(36f, 2f, 36f), 63f, -8f, true);
            yield return Picture("09-lighthouse");
            // On the tower's ground floor, which stands on its own stone foot.
            foreach (Thing thing in world.Things)
                if (thing.Kind == ThingKind.Lighthouse)
                    studio.Walker.Put(new Vector3(thing.X, LighthousePlan.Base(world, thing) + LighthousePlan.Ground, thing.Z), 0f, 0f, false);
            yield return Picture("10-lighthouse-inside");
            world.Hour = 23.5f;
            Put(shore, -5f, 52f, -6f);
            yield return Picture("11-night");
            world.Hour = 16.5f;
            Put(-36, 0, 10f, -6f);
            yield return Picture("12-forest");
        }
    }
}
#endif
