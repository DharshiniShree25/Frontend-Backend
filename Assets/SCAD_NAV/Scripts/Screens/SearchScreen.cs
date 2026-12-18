using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 05 — Destination search: live search by room name, room number or department,
    /// category filters, recent searches, result cards, empty state and a clear button.
    /// </summary>
    public class SearchScreen : ScreenBase
    {
        public class Args
        {
            public string category;
            public string query;
        }

        public override ScreenId Id { get { return ScreenId.Search; } }

        TMP_InputField _input;
        Button _clear;
        RectTransform _chipRow;
        RectTransform _results;
        ScrollRect _scroll;
        string _category;
        Coroutine _debounce;

        protected override void Build()
        {
            // Header: back + search field
            var header = UIFactory.Rect(Content, "Header").TopBar(Metrics.HeaderHeight);
            header.HStack(20f, UIFactory.Pad(Metrics.Margin - 16f, Metrics.Margin, 24f, 8f));
            UIFactory.IconButton(header, "arrow_back", () => AppManager.Screens.Back(), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            BuildInput(header);

            // Category chips (horizontal scroll)
            var chipScrollRt = UIFactory.Rect(Content, "ChipScroll").TopBar(124f, Metrics.HeaderHeight + 4f);
            var chipScroll = chipScrollRt.gameObject.AddComponent<ScrollRect>();
            chipScroll.horizontal = true;
            chipScroll.vertical = false;
            chipScroll.movementType = ScrollRect.MovementType.Elastic;
            var vp = UIFactory.Rect(chipScrollRt, "Viewport").Fill();
            vp.gameObject.AddComponent<RectMask2D>();
            var vpHit = vp.gameObject.AddComponent<Image>();
            vpHit.color = new Color(0, 0, 0, 0);
            _chipRow = UIFactory.Rect(vp, "Chips");
            _chipRow.anchorMin = new Vector2(0, 0);
            _chipRow.anchorMax = new Vector2(0, 1);
            _chipRow.pivot = new Vector2(0, 0.5f);
            _chipRow.offsetMin = Vector2.zero;
            _chipRow.offsetMax = Vector2.zero;
            var h = _chipRow.HStack(20f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 14f, 14f), TextAnchor.MiddleLeft);
            h.childControlHeight = true;
            var fit = _chipRow.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            chipScroll.viewport = vp;
            chipScroll.content = _chipRow;

            // Results
            var body = UIFactory.Rect(Content, "Body").Fill(0, Metrics.HeaderHeight + 136f, 0, 0);
            _scroll = UIFactory.ScrollList(body, out _results, 24f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        void BuildInput(RectTransform header)
        {
            var bg = UIFactory.RoundRect(header, "SearchField", ColorRole.InputField, 56f);
            bg.raycastTarget = true;
            bg.Layout(112f, -1, 1);
            UIFactory.Outline(bg.transform, ColorRole.Primary, 56f, 3f, 0.55f);

            var icon = UIFactory.Icon(bg.transform, "search", 56f, ColorRole.TextSecondary);
            icon.IgnoreLayout();
            icon.rectTransform.Anchor(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40f, 0), new Vector2(56f, 56f));

            var go = new GameObject("Input", typeof(RectTransform));
            go.SetActive(false);
            go.layer = 5;
            go.transform.SetParent(bg.transform, false);
            var inputRt = ((RectTransform)go.transform).Fill(116f, 0, 110f, 0);

            var area = UIFactory.Rect(inputRt, "TextArea").Fill(0, 10f, 0, 10f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = UIFactory.Text(area, "Ask Hopper for a room, lab or subject", TextSize.BodySmall, FontWeight.Regular,
                ColorRole.TextMuted, TextAlignmentOptions.MidlineLeft, "Placeholder");
            placeholder.rectTransform.Fill();
            placeholder.SingleLine();
            var text = UIFactory.Text(area, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary,
                TextAlignmentOptions.MidlineLeft, "Text");
            text.rectTransform.Fill();
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;

            _input = go.AddComponent<TMP_InputField>();
            _input.textViewport = area;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.fontAsset = Fonts.Get(FontWeight.Regular);
            _input.pointSize = TextSize.BodySmall;
            _input.lineType = TMP_InputField.LineType.SingleLine;
            _input.contentType = TMP_InputField.ContentType.Standard;
            _input.customCaretColor = true;
            _input.caretColor = ThemeManager.Color(ColorRole.Primary);
            _input.caretWidth = 4;
            _input.selectionColor = ThemeManager.Color(ColorRole.Primary) * new Color(1, 1, 1, 0.35f);
            _input.shouldHideMobileInput = true;
            _input.onFocusSelectAll = false;
            _input.characterLimit = 60;
            go.SetActive(true);

            _input.onValueChanged.AddListener(_ => ScheduleSearch());
            _input.onSubmit.AddListener(q => AppManager.Search.AddRecent(q));

            _clear = UIFactory.IconButton(bg.transform, "cancel", () =>
            {
                _input.text = "";
                _input.ActivateInputField();
            }, ColorRole.Transparent, ColorRole.TextSecondary, 96f);
            _clear.IgnoreLayout();
            ((RectTransform)_clear.transform).Anchor(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16f, 0), new Vector2(96f, 96f));
        }

        public override void OnShow(object args)
        {
            var a = args as Args;
            _category = a != null ? a.category : null;
            _input.SetTextWithoutNotify(a != null && a.query != null ? a.query : "");
            _input.caretColor = ThemeManager.Color(ColorRole.Primary);
            BuildChips();
            Render();
            if (a == null || string.IsNullOrEmpty(a.category))
                Tween.Delay(0.32f, () => { if (this != null && isActiveAndEnabled) _input.ActivateInputField(); });
        }

        public override void OnHide()
        {
            if (_input != null) _input.DeactivateInputField();
        }

        void BuildChips()
        {
            UIFactory.Clear(_chipRow);
            AddChip("All", null, null);
            foreach (var c in AppManager.Destinations.Categories) AddChip(c.name, c.id, c.icon);
        }

        void AddChip(string label, string categoryId, string icon)
        {
            bool selected = categoryId == _category;
            UIFactory.Chip(_chipRow, label, selected, () =>
            {
                _category = categoryId;
                BuildChips();
                Render();
            }, icon);
        }

        void ScheduleSearch()
        {
            if (_debounce != null) Tween.Stop(_debounce);
            _debounce = Tween.Delay(0.12f, () => { _debounce = null; if (this != null && isActiveAndEnabled) Render(); });
            _clear.gameObject.SetActive(!string.IsNullOrEmpty(_input.text));
        }

        void Render()
        {
            string query = _input.text != null ? _input.text.Trim() : "";
            _clear.gameObject.SetActive(query.Length > 0);
            UIFactory.Clear(_results);

            // Recent searches (only when idle)
            if (query.Length == 0 && _category == null && AppManager.Search.Recent.Count > 0)
            {
                UIFactory.SectionHeader(_results, "Recent searches", "Clear", () =>
                {
                    AppManager.Search.ClearRecent();
                    Render();
                });
                foreach (var r in AppManager.Search.Recent)
                {
                    var q = r;
                    var row = UIFactory.Image(_results, "Recent", ColorRole.Transparent);
                    row.Layout(104f);
                    var rr = row.rectTransform;
                    rr.HStack(28f, UIFactory.Pad(12f, 12f, 0, 0));
                    UIFactory.Icon(rr, "history", 52f, ColorRole.TextSecondary);
                    UIFactory.Text(rr, q, TextSize.Body, FontWeight.Regular).SingleLine().Layout(-1, -1, 1);
                    UIFactory.Icon(rr, "north", 44f, ColorRole.TextMuted).transform.localRotation = Quaternion.Euler(0, 0, 45f);
                    UIFactory.MakeClickable(row, () => { _input.text = q; }, 0.98f);
                }
                UIFactory.Spacer(_results, 12f);
            }

            var hits = AppManager.Search.Search(query, _category);
            string scope = _category != null ? AppManager.Destinations.CategoryName(_category) : "All destinations";
            string header = query.Length > 0
                ? hits.Count + (hits.Count == 1 ? " result" : " results") + (_category != null ? " in " + scope : "")
                : scope;
            UIFactory.SectionHeader(_results, header);

            if (hits.Count == 0)
            {
                EmptyState(_results, "search", "No matches for “" + query + "”",
                    "Try a room number like “1-01”, a name like “Library”, or a department like “CSE”.",
                    _category != null ? "Search all categories" : null,
                    () => { _category = null; BuildChips(); Render(); });
            }
            else
            {
                foreach (var hit in hits)
                {
                    var d = hit.destination;
                    string sub = d.roomNumber + "  ·  " + AppManager.Map.FloorName(d.floorId) + "  ·  " + d.department;
                    string id = d.id;
                    string q = query;
                    Widgets.DestinationRow(_results, d, () =>
                    {
                        AppManager.Search.AddRecent(q);
                        AppManager.Screens.Push(ScreenId.Details, id);
                    }, sub);
                }
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        public override bool OnBack()
        {
            if (_input.isFocused) { _input.DeactivateInputField(); return true; }
            return false;
        }
    }
}
