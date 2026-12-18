using System;
using System.Collections.Generic;
using System.Text;
using SCADNav.Data;

namespace SCADNav.Destinations
{
    /// <summary>
    /// Local, allocation-light search over the destination dataset. Matches room name, room number,
    /// department, category and tags. Every query token must match at least one field (AND semantics),
    /// results are ranked by relevance. Pure C# so it can be unit tested outside Unity.
    /// </summary>
    public static class DestinationSearch
    {
        public class Hit
        {
            public Destination destination;
            public int score;
            public string matchedField;   // "name" | "room" | "department" | "category" | "tag"
        }

        public static List<Hit> Search(IList<Destination> all, string query, string categoryFilter,
                                       Func<string, string> categoryName)
        {
            var results = new List<Hit>();
            var tokens = Tokenize(query);
            foreach (var d in all)
            {
                if (!string.IsNullOrEmpty(categoryFilter) && d.category != categoryFilter) continue;
                if (tokens.Count == 0)
                {
                    results.Add(new Hit { destination = d, score = d.popular ? 1 : 0, matchedField = "" });
                    continue;
                }
                int total = 0;
                string bestField = null;
                int bestFieldScore = -1;
                bool allMatched = true;
                foreach (var t in tokens)
                {
                    string field;
                    int s = ScoreToken(d, t, categoryName, out field);
                    if (s <= 0) { allMatched = false; break; }
                    total += s;
                    if (s > bestFieldScore) { bestFieldScore = s; bestField = field; }
                }
                if (!allMatched) continue;
                if (d.popular) total += 2;
                results.Add(new Hit { destination = d, score = total, matchedField = bestField });
            }
            results.Sort((a, b) =>
            {
                int c = b.score.CompareTo(a.score);
                return c != 0 ? c : string.Compare(a.destination.name, b.destination.name, StringComparison.OrdinalIgnoreCase);
            });
            return results;
        }

        static int ScoreToken(Destination d, string token, Func<string, string> categoryName, out string field)
        {
            int best = 0;
            field = null;
            string compactToken = Compact(token);

            string name = Normalize(d.name);
            if (name.StartsWith(token, StringComparison.Ordinal)) { best = 100; field = "name"; }
            else if (WordStarts(name, token)) { best = 80; field = "name"; }
            else if (name.Contains(token)) { best = 55; field = "name"; }

            string room = Compact(d.roomNumber);
            if (compactToken.Length > 0 && room.Length > 0)
            {
                int s = 0;
                if (room == compactToken || room.EndsWith(compactToken, StringComparison.Ordinal)) s = 95;
                else if (room.Contains(compactToken)) s = 70;
                if (s > best) { best = s; field = "room"; }
            }

            string dept = Normalize(d.department);
            if (dept.Length > 0)
            {
                int s = WordStarts(dept, token) ? 45 : (dept.Contains(token) ? 30 : 0);
                if (s == 0 && token.Length >= 2 && Acronym(dept).StartsWith(token, StringComparison.Ordinal)) s = 50;
                if (s > best) { best = s; field = "department"; }
            }

            if (categoryName != null)
            {
                string cat = Normalize(categoryName(d.category) ?? d.category);
                int s = WordStarts(cat, token) ? 35 : 0;
                if (s > best) { best = s; field = "category"; }
            }

            if (d.tags != null)
            {
                foreach (var tag in d.tags)
                {
                    string nt = Normalize(tag);
                    int s = nt == token ? 25 : (WordStarts(nt, token) ? 15 : 0);
                    if (s > best) { best = s; field = "tag"; }
                }
            }
            return best;
        }

        public static List<string> Tokenize(string query)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(query)) return list;
            foreach (var raw in Normalize(query).Split(' '))
            {
                if (raw.Length == 0) continue;
                if (raw == "&" || raw == "and" || raw == "the" || raw == "of") continue;
                list.Add(raw);
            }
            return list;
        }

        /// <summary>Lower-case, letters/digits/hyphen kept, everything else becomes a single space.</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char ch in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch) || ch == '-' || ch == '&')
                {
                    sb.Append(ch);
                    space = false;
                }
                else if (!space && sb.Length > 0)
                {
                    sb.Append(' ');
                    space = true;
                }
            }
            return sb.ToString().Trim();
        }

        /// <summary>Letters and digits only ("SCAD 1-01" -> "scad101"), used for room-number matching.</summary>
        public static string Compact(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        static bool WordStarts(string text, string token)
        {
            if (text.StartsWith(token, StringComparison.Ordinal)) return true;
            return text.Contains(" " + token) || text.Contains("-" + token);
        }

        static string Acronym(string text)
        {
            var sb = new StringBuilder();
            foreach (var w in text.Split(' '))
                if (w.Length > 0 && w != "&" && w != "and") sb.Append(w[0]);
            return sb.ToString();
        }
    }
}
