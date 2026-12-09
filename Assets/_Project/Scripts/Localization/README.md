# PowerCutCrew.Localization

Language switching and the right-to-left helpers. References only `Core`; `UI`, `Shift`, `Net`, `Generator`, `Cables`, `Buildings`, `Breakdowns`, `Editor` and the tests reference it.

- `LocalizedRtlText`: binds a TMP label to a string of the `UI` table; in Arabic it switches to the Arabic font, shapes the text with RTLTMPro (`Farsi` off, Arabic-Indic digits) and turns the font features off (`ApplyDirection`: RTLTMPro hands TMP reversed text, so kerning pairs hit the wrong letters; in Lalezar ر vanished under the next letter in the player). English keeps kerning.
- `ArabicNumbers.ForRtl`: writes a decimal, a clock time or a percentage so that RTLTMPro's reversal shows it the right way.
- `RtlBinding`: key bindings in Arabic strings (the slash-separated parts are written in reverse so they read as intended).
- `IsolatedForms`: Lalezar lacks the isolated Arabic presentation forms; they are mapped to the letters' own glyphs (also over a fallback entry TMP cached), so a word never mixes Lalezar with the Noto fallback.
