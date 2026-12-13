using System.Collections.Generic;
using System.Text;

namespace FloodResponse.UI
{
    /// <summary>
    /// Minimal Arabic support for TextMeshPro: joins letters into their contextual forms (Unicode Presentation
    /// Forms-B, incl. lam-alef ligatures) and prepares mixed Arabic/English text for right-to-left display.
    /// TextMeshPro itself does not shape Arabic, so without this letters show unconnected or as boxes.
    /// </summary>
    public static class ArabicText
    {
        // base letter -> isolated, final, initial, medial (0 = form does not exist: letter does not join forward)
        static readonly Dictionary<char, int[]> Forms = new Dictionary<char, int[]>
        {
            { 'ء', new[] { 0xFE80, 0, 0, 0 } },
            { 'آ', new[] { 0xFE81, 0xFE82, 0, 0 } }, { 'أ', new[] { 0xFE83, 0xFE84, 0, 0 } },
            { 'ؤ', new[] { 0xFE85, 0xFE86, 0, 0 } }, { 'إ', new[] { 0xFE87, 0xFE88, 0, 0 } },
            { 'ئ', new[] { 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C } }, { 'ا', new[] { 0xFE8D, 0xFE8E, 0, 0 } },
            { 'ب', new[] { 0xFE8F, 0xFE90, 0xFE91, 0xFE92 } }, { 'ة', new[] { 0xFE93, 0xFE94, 0, 0 } },
            { 'ت', new[] { 0xFE95, 0xFE96, 0xFE97, 0xFE98 } }, { 'ث', new[] { 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C } },
            { 'ج', new[] { 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 } }, { 'ح', new[] { 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 } },
            { 'خ', new[] { 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 } }, { 'د', new[] { 0xFEA9, 0xFEAA, 0, 0 } },
            { 'ذ', new[] { 0xFEAB, 0xFEAC, 0, 0 } }, { 'ر', new[] { 0xFEAD, 0xFEAE, 0, 0 } },
            { 'ز', new[] { 0xFEAF, 0xFEB0, 0, 0 } }, { 'س', new[] { 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 } },
            { 'ش', new[] { 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 } }, { 'ص', new[] { 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC } },
            { 'ض', new[] { 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 } }, { 'ط', new[] { 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 } },
            { 'ظ', new[] { 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 } }, { 'ع', new[] { 0xFEC9, 0xFECA, 0xFECB, 0xFECC } },
            { 'غ', new[] { 0xFECD, 0xFECE, 0xFECF, 0xFED0 } }, { 'ف', new[] { 0xFED1, 0xFED2, 0xFED3, 0xFED4 } },
            { 'ق', new[] { 0xFED5, 0xFED6, 0xFED7, 0xFED8 } }, { 'ك', new[] { 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC } },
            { 'ل', new[] { 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 } }, { 'م', new[] { 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 } },
            { 'ن', new[] { 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 } }, { 'ه', new[] { 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC } },
            { 'و', new[] { 0xFEED, 0xFEEE, 0, 0 } }, { 'ى', new[] { 0xFEEF, 0xFEF0, 0, 0 } },
            { 'ي', new[] { 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 } },
            { 'ـ', new[] { 0x0640, 0x0640, 0x0640, 0x0640 } },   // tatweel joins both ways
        };

        // lam + alef ligatures: alef variant -> isolated, final
        static readonly Dictionary<char, int[]> LamAlef = new Dictionary<char, int[]>
        {
            { 'آ', new[] { 0xFEF5, 0xFEF6 } }, { 'أ', new[] { 0xFEF7, 0xFEF8 } },
            { 'إ', new[] { 0xFEF9, 0xFEFA } }, { 'ا', new[] { 0xFEFB, 0xFEFC } },
        };

        public static bool IsArabic(char c) => (c >= '؀' && c <= 'ۿ') || (c >= 'ﭐ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿');
        static bool IsMark(char c) => (c >= 'ً' && c <= 'ٟ') || c == 'ٰ';

        public static bool ContainsArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (IsArabic(c)) return true;
            return false;
        }

        static bool JoinsForward(char c) => Forms.TryGetValue(c, out var f) && f[2] != 0;   // has an initial form
        static bool Joinable(char c) => Forms.ContainsKey(c);

        /// <summary>Replaces Arabic letters by their contextual presentation forms (logical order is kept).</summary>
        public static string Shape(string s)
        {
            var sb = new StringBuilder(s.Length);
            int n = s.Length;
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (!Joinable(c)) { sb.Append(c); continue; }
                int p = i - 1; while (p >= 0 && IsMark(s[p])) p--;
                int q = i + 1; while (q < n && IsMark(s[q])) q++;
                bool prevJoins = p >= 0 && JoinsForward(s[p]);
                // lam-alef ligature
                if (c == 'ل' && q < n && LamAlef.TryGetValue(s[q], out var lig))
                {
                    sb.Append((char)(prevJoins ? lig[1] : lig[0]));
                    for (int k = i + 1; k < q; k++) sb.Append(s[k]);   // keep marks on the lam
                    i = q; continue;
                }
                bool nextJoins = JoinsForward(c) && q < n && Joinable(s[q]);
                var f = Forms[c];
                int form = prevJoins && nextJoins ? 3 : prevJoins ? 1 : nextJoins ? 2 : 0;
                int g = f[form] != 0 ? f[form] : (prevJoins && f[1] != 0 ? f[1] : f[0]);
                sb.Append((char)g);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Prepares text for a TextMeshPro component that renders right-to-left (isRightToLeftText = true):
        /// Arabic is shaped, and every left-to-right run (English words, numbers) is reversed so it reads correctly.
        /// </summary>
        public static string PrepareRtl(string s)
        {
            string shaped = Shape(s);
            var lines = shaped.Split('\n');
            for (int l = 0; l < lines.Length; l++) lines[l] = ReverseLtrRuns(lines[l]);
            return string.Join("\n", lines);
        }

        static bool IsLtr(char c) => char.IsLetterOrDigit(c) && !IsArabic(c);

        static string ReverseLtrRuns(string line)
        {
            var chars = line.ToCharArray();
            int i = 0, n = chars.Length;
            while (i < n)
            {
                if (!IsLtr(chars[i])) { i++; continue; }
                // a run starts at an LTR char and extends over LTR chars plus neutrals between them
                int start = i, end = i;
                int j = i + 1;
                while (j < n && !IsArabic(chars[j]))
                {
                    if (IsLtr(chars[j])) end = j;
                    j++;
                }
                // include brackets / punctuation that directly wrap the run, e.g. "(source: llm)"
                if (start > 0 && !IsArabic(chars[start - 1]) && "([\"'".IndexOf(chars[start - 1]) >= 0) start--;
                if (end + 1 < n && !IsArabic(chars[end + 1]) && ")]\"':.?!,".IndexOf(chars[end + 1]) >= 0) end++;
                System.Array.Reverse(chars, start, end - start + 1);
                i = end + 1;
            }
            return new string(chars);
        }
    }
}
