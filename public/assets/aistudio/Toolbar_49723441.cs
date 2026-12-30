using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Studio
{
    /// <summary>One quiet row of small icons along the bottom, drawn in code.</summary>
    internal sealed class Toolbar
    {
        private static readonly IReadOnlyList<Tool> Tools = Tool.Bar;
        private readonly Texture2D[] icons = new Texture2D[Tools.Count];
        private readonly Texture2D plate;
        private static readonly IReadOnlyList<ThingKind> Kinds = Tool.Built;
        private static readonly IReadOnlyList<(string name, IReadOnlyList<Tool> tools)> Groups = Tool.Groups;
        private readonly Dictionary<Tool, Texture2D> groupIcons = new Dictionary<Tool, Texture2D>();
        private readonly Texture2D[] thingIcons = new Texture2D[Tool.Built.Count];
        /// <summary>The group whose tools are up, or -1: the one that holds the tool in hand.</summary>
        private int open = -1;
        /// <summary>Whether the small choice of things is up: only while the things tool is in hand.</summary>
        private bool choosing;
        private GUIStyle label;

        public Toolbar()
        {
            for (int i = 0; i < Tools.Count; i++) icons[i] = Icon(Tools[i]);
            for (int i = 0; i < Kinds.Count; i++) thingIcons[i] = Icon(Tool.Place(Kinds[i]));
            foreach ((string _, IReadOnlyList<Tool> tools) in Groups)
            foreach (Tool tool in tools)
                groupIcons[tool] = Icon(tool);
            var disc = new Canvas(64, 64);
            disc.Ellipse(32, 32, 31, 31, 0, Color.white);
            plate = Texture(disc);
        }

        private static float Size => Mathf.Max(30f, Screen.height / 24f);

        /// <summary>Icon rectangles in screen coordinates with y from the top, as OnGUI wants them.</summary>
        private static Rect Place(int i)
        {
            float size = Size, gap = size * .25f, width = Tools.Count * size + (Tools.Count - 1) * gap;
            return new Rect((Screen.width - width) / 2 + i * (size + gap), Screen.height - size * 2.1f, size, size);
        }

        /// <summary>The middle of a tool's icon, y from the bottom.</summary>
        public static Vector2 Centre(Tool tool)
        {
            int i = 0;
            while (i < Tools.Count - 1 && !Tools[i].SameButton(tool)) i++;
            Rect at = Place(i);
            return new Vector2(at.center.x, Screen.height - at.center.y);
        }

        /// <summary>The small choice above the things button.</summary>
        private static Rect Choice(int i)
        {
            int at = 0;
            while (at < Tools.Count - 1 && Tools[at].Kind != ToolKind.Thing) at++;
            Rect under = Place(at);
            float size = Size * .9f, gap = size * .22f;
            return new Rect(under.center.x - size * 1.5f - gap + i * (size + gap), under.y - size * 1.35f, size, size);
        }

        /// <summary>A group's button, left of the bar; nearest to it the last group.</summary>
        private static Rect Group(int g)
        {
            Rect first = Place(0);
            float size = Size * .8f, gap = size * .25f;
            return new Rect(first.x - (Groups.Count - g) * (size + gap) - Size * .5f, first.y + (first.height - size) / 2, size, size);
        }

        /// <summary>A tool of the open group, in a row above its button.</summary>
        private static Rect Member(int g, int i)
        {
            Rect under = Group(g);
            float size = under.width, gap = size * .22f, width = Groups[g].tools.Count * (size + gap) - gap;
            return new Rect(Mathf.Max(gap, under.center.x - width / 2) + i * (size + gap), Place(0).y - size * 1.5f, size, size);
        }

        private void Button(Rect at, Texture2D icon, bool on)
        {
            GUI.color = on ? new Color(1f, .93f, .82f, .92f) : new Color(.08f, .09f, .2f, .42f);
            GUI.DrawTexture(at, plate);
            GUI.color = on ? new Color(.2f, .16f, .3f, 1f) : new Color(1f, .94f, .86f, .85f);
            GUI.DrawTexture(new Rect(at.x + at.width * .16f, at.y + at.height * .16f, at.width * .68f, at.height * .68f), icon);
        }

        /// <summary>The tool under a pointer (y from the bottom), if any.</summary>
        public bool Over(Vector2 pointer, out Tool tool)
        {
            var at = new Vector2(pointer.x, Screen.height - pointer.y);
            for (int g = 0; g < Groups.Count; g++)
            {
                for (int i = 0; g == open && i < Groups[g].tools.Count; i++)
                    if (Member(g, i).Contains(at))
                    {
                        tool = Groups[g].tools[i];
                        return true;
                    }
                if (Group(g).Contains(at))
                {
                    tool = Groups[g].tools[0];
                    return true;
                }
            }
            for (int i = 0; choosing && i < Kinds.Count; i++)
                if (Choice(i).Contains(at))
                {
                    tool = Tool.Place(Kinds[i]);
                    return true;
                }
            for (int i = 0; i < Tools.Count; i++)
                if (Place(i).Contains(at))
                {
                    tool = Tools[i];
                    return true;
                }
            tool = default;
            return false;
        }

        public void Draw(Tool chosen)
        {
            int font = Mathf.Max(10, Screen.height / 90);
            if (label == null || label.fontSize != font)
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = font };
            for (int i = 0; i < Tools.Count; i++)
            {
                Rect at = Place(i);
                bool on = Tools[i].SameButton(chosen);
                GUI.color = on ? new Color(1f, .93f, .82f, .92f) : new Color(.08f, .09f, .2f, .42f);
                GUI.DrawTexture(at, plate);
                GUI.color = on ? new Color(.2f, .16f, .3f, 1f) : new Color(1f, .94f, .86f, .85f);
                Texture2D icon = on && chosen.Kind == ToolKind.Thing ? thingIcons[(int)chosen.Thing] : icons[i];
                GUI.DrawTexture(new Rect(at.x + at.width * .18f, at.y + at.height * .18f, at.width * .64f, at.height * .64f), icon);
                GUI.color = new Color(1f, .94f, .86f, on ? .95f : .6f);
                GUI.Label(new Rect(at.x, at.yMax, at.width, font * 1.6f), i < Tools.Count - 1 ? (i + 1).ToString() : "E", label);
            }
            open = -1;
            for (int g = 0; g < Groups.Count; g++)
            {
                (string name, IReadOnlyList<Tool> tools) = Groups[g];
                for (int i = 0; i < tools.Count; i++)
                    if (tools[i] == chosen)
                        open = g;
                Button(Group(g), groupIcons[tools[0]], open == g);
                GUI.color = new Color(1f, .94f, .86f, .6f);
                GUI.Label(new Rect(Group(g).x - font, Group(g).yMax, Group(g).width + font * 2, font * 1.6f), name, label);
                for (int i = 0; open == g && i < tools.Count; i++)
                    Button(Member(g, i), groupIcons[tools[i]], tools[i] == chosen);
            }
            choosing = chosen.Kind == ToolKind.Thing && chosen.SameButton(Tool.Place(Kinds[0]));
            for (int i = 0; choosing && i < Kinds.Count; i++)
            {
                Rect at = Choice(i);
                Button(at, thingIcons[i], Kinds[i] == chosen.Thing);
            }
            GUI.color = Color.white;
        }

        /// <summary>A fill that leaves open the given cuts (segments), each wide as <paramref name="width"/>.</summary>
        private static Canvas.Fill Gaps(float width, params (Vector2 a, Vector2 b)[] cuts) => (x, y) =>
        {
            var p = new Vector2(x, y);
            foreach ((Vector2 a, Vector2 b) in cuts)
                if (Across(p, a, b) < width) return new Color(1f, 1f, 1f, 0f);
            return Color.white;
        };

        /// <summary>The distance from a point to a segment.</summary>
        private static float Across(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a, ap = p - a;
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private static Texture2D Texture(Canvas canvas)
        {
            var texture = new Texture2D(canvas.Width, canvas.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = canvas.Mips(canvas.Width, canvas.Height, 0)[0];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, pixels[i].a); // tinted when drawn
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static Texture2D Icon(Tool tool)
        {
            var c = new Canvas(64, 64);
            Color w = Color.white;
            Vector2 V(float x, float y) => new Vector2(x, y);
            string icon = tool.Kind == ToolKind.Grow ? tool.Recipe.Icon
                : (tool.Kind == ToolKind.Thing ? tool.Thing.ToString() : tool.Kind.ToString()).ToLowerInvariant();
            switch (icon)
            {
                case "hills":
                    c.Polygon(new[] { V(2, 52), V(22, 20), V(34, 38), V(42, 28), V(62, 52) }, w);
                    break;
                case "water":
                    for (int row = 0; row < 3; row++)
                    {
                        float y = 18 + row * 15;
                        c.Curve(V(6, y), V(18, y - 10), V(31, y), 5, w);
                        c.Curve(V(31, y), V(45, y + 10), V(58, y), 5, w);
                    }
                    break;
                case "tree":
                    c.Polygon(new[] { V(32, 3), V(45, 22), V(38, 21), V(50, 38), V(41, 37), V(55, 52), V(9, 52), V(23, 37), V(14, 38), V(26, 21), V(19, 22) }, w);
                    c.Rect(29, 50, 6, 12, w);
                    break;
                case "flower":
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2 / 5;
                        c.Ellipse(32 + Mathf.Sin(a) * 13, 24 - Mathf.Cos(a) * 13, 8, 8, 0, w);
                    }
                    c.Line(V(32, 38), V(32, 60), 4, w);
                    c.Curve(V(32, 56), V(16, 54), V(12, 40), 4, w);
                    break;
                case "stones":
                    c.Polygon(new[] { V(4, 52), V(10, 32), V(24, 22), V(36, 32), V(40, 52) }, w);
                    c.Polygon(new[] { V(36, 52), V(42, 38), V(54, 36), V(61, 52) }, w);
                    break;
                case "sea":
                    c.Ellipse(44, 18, 9, 9, 0, w);
                    for (int row = 0; row < 2; row++)
                    {
                        float y = 36 + row * 15;
                        c.Curve(V(4, y), V(17, y - 9), V(32, y), 5, w);
                        c.Curve(V(32, y), V(47, y + 9), V(60, y), 5, w);
                    }
                    break;
                case "cliff":
                    c.Polygon(new[] { V(4, 56), V(10, 22), V(18, 14), V(40, 14), V(42, 30), V(48, 34), V(50, 56) }, w);
                    c.Line(V(52, 58), V(62, 58), 4, w);
                    break;
                case "pier":
                    c.Rect(4, 24, 56, 8, w);
                    for (int i = 0; i < 4; i++) c.Rect(9 + i * 15, 30, 5, 28, w);
                    break;
                case "boat":
                    c.Polygon(new[] { V(4, 30), V(60, 30), V(50, 48), V(14, 48) }, w);
                    c.Line(V(20, 12), V(46, 42), 4, w);
                    break;
                case "lighthouse":
                    c.Polygon(new[] { V(22, 58), V(26, 22), V(38, 22), V(42, 58) }, w);
                    c.Rect(25, 12, 14, 8, w);
                    c.Polygon(new[] { V(23, 12), V(32, 3), V(41, 12) }, w);
                    c.Line(V(8, 10), V(18, 14), 3, w);
                    c.Line(V(56, 10), V(46, 14), 3, w);
                    break;
                case "cabin":
                    c.Polygon(new[] { V(4, 32), V(32, 8), V(60, 32), V(52, 32), V(52, 56), V(38, 56), V(38, 40), V(26, 40), V(26, 56), V(12, 56), V(12, 32) }, w);
                    break;
                // Shaping the land: arrows, a base line, a curve.
                case "raise":
                    c.Polygon(new[] { V(14, 30), V(32, 6), V(50, 30) }, w);
                    c.Line(V(32, 26), V(32, 54), 6, w);
                    c.Rect(8, 56, 48, 5, w);
                    break;
                case "lower":
                    c.Polygon(new[] { V(14, 34), V(32, 58), V(50, 34) }, w);
                    c.Line(V(32, 38), V(32, 10), 6, w);
                    c.Rect(8, 3, 48, 5, w);
                    break;
                case "push":
                    c.Rect(6, 16, 6, 32, w);
                    c.Line(V(14, 32), V(48, 32), 6, w);
                    c.Polygon(new[] { V(40, 16), V(60, 32), V(40, 48) }, w);
                    break;
                case "smooth":
                    c.Curve(V(4, 46), V(32, 12), V(60, 46), 6, w);
                    c.Rect(4, 52, 56, 5, w);
                    break;
                case "flatten":
                    c.Rect(4, 40, 56, 8, w);
                    c.Line(V(16, 8), V(16, 32), 5, w);
                    c.Polygon(new[] { V(8, 28), V(16, 38), V(24, 28) }, w);
                    c.Line(V(48, 8), V(48, 32), 5, w);
                    c.Polygon(new[] { V(40, 28), V(48, 38), V(56, 28) }, w);
                    break;
                case "roughen":
                    c.Stroke(new[] { V(4, 44), V(14, 24), V(22, 46), V(32, 18), V(42, 46), V(50, 24), V(60, 44) }, 5f, w);
                    break;
                // Painting the ground: a dune, tufts, bare stone.
                case "sand":
                    c.Polygon(new[] { V(4, 56), V(12, 46), V(24, 38), V(36, 36), V(48, 40), V(56, 48), V(60, 56) }, w);
                    foreach (Vector2 grain in new[] { V(18, 22), V(30, 14), V(44, 20), V(54, 28), V(34, 26) })
                        c.Ellipse(grain.x, grain.y, 3f, 3f, 0, w);
                    break;
                case "grass":
                    c.Line(V(32, 56), V(18, 22), 5, w);
                    c.Line(V(32, 56), V(32, 12), 5, w);
                    c.Line(V(32, 56), V(46, 22), 5, w);
                    c.Rect(6, 54, 52, 6, w);
                    break;
                case "barerock":
                    // Two cracks cut through the stone: the fill leaves them open.
                    c.Polygon(new[] { V(6, 58), V(10, 34), V(24, 22), V(40, 20), V(56, 34), V(58, 58) },
                        Gaps(3f, (V(28, 20), V(33, 40)), (V(33, 40), V(26, 58)), (V(44, 24), V(42, 44)), (V(42, 44), V(52, 56))));
                    break;
                // Natural: a small leaf over a wavy line.
                case "natural":
                    c.Polygon(new[] { V(40, 10), V(56, 14), V(52, 30), V(36, 28) }, w);
                    c.Stroke(new[] { V(4, 42), V(14, 36), V(24, 42), V(34, 36), V(44, 42), V(54, 36), V(60, 40) }, 5f, w);
                    c.Stroke(new[] { V(4, 54), V(14, 48), V(24, 54), V(34, 48), V(44, 54), V(54, 48), V(60, 52) }, 5f, w);
                    break;
                // Things to place.
                case "rock":
                    c.Polygon(new[] { V(10, 52), V(16, 32), V(30, 22), V(46, 26), V(54, 52) }, w);
                    break;
                case "boulder":
                    c.Ellipse(32, 38, 24, 18, 0, w);
                    c.Rect(4, 52, 56, 6, w);
                    break;
                case "seastack":
                    c.Polygon(new[] { V(20, 58), V(24, 22), V(30, 8), V(38, 14), V(42, 58) }, w);
                    c.Rect(2, 56, 60, 6, w);
                    break;
                case "bush":
                    c.Ellipse(18, 40, 12, 10, 0, w);
                    c.Ellipse(34, 34, 14, 13, 0, w);
                    c.Ellipse(48, 42, 11, 9, 0, w);
                    c.Rect(6, 50, 52, 6, w);
                    break;
                case "plant":
                    c.Line(V(32, 58), V(32, 30), 4.5f, w);
                    c.Polygon(new[] { V(32, 44), V(8, 38), V(20, 20) }, w);
                    c.Polygon(new[] { V(32, 32), V(56, 26), V(44, 8) }, w);
                    break;
                case "shell":
                    // A fan of ribs: solid where the rib is, faint between.
                    var fan = new List<Vector2> { V(32, 58) };
                    for (int k = 0; k <= 16; k++)
                    {
                        float a = Mathf.Lerp(Mathf.PI * .06f, Mathf.PI * .94f, k / 16f);
                        fan.Add(V(32 + Mathf.Cos(a) * 28, 58 - Mathf.Sin(a) * 28));
                    }
                    // The ribs are gaps: narrow open lines fanning out from the hinge.
                    c.Polygon(fan, (x, y) => new Color(1f, 1f, 1f, Mathf.Sin(Mathf.Atan2(58 - y, x - 32) * 9f) < -.75f ? 0f : 1f));
                    break;
                case "driftwood":
                    c.Line(V(6, 46), V(56, 20), 9, w);
                    c.Line(V(34, 33), V(48, 10), 4.5f, w);
                    c.Line(V(22, 40), V(16, 58), 4.5f, w);
                    break;
                default:
                    c.Polygon(new[] { V(8, 42), V(34, 12), V(56, 30), V(32, 56), V(22, 56) }, w);
                    c.Line(V(12, 60), V(56, 60), 4, w);
                    break;
            }
            return Texture(c);
        }
    }
}
