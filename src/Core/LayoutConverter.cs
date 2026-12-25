using System;
using System.Collections.Generic;
using System.Text;

namespace KeyFlip
{
    public enum FlipDirection { Auto, ToArabic, ToEnglish }

    /// <summary>Maps physical keys on US English and Windows Arabic (101).</summary>
    public static class LayoutConverter
    {
        // A single Arabic key may produce two Unicode characters.
        private static readonly Dictionary<char, string> Plain = new Dictionary<char, string>();
        private static readonly Dictionary<char, string> Shift = new Dictionary<char, string>();
        private static readonly Dictionary<char, char> Reverse = new Dictionary<char, char>();
        private static readonly Dictionary<char, char> ReverseShift = new Dictionary<char, char>();
        private static readonly Dictionary<char, char> LamAlef = new Dictionary<char, char>();

        static LayoutConverter()
        {
            AddRow("`qwertyuiop[]", "ذ ض ص ث ق ف غ ع ه خ ح ج د", false);
            AddRow("asdfghjkl;'", "ش س ي ب ل ا ت ن م ك ط", false);
            AddRow("zxcvbnm,./", "ئ ء ؤ ر لا ى ة و ز ظ", false);

            AddRow("~QWERTYUIOP{}", "\u0651 \u064E \u064B \u064F \u064C لإ إ ‘ ÷ × ؛ < >", true);
            AddRow("ASDFGHJKL", "\u0650 \u064D ] [ لأ أ ـ ، /", true);
            AddRow("ZXCVBNM<>?", "~ \u0652 } { لآ آ ’ , . ؟", true);
            AddRow("()", ") (", true);
        }

        private static void AddRow(string keys, string values, bool shifted)
        {
            var forward = shifted ? Shift : Plain;
            var backward = shifted ? ReverseShift : Reverse;
            string[] row = values.Split(' ');
            for (int i = 0; i < keys.Length; ++i)
            {
                forward.Add(keys[i], row[i]);
                if (row[i].Length == 1)
                    backward.Add(row[i][0], keys[i]);
                else
                    LamAlef.Add(row[i][1], keys[i]);
            }
        }

        /// <summary>Returns Auto for a tie or an input without letters.</summary>
        public static FlipDirection Detect(string text)
        {
            int balance = 0;
            if (text != null)
            {
                foreach (char c in text)
                {
                    if (IsEnglish(c)) ++balance;
                    else if (IsArabic(c)) --balance;
                }
            }
            if (balance > 0) return FlipDirection.ToArabic;
            if (balance < 0) return FlipDirection.ToEnglish;
            return FlipDirection.Auto;
        }

        public static string Convert(string text, FlipDirection direction = FlipDirection.Auto, bool shifted = false)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (direction == FlipDirection.Auto) direction = Detect(text);
            if (direction == FlipDirection.Auto) return text;
            if (direction != FlipDirection.ToEnglish && direction != FlipDirection.ToArabic)
                throw new ArgumentOutOfRangeException("direction");

            var output = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; ++i)
            {
                char c = text[i];
                // Don't turn decimal separators, dates or thousands separators into letters.
                if ((c == '.' || c == ',' || c == '/') && i > 0 && i + 1 < text.Length &&
                    char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]))
                {
                    output.Append(c);
                    continue;
                }

                if (direction == FlipDirection.ToArabic)
                {
                    if (!shifted && c >= 'A' && c <= 'Z') c = char.ToLowerInvariant(c);
                    string mapped;
                    if (Plain.TryGetValue(c, out mapped) || (shifted && Shift.TryGetValue(c, out mapped)))
                        output.Append(mapped);
                    else
                        output.Append(c);
                    continue;
                }

                char key;
                // "لا" can come from 'b' or 'g' then 'h'. Prefer the single physical key.
                if (c == 'ل' && i + 1 < text.Length && LamAlef.TryGetValue(text[i + 1], out key) &&
                    (shifted || key == 'b'))
                {
                    output.Append(key);
                    ++i;
                }
                else if (c >= '\uFEF5' && c <= '\uFEFC' && (shifted || c >= '\uFEFB'))
                    output.Append("BGTb"[(c - '\uFEF5') / 2]);
                else if (Reverse.TryGetValue(c, out key) || (shifted && ReverseShift.TryGetValue(c, out key)))
                    output.Append(key);
                else if (c == '؟') output.Append('?');
                else if (c == '،') output.Append(',');
                else if (c == '؛') output.Append(';');
                else output.Append(c);
            }
            return output.ToString();
        }

        private static bool IsEnglish(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        private static bool IsArabic(char c)
        {
            return (c >= '\u0621' && c <= '\u064A') || (c >= '\uFEF5' && c <= '\uFEFC');
        }
    }
}
