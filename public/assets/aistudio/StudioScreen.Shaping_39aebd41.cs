// What the land brushes need from the screen. after Shadeland (MIT), src/ui/editor.js
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed partial class StudioScreen
    {
        private GUIStyle number;

        /// <summary>One slider of the panel: its value from 0 to 1, and how it reads.</summary>
        private readonly struct Slider
        {
            public readonly string Name;
            public readonly Func<float> Get;
            public readonly Action<float> Set;
            public readonly Func<string> Words;

            public Slider(string name, Func<float> get, Action<float> set, Func<string> words)
            {
                Name = name;
                Get = get;
                Set = set;
                Words = words;
            }
        }

        private readonly List<Slider> sliders = new List<Slider>();
        /// <summary>What each tool was last set to: its size, strength and cliff height.</summary>
        private readonly Dictionary<Tool, (float radius, float strength, float height)> settings =
            new Dictionary<Tool, (float, float, float)>();
        private Tool? settled;
        private int dragging = -1;
        private GUIStyle word;

        private bool Planted => Tool.Kind == ToolKind.Thing && Planting.Is(Tool.Thing);
        private bool Strong => Shaping.Holds(Tool.Kind) || Tool.Kind == ToolKind.Push;

        /// <summary>When the tool in hand changes, put its own settings back and list its sliders.</summary>
        private void Settle()
        {
            if (settled.HasValue && settled.Value == Tool)
            {
                settings[Tool] = (Radius, Shaping.Strength, Shaping.CliffHeight);
                return;
            }
            settled = Tool;
            dragging = -1;
            if (settings.TryGetValue(Tool, out var had))
            {
                Radius = had.radius;
                if (Strong) Shaping.Strength = had.strength;
                if (Tool.Kind == ToolKind.Cliff) Shaping.CliffHeight = had.height;
            }
            sliders.Clear();
            if (Planted)
            {
                ThingKind kind = Tool.Thing;
                int sorts = Planting.Sorts(kind).Count - 1;
                sliders.Add(new Slider("size", () => Planting.GetSize(kind), v => Planting.SetSize(kind, v),
                    () => Planting.Metres(kind).ToString("0.0") + " m"));
                sliders.Add(new Slider("density", () => Planting.Density, v => Planting.Density = v,
                    () => Mathf.RoundToInt(Planting.Density * 100) + "%"));
                sliders.Add(new Slider("kind", () => Planting.GetSort(kind) / (float)sorts,
                    v => Planting.SetSort(kind, Mathf.RoundToInt(v * sorts)), () => Planting.Sorts(kind)[Planting.GetSort(kind)]));
                return;
            }
            // Single things and cabins are one click each: nothing to set.
            if (Tool.Kind == ToolKind.Thing || Tool.Kind == ToolKind.Cabin) return;
            float span = Painting.MaxRadius / Painting.MinRadius;
            sliders.Add(new Slider("size", () => Mathf.Log(Radius / Painting.MinRadius) / Mathf.Log(span),
                v => Radius = Painting.MinRadius * Mathf.Pow(span, v), () => Radius.ToString("0") + " m"));
            if (Strong)
                sliders.Add(new Slider("strength", () => Mathf.InverseLerp(.05f, 1f, Shaping.Strength),
                    v => Shaping.Strength = Mathf.Lerp(.05f, 1f, v), () => Mathf.RoundToInt(Shaping.Strength * 100) + "%"));
            if (Tool.Kind == ToolKind.Cliff)
                sliders.Add(new Slider("height", () => Mathf.InverseLerp(1f, 20f, Shaping.CliffHeight),
                    v => Shaping.CliffHeight = Mathf.Round(Mathf.Lerp(1f, 20f, v) * 2f) / 2f,
                    () => Shaping.CliffHeight.ToString("0.#") + " m"));
        }

        private float Nudge(string name, float by)
        {
            foreach (Slider slider in sliders)
                if (slider.Name == name)
                {
                    slider.Set(Mathf.Clamp01(slider.Get() + by));
                    Say(name + " " + slider.Words(), 1.5f);
                    return by;
                }
            return 0f;
        }

        private static float Pressed(KeyControl up, KeyControl down) =>
            (up.wasPressedThisFrame ? 1f : 0f) - (down.wasPressedThisFrame ? 1f : 0f);

        /// <summary>
        /// Shift, and the sliders' keys: [ ] a plant's size, , . strength or density, ; ' cliff height,
        /// V the sort of plant. True where the key is used up.
        /// </summary>
        private bool ShapingKeys(Keyboard keys)
        {
            Shaping.Shift = keys.shiftKey.isPressed;
            Settle();
            float more = Pressed(keys.periodKey, keys.commaKey);
            if (more != 0f) Nudge(Planted ? "density" : "strength", more * .1f);
            float higher = Pressed(keys.quoteKey, keys.semicolonKey);
            if (higher != 0f) Nudge("height", higher * .5f / 19f);
            if (!Planted) return false;
            if (keys.vKey.wasPressedThisFrame)
            {
                Planting.SetSort(Tool.Thing, Planting.GetSort(Tool.Thing) + 1);
                Say(Planting.Sorts(Tool.Thing)[Planting.GetSort(Tool.Thing)], 1.5f);
            }
            float bigger = Pressed(keys.rightBracketKey, keys.leftBracketKey);
            if (bigger == 0f) return false;
            Nudge("size", bigger * .1f);
            return true;
        }

        private static int Small => Mathf.Max(11, Screen.height / 80);

        /// <summary>The panel at the bottom right, above the toolbar where the two would meet; y from the top.</summary>
        private Rect Panel()
        {
            float row = Small * 2f, wide = Small * 19f, pad = Small * .6f;
            float tall = sliders.Count * row + pad * 2f, left = Screen.width - wide - pad;
            Vector2 last = Toolbar.Centre(Tool.Erase);
            float icon = Mathf.Max(30f, Screen.height / 24f);
            float bottom = last.x + icon > left ? Screen.height - icon * 3.8f : Screen.height - pad;
            // In the browser the page's Share and Full screen buttons lie over the bottom right corner.
            if (Application.platform == RuntimePlatform.WebGLPlayer) bottom = Mathf.Min(bottom, Screen.height - 64f);
            return new Rect(left, bottom - tall, wide, tall);
        }

        private Rect Track(Rect panel, int i) =>
            new Rect(panel.x + Small * 5.2f, panel.y + Small * .6f + i * Small * 2f, Small * 8f, Small * 2f);

        /// <summary>True while the pointer is the panel's and not the land's.</summary>
        private bool PanelTakes(Mouse mouse, Vector2 pointer)
        {
            Settle();
            if (!mouse.leftButton.isPressed) dragging = -1;
            if (sliders.Count == 0 || brush.Stroking) return false;
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            Rect panel = Panel();
            bool over = panel.Contains(at);
            if (over && mouse.leftButton.wasPressedThisFrame)
                for (int i = 0; i < sliders.Count; i++)
                    if (Track(panel, i).Contains(at)) dragging = i;
            if (dragging < 0) return over;
            Rect track = Track(panel, dragging);
            sliders[dragging].Set(Mathf.Clamp01((at.x - track.x) / track.width));
            return true;
        }

        private void DrawPanel()
        {
            if (Quiet || Walker != null || Moving || sliders.Count == 0) return;
            if (word == null) word = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            word.fontSize = Small;
            word.normal.textColor = new Color(1f, .94f, .86f, .85f);
            Rect panel = Panel();
            void Box(Rect r, Color c)
            {
                GUI.color = c;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            Box(panel, new Color(.08f, .09f, .2f, .42f));
            for (int i = 0; i < sliders.Count; i++)
            {
                Rect track = Track(panel, i);
                float at = Mathf.Clamp01(sliders[i].Get()), mid = track.center.y;
                GUI.Label(new Rect(panel.x + Small * .7f, track.y, Small * 4.5f, track.height), sliders[i].Name, word);
                Box(new Rect(track.x, mid - 1f, track.width, 2f), new Color(1f, .94f, .86f, .25f));
                Box(new Rect(track.x, mid - 1f, track.width * at, 2f), new Color(1f, .93f, .82f, .8f));
                Box(new Rect(track.x + track.width * at - Small * .25f, mid - Small * .5f, Small * .5f, Small), new Color(1f, .93f, .82f, .95f));
                GUI.Label(new Rect(track.xMax + Small * .6f, track.y, Small * 5f, track.height), sliders[i].Words(), word);
            }
        }

        /// <summary>A held button keeps working, also while the pointer rests.</summary>
        private void ShapingMouse(Mouse mouse)
        {
            Settle(); // a click on the toolbar has just changed the tool
            // The stroke is over: draw the shore it moved once more, now exactly.
            if (!brush.Stroking && !Shaping.SeaTouched.Empty)
            {
                Changed(Shaping.SeaTouched);
                Shaping.SeaTouched = new Area();
            }
            if (!mouse.leftButton.isPressed || !brush.Stroking || !aim.HasValue) return;
            Stroke(brush.Hold(Tool, aim.Value.x, aim.Value.z, Time.deltaTime), false);
            if (Shaping.Refused != null) Say(Shaping.Refused, 1.5f);
        }

        /// <summary>The height above the sea, small and quiet beside the brush.</summary>
        private void ShapingReadout()
        {
            if (Event.current.type == EventType.Repaint) DrawPanel();
            if (Quiet || !aim.HasValue || !Shaping.Shapes(Tool.Kind) || Event.current.type != EventType.Repaint) return;
            Vector3 at = view.WorldToScreenPoint(aim.Value);
            if (at.z <= 0f) return;
            if (number == null) number = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            number.fontSize = Mathf.Max(11, Screen.height / 80);
            var where = new Rect(at.x + number.fontSize * 1.4f, Screen.height - at.y + number.fontSize * .4f, number.fontSize * 8f, number.fontSize * 2f);
            string words = Shaping.Readout(World, aim.Value.x, aim.Value.z);
            number.normal.textColor = new Color(.08f, .05f, .12f, .5f);
            GUI.Label(new Rect(where.x + 1, where.y + 1, where.width, where.height), words, number);
            number.normal.textColor = new Color(1f, .94f, .86f, .75f);
            GUI.Label(where, words, number);
        }
    }
}
