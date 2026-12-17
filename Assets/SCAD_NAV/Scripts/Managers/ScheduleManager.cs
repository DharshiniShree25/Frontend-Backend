using System;
using System.Collections.Generic;
using UnityEngine;
using SCADNav.Data;
using SCADNav.Core;

namespace SCADNav.Managers
{
    /// <summary>Loads the locally supplied recurring class schedule.</summary>
    public class ScheduleManager
    {
        public const string ResourcePath = "Data/scad_schedule";
        const string StartKey = "scadnav.schedule_start_utc";
        ScheduleDatabase _data = new ScheduleDatabase();

        public string Recurrence { get { return _data.recurrence ?? "Weekly"; } }
        public string Note { get { return _data.note ?? ""; } }
        public int DurationMonths { get { return _data.durationMonths > 0 ? _data.durationMonths : 3; } }
        public bool IsActive { get { return DateTime.UtcNow < StartDate.AddMonths(DurationMonths); } }
        public IList<ScheduleEntry> Entries { get { return _data.entries; } }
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
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning("[SCAD NAV] Schedule data is missing (" + ResourcePath + ".json).");
                return;
            }
            try { _data = JsonUtility.FromJson<ScheduleDatabase>(asset.text) ?? new ScheduleDatabase(); }
            catch (System.Exception e) { Debug.LogError("[SCAD NAV] Schedule data could not be read: " + e.Message); }
        }

        public List<ScheduleEntry> ForFloor(string floorId, string profile = "Mike")
        {
            var result = new List<ScheduleEntry>();
            if (!IsActive) return result;
            foreach (var entry in _data.entries)
            {
                var destination = AppManager.Destinations.Get(entry.destinationId);
                if (entry.profile == profile && destination != null && destination.floorId == floorId)
                    result.Add(entry);
            }
            return result;
        }
    }
}
