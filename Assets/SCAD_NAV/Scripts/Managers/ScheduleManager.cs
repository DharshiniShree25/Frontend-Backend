using System;
using System.Collections.Generic;
using UnityEngine;
using SCADNav.Data;
using SCADNav.Core;
using SCADNav.Utilities;

namespace SCADNav.Managers
{
    /// <summary>Loads the built-in recurring schedule and merges student-added classes.</summary>
    public class ScheduleManager
    {
        public const string ResourcePath = "Data/scad_schedule";
        const string StartKey = "scadnav.schedule_start_utc";
        const string UserFile = "user_schedule.json";

        ScheduleDatabase _data = new ScheduleDatabase();
        readonly List<ScheduleEntry> _builtInEntries = new List<ScheduleEntry>();
        CustomScheduleData _userData = new CustomScheduleData();

        public event Action Changed;

        public string Recurrence { get { return _data.recurrence ?? "Weekly"; } }
        public string Note { get { return _data.note ?? ""; } }
        public int DurationMonths { get { return _data.durationMonths > 0 ? _data.durationMonths : 3; } }
        public bool IsActive { get { return DateTime.UtcNow < StartDate.AddMonths(DurationMonths); } }
        public IList<ScheduleEntry> Entries { get { return _data.entries; } }
        public int HiddenBuiltInCount { get { return _userData.hiddenBuiltInKeys != null ? _userData.hiddenBuiltInKeys.Count : 0; } }
        DateTime StartDate
        {
            get
            {
                string stored = PlayerPrefs.GetString(StartKey, "");
                long ticks;
                long.TryParse(stored, out ticks);
                if (ticks <= 0)
                {
                    ticks = DateTime.UtcNow.Ticks;
                    PlayerPrefs.SetString(StartKey, ticks.ToString());
                    PlayerPrefs.Save();
                }
                return new DateTime(ticks, DateTimeKind.Utc);
            }
        }

        public void Load()
        {
            _builtInEntries.Clear();
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning("[SCAD NAV] Schedule data is missing (" + ResourcePath + ".json).");
            }
            else
            {
                try { _data = JsonUtility.FromJson<ScheduleDatabase>(asset.text) ?? new ScheduleDatabase(); }
                catch (Exception e) { Debug.LogError("[SCAD NAV] Schedule data could not be read: " + e.Message); }
                if (_data.entries != null) _builtInEntries.AddRange(_data.entries);
            }
            _userData = JsonStore.Load<CustomScheduleData>(UserFile);
            if (_userData.customEntries == null) _userData.customEntries = new List<ScheduleEntry>();
            if (_userData.hiddenBuiltInKeys == null) _userData.hiddenBuiltInKeys = new List<string>();
            RebuildMergedEntries();
        }

        public List<ScheduleEntry> ForFloor(string floorId, string profile = null)
        {
            var result = new List<ScheduleEntry>();
            if (!IsActive) return result;
            foreach (var entry in _data.entries)
            {
                var destination = AppManager.Destinations.Get(entry.destinationId);
                if (destination == null || destination.floorId != floorId) continue;
                bool profileMatch = string.IsNullOrEmpty(profile)
                    ? (entry.userAdded || entry.profile == "Mike" || entry.profile == "Student")
                    : entry.profile == profile;
                if (profileMatch) result.Add(entry);
            }
            return result;
        }

        public ScheduleEntry AddEntry(string start, string end, string subject, string destinationId, string kind = "class")
        {
            var entry = new ScheduleEntry
            {
                id = Guid.NewGuid().ToString("N"),
                profile = "Student",
                start = string.IsNullOrEmpty(start) ? "09:00" : start.Trim(),
                end = string.IsNullOrEmpty(end) ? "10:00" : end.Trim(),
                subject = (subject ?? "").Trim(),
                destinationId = destinationId ?? "",
                kind = string.IsNullOrEmpty(kind) ? "class" : kind,
                userAdded = true
            };
            _userData.customEntries.Add(entry);
            JsonStore.Save(UserFile, _userData);
            RebuildMergedEntries();
            if (Changed != null) Changed();
            return entry;
        }

        public void RemoveEntry(ScheduleEntry entry)
        {
            if (entry == null) return;
            bool modified = false;
            if (entry.userAdded)
            {
                for (int i = _userData.customEntries.Count - 1; i >= 0; i--)
                {
                    var item = _userData.customEntries[i];
                    if ((string.IsNullOrEmpty(entry.id) && item.start == entry.start && item.subject == entry.subject && item.destinationId == entry.destinationId)
                        || (!string.IsNullOrEmpty(entry.id) && item.id == entry.id))
                    {
                        _userData.customEntries.RemoveAt(i);
                        modified = true;
                        break;
                    }
                }
            }
            else
            {
                string key = BuiltInKey(entry);
                if (!_userData.hiddenBuiltInKeys.Contains(key))
                {
                    _userData.hiddenBuiltInKeys.Add(key);
                    modified = true;
                }
            }
            if (!modified) return;
            JsonStore.Save(UserFile, _userData);
            RebuildMergedEntries();
            if (Changed != null) Changed();
        }

        public void RestoreBuiltInEntries()
        {
            if (_userData.hiddenBuiltInKeys.Count == 0) return;
            _userData.hiddenBuiltInKeys.Clear();
            JsonStore.Save(UserFile, _userData);
            RebuildMergedEntries();
            if (Changed != null) Changed();
        }

        void RebuildMergedEntries()
        {
            var merged = new List<ScheduleEntry>();
            foreach (var b in _builtInEntries)
                if (!_userData.hiddenBuiltInKeys.Contains(BuiltInKey(b))) merged.Add(b);
            foreach (var c in _userData.customEntries)
            {
                c.userAdded = true;
                merged.Add(c);
            }
            merged.Sort((a, b) => string.Compare(a.start ?? "", b.start ?? "", StringComparison.Ordinal));
            _data.entries = merged;
        }

        static string BuiltInKey(ScheduleEntry e)
        {
            return (e.profile ?? "") + "|" + (e.start ?? "") + "|" + (e.end ?? "") + "|" + (e.destinationId ?? "");
        }
    }
}
