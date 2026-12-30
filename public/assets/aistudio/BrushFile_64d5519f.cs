using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wildbrush.World
{
    /// <summary>
    /// A recipe as a small text file (JSON). Reading checks everything and says what is wrong; a
    /// recipe with any mistake is not used at all.
    /// </summary>
    public static class BrushFile
    {
        public const int Format = 1;
        public const int LongestText = 8192;
        private const int MostGrowths = 8, LongestId = 32, LongestName = 40, HighestStep = 20;
        private const float Loudest = .5f, Widest = 30f, HighestLand = 60f, Steepest = 10f, FarthestWater = 30f, FarthestCabin = 60f;

        private static readonly string[] Icons = { "tree", "flower", "stones" };
        private static readonly string[] Heads = { "version", "id", "name", "maker", "icon", "ground", "note", "woods", "attracts", "grows" };

        private static readonly string[] Fields =
            { "kind", "looks", "spacing", "density", "clump", "gold", "taller", "size", "big", "height", "slope", "water", "cabin" };

        /// <summary>Null if there is anything wrong; every mistake found is added to the list.</summary>
        public static BrushRecipe Read(string text, List<string> mistakes)
        {
            int before = mistakes.Count;
            if (text == null || text.Length > LongestText)
            {
                mistakes.Add($"the file is longer than {LongestText} letters");
                return null;
            }
            object json;
            try
            {
                json = Json.Read(text);
            }
            catch (FormatException e)
            {
                mistakes.Add(e.Message);
                return null;
            }
            if (!(json is Dictionary<string, object> top))
            {
                mistakes.Add("the file must be one object, in { }");
                return null;
            }
            var check = new Check(mistakes);
            check.Only(top, "", Heads);
            if (check.Number(top, "", "version", Format, Format, Format) != Format) return null;

            var recipe = new BrushRecipe
            {
                Id = check.Text(top, "", "id", 1, LongestId, null),
                Name = check.Text(top, "", "name", 1, LongestName, null),
                Maker = check.Text(top, "", "maker", 0, LongestName, ""),
                Icon = check.Word(top, "", "icon", Icons),
                Woods = check.Flag(top, "", "woods")
            };
            if (recipe.Id != null && !IsId(recipe.Id))
                mistakes.Add($"id: \"{recipe.Id}\" may only have small letters, digits and -");

            Dictionary<string, object> ground = check.Object(top, "", "ground");
            if (ground != null)
            {
                check.Only(ground, "ground.", "look", "cover");
                recipe.Ground = check.Choice<GroundLook>(ground, "ground.", "look");
                recipe.Cover = check.Number(ground, "ground.", "cover", 0f, 1f, 1f);
            }
            Dictionary<string, object> note = check.Object(top, "", "note");
            if (note != null)
            {
                check.Only(note, "note.", "voice", "step", "volume");
                recipe.Voice = check.Choice<NoteVoice>(note, "note.", "voice");
                recipe.Step = check.Whole(note, "note.", "step", 0, HighestStep);
                recipe.Volume = check.Number(note, "note.", "volume", 0f, Loudest, null);
            }
            if (top.TryGetValue("attracts", out object attracts))
                foreach (object animal in check.List(attracts, "attracts", 0, 16))
                {
                    if (animal is string word && TryName(word, out Draws draws) && draws != Draws.None) recipe.Attracts |= draws;
                    else mistakes.Add($"attracts: \"{animal}\" is not an animal; use one of {Names<Draws>(1)}");
                }

            var grows = new List<Growth>();
            if (!top.TryGetValue("grows", out object list)) mistakes.Add("grows: is missing");
            else
                foreach (object item in check.List(list, "grows", 0, MostGrowths))
                {
                    string at = $"grows[{grows.Count}].";
                    if (item is Dictionary<string, object> one) grows.Add(ReadGrowth(one, at, check));
                    else mistakes.Add($"grows[{grows.Count}]: must be an object, in {{ }}");
                }
            recipe.Grows = grows.ToArray();
            return mistakes.Count == before ? recipe : null;
        }

        private static Growth ReadGrowth(Dictionary<string, object> from, string at, Check check)
        {
            check.Only(from, at, Fields);
            var kind = check.Choice<GrowKind>(from, at, "kind");
            KindRules rules = KindRules.Of(kind);
            var g = new Growth(kind, 0f);
            bool grass = kind == GrowKind.Grass;
            g.Density = check.Number(from, at, "density", grass ? -1f : 0f, 1f, null);
            if (grass)
            {
                foreach (string field in new[] { "looks", "spacing", "clump", "gold", "size", "big", "height", "slope", "water", "cabin" })
                    if (from.ContainsKey(field))
                        check.Mistakes.Add($"{at}{field}: grass grows everywhere, it only has density and taller");
                g.Taller = check.Number(from, at, "taller", 0f, 1f, 0f);
                return g;
            }
            if (from.ContainsKey("taller")) check.Mistakes.Add($"{at}taller: only grass has it");
            if (from.ContainsKey("gold") && kind != GrowKind.Bush) check.Mistakes.Add($"{at}gold: only bushes have it");
            if (from.ContainsKey("big") && kind != GrowKind.Rock) check.Mistakes.Add($"{at}big: only rocks have it");
            g.Gold = check.Number(from, at, "gold", 0f, 1f, 0f);
            g.Clump = check.Number(from, at, "clump", 0f, 1f, 0f);
            g.Spacing = check.Number(from, at, "spacing", rules.LeastSpacing, Widest, rules.Spacing);
            if (from.TryGetValue("looks", out object looks))
            {
                var chosen = new List<int>();
                foreach (object look in check.List(looks, at + "looks", 1, rules.Looks))
                    if (look is double n && n == Math.Floor(n) && n >= 0 && n < rules.Looks && !chosen.Contains((int)n)) chosen.Add((int)n);
                    else check.Mistakes.Add($"{at}looks: {look} is not one of 0 to {rules.Looks - 1}, each once");
                g.Looks = chosen.ToArray();
            }
            check.Span(from, at, "size", rules.SmallestSize, rules.LargestSize, ref g.SizeMin, ref g.SizeMax);
            check.Span(from, at, "big", rules.SmallestSize, rules.LargestSize, ref g.BigMin, ref g.BigMax);
            check.Span(from, at, "height", rules.AboveWater, HighestLand, ref g.HeightMin, ref g.HeightMax);
            check.Span(from, at, "slope", 0f, Steepest, ref g.SlopeMin, ref g.SlopeMax);
            check.Span(from, at, "water", 0f, FarthestWater, ref g.WaterMin, ref g.WaterMax);
            check.Span(from, at, "cabin", rules.FromCabin, FarthestCabin, ref g.CabinMin, ref g.CabinMax);
            return g;
        }

        private static bool IsId(string id)
        {
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-'))
                    return false;
            return true;
        }

        private static bool TryName<T>(string word, out T value) where T : struct
        {
            foreach (T v in (T[])Enum.GetValues(typeof(T)))
                if (v.ToString().ToLowerInvariant() == word)
                {
                    value = v;
                    return true;
                }
            value = default;
            return false;
        }

        private static string Names<T>(int skip = 0) =>
            string.Join(", ", Enum.GetNames(typeof(T)), skip, Enum.GetNames(typeof(T)).Length - skip).ToLowerInvariant();

        public static string Write(BrushRecipe r)
        {
            var to = new StringBuilder();
            to.Append("{\"version\":").Append(Format);
            to.Append(",\"id\":").Append(Quote(r.Id)).Append(",\"name\":").Append(Quote(r.Name));
            to.Append(",\"maker\":").Append(Quote(r.Maker)).Append(",\"icon\":").Append(Quote(r.Icon));
            to.Append(",\"ground\":{\"look\":").Append(Quote(r.Ground.ToString().ToLowerInvariant()));
            to.Append(",\"cover\":").Append(Number(r.Cover)).Append('}');
            to.Append(",\"note\":{\"voice\":").Append(Quote(r.Voice.ToString().ToLowerInvariant()));
            to.Append(",\"step\":").Append(r.Step).Append(",\"volume\":").Append(Number(r.Volume)).Append('}');
            if (r.Woods) to.Append(",\"woods\":true");
            var animals = new List<string>();
            foreach (Draws d in (Draws[])Enum.GetValues(typeof(Draws)))
                if (d != Draws.None && (r.Attracts & d) != 0)
                    animals.Add(Quote(d.ToString().ToLowerInvariant()));
            to.Append(",\"attracts\":[").Append(string.Join(",", animals)).Append(']');
            to.Append(",\"grows\":[");
            for (int i = 0; i < r.Grows.Length; i++)
            {
                if (i > 0) to.Append(',');
                WriteGrowth(to, r.Grows[i]);
            }
            return to.Append("]}").ToString();
        }

        /// <summary>Only what differs from the kind's own ways.</summary>
        private static void WriteGrowth(StringBuilder to, Growth g)
        {
            var usual = new Growth(g.Kind, g.Density);
            to.Append("{\"kind\":").Append(Quote(g.Kind.ToString().ToLowerInvariant()));
            to.Append(",\"density\":").Append(Number(g.Density));
            void One(string name, float value, float plain)
            {
                if (value != plain) to.Append(",\"").Append(name).Append("\":").Append(Number(value));
            }
            void Two(string name, float min, float max, float plainMin, float plainMax)
            {
                if (min != plainMin || max != plainMax)
                    to.Append(",\"").Append(name).Append("\":[").Append(Number(min)).Append(',').Append(Number(max)).Append(']');
            }
            One("taller", g.Taller, 0f);
            if (g.Kind != GrowKind.Grass)
            {
                One("clump", g.Clump, 0f);
                One("gold", g.Gold, 0f);
                One("spacing", g.Spacing, usual.Spacing);
                if (string.Join(",", g.Looks) != string.Join(",", usual.Looks))
                    to.Append(",\"looks\":[").Append(string.Join(",", g.Looks)).Append(']');
                Two("size", g.SizeMin, g.SizeMax, usual.SizeMin, usual.SizeMax);
                Two("big", g.BigMin, g.BigMax, usual.BigMin, usual.BigMax);
                Two("height", g.HeightMin, g.HeightMax, usual.HeightMin, usual.HeightMax);
                Two("slope", g.SlopeMin, g.SlopeMax, usual.SlopeMin, usual.SlopeMax);
                Two("water", g.WaterMin, g.WaterMax, usual.WaterMin, usual.WaterMax);
                Two("cabin", g.CabinMin, g.CabinMax, usual.CabinMin, usual.CabinMax);
            }
            to.Append('}');
        }

        /// <summary>A side without a limit is written as null.</summary>
        private static string Number(float v) => v == Growth.Never ? "null" : v.ToString("R", CultureInfo.InvariantCulture);

        private static string Quote(string text)
        {
            var to = new StringBuilder("\"");
            foreach (char c in text ?? "")
                if (c == '"' || c == '\\') to.Append('\\').Append(c);
                else if (c < ' ') to.Append("\\u").Append(((int)c).ToString("x4"));
                else to.Append(c);
            return to.Append('"').ToString();
        }

        /// <summary>Reads single fields and notes what is wrong with them.</summary>
        private sealed class Check
        {
            public readonly List<string> Mistakes;

            public Check(List<string> mistakes) => Mistakes = mistakes;

            public void Only(Dictionary<string, object> from, string at, params string[] known)
            {
                foreach (string key in from.Keys)
                    if (Array.IndexOf(known, key) < 0)
                        Mistakes.Add($"{at}{key}: is not a field; the fields here are {string.Join(", ", known)}");
            }

            public float Number(Dictionary<string, object> from, string at, string name, float least, float most, float? otherwise)
            {
                if (!from.TryGetValue(name, out object value))
                {
                    if (!otherwise.HasValue) Mistakes.Add($"{at}{name}: is missing");
                    return otherwise ?? least;
                }
                return Within(value, at + name, least, most);
            }

            private float Within(object value, string at, float least, float most)
            {
                if (!(value is double n)) Mistakes.Add($"{at}: must be a number");
                else if ((float)n < least) Mistakes.Add($"{at}: {Say(n)} is too small, the least is {Say(least)}");
                else if ((float)n > most) Mistakes.Add($"{at}: {Say(n)} is too large, the most is {Say(most)}");
                else return (float)n;
                return least;
            }

            private static string Say(double n) => ((float)n).ToString(CultureInfo.InvariantCulture);

            /// <summary>[least, most]; null leaves that side as it is.</summary>
            public void Span(Dictionary<string, object> from, string at, string name, float least, float most, ref float min, ref float max)
            {
                if (!from.TryGetValue(name, out object value)) return;
                if (!(value is List<object> pair) || pair.Count != 2)
                {
                    Mistakes.Add($"{at}{name}: must be two numbers, [least, most]");
                    return;
                }
                if (pair[0] != null) min = Within(pair[0], at + name, least, most);
                if (pair[1] != null) max = Within(pair[1], at + name, least, most);
                if (min > max) Mistakes.Add($"{at}{name}: the least, {Say(min)}, is above the most, {Say(max)}");
            }

            public int Whole(Dictionary<string, object> from, string at, string name, int least, int most)
            {
                float n = Number(from, at, name, least, most, null);
                if (n != Math.Floor(n)) Mistakes.Add($"{at}{name}: must be a whole number");
                return (int)n;
            }

            public string Text(Dictionary<string, object> from, string at, string name, int least, int most, string otherwise)
            {
                if (!from.TryGetValue(name, out object value))
                {
                    if (otherwise == null) Mistakes.Add($"{at}{name}: is missing");
                    return otherwise;
                }
                if (value is string s && s.Length >= least && s.Length <= most) return s;
                Mistakes.Add($"{at}{name}: must be a text of {least} to {most} letters");
                return otherwise;
            }

            public string Word(Dictionary<string, object> from, string at, string name, string[] known)
            {
                if (from.TryGetValue(name, out object value) && value is string s && Array.IndexOf(known, s) >= 0) return s;
                Mistakes.Add($"{at}{name}: must be one of {string.Join(", ", known)}");
                return null;
            }

            public T Choice<T>(Dictionary<string, object> from, string at, string name) where T : struct
            {
                if (from.TryGetValue(name, out object value) && value is string s && TryName(s, out T chosen)) return chosen;
                Mistakes.Add($"{at}{name}: must be one of {Names<T>()}");
                return default;
            }

            public bool Flag(Dictionary<string, object> from, string at, string name)
            {
                if (!from.TryGetValue(name, out object value)) return false;
                if (value is bool b) return b;
                Mistakes.Add($"{at}{name}: must be true or false");
                return false;
            }

            public Dictionary<string, object> Object(Dictionary<string, object> from, string at, string name)
            {
                if (from.TryGetValue(name, out object value) && value is Dictionary<string, object> o) return o;
                Mistakes.Add($"{at}{name}: must be an object, in {{ }}");
                return null;
            }

            public List<object> List(object value, string at, int least, int most)
            {
                if (value is List<object> list && list.Count >= least && list.Count <= most) return list;
                Mistakes.Add($"{at}: must be a list of {least} to {most}, in [ ]");
                return new List<object>();
            }
        }
    }
}
