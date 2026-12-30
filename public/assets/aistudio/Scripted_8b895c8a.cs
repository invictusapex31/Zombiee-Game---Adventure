#if !UNITY_WEBGL || UNITY_EDITOR
using UnityEngine.InputSystem;

namespace Wildbrush.App
{
    internal static class Scripted
    {
        /// <summary>A scripted run listens to no real keyboard or mouse.</summary>
        public static void TakeOver()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray()) InputSystem.DisableDevice(device);
        }
    }
}
#endif
