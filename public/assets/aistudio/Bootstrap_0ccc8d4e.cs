using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.Scenery.Room;

namespace Wildbrush.App
{
    /// <summary>
    /// Starts the game. <c>-look [-shot file]</c> shows the fixed test scene of the approved picture;
    /// <c>-tour folder</c> plays the game by itself, with pictures and frame times; <c>-world file</c>
    /// saves somewhere else; <c>-bay</c> visits Lighthouse Bay; <c>-film out.mp4</c> records the game film (with <c>-bay</c>, the film of the bay); <c>-time hour</c> starts with the clock standing at that hour.
    /// </summary>
    internal sealed class Bootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch() => new GameObject("App").AddComponent<Bootstrap>();

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Start()
        {
            // A calm game has no use for more, and a laptop stays cooler. Scripted runs lift it again.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                camera.gameObject.AddComponent<AudioListener>();
            }
            Kit kit = null;
            if (!WebPage.InBrowser) kit = Kit.Make();
            else
            {
                // No threads here: one picture per frame, while the page shows how far it is.
                Textures pictures = null;
                Texture2DArray painted = null;
                float began = Time.realtimeSinceStartup;
                yield return null;
                foreach (float done in Textures.PaintInTurn(t => pictures = t))
                {
                    WebPage.Progress(done * .9f);
                    yield return null;
                }
                foreach (float done in RoomPaint.PaintInTurn(t => painted = t))
                {
                    WebPage.Progress(.9f + done * .1f);
                    yield return null;
                }
                kit = Kit.Make(pictures, painted);
                Debug.Log($"pictures painted in {Time.realtimeSinceStartup - began:F1} s");
            }
            Atmosphere.Build(camera);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-look") >= 0)
            {
                Showcase.Showcase.Open(kit, camera);
                string shot = Argument("-shot");
                if (shot == null) yield break;
                Application.runInBackground = true;
                yield return Capture(camera, shot, 1600, 900);
                Application.Quit();
                yield break;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            gameObject.AddComponent<Pace>();
            // Opens the player's own world, or the one the link names, and tells the page.
            ShareBridge.Open(kit, camera, Path.Combine(Application.persistentDataPath, "world.wild"));
#else
            string tour = Argument("-tour"), stills = Argument("-stills"), film = Argument("-film"), coast = Argument("-seastills"), shots = Argument("-shots");
            // A scripted run has a world file of its own, never the player's.
            string scripted = tour ?? stills ?? coast ?? shots ?? (film != null ? Path.GetDirectoryName(Path.GetFullPath(film)) : null);
            string save = Argument("-world") ?? (scripted != null
                ? Path.Combine(scripted, "scripted.world")
                : Path.Combine(Application.persistentDataPath, "world.wild"));
            // The scripted play starts from an empty meadow every time, not from what its last run left.
            if (scripted != null) File.Delete(save);
            bool visit = Array.IndexOf(Environment.GetCommandLineArgs(), "-bay") >= 0;
            StudioScreen studio = StudioScreen.Open(kit, camera, Path.GetFullPath(save), scripted == null,
                visit ? Wildbrush.World.Bay.Make() : null);
            string hour = Argument("-time");
            if (hour != null && float.TryParse(hour, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float at))
            {
                studio.World.Hour = Wildbrush.World.DayClock.Wrap(at);
                studio.World.Stopped = true;
            }
            if (film != null && visit) BayFilm.Begin(studio, camera, film, Argument("-filmsize"));
            else if (film != null) Film.Begin(studio, camera, film);
            else if (tour != null) Tour.Start(studio, camera, Path.GetFullPath(tour));
            else if (stills != null) Stills.Start(studio, camera, Path.GetFullPath(stills));
            else if (coast != null) SeaStills.Start(studio, Path.GetFullPath(coast));
            else if (shots != null) Shots.Start(studio, Path.GetFullPath(shots));
#endif
        }

        /// <summary>A picture of exactly this size, whatever the window is.</summary>
        private static IEnumerator Capture(Camera camera, string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            for (int i = 0; i < 30; i++) yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Destroy(picture);
            target.Release();
        }

        private void Update() => Shader.SetGlobalFloat("_Now", Time.time);
    }
}
