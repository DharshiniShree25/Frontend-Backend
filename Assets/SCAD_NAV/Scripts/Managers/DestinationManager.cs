using System;
using System.Collections.Generic;
using UnityEngine;
using SCADNav.Data;
using SCADNav.Utilities;

namespace SCADNav.Managers
{
    /// <summary>Loads and indexes the destination dataset (Resources/Data/scad_destinations.json) plus user-edited classrooms/subjects.</summary>
    public class DestinationManager
    {
        public const string ResourcePath = "Data/scad_destinations";
        const string UserFile = "user_destinations.json";

        DestinationDatabase _db = new DestinationDatabase();
        CustomDestinationsData _userData = new CustomDestinationsData();
        readonly Dictionary<string, Destination> _byId = new Dictionary<string, Destination>();
        readonly Dictionary<string, CategoryInfo> _categories = new Dictionary<string, CategoryInfo>();
        readonly Dictionary<string, string> _defaultSubjects = new Dictionary<string, string>();
        readonly Dictionary<string, string> _defaultDescriptions = new Dictionary<string, string>();
        readonly HashSet<string> _customIds = new HashSet<string>();

        public event Action Changed;

        public string LoadError { get; private set; }
        public bool IsLoaded { get { return LoadError == null && _db.destinations.Count > 0; } }

        /// <summary>True only for the original placeholder dataset.</summary>
        public bool IsFixture { get { return _db.datasetStatus == "development_fixture"; } }
        public bool IsApproximate { get { return _db.datasetStatus != "verified"; } }
        public string DatasetNote { get { return _db.note; } }
        public string Institution { get { return string.IsNullOrEmpty(_db.institution) ? "SIMATS University" : _db.institution; } }
        public string Building { get { return string.IsNullOrEmpty(_db.building) ? "SCAD Building" : _db.building; } }

        public IList<Destination> All { get { return _db.destinations; } }
        public IList<CategoryInfo> Categories { get { return _db.categories; } }
        public IList<CustomClassroomRecord> CustomClassrooms { get { return _userData.customClassrooms; } }

        public void Load()
        {
            LoadError = null;
            _byId.Clear();
            _categories.Clear();
            _defaultSubjects.Clear();
            _defaultDescriptions.Clear();
            _customIds.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                LoadError = "Destination data file is missing (" + ResourcePath + ".json).";
                Debug.LogError("[SCAD NAV] " + LoadError);
                return;
            }
            try
            {
                _db = JsonUtility.FromJson<DestinationDatabase>(asset.text) ?? new DestinationDatabase();
            }
            catch (Exception e)
            {
                LoadError = "Destination data could not be read: " + e.Message;
                Debug.LogError("[SCAD NAV] " + LoadError);
                _db = new DestinationDatabase();
                return;
            }

            foreach (var c in _db.categories) _categories[c.id] = c;
            foreach (var d in _db.destinations)
            {
                if (string.IsNullOrEmpty(d.id)) continue;
                if (_byId.ContainsKey(d.id)) Debug.LogWarning("[SCAD NAV] Duplicate destination id: " + d.id);
                _byId[d.id] = d;
                _defaultSubjects[d.id] = d.name ?? "";
                _defaultDescriptions[d.id] = d.description ?? "";
                if (d.tags == null) d.tags = new string[0];
            }

            LoadUserOverrides();
            if (IsFixture) Debug.Log("[SCAD NAV] Using DEVELOPMENT FIXTURE destination data: " + _db.note);
        }

        void LoadUserOverrides()
        {
            _userData = JsonStore.Load<CustomDestinationsData>(UserFile);
            if (_userData.subjectOverrides == null) _userData.subjectOverrides = new List<ClassroomSubjectOverride>();
            if (_userData.customClassrooms == null) _userData.customClassrooms = new List<CustomClassroomRecord>();

            foreach (var rec in _userData.customClassrooms)
            {
                if (rec == null || string.IsNullOrEmpty(rec.id)) continue;
                var dest = BuildDestinationFromRecord(rec);
                _db.destinations.Add(dest);
                _byId[dest.id] = dest;
                _customIds.Add(dest.id);
            }

            foreach (var ov in _userData.subjectOverrides)
            {
                if (ov == null || string.IsNullOrEmpty(ov.destinationId)) continue;
                Destination dest;
                if (_byId.TryGetValue(ov.destinationId, out dest))
                    ApplySubjectToDestination(dest, ov.subject);
            }
        }

        public bool IsCustomClassroom(string id) { return !string.IsNullOrEmpty(id) && _customIds.Contains(id); }

        public CustomClassroomRecord GetCustomRecord(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var rec in _userData.customClassrooms)
                if (rec != null && rec.id == id) return rec;
            return null;
        }

        public bool HasSubjectOverride(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var ov in _userData.subjectOverrides)
                if (ov.destinationId == id) return true;
            return false;
        }

        public string DefaultSubject(string id)
        {
            string s;
            return id != null && _defaultSubjects.TryGetValue(id, out s) ? s : "";
        }

        public bool SetClassroomSubject(string destinationId, string subject)
        {
            Destination dest = Get(destinationId);
            string clean = (subject ?? "").Trim();
            if (dest == null || string.IsNullOrEmpty(clean)) return false;

            if (_customIds.Contains(destinationId))
            {
                foreach (var rec in _userData.customClassrooms)
                {
                    if (rec.id == destinationId)
                    {
                        rec.subject = clean;
                        rec.description = "Custom room · Subject: " + clean;
                        break;
                    }
                }
            }
            else
            {
                bool found = false;
                foreach (var ov in _userData.subjectOverrides)
                {
                    if (ov.destinationId == destinationId)
                    {
                        ov.subject = clean;
                        found = true;
                        break;
                    }
                }
                if (!found)
                    _userData.subjectOverrides.Add(new ClassroomSubjectOverride { destinationId = destinationId, subject = clean });
            }

            ApplySubjectToDestination(dest, clean);
            JsonStore.Save(UserFile, _userData);
            if (Changed != null) Changed();
            return true;
        }

        public void ResetClassroomSubject(string destinationId)
        {
            Destination dest = Get(destinationId);
            if (dest == null || _customIds.Contains(destinationId)) return;
            for (int i = _userData.subjectOverrides.Count - 1; i >= 0; i--)
                if (_userData.subjectOverrides[i].destinationId == destinationId)
                    _userData.subjectOverrides.RemoveAt(i);
            string defSubj;
            if (_defaultSubjects.TryGetValue(destinationId, out defSubj))
                dest.name = defSubj;
            string defDesc;
            if (_defaultDescriptions.TryGetValue(destinationId, out defDesc))
                dest.description = defDesc;
            JsonStore.Save(UserFile, _userData);
            if (Changed != null) Changed();
        }

        public Destination AddCustomClassroom(string roomNumber, string subject, string category, string floorId, string anchorNodeId,
            string placeKind = "Classroom", string[] hashes = null, string mediaType = "", string localPhotoPath = "",
            string cloudMediaUrl = "", int videoFrameCount = 0, string customId = null)
        {
            string cleanRoom = (roomNumber ?? "").Trim();
            string cleanSubject = (subject ?? "").Trim();
            if (string.IsNullOrEmpty(cleanRoom)) cleanRoom = "Room " + (_userData.customClassrooms.Count + 1);
            if (string.IsNullOrEmpty(cleanSubject)) cleanSubject = cleanRoom;
            string cleanCat = category == "laboratory" ? "laboratory" : (category == "facility" ? "facility" : "classroom");
            string id = string.IsNullOrEmpty(customId) ? ("custom_" + DateTime.UtcNow.Ticks.ToString("x")) : customId;

            var rec = new CustomClassroomRecord
            {
                id = id,
                roomNumber = cleanRoom,
                subject = cleanSubject,
                category = cleanCat,
                placeKind = string.IsNullOrEmpty(placeKind) ? "Classroom" : placeKind,
                floorId = string.IsNullOrEmpty(floorId) ? "G" : floorId,
                anchorNodeId = anchorNodeId ?? "",
                description = (placeKind == "Environment" ? "Captured environment: " : "Added room · Subject: ") + cleanSubject,
                hashes = hashes ?? new string[0],
                mediaType = mediaType ?? "",
                localPhotoPath = localPhotoPath ?? "",
                cloudMediaUrl = cloudMediaUrl ?? "",
                videoFrameCount = videoFrameCount,
                updatedAtUtcTicks = DateTime.UtcNow.Ticks,
                createdBy = "student"
            };

            return UpsertCustomRecord(rec);
        }

        public Destination UpsertCustomRecord(CustomClassroomRecord rec)
        {
            if (rec == null || string.IsNullOrEmpty(rec.id)) return null;
            for (int i = _userData.customClassrooms.Count - 1; i >= 0; i--)
                if (_userData.customClassrooms[i].id == rec.id)
                    _userData.customClassrooms.RemoveAt(i);
            _userData.customClassrooms.Add(rec);

            var dest = BuildDestinationFromRecord(rec);
            for (int i = _db.destinations.Count - 1; i >= 0; i--)
                if (_db.destinations[i].id == dest.id)
                    _db.destinations.RemoveAt(i);
            _db.destinations.Add(dest);
            _byId[dest.id] = dest;
            _customIds.Add(dest.id);
            JsonStore.Save(UserFile, _userData);
            if (Changed != null) Changed();
            return dest;
        }

        public void UpdateCloudMediaUrl(string id, string url)
        {
            var rec = GetCustomRecord(id);
            if (rec == null || string.IsNullOrEmpty(url)) return;
            rec.cloudMediaUrl = url;
            rec.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            JsonStore.Save(UserFile, _userData);
        }

        public void RemoveCustomClassroom(string destinationId)
        {
            if (!_customIds.Contains(destinationId)) return;
            for (int i = _userData.customClassrooms.Count - 1; i >= 0; i--)
                if (_userData.customClassrooms[i].id == destinationId)
                    _userData.customClassrooms.RemoveAt(i);
            for (int i = _userData.subjectOverrides.Count - 1; i >= 0; i--)
                if (_userData.subjectOverrides[i].destinationId == destinationId)
                    _userData.subjectOverrides.RemoveAt(i);
            _customIds.Remove(destinationId);
            _byId.Remove(destinationId);
            for (int i = _db.destinations.Count - 1; i >= 0; i--)
                if (_db.destinations[i].id == destinationId)
                    _db.destinations.RemoveAt(i);
            JsonStore.Save(UserFile, _userData);
            if (Changed != null) Changed();
        }

        static Destination BuildDestinationFromRecord(CustomClassroomRecord rec)
        {
            string cat = rec.category == "laboratory" ? "laboratory" : (rec.category == "facility" ? "facility" : "classroom");
            string icon = cat == "laboratory" ? "science" : (cat == "facility" ? "apartment" : "school");
            return new Destination
            {
                id = rec.id,
                name = rec.subject,
                category = cat,
                department = "SCAD Building",
                roomNumber = rec.roomNumber,
                floorId = rec.floorId,
                description = string.IsNullOrEmpty(rec.description) ? ("Scheduled subject: " + rec.subject) : rec.description,
                icon = icon,
                nodeId = "custom_door_" + rec.id,
                popular = false,
                tags = new[] { rec.subject ?? "", rec.roomNumber ?? "", rec.floorId ?? "", cat, rec.placeKind ?? "", "custom" }
            };
        }

        static void ApplySubjectToDestination(Destination dest, string subject)
        {
            dest.name = subject;
            dest.description = "Scheduled subject: " + subject;
            var tags = new List<string>(dest.tags ?? new string[0]);
            if (!tags.Contains(subject)) tags.Add(subject);
            dest.tags = tags.ToArray();
        }

        public Destination Get(string id)
        {
            Destination d;
            return id != null && _byId.TryGetValue(id, out d) ? d : null;
        }

        public List<Destination> ByCategory(string categoryId)
        {
            var list = new List<Destination>();
            foreach (var d in _db.destinations) if (d.category == categoryId) list.Add(d);
            list.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public List<Destination> Popular()
        {
            var list = new List<Destination>();
            foreach (var d in _db.destinations) if (d.popular) list.Add(d);
            return list;
        }

        public int CountInCategory(string categoryId)
        {
            int n = 0;
            foreach (var d in _db.destinations) if (d.category == categoryId) n++;
            return n;
        }

        public string CategoryName(string id)
        {
            CategoryInfo c;
            return id != null && _categories.TryGetValue(id, out c) ? c.name : id;
        }

        public string CategoryIcon(string id)
        {
            CategoryInfo c;
            return id != null && _categories.TryGetValue(id, out c) ? c.icon : "place";
        }
    }
}
