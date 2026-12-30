#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;
using Debug = UnityEngine.Debug;

namespace Wildbrush.App
{
    /// <summary>
    /// Scripted pictures and frame rates of the sea: <c>-seastills folder</c>. Paints a coast with the
    /// brushes, places each thing, rows, then looks round Lighthouse Bay. Never touches a saved world.
    /// </summary>
    internal sealed class SeaStills : MonoBehaviour
    {
        private StudioScreen studio;
        private string folder;
        private readonly StringBuilder report = new StringBuilder();

        public static void Start(StudioScreen studio, string folder)
        {
            var stills = studio.gameObject.AddComponent<SeaStills>();
            stills.studio = studio;
            stills.folder = folder;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Scripted.TakeOver();
            yield return new WaitForSeconds(1.5f);
            while (studio.Moving) yield return null; // a visit glides down first
            bool bay = studio.World.Things.Count > 0;
            if (bay) yield return Bay();
            else yield return Painted();
            File.WriteAllText(Path.Combine(folder, bay ? "bay.txt" : "painted.txt"), report.ToString());
            Application.Quit();
        }

        private void Stroke(Tool tool, float radius, params float[] path)
        {
            studio.Draw(tool, radius, new Vector2(path[0], path[1]), true);
            for (int i = 2; i < path.Length; i += 2)
                studio.Draw(tool, radius, new Vector2(path[i], path[i + 1]), false);
            studio.Lift();
        }

        private void Check(bool ok, string what) => report.AppendLine((ok ? "ok   " : "FAIL ") + what);

        private IEnumerator Picture(string name)
        {
            yield return new WaitForSeconds(.6f);
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }

        private IEnumerator Rate(string what)
        {
            yield return new WaitForSeconds(2f);
            int frames = Time.frameCount;
            float began = Time.unscaledTime;
            yield return new WaitForSeconds(5f);
            report.AppendLine($"{what} {Screen.width}x{Screen.height}: {(Time.frameCount - frames) / (Time.unscaledTime - began):F0} fps");
        }

        private IEnumerator Painted()
        {
            WorldData world = studio.World;
            world.Seed = 4711;
            world.Hour = 16.5f;
            world.Stopped = true;
            studio.ShowWorld();
            var clock = Stopwatch.StartNew();
            Stroke(Tool.Sea, 30f, 75, -150, 62, -60, 48, -10, 46, 40, 30, 90, 10, 140);
            Stroke(Tool.Sea, 30f, 110, -100, 100, 0, 90, 60, 70, 110, 45, 150);
            Stroke(Tool.Sea, 30f, 140, -60, 140, 40, 110, 110);
            report.AppendLine($"painting the sea took {clock.ElapsedMilliseconds} ms");
            Stroke(Tool.Water, 6f, -70, 20, -30, 6, 0, 8, 34, 2);
            Stroke(Tool.Forest, 14f, -40, -30, -46, 20, -30, 50);
            Stroke(Tool.Meadow, 10f, -6, -28, -4, -6, -10, 30);
            Stroke(Tool.Cliff, 9f, -18, 66, -4, 74, 14, 78, 30, 84);
            Stroke(Tool.Cliff, 6f, -62, 2, -40, -4, -26, -6);
            studio.Orbit.Place(20f, 40f, 90f, new Vector3(14, 0, 8));
            yield return new WaitForSeconds(.5f);
            while (studio.View.Waiting > 0) yield return null;
            yield return Picture("1-above-painting");
            Check(world.Underwater(60, 0), "the sea digs");
            Check(!world.Underwater(0, 0) || world.Coast.At(0, 0) < 0, "the land stays land");
            Check(world.Height(-4, 74) > 3f, "the cliff stands");

            studio.Draw(Tool.Place(ThingKind.Pier), 8f, Shore(-14f, 0f), true);
            studio.Lift();
            studio.Draw(Tool.Place(ThingKind.Boat), 8f, Shore(8f, 4f), true);
            studio.Lift();
            studio.Draw(Tool.Place(ThingKind.Lighthouse), 8f, new Vector2(56f, 46f), true);
            studio.Lift();
            Check(world.Things.Count == 3, "pier, boat and lighthouse stand: " + world.Things.Count);
            studio.ShowWorld();
            studio.Orbit.Place(30f, 34f, 70f, new Vector3(30, 0, 12));
            yield return Picture("2-above-things");

            studio.StepIn(true);
            yield return new WaitForSeconds(2.4f);
            Vector2 stand = Shore(-30f, -5f);
            Put(stand.x, stand.y, 40f, -3f);
            yield return Picture("3-beach");
            Put(stand.x, stand.y, 80f, 14f);
            yield return Picture("4-shallows");
            Put(-14, 44, -8f, -8f);
            yield return Picture("5-cliff");

            // Rowing: get in, row, and see that one stays afloat and can get out again.
            Thing boat = world.Things.Find(t => t.Kind == ThingKind.Boat);
            int number = world.Things.IndexOf(boat) + 1;
            Put(boat.X - 2f, boat.Z, 90f, 0f);
            Check(studio.Walker.Board(number), "into the boat");
            yield return Row(new Vector2(0, 1), 5f);
            yield return Picture("6-rowing");
            yield return Row(new Vector2(1, .6f), 2f);
            Thing now = world.Things[number - 1];
            Check(Vector2.Distance(new Vector2(now.X, now.Z), new Vector2(boat.X, boat.Z)) > 3f, "the boat moves");
            Check(Things.Floats(world, now.X, now.Z, now.Yaw), "the boat stays afloat");
            // Straight at the land for a while, then out.
            studio.Walker.Put(studio.Walker.Position, 0, 0, false);
            studio.Walker.Board(number);
            yield return Row(new Vector2(-.3f, 1f), 3f);
            now = world.Things[number - 1];
            Check(Things.Floats(world, now.X, now.Z, now.Yaw), "never on land");
            world.Hour = 20.4f;
            studio.Walker.Put(studio.Walker.Position, 0, 0, false);
            Put(stand.x, stand.y, 52f, -6f);
            yield return Picture("7-evening-lighthouse");
            world.Hour = 23.5f;
            yield return Picture("8-night");
            Put(stand.x, stand.y, 150f, -4f);
            yield return Picture("8b-night-moon");
            world.Hour = 12f;
            yield return Picture("9-noon");
            yield return Rate("by the sea");
        }

        private IEnumerator Row(Vector2 stick, float seconds)
        {
            studio.Drive = new Wildbrush.Explore.Controls { Stick = stick };
            yield return new WaitForSeconds(seconds);
            studio.Drive = new Wildbrush.Explore.Controls();
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel), z), yaw, pitch, false);

        /// <summary>The first spot east of here that is just inland of the sea.</summary>
        private Vector2 Shore(float x, float z)
        {
            while (x < 100f && studio.World.Shore(x, z) < -3f) x += .5f;
            return new Vector2(x, z);
        }

        private IEnumerator Bay()
        {
            WorldData world = studio.World;
            world.Stopped = true;
            yield return Picture("bay-1-arrive");
            world.Hour = 17f;
            yield return Picture("bay-2-hour17");
            world.Hour = 19.6f;
            yield return Picture("bay-3-dusk");
            world.Hour = 23f;
            yield return Picture("bay-4-night");
            world.Hour = Wildbrush.World.Bay.Hour;
            yield return Rate("lighthouse bay");
            studio.StepOut();
            yield return new WaitForSeconds(1.8f);
            studio.Orbit.Place(10f, 38f, 80f, new Vector3(0, 0, 20));
            yield return Picture("bay-5-above");
        }
    }
}
#endif
