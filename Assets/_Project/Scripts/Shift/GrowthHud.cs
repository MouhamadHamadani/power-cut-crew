using System.Collections.Generic;
using System.Globalization;
using PowerCutCrew.Buildings;
using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using PowerCutCrew.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// The growing street on screen (Prompt 13 D), from replicated state only: the summary's "Next shift" panel beside the summary card (every building of the next shift with
    /// what it asked for and what it will ask for, a "+4 %" or NEW badge, the total), and the "New building: name (X A)" banner in the first seconds of a shift that opened one.
    /// Built in code from <see cref="UiTheme"/>; the panel swaps sides in Arabic.
    /// </summary>
    public class GrowthHud : MonoBehaviour
    {
        private const int MaxRows = 8;
        private const float PanelWidth = 430f, RowHeight = 72f;   // room for a long name on two lines (the Arabic font's lines are taller)

        private ShiftNet _shift;
        private ShiftHud _hud;
        private Canvas _canvas;
        private RectTransform _panel;
        private LocalizedRtlText _title, _total;
        private readonly LocalizedRtlText[] _rows = new LocalizedRtlText[MaxRows];
        private readonly LocalizedRtlText[] _badges = new LocalizedRtlText[MaxRows];
        private readonly Image[] _badgeFaces = new Image[MaxRows];
        private RectTransform _banner;
        private LocalizedRtlText _bannerText;
        private float _bannerUntil;
        private string _shown;
        private bool? _arabic;

        public bool PanelVisible => _panel != null && _panel.gameObject.activeInHierarchy;
        public bool BannerVisible => _banner != null && _banner.gameObject.activeSelf;

        /// <summary>What the panel shows, as "building:current tenths>next tenths[N]|..." (tests).</summary>
        public string ShownRows => _shown;

        public void Bind(ShiftNet shift, ShiftHud hud)
        {
            _shift = shift;
            _hud = hud;
            Build();
            ShiftNet.StateChanged += OnStateChanged;
            if (shift.State == ShiftState.Running && shift.NewBuildingsMask != 0 && shift.TimeLeft > shift.Duration - ShiftTuning.Instance.NewBuildingBannerSeconds) { ShowBanner(); }
        }

        private void OnDestroy()
        {
            ShiftNet.StateChanged -= OnStateChanged;
            if (_canvas != null) { Destroy(_canvas.gameObject); }
        }

        private void OnStateChanged(ShiftState previous, ShiftState now)
        {
            if (now == ShiftState.Running && _shift != null && _shift.NewBuildingsMask != 0) { ShowBanner(); }
        }

        private static string Name(int building) => LocalizationSettings.StringDatabase.GetLocalizedString("UI", "bld.name." + building);

        private static BuildingNet Building(int index)
        {
            BuildingNet found = null;
            foreach (BuildingNet b in BuildingNet.All) { if (b != null && b.IsSpawned && b.Index == index && (found == null || b.IsServer)) { found = b; } }
            return found;
        }

        /// <summary>The banner names every building that opened this shift, with what it asks for.</summary>
        public void ShowBanner()
        {
            if (_bannerText == null) { return; }
            int mask = _shift.NewBuildingsMask;
            _bannerText.Format = text =>
            {
                var lines = new List<string>();
                for (int i = 0; i < 8; i++)
                {
                    if ((mask & (1 << i)) == 0) { continue; }
                    BuildingNet b = Building(i);
                    float amps = b != null ? b.ShownAmps : 0f;
                    lines.Add(string.Format(CultureInfo.InvariantCulture, text, Name(i), BuildingSchedule.FormatAmps(amps)));
                }
                return string.Join("\n", lines);
            };
            _bannerText.Refresh();
            _bannerUntil = Time.time + ShiftTuning.Instance.NewBuildingBannerSeconds;
            Debug.Log($"[UI] new building banner (mask {mask})");
        }

        private void Build()
        {
            UiTheme theme = UiTheme.Instance;
            _canvas = HudKit.MakeCanvas("GrowthCanvas", 21);   // above the shift HUD (20)
            _canvas.transform.SetParent(transform, false);

            _panel = HudKit.MakeRect(_canvas.transform, "NextShift", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelWidth, 200f));
            Image face = _panel.gameObject.AddComponent<Image>();
            face.sprite = theme.Round;
            face.type = Image.Type.Sliced;
            face.color = theme.Scrim;
            face.raycastTarget = false;
            Image border = HudKit.MakeImage(_panel, "Border", theme.RoundBorder, theme.Lamp, Vector2.zero);
            var brt = (RectTransform)border.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.sizeDelta = Vector2.zero;
            _title = HudKit.MakeText(_panel, "Title", "shift.next.title", 40f, theme.Lamp, TextAlignmentOptions.Center, new Vector2(PanelWidth - 30f, 56f));
            for (int i = 0; i < MaxRows; i++)
            {
                _rows[i] = HudKit.MakeText(_panel, "Row" + i, "shift.next.row", 22f, theme.Cream, TextAlignmentOptions.MidlineLeft, new Vector2(PanelWidth - 130f, RowHeight));
                _badgeFaces[i] = HudKit.MakeImage(_panel, "Badge" + i, theme.Round, theme.Lamp, new Vector2(88f, 36f));
                _badges[i] = HudKit.MakeText(_badgeFaces[i].transform, "Text", "bld.growth_chip", 24f, theme.Night, TextAlignmentOptions.Center, new Vector2(88f, 36f));
            }
            _total = HudKit.MakeText(_panel, "Total", "shift.next.total", 32f, theme.Lamp, TextAlignmentOptions.Center, new Vector2(PanelWidth - 30f, 50f));
            _panel.gameObject.SetActive(false);

            _banner = HudKit.MakeRect(_canvas.transform, "NewBuilding", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(900f, 90f));   // below the event banner: both can show at once
            Image bannerFace = _banner.gameObject.AddComponent<Image>();
            bannerFace.sprite = theme.Round;
            bannerFace.type = Image.Type.Sliced;
            bannerFace.color = theme.Lamp;
            bannerFace.raycastTarget = false;
            _bannerText = HudKit.MakeText(_banner, "Text", "shift.newbuilding", 38f, theme.Night, TextAlignmentOptions.Center, new Vector2(860f, 84f));
            _banner.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_shift == null || !_shift.IsSpawned || _canvas == null) { return; }
            bool banner = _shift.State == ShiftState.Running && Time.time < _bannerUntil;
            if (_banner.gameObject.activeSelf != banner) { _banner.gameObject.SetActive(banner); }

            bool panel = _shift.State == ShiftState.Summary && _hud != null && _hud.SummaryCardVisible && _shift.NextShift != null && _shift.NextShift.Count > 0;
            if (_panel.gameObject.activeSelf != panel) { _panel.gameObject.SetActive(panel); if (panel) { _shown = null; } }
            if (!panel) { return; }
            bool arabic = LocalizationSettings.SelectedLocale != null && LocalizationSettings.SelectedLocale.Identifier.Code == "ar";
            if (arabic != _arabic) { _arabic = arabic; _shown = null; }
            Fill(arabic);
        }

        private void Fill(bool arabic)
        {
            var list = _shift.NextShift;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count; i++) { NextShiftRow r = list[i]; sb.Append(r.Building).Append(':').Append(r.CurrentTenths).Append('>').Append(r.NextTenths).Append(r.IsNew ? "N" : "").Append('|'); }
            string key = sb.ToString();
            if (key == _shown) { return; }
            _shown = key;

            int count = Mathf.Min(list.Count, MaxRows);
            float height = 70f + count * RowHeight + 66f;
            _panel.sizeDelta = new Vector2(PanelWidth, height);
            // beside the summary card (1000 wide in the middle): on the right in English, on the left in Arabic
            float x = (500f + 24f + PanelWidth * 0.5f) * (arabic ? -1f : 1f);
            _panel.anchoredPosition = new Vector2(x, 0f);
            float top = height * 0.5f;
            int nextShift = Mathf.Min(_shift.RunLength, _shift.RunShift + 1);
            int runLength = _shift.RunLength;
            Place(_title.transform, 0f, top - 40f);
            _title.Format = text => string.Format(CultureInfo.InvariantCulture, text, nextShift, runLength);
            _title.Refresh();
            float total = 0f;
            int percent = Mathf.RoundToInt(ShiftTuning.Instance.RunDemandPerShift * 100f);
            float rowX = arabic ? 50f : -50f, badgeX = (PanelWidth * 0.5f - 60f) * (arabic ? -1f : 1f);
            for (int i = 0; i < MaxRows; i++)
            {
                bool on = i < count;
                _rows[i].gameObject.SetActive(on);
                _badgeFaces[i].gameObject.SetActive(false);
                if (!on) { continue; }
                NextShiftRow r = list[i];
                total += r.NextAmps;
                float y = top - 70f - RowHeight * (i + 0.5f);
                Place(_rows[i].transform, rowX, y);
                ((TMP_Text)_rows[i].GetComponent<TMP_Text>()).alignment = arabic ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
                string current = BuildingSchedule.FormatAmps(r.CurrentAmps), next = BuildingSchedule.FormatAmps(r.NextAmps);
                int building = r.Building;
                string rowKey = r.IsNew ? "shift.next.row_new" : "shift.next.row";
                _rows[i].SetKey(rowKey);
                // the template is read now, in the selected language: the label's own async update can arrive with the old one right after a switch
                string template = LocalizationSettings.StringDatabase.GetLocalizedString("UI", rowKey);
                _rows[i].Format = _ => string.Format(CultureInfo.InvariantCulture, template, Name(building), current, next);
                _rows[i].Refresh();
                if (r.IsNew || r.Grows)
                {
                    _badgeFaces[i].gameObject.SetActive(true);
                    _badgeFaces[i].color = r.IsNew ? UiTheme.Instance.Spark : UiTheme.Instance.Lamp;
                    Place(_badgeFaces[i].transform, badgeX, y);
                    _badges[i].SetKey(r.IsNew ? "shift.next.badge_new" : "bld.growth_chip");
                    _badges[i].Format = text => string.Format(CultureInfo.InvariantCulture, text, percent);
                    _badges[i].Refresh();
                }
            }
            float sum = total;
            Place(_total.transform, 0f, -top + 40f);
            _total.Format = text => string.Format(CultureInfo.InvariantCulture, text, BuildingSchedule.FormatAmps(sum));
            _total.Refresh();
        }

        private static void Place(Transform t, float x, float y) => ((RectTransform)t).anchoredPosition = new Vector2(x, y);
    }
}
