using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;

namespace SCADNav.UI.Screens
{
    /// <summary>Reusable composite widgets shared by several screens.</summary>
    public static class Widgets
    {
        /// <summary>Square rounded tile with a destination/category icon.</summary>
        public static Image IconTile(Transform parent, string icon, float size, ColorRole bg = ColorRole.Elevated, ColorRole fg = ColorRole.Primary)
        {
            var tile = UIFactory.RoundRect(parent, "Tile", bg, size * 0.28f);
            tile.rectTransform.sizeDelta = new Vector2(size, size);
            tile.Layout(size, size, 0, 0);
            var ic = UIFactory.Icon(tile.transform, icon, size * 0.5f, fg);
            ic.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            return tile;
        }

        public static string Subtitle(Destination d)
        {
            if (d == null) return "";
            string floor = AppManager.Map.FloorName(d.floorId);
            return d.roomNumber + "  ·  " + floor;
        }

        /// <summary>
        /// Destination list row (search results, favourites, popular...). Optional trailing text and
        /// an optional trailing icon button (e.g. remove from favourites / more options).
        /// </summary>
        public static Image DestinationRow(Transform parent, Destination d, Action onClick, string subtitle = null,
                                           string trailingText = null, string trailingIcon = "chevron_right",
                                           Action onTrailing = null)
        {
            var card = UIFactory.Card(parent, "Row_" + d.id);
            card.Holder().Layout(Metrics.ListItemHeight);
            var row = card.rectTransform;
            row.HStack(32f, UIFactory.Pad(32f, 28f, 24f, 24f));
            IconTile(row, d.icon, 136f);

            var texts = UIFactory.Rect(row, "Texts");
            texts.VStack(6f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, d.name, TextSize.Body, FontWeight.SemiBold).SingleLine();
            UIFactory.Text(texts, subtitle ?? Subtitle(d), TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();

            if (!string.IsNullOrEmpty(trailingText))
            {
                var tt = UIFactory.Text(row, trailingText, TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary, TextAlignmentOptions.Right);
                tt.SingleLine();
                tt.Layout(-1, 150f, 0);
            }
            if (!string.IsNullOrEmpty(trailingIcon))
            {
                if (onTrailing != null)
                    UIFactory.IconButton(row, trailingIcon, onTrailing, ColorRole.Transparent, ColorRole.TextSecondary, 104f);
                else
                    UIFactory.Icon(row, trailingIcon, 56f, ColorRole.TextSecondary);
            }
            UIFactory.MakeClickable(card, onClick, 0.98f);
            return card;
        }

        /// <summary>Thin banner making it explicit that sample data is in use.</summary>
        public static Image FixtureBanner(Transform parent, string text = null)
        {
            var b = UIFactory.RoundRect(parent, "FixtureBanner", ColorRole.Warning, 28f, 0.14f);
            var rt = b.rectTransform;
            rt.HStack(18f, UIFactory.Pad(32f, 20f));
            UIFactory.Icon(rt, "info", 44f, ColorRole.Warning);
            var t = UIFactory.Text(rt, text ?? "Measured corridor map · some interior positions are approximate.",
                TextSize.Micro, FontWeight.Medium, ColorRole.Warning);
            t.Layout(-1, -1, 1);
            return b;
        }

        /// <summary>Search field look-alike used on Home (opens the Search screen).</summary>
        public static Image SearchLauncher(Transform parent, Action onClick)
        {
            var bg = UIFactory.RoundRect(parent, "SearchLauncher", ColorRole.InputField, Metrics.SearchHeight / 2f);
            UIFactory.Outline(bg.transform, ColorRole.Border, Metrics.SearchHeight / 2f, 3f);
            bg.Layout(Metrics.SearchHeight);
            var row = UIFactory.Rect(bg.transform, "Row").Fill();
            row.HStack(24f, UIFactory.Pad(44f, 36f, 0, 0));
            UIFactory.Icon(row, "search", 60f, ColorRole.TextSecondary);
            var t = UIFactory.Text(row, "Ask Hopper to find a room, lab or facility…", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
            t.SingleLine();
            t.Layout(-1, -1, 1);
            UIFactory.MakeClickable(bg, onClick, 0.98f);
            return bg;
        }
    }
}
