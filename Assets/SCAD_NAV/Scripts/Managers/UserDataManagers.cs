using System;
using System.Collections.Generic;
using SCADNav.Data;
using SCADNav.Destinations;
using SCADNav.Utilities;

namespace SCADNav.Managers
{
    /// <summary>Saved destinations, persisted to favorites.json.</summary>
    public class FavoritesManager
    {
        const string File = "favorites.json";
        FavoritesData _data = new FavoritesData();
        public event Action Changed;

        public void Load() { _data = JsonStore.Load<FavoritesData>(File); }

        public bool IsFavorite(string destinationId)
        {
            return destinationId != null && _data.destinationIds.Contains(destinationId);
        }

        /// <summary>Returns the new state (true = now a favourite).</summary>
        public bool Toggle(string destinationId)
        {
            if (string.IsNullOrEmpty(destinationId)) return false;
            bool now;
            if (_data.destinationIds.Contains(destinationId)) { _data.destinationIds.Remove(destinationId); now = false; }
            else { _data.destinationIds.Insert(0, destinationId); now = true; }
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
            return now;
        }

        public void Remove(string destinationId)
        {
            if (_data.destinationIds.Remove(destinationId))
            {
                JsonStore.Save(File, _data);
                if (Changed != null) Changed();
            }
        }

        public List<Destination> List(DestinationManager destinations)
        {
            var list = new List<Destination>();
            foreach (var id in _data.destinationIds)
            {
                var d = destinations.Get(id);
                if (d != null) list.Add(d);
            }
            return list;
        }

        public int Count { get { return _data.destinationIds.Count; } }

        public string ExportJson() { return UnityEngine.JsonUtility.ToJson(_data); }
        public void ImportJson(string json)
        {
            var value = string.IsNullOrEmpty(json) ? null : UnityEngine.JsonUtility.FromJson<FavoritesData>(json);
            _data = value ?? new FavoritesData();
            if (_data.destinationIds == null) _data.destinationIds = new List<string>();
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
        }
    }

    /// <summary>Navigation history (newest first), persisted to history.json.</summary>
    public class HistoryManager
    {
        const string File = "history.json";
        const int MaxEntries = 50;
        HistoryData _data = new HistoryData();
        public event Action Changed;

        public string ExportJson() { return UnityEngine.JsonUtility.ToJson(_data); }
        public void ImportJson(string json)
        {
            var value = string.IsNullOrEmpty(json) ? null : UnityEngine.JsonUtility.FromJson<HistoryData>(json);
            _data = value ?? new HistoryData();
            if (_data.entries == null) _data.entries = new List<HistoryEntry>();
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
        }

        public void Load() { _data = JsonStore.Load<HistoryData>(File); }

        public IList<HistoryEntry> Entries { get { return _data.entries; } }

        public void Add(string destinationId, string startPointId, float distance, float duration)
        {
            _data.entries.Insert(0, new HistoryEntry
            {
                destinationId = destinationId,
                startPointId = startPointId,
                timestampUtcTicks = DateTime.UtcNow.Ticks,
                distanceMeters = distance,
                durationSeconds = duration
            });
            while (_data.entries.Count > MaxEntries) _data.entries.RemoveAt(_data.entries.Count - 1);
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= _data.entries.Count) return;
            _data.entries.RemoveAt(index);
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
        }

        public void Clear()
        {
            _data.entries.Clear();
            JsonStore.Save(File, _data);
            if (Changed != null) Changed();
        }

        /// <summary>Most recent distinct destinations.</summary>
        public List<string> RecentDestinationIds(int max)
        {
            var list = new List<string>();
            foreach (var e in _data.entries)
            {
                if (!list.Contains(e.destinationId)) list.Add(e.destinationId);
                if (list.Count >= max) break;
            }
            return list;
        }

        public static string FormatTime(long utcTicks)
        {
            var local = new DateTime(utcTicks, DateTimeKind.Utc).ToLocalTime();
            var today = DateTime.Now.Date;
            string day;
            if (local.Date == today) day = "Today";
            else if (local.Date == today.AddDays(-1)) day = "Yesterday";
            else day = local.ToString("dd MMM yyyy");
            return day + " · " + local.ToString("h:mm tt");
        }
    }

    /// <summary>Destination search + recent search persistence.</summary>
    public class SearchManager
    {
        const string File = "recent_searches.json";
        const int MaxRecent = 8;
        RecentSearchData _recent = new RecentSearchData();
        readonly DestinationManager _destinations;
        public event Action Changed;

        public SearchManager(DestinationManager destinations) { _destinations = destinations; }

        public void Load() { _recent = JsonStore.Load<RecentSearchData>(File); }

        public List<DestinationSearch.Hit> Search(string query, string categoryFilter)
        {
            return DestinationSearch.Search(_destinations.All, query, categoryFilter, _destinations.CategoryName);
        }

        public IList<string> Recent { get { return _recent.queries; } }

        public void AddRecent(string query)
        {
            if (string.IsNullOrEmpty(query)) return;
            query = query.Trim();
            if (query.Length < 2) return;
            _recent.queries.RemoveAll(q => string.Equals(q, query, StringComparison.OrdinalIgnoreCase));
            _recent.queries.Insert(0, query);
            while (_recent.queries.Count > MaxRecent) _recent.queries.RemoveAt(_recent.queries.Count - 1);
            JsonStore.Save(File, _recent);
            if (Changed != null) Changed();
        }

        public void ClearRecent()
        {
            _recent.queries.Clear();
            JsonStore.Save(File, _recent);
            if (Changed != null) Changed();
        }

        public string ExportJson() { return UnityEngine.JsonUtility.ToJson(_recent); }
        public void ImportJson(string json)
        {
            var value = string.IsNullOrEmpty(json) ? null : UnityEngine.JsonUtility.FromJson<RecentSearchData>(json);
            _recent = value ?? new RecentSearchData();
            if (_recent.queries == null) _recent.queries = new List<string>();
            JsonStore.Save(File, _recent);
            if (Changed != null) Changed();
        }
    }
}
