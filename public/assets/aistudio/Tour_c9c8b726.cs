#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Plays the game with a keyboard and mouse of its own: every tool, undo, step in, walk, jump,
    /// fly, back, then save. Writes pictures, frame times and what did not behave, and quits.
    /// </summary>
    internal sealed class Tour : MonoBehaviour
    {
        private StudioScreen studio;
        private Camera view;
        private string folder;
        private Keyboard keys;
        private Mouse mouse;
        private Vector2 pointer;
        private readonly StringBuilder report = new StringBuilder();
        private int failures, errors;

        public static void Start(StudioScreen studio, Camera view, string folder)
        {
            var tour = studio.gameObject.AddComponent<Tour>();
            tour.studio = studio;
            tour.view = view;
            tour.folder = folder;
        }

        private void OnEnable() => Application.logMessageReceived += Count;
        private void OnDisable() => Application.logMessageReceived -= Count;

        private void Count(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            errors++;
            report.AppendLine("ERROR " + message);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // Only the tour's own devices count, so a hand on the real mouse cannot disturb it.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray()) InputSystem.DisableDevice(device);
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return new WaitForSeconds(1.5f);
            report.AppendLine($"screen {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}");
            var world = studio.World;
            yield return Picture("1-empty");

            // Every tool, by its key.
            yield return Stroke(Key.Digit1, new Vector3(-62, 0, 40), new Vector3(-20, 0, 70), new Vector3(30, 0, 72));
            Check(world.Height(-20, 68) > 3f, "hills rise");
            yield return Stroke(Key.Digit2, new Vector3(34, 0, 78), new Vector3(16, 0, 34), new Vector3(20, 0, -4), new Vector3(34, 0, -44));
            Check(world.Underwater(20, -4), "the river digs");
            yield return Tap(Key.RightBracket);
            yield return Stroke(Key.Digit3, new Vector3(-42, 0, 8), new Vector3(-48, 0, 44), new Vector3(-20, 0, 56), new Vector3(2, 0, 46));
            studio.Orbit.Place(0f, 35f, 95f, new Vector3(-12, 0, 24));
            yield return new WaitForSeconds(.4f);
            yield return Picture("2-painting");
            yield return Stroke(Key.Digit3, new Vector3(46, 0, -30), new Vector3(48, 0, 20), new Vector3(52, 0, 56), new Vector3(10, 0, 70));
            yield return Stroke(Key.Digit3, new Vector3(-48, 0, -10), new Vector3(-44, 0, -34));
            Check(world.Sample("forest", -48, 40) > 128, "forest is painted");
            yield return Stroke(Key.Digit4, new Vector3(-24, 0, -18), new Vector3(2, 0, -14), new Vector3(0, 0, 18), new Vector3(-20, 0, 24));
            Check(world.Sample("meadow", 0, 0) > 100, "meadow is painted");
            yield return Tap(Key.LeftBracket);
            yield return Stroke(Key.Digit5, new Vector3(-26, 0, 2), new Vector3(-24, 0, 6));
            Check(world.Sample("rocks", -25, 4) > 100, "rocks are painted");
            yield return Stroke(Key.Digit6, new Vector3(-8, 0, 12));
            yield return Stroke(Key.Digit6, new Vector3(-20, 0, -30));
            Check(world.Cabins.Count == 2, "one click, one cabin");
            yield return Stroke(Key.E, new Vector3(-46, 0, -34), new Vector3(-46, 0, -22));
            WorldData before = world.Clone();
            yield return Stroke(Key.Digit3, new Vector3(-10, 0, -50), new Vector3(10, 0, -52));
            Check(!world.SameAs(before), "a stroke changes the world");
            yield return Chord(Key.LeftCtrl, Key.Z);
            Check(world.SameAs(before), "Ctrl+Z gives back the earlier world");
            yield return Chord(Key.LeftCtrl, Key.Y);
            Check(!world.SameAs(before), "Ctrl+Y redoes it");
            studio.Orbit.Place(0f, 35f, 95f, new Vector3(0, 0, 10));
            yield return new WaitForSeconds(2f);
            yield return Picture("3-from-above");
            yield return Frames("from above, turning", 6f, t => Mouse(new Vector2(Mathf.Sin(t) * 4f, 0), false, true));
            Mouse(Vector2.zero, false, false);
            yield return new WaitForSeconds(.5f);
            yield return Controls();

            // Step in beside the first cabin, towards the sun.
            studio.Orbit.Place(0f, 34f, 80f, new Vector3(-9, 0, -4));
            yield return new WaitForSeconds(.5f);
            Point(new Vector3(-8.5f, 0, -3));
            yield return null;
            yield return Tap(Key.Space);
            yield return new WaitForSeconds(2.6f);
            Check(studio.Walker != null && !studio.Moving, "Space steps in");
            if (studio.Walker == null)
            {
                Finish();
                yield break;
            }
            yield return Picture("4-towards-sun");
            yield return Frames("on the ground, standing", 4f, null);
            Vector3 start = studio.Walker.Position;
            yield return Hold(1.5f, Key.W);
            Check(Vector3.Distance(start, studio.Walker.Position) > 2f, "W walks");
            yield return Frames("on the ground, looking round", 6f, t => Mouse(new Vector2(1500f * Time.unscaledDeltaTime * .5f, 0), false, false));
            yield return Turn(180f);
            yield return Picture("5-away-from-sun");
            float ground = studio.Walker.Position.y;
            yield return Tap(Key.Space);
            yield return new WaitForSeconds(.25f);
            Check(studio.Walker.Position.y > ground + .4f, "Space jumps");
            yield return new WaitForSeconds(1f);
            ground = studio.Walker.Position.y;
            yield return Chord(Key.LeftShift, Key.Space);
            yield return new WaitForSeconds(.9f);
            Check(studio.Walker.Position.y > ground + 4f, "Shift+Space jumps high");
            yield return Tap(Key.Space);
            Check(studio.Walker.Flying, "Space in the air flies");
            yield return Hold(1.5f, Key.Space);
            yield return new WaitForSeconds(1.2f);
            float high = studio.Walker.Position.y;
            yield return new WaitForSeconds(1.5f);
            Check(Mathf.Abs(studio.Walker.Position.y - high) < .8f, "hovering holds the height");
            yield return Picture("7-flying");

            // The far woods from twenty up and from as high as flying goes.
            float land = world.Height(studio.Walker.Position.x, studio.Walker.Position.z);
            yield return Until(Key.Space, () => studio.Walker.Position.y > land + 20f);
            yield return new WaitForSeconds(1f);
            yield return Picture("10-twenty-up");
            yield return Until(Key.Space, () => studio.Walker.Position.y > 68f);
            yield return new WaitForSeconds(1f);
            yield return Picture("11-as-high-as-it-goes");
            yield return Until(Key.C, () => studio.Walker.Position.y < land + 6f);
            yield return Tap(Key.F);
            yield return new WaitForSeconds(3f);
            Check(!studio.Walker.Flying && studio.Walker.Grounded, "F ends flight and you come down");

            // By the water: put down on the bank, facing the river.
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(2f);
            Check(studio.Walker == null, "Tab goes back up");
            studio.Orbit.Place(40f, 34f, 80f, new Vector3(8, 0, 4));
            yield return new WaitForSeconds(.5f);
            Point(new Vector3(9, 0, 6));
            yield return null;
            yield return Chord(Key.LeftShift, Key.Enter);
            yield return new WaitForSeconds(2.6f);
            yield return Turn(60f - studio.Walker.Yaw);
            yield return Picture("6-by-water");
            yield return Hold(5f, Key.W);
            Check(studio.Walker.Position.y > -1.8f, "wading stays on the bed");
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(2f);

            WorldData saved = WorldStore.Load(Path.Combine(folder, "scripted.world"));
            Check(saved != null && saved.SameAs(world), "the world was saved by itself and loads the same");

            // The heaviest case: forest over all the walking ground.
            studio.Cover(Tool.Forest, 24f, 160f, 24f);
            studio.Orbit.Place(0f, 35f, 105f, Vector3.zero);
            yield return new WaitForSeconds(4f);
            yield return Frames("full forest from above", 5f, t => Mouse(new Vector2(Mathf.Sin(t) * 4f, 0), false, true));
            Mouse(Vector2.zero, false, false);
            studio.Orbit.Place(0f, 35f, 105f, Vector3.zero); // the turning has left it facing elsewhere
            yield return new WaitForSeconds(.5f);
            yield return Picture("8-full-forest");
            Point(new Vector3(0, 0, 0));
            yield return null;
            yield return Chord(Key.LeftShift, Key.Space);
            yield return new WaitForSeconds(3f);
            yield return Picture("9-in-the-forest");
            yield return Frames("full forest on the ground, looking round", 6f,
                t => Mouse(new Vector2(1500f * Time.unscaledDeltaTime * .5f, 0), false, false));
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(2f);
            Finish();
        }

        /// <summary>Wheel, middle drag, the icons, a new seed and the help line.</summary>
        private IEnumerator Controls()
        {
            studio.Orbit.Place(0f, 35f, 70f, Vector3.zero);
            yield return new WaitForSeconds(.3f);
            pointer = new Vector2(Screen.width * .5f, Screen.height * .5f);
            float distance = studio.Orbit.Distance;
            for (int i = 0; i < 3; i++) yield return Wheel(120f);
            yield return new WaitForSeconds(.5f);
            Check(studio.Orbit.Distance < distance - 5f, "wheel up zooms in");
            distance = studio.Orbit.Distance;
            for (int i = 0; i < 3; i++) yield return Wheel(-120f);
            yield return new WaitForSeconds(.5f);
            Check(studio.Orbit.Distance > distance + 5f, "wheel down zooms out");

            Vector3 target = studio.Orbit.Target;
            for (int i = 0; i < 10; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, delta = new Vector2(12f, 6f) }.WithButton(MouseButton.Middle, true));
                yield return null;
            }
            Mouse(Vector2.zero, false, false);
            yield return new WaitForSeconds(.3f);
            Check(Vector3.Distance(target, studio.Orbit.Target) > 3f, "middle drag slides");

            WorldData before = studio.World.Clone();
            bool picked = true;
            foreach (Tool tool in Tool.Bar)
            {
                pointer = studio.ToolSpot(tool);
                Mouse(Vector2.zero, false, false);
                yield return null;
                Mouse(Vector2.zero, true, false);
                yield return null;
                Mouse(Vector2.zero, false, false);
                yield return null;
                picked &= studio.Tool == tool;
            }
            Check(picked && studio.World.SameAs(before), "clicking each icon picks its tool and paints nothing");

            bool help = studio.HelpShown;
            yield return Tap(Key.H);
            Check(studio.HelpShown != help, "H hides the help line");
            yield return Tap(Key.H);
            Check(studio.HelpShown == help, "H brings it back");

            int seed = studio.World.Seed;
            yield return Tap(Key.R);
            Check(studio.World.Seed != seed, "R takes a new seed");
            yield return new WaitForSeconds(2f);
        }

        private IEnumerator Wheel(float by)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, scroll = new Vector2(0, by) });
            yield return null;
            Mouse(Vector2.zero, false, false);
            yield return null;
        }

        private IEnumerator Until(Key key, System.Func<bool> there)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            for (float t = 0; t < 20f && !there(); t += Time.deltaTime) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
        }

        private void Finish()
        {
            report.AppendLine($"checks failed: {failures}, errors logged: {errors}");
            File.WriteAllText(Path.Combine(folder, "tour.txt"), report.ToString());
            Application.Quit(failures + errors == 0 ? 0 : 1);
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failures++;
        }

        private IEnumerator Picture(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return null;
            yield return null;
        }

        private IEnumerator Frames(string what, float seconds, System.Action<float> each)
        {
            var ms = new List<float>();
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                each?.Invoke(t);
                yield return null;
                ms.Add(Time.unscaledDeltaTime * 1000f);
            }
            ms.Sort();
            float sum = 0;
            foreach (float m in ms) sum += m;
            report.AppendLine($"{what}: {1000f * ms.Count / sum:F0} fps mean, 99th percentile frame {ms[(int)(ms.Count * .99f)]:F1} ms");
        }

        private void Mouse(Vector2 delta, bool left, bool right)
        {
            var state = new MouseState { position = pointer, delta = delta };
            state = state.WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right);
            InputSystem.QueueStateEvent(mouse, state);
        }

        /// <summary>Move the pointer onto this spot of the land, keeping the button as it is.</summary>
        private void Point(Vector3 ground, bool held = false)
        {
            ground.y = Mathf.Max(studio.World.Height(ground.x, ground.z), WorldData.WaterLevel);
            pointer = view.WorldToScreenPoint(ground);
            Mouse(Vector2.zero, held, false);
        }

        /// <summary>Pick a tool by its key and drag along points on the ground, seen from nearly overhead.</summary>
        private IEnumerator Stroke(Key tool, params Vector3[] path)
        {
            yield return Tap(tool);
            studio.Orbit.Place(0f, 62f, 190f, Vector3.zero);
            yield return new WaitForSeconds(.2f);
            Point(path[0]);
            yield return null;
            Mouse(Vector2.zero, true, false);
            yield return null;
            for (int i = 1; i < path.Length; i++)
            for (int k = 1; k <= 12; k++)
            {
                Point(Vector3.Lerp(path[i - 1], path[i], k / 12f), true);
                yield return null;
            }
            Mouse(Vector2.zero, false, false);
            yield return null;
            yield return null;
        }

        private IEnumerator Turn(float degrees)
        {
            Mouse(new Vector2(degrees / .12f, 0), false, false);
            yield return null;
            yield return null;
            Mouse(Vector2.zero, false, false);
            yield return new WaitForSeconds(.4f);
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
        }

        private IEnumerator Chord(Key held, Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(held));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState(held, key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
        }

        private IEnumerator Hold(float seconds, Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
        }
    }
}
#endif
