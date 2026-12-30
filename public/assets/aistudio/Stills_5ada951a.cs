#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Scripted pictures and frame rates of a painted sample world: <c>-stills folder</c>. It never
    /// touches anyone's saved world.
    /// </summary>
    internal sealed class Stills : MonoBehaviour
    {
        private StudioScreen studio;
        private Camera view;
        private string folder;
        private RenderTexture target;
        private float zoom;

        private void LateUpdate()
        {
            if (zoom > 0f) view.fieldOfView = zoom;
        }

        private IEnumerator Animals()
        {
            var shots = new (string name, Kind kind, Vector3 from, Vector3 spot, float fov)[]
            {
                ("deer", Kind.Deer, new Vector3(-6, 0, -28), new Vector3(-6, 0, -15), 24), ("fox", Kind.Fox, new Vector3(-20, 0, -26), new Vector3(-20, 0, -12), 12),
                ("duck", Kind.Duck, new Vector3(9, 0, 4), new Vector3(20, 0, 4), 18), ("squirrel", Kind.Squirrel, new Vector3(-28, 0, 24), new Vector3(-38, 0, 24), 24),
                ("owl", Kind.Owl, new Vector3(-28, 0, 40), new Vector3(-40, 0, 40), 16)
            };
            foreach (var s in shots)
            {
                zoom = s.fov;
                Vector3 from = s.from;
                from.y = studio.World.Height(from.x, from.z);
                studio.Walker.Put(from, 0, 0, false);
                yield return null;
                studio.Herd.Animals.Clear();
                Animal animal = studio.Herd.Add(s.kind, s.spot.x, s.spot.z);
                if (s.kind == Kind.Duck) studio.Herd.Add(s.kind, s.spot.x + .8f, s.spot.z + 1.4f);
                if (animal == null) continue;
                for (int i = 0; i < 2; i++)
                {
                    for (int k = 0; k < 40; k++) yield return null;
                    Vector3 to = animal.At + Vector3.up * .3f - (from + Vector3.up * 1.65f);
                    studio.Walker.Put(from, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, false);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Save(Path.Combine(folder, $"animal-{s.name}-{i}.png"));
                }
            }
            zoom = 0f;
        }

        public static void Start(StudioScreen studio, Camera view, string folder)
        {
            var stills = studio.gameObject.AddComponent<Stills>();
            stills.studio = studio;
            stills.view = view;
            stills.folder = folder;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Scripted.TakeOver();
            DemoWorld.Paint(studio.World);
            studio.ShowWorld();
            yield return new WaitForSeconds(1.5f);
            studio.StepIn(true);
            yield return new WaitForSeconds(2.6f);
            target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            view.targetTexture = target;

            foreach (float hour in new[] { 6f, 12f, 18f, 23f })
            {
                studio.World.Hour = hour;
                studio.World.Stopped = true;
                studio.Life.Of(studio.World.Cabins[0]);
                yield return Shot($"day-{hour:00}-ground", new Vector3(-10, 0, -10), 8, -5, false);
                yield return Shot($"day-{hour:00}-above", new Vector3(-4, 34, -46), 4, 24, true);
            }
            studio.World.Hour = 17f;

            for (int i = 0; i < 8; i++) yield return Shot($"ground-{i * 45:000}", new Vector3(-6, 0, -14), i * 45, -4, false);
            for (int i = 0; i < 8; i++) yield return Shot($"air-{i * 45:000}", new Vector3(-4, 24, -10), i * 45, 8, true);

            yield return Animals();

            // Inside the cabin: in the cabin's own measures.
            Cabin cabin = studio.World.Cabins[0];
            float ground = CabinPlan.Base(studio.World, cabin);
            studio.Life.Of(cabin).Door.Press();
            var inside = new (string name, float x, float y, float z, float yaw, float pitch)[]
            {
                ("out-porch", -.2f, .17f, -5.6f, 2, 2), ("in-door", 0f, .17f, -1.55f, -4, 4), ("in-fire", .5f, .17f, -.3f, -68, 10),
                ("in-kitchen", -.3f, .17f, .3f, 118, 14), ("in-back", -1.9f, .17f, -1.2f, 45, 6), ("in-loft", 1.2f, 2.7f, -.35f, -112, 22),
                ("in-window", .2f, 2.7f, -.2f, 180, -2), ("in-down", 1.0f, 2.7f, -.1f, -35, 36), ("in-stairs", -.9f, .17f, -.4f, 62, -10)
            };
            foreach (var s in inside)
            {
                var at = CabinPlan.ToWorld(cabin, s.x, s.z);
                studio.Walker.Put(new Vector3(at.x, ground + s.y, at.z), s.yaw + cabin.Yaw, s.pitch, false);
                for (int i = 0; i < 90; i++) yield return null;
                yield return new WaitForEndOfFrame();
                Save(Path.Combine(folder, s.name + ".png"));
            }
            float began = Time.unscaledTime;
            int frames = Time.frameCount;
            view.targetTexture = null;
            var put = CabinPlan.ToWorld(cabin, 0f, -1.5f);
            studio.Walker.Put(new Vector3(put.x, ground + .17f, put.z), cabin.Yaw - 20, 5, false);
            yield return new WaitForSeconds(5f);
            float fps = (Time.frameCount - frames) / (Time.unscaledTime - began);
            File.WriteAllText(Path.Combine(folder, "fps.txt"), $"inside {Screen.width}x{Screen.height}: {fps:F0} fps\n");
            // And out in a land that is forest from end to end.
            studio.Cover(Tool.Forest, 14f, 100f, 16f);
            studio.ShowWorld();
            studio.Walker.Put(new Vector3(-40, studio.World.Height(-40, -40), -40), 45, 0, false);
            yield return new WaitForSeconds(4f);
            began = Time.unscaledTime;
            frames = Time.frameCount;
            yield return new WaitForSeconds(5f);
            fps = (Time.frameCount - frames) / (Time.unscaledTime - began);
            File.AppendAllText(Path.Combine(folder, "fps.txt"), $"full forest {Screen.width}x{Screen.height}: {fps:F0} fps\n");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "full-forest.png"));
            yield return new WaitForSeconds(.5f);
            Application.Quit();
        }

        private IEnumerator Shot(string name, Vector3 at, float yaw, float pitch, bool flying)
        {
            if (!flying) at.y = studio.World.Height(at.x, at.z);
            studio.Walker.Put(at, yaw, pitch, flying);
            for (int i = 0; i < 20; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Save(Path.Combine(folder, name + ".png"));
        }

        private void Save(string path)
        {
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Destroy(picture);
        }
    }
}
#endif
