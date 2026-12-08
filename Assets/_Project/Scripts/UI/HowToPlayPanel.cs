using System;
using System.Collections.Generic;
using System.Globalization;
using PowerCutCrew.Core;
using PowerCutCrew.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PowerCutCrew.UI
{
    /// <summary>
    /// How to Play (Prompt 15 part 3), from the main menu and the pause menu: seven pages, each a picture with live localized callouts, a title and two or
    /// three lines; Previous / Next, Back (Escape and gamepad East are handled by the menu that opened it). The last page has Replay tutorial. A canvas of its own;
    /// the picture and the text swap sides in Arabic (<see cref="RtlLayout"/>), the callouts stay on what they point at.
    /// </summary>
    public class HowToPlayPanel : MonoBehaviour
    {
        [SerializeField] private HowToPlayPages _pages;
        [SerializeField] private LocalizedRtlText _title;
        [SerializeField] private LocalizedRtlText _body;
        [SerializeField] private LocalizedRtlText _counter;
        [SerializeField] private RawImage _picture;
        [Tooltip("A callout to copy: Dot, Line and Label (a box with a LocalizedRtlText). Kept inactive.")]
        [SerializeField] private RectTransform _calloutTemplate;
        [SerializeField] private Button _previous;
        [SerializeField] private Button _next;
        [SerializeField] private Button _back;
        [SerializeField] private Button _replay;
        [SerializeField] private LocalizedRtlText _replayDone;

        /// <summary>The game's replay (Shift's TutorialController.Replay registers itself here; UI does not reference Shift). Without it only the saved flags are cleared.</summary>
        public static Action ReplayHandler;

        private readonly List<GameObject> _callouts = new List<GameObject>();
        private int _page;

        public event Action Closed;

        public int Page => _page;
        public int PageCount => _pages != null ? _pages.Pages.Length : 0;
        public bool ReplayVisible => _replay != null && _replay.gameObject.activeSelf;
        public int CalloutCount => _callouts.Count;
        public GameObject First => _next != null ? _next.gameObject : null;

        private void Awake()
        {
            if (_previous != null) { _previous.onClick.AddListener(Previous); }
            if (_next != null) { _next.onClick.AddListener(Next); }
            if (_back != null) { _back.onClick.AddListener(Close); }
            if (_replay != null) { _replay.onClick.AddListener(ReplayTutorial); }
        }

        // every label follows a language switch through its own subscription (keys are not set again during a switch: a new subscription made then can draw the old language)
        private void OnEnable() => Show(0);

        public void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void Next() => Show(Mathf.Min(_page + 1, PageCount - 1));

        public void Previous() => Show(Mathf.Max(_page - 1, 0));

        public void ReplayTutorial()
        {
            if (ReplayHandler != null) { ReplayHandler(); }
            else { GameSettings.TutorialSeen = false; GameSettings.TutorialTipsSeen = 0; }
            if (_replayDone != null) { _replayDone.gameObject.SetActive(true); }
            Debug.Log("[UI] how to play: replay tutorial");
        }

        public void Show(int page)
        {
            if (PageCount == 0) { return; }
            _page = Mathf.Clamp(page, 0, PageCount - 1);
            HowToPlayPages.Page p = _pages.Pages[_page];
            _title.SetKey(p.TitleKey);
            _body.SetKey(p.BodyKey);
            _picture.texture = p.Picture;
            int shown = _page + 1, count = PageCount;
            _counter.Format = text => string.Format(CultureInfo.InvariantCulture, text, shown, count);
            _counter.Refresh();
            bool last = _page == PageCount - 1;
            if (_replay != null) { _replay.gameObject.SetActive(last); }
            if (_replayDone != null && !last) { _replayDone.gameObject.SetActive(false); }
            if (_previous != null) { _previous.interactable = _page > 0; }
            if (_next != null) { _next.interactable = !last; }
            if (EventSystem.current != null && (EventSystem.current.currentSelectedGameObject == null || !EventSystem.current.currentSelectedGameObject.activeInHierarchy
                || (last && EventSystem.current.currentSelectedGameObject == _next.gameObject)))
            {
                EventSystem.current.SetSelectedGameObject(last && _replay != null ? _replay.gameObject : First);
            }
            Callouts(p);
        }

        private void Callouts(HowToPlayPages.Page p)
        {
            foreach (GameObject c in _callouts) { Destroy(c); }
            _callouts.Clear();
            if (_calloutTemplate == null || p.Callouts == null) { return; }
            var area = (RectTransform)_picture.transform;
            Vector2 size = area.rect.size;
            foreach (HowToPlayPages.Callout c in p.Callouts)
            {
                RectTransform rt = Instantiate(_calloutTemplate, area);
                rt.gameObject.SetActive(true);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                Vector2 target = Vector2.Scale(c.Target, size), label = Vector2.Scale(c.Label, size);
                var dot = (RectTransform)rt.Find("Dot");
                var line = (RectTransform)rt.Find("Line");
                var box = (RectTransform)rt.Find("Label");
                dot.anchoredPosition = target;
                box.anchoredPosition = label;
                Vector2 d = target - label;
                line.anchoredPosition = (target + label) * 0.5f;
                line.sizeDelta = new Vector2(d.magnitude, line.sizeDelta.y);
                line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                box.GetComponentInChildren<LocalizedRtlText>(true).SetKey(c.Key);
                _callouts.Add(rt.gameObject);
            }
        }
    }
}
