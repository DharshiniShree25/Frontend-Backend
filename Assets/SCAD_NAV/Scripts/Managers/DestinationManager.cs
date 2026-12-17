using System;
using System.Collections.Generic;
using UnityEngine;
using SCADNav.Data;

namespace SCADNav.Managers
{
    /// <summary>Loads and indexes the destination dataset (Resources/Data/scad_destinations.json).</summary>
    public class DestinationManager
    {
        public const string ResourcePath = "Data/scad_destinations";

        DestinationDatabase _db = new DestinationDatabase();
        readonly Dictionary<string, Destination> _byId = new Dictionary<string, Destination>();
        readonly Dictionary<string, CategoryInfo> _categories = new Dictionary<string, CategoryInfo>();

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

        public void Load()
        {
            LoadError = null;
            _byId.Clear();
            _categories.Clear();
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
                if (d.tags == null) d.tags = new string[0];
            }
            if (IsFixture) Debug.Log("[SCAD NAV] Using DEVELOPMENT FIXTURE destination data: " + _db.note);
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
