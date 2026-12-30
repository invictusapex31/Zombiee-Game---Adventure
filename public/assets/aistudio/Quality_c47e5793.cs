using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// How fine the game draws, 3 (all of it) down to 0 (a slow machine). App/Pace moves it; views read
    /// <see cref="Step"/> or listen to <see cref="Changed"/>, shaders read <c>_Quality</c>.
    /// </summary>
    public static class Quality
    {
        public const int Best = 3;
        public static int Step { get; private set; } = Best;
        public static event System.Action Changed;

        public static void Set(int step)
        {
            step = Mathf.Clamp(step, 0, Best);
            bool moved = step != Step;
            Step = step;
            Shader.SetGlobalFloat("_Quality", step);
            if (moved) Changed?.Invoke();
        }
    }
}
