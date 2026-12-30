using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// The game's side of sharing, for the browser: it hands the page the world as a file, opens a
    /// visited one, keeps and brings back the player's own, and takes photos. The page (share.js) calls
    /// it by the name "Share" and does all the talking to the server.
    /// </summary>
    public sealed class ShareBridge : MonoBehaviour
    {
        private const int PhotoWidth = 1920, WidestPhoto = 4096;

        private Kit kit;
        private Camera view;
        private string own;
        private StudioScreen studio;
        private bool taking;

        public static void Open(Kit kit, Camera camera, string own)
        {
            var bridge = new GameObject("Share").AddComponent<ShareBridge>();
            bridge.kit = kit;
            bridge.view = camera;
            bridge.own = own;
            if (WebPage.VisitingBay)
            {
                bridge.studio = StudioScreen.Open(kit, camera, own, true, Bay.Make());
                bridge.Ready();
            }
            else if (WebPage.Visiting) WebPage.AwaitWorld();
            else
            {
                bridge.studio = StudioScreen.Open(kit, camera, own);
                bridge.Ready();
            }
        }

        private void Ready()
        {
            Ask();
            WebPage.Ready();
        }

        // Temporary files stay in memory in a browser: a visited world is never kept unasked.
        private static string Passing => Path.Combine(Application.temporaryCachePath, "passing.wild");

        /// <summary>From the page: the file of the world that was asked for, as base64.</summary>
        public void Visit(string file)
        {
            if (studio != null) return;
            WorldData world = null;
            bool newer = false;
            try
            {
                File.WriteAllBytes(Passing, Convert.FromBase64String(file));
                newer = WorldStore.IsNewer(Passing);
                if (!newer) world = WorldStore.Load(Passing);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("Could not read the visited world: " + e.Message);
            }
            if (world == null)
            {
                WebPage.VisitFailed(newer);
                return;
            }
            studio = StudioScreen.Open(kit, view, own, true, world);
            Ready();
        }

        /// <summary>From the page: the world as it should open for a friend.</summary>
        public void Gather()
        {
            if (studio == null) return;
            WorldStore.Save(studio.Seen(), Passing);
            WebPage.World(File.ReadAllBytes(Passing));
        }

        /// <summary>From the page: is there an own world that would be replaced, and is one kept aside?</summary>
        public void Ask() => WebPage.Own(Keeping.HasOwn(own), File.Exists(Keeping.Aside(own)));

        /// <summary>From the page: this visited world becomes the player's own.</summary>
        public void Adopt()
        {
            if (studio == null || !studio.Visiting) return;
            Keeping.Adopt(studio.Seen(), own);
            WebPage.Kept();
        }

        /// <summary>From the page: the kept world comes back, and this one is kept instead.</summary>
        public void Restore()
        {
            if (studio == null || studio.Visiting) return;
            studio.PageHidden(); // save what is on screen first
            studio.Frozen = true;
            if (Keeping.BringBack(own)) WebPage.Kept();
            else studio.Frozen = false;
        }

        /// <summary>From the page: a file the player chose, as base64. It is checked at once, and not replaced yet.</summary>
        public void Offer(string file)
        {
            if (studio != null && !studio.Visiting) WorldFile.Offer(file);
        }

        /// <summary>From the page: the checked file becomes the player's own, and the world it replaces is kept aside.</summary>
        public void Replace()
        {
            if (studio == null || studio.Visiting || !WorldFile.Waiting) return;
            studio.PageHidden(); // save what is on screen first, then nothing is saved over the file
            studio.Frozen = true;
            if (WorldFile.Keep(own)) WebPage.Kept();
            else
            {
                studio.Frozen = false;
                WorldFile.Refuse(WorldFile.CouldNotKeep);
            }
        }

        /// <summary>From the page: 0 while one types into a box on the page, 1 when the keys are the game's.</summary>
        public void Keys(int game)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = game != 0;
#endif
        }

        /// <summary>
        /// From the page: the mouse is free. Unity would otherwise take it again with the next click
        /// anywhere, also one on the page's buttons; the page asks for it back itself.
        /// </summary>
        public void Free()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (WebPage.InBrowser && studio != null && !taking && keys != null && keys.pKey.wasPressedThisFrame)
                StartCoroutine(Photo());
        }

        /// <summary>The camera's view alone, without words or buttons, at least 1920 wide.</summary>
        private IEnumerator Photo()
        {
            taking = true;
            studio.Shutter = true;
            int most = Mathf.Min(WidestPhoto, SystemInfo.maxTextureSize);
            float width = Mathf.Max(PhotoWidth, Screen.width), height = width * Screen.height / Screen.width;
            float fit = Mathf.Min(1f, most / Mathf.Max(width, height));
            int w = Mathf.RoundToInt(width * fit), h = Mathf.RoundToInt(height * fit);
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            // A slow machine draws coarser while playing; a photo is taken at full sharpness.
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scale = pipeline != null ? pipeline.renderScale : 1f;
            if (pipeline != null) pipeline.renderScale = 1f;
            view.targetTexture = target;
            yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var picture = new Texture2D(w, h, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            view.targetTexture = null;
            if (pipeline != null) pipeline.renderScale = scale;
            studio.Shutter = false;
            WebPage.Photo(picture.EncodeToPNG());
            Destroy(picture);
            target.Release();
            Destroy(target);
            taking = false;
        }
    }
}
