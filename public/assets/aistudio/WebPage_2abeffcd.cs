#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    /// <summary>The web page around the game. Every call does nothing outside a browser.</summary>
    public static partial class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildProgress(float done);
        [DllImport("__Internal")] private static extern void WildReady();
        [DllImport("__Internal")] private static extern void WildWalking(int walking);
        [DllImport("__Internal")] private static extern void WildFlush();
        [DllImport("__Internal")] private static extern void WildOnHide(string receiver);

        public const bool InBrowser = true;
        private static bool walkingNow;

        /// <summary>How much of the painting of the pictures is done, 0 to 1.</summary>
        public static void Progress(float done) => WildProgress(done);
        public static void Ready() => WildReady();

        /// <summary>While walking, the page asks for a click whenever the mouse is not held.</summary>
        public static void Walking(bool walking)
        {
            if (walking == walkingNow) return;
            walkingNow = walking;
            WildWalking(walking ? 1 : 0);
        }

        /// <summary>Push what was written into the browser's storage.</summary>
        public static void Flush() => WildFlush();

        /// <summary>Send <c>PageHidden</c> to this object when the tab is hidden or closed.</summary>
        public static void OnHide(string receiver) => WildOnHide(receiver);
#else
        public const bool InBrowser = false;
        public static void Progress(float done) { }
        public static void Ready() { }
        public static void Walking(bool walking) { }
        public static void Flush() { }
        public static void OnHide(string receiver) { }
#endif
    }
}
