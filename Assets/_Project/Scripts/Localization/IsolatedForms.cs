using TMPro;

namespace PowerCutCrew.Localization
{
    /// <summary>
    /// Lalezar has the initial, medial and final Arabic presentation forms but not the isolated ones (U+FE8D alef, U+FEAD reh...). RTLTMPro writes those for a
    /// letter standing alone, so TMP drew them from the fallback font in another weight, mid-word (Prompt 12). The isolated form is the base letter's own glyph, so
    /// each missing one is mapped to it in the font asset, once per font.
    /// </summary>
    public static class IsolatedForms
    {
        // each isolated presentation form and its letter (a table: Unity's Mono does not normalize these with NFKC)
        public const string Isolated = "\uFE80\uFE81\uFE83\uFE85\uFE87\uFE89\uFE8D\uFE8F\uFE93\uFE95\uFE99\uFE9D\uFEA1\uFEA5\uFEA9\uFEAB\uFEAD\uFEAF\uFEB1\uFEB5\uFEB9\uFEBD\uFEC1\uFEC5\uFEC9\uFECD\uFED1\uFED5\uFED9\uFEDD\uFEE1\uFEE5\uFEE9\uFEED\uFEEF\uFEF1";
        public const string Letters = "\u0621\u0622\u0623\u0624\u0625\u0626\u0627\u0628\u0629\u062A\u062B\u062C\u062D\u062E\u062F\u0630\u0631\u0632\u0633\u0634\u0635\u0636\u0637\u0638\u0639\u063A\u0641\u0642\u0643\u0644\u0645\u0646\u0647\u0648\u0649\u064A";

        /// <summary>
        /// Runs on every Arabic text change (36 lookups): TMP caches a character it found in a fallback font in the source font's lookup (the "العربية" button
        /// draws before the language changes), and a dynamic font can rebuild its tables, so an entry that is not the font's own is replaced each time.
        /// </summary>
        public static void Fill(TMP_FontAsset font)
        {
            if (font == null) { return; }
            for (int i = 0; i < Isolated.Length; i++)
            {
                uint c = Isolated[i];
                if (font.characterLookupTable.TryGetValue(c, out TMP_Character have) && have.textAsset == font) { continue; }
                if (!font.HasCharacter(Letters[i], false, true)) { continue; }
                TMP_Character letter = font.characterLookupTable[Letters[i]];
                if (letter.textAsset != font) { continue; }   // the letter itself is not in this font
                var ch = new TMP_Character(c, font, letter.glyph);
                font.characterTable.RemoveAll(x => x.unicode == c);
                font.characterTable.Add(ch);
                font.characterLookupTable[c] = ch;
            }
        }
    }
}
