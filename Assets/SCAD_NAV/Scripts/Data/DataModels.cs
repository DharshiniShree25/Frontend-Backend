using System;
using System.Collections.Generic;

// Plain serialisable data models. Kept free of UnityEngine types so the navigation core can be
// unit-tested outside Unity. Field names match the JSON files in Resources/Data.
namespace SCADNav.Data
{
    [Serializable]
    public class DestinationDatabase
    {
        public string datasetStatus;
        public string note;
        public string institution;
        public string building;
        public List<CategoryInfo> categories = new List<CategoryInfo>();
        public List<Destination> destinations = new List<Destination>();
    }

    [Serializable]
    public class CategoryInfo
    {
        public string id;
        public string name;
        public string icon;
    }

    [Serializable]
    public class Destination
    {
        public string id;
        public string name;
        public string category;      // classroom | laboratory | faculty | facility
        public string department;
        public string roomNumber;
        public string floorId;
        public string description;
        public string icon;
        public string nodeId;        // map graph node used as the routing target (door)
        public bool popular;
        public string[] tags = new string[0];
    }

    [Serializable]
    public class MapData
    {
        public string datasetStatus;
        public string note;
        public string building;
        public string units;
        public float floorHeight = 4f;
        public float stairsCostPerFloor = 12f;
        public float liftCostPerFloor = 6f;
        public float liftWaitCost = 20f;
        public float walkingSpeed = 1.2f;
        public List<FloorData> floors = new List<FloorData>();
        public List<MapNode> nodes = new List<MapNode>();
        public List<MapEdge> edges = new List<MapEdge>();
        public List<StartPoint> startPoints = new List<StartPoint>();
    }

    [Serializable]
    public class FloorData
    {
        public string id;
        public string name;
        public string shortName;
        public int level;
        public float width;
        public float height;
        public List<MapArea> areas = new List<MapArea>();
    }

    [Serializable]
    public class MapArea
    {
        public string id;
        public string kind;          // outline | corridor | room | stairs | lift | entrance
        public string label;
        public float x, y, w, h;     // metres, origin top-left, y grows downward
        public string destinationId;
    }

    [Serializable]
    public class MapNode
    {
        public string id;
        public string floorId;
        public float x, y;
        public string kind;          // corridor | door | stairs | lift | entrance
        public string label;
    }

    [Serializable]
    public class MapEdge
    {
        public string a;
        public string b;
        public string kind = "walk"; // walk | stairs | lift
    }

    [Serializable]
    public class StartPoint
    {
        public string id;
        public string label;
        public string nodeId;
        public string qrValue;      // Set only for entrance locations that have a physical QR label.
        public bool isDefault;
    }

    // ------------------------------------------------------------------ user data (persisted)

    [Serializable]
    public class FavoritesData
    {
        public List<string> destinationIds = new List<string>();
    }

    [Serializable]
    public class HistoryEntry
    {
        public string destinationId;
        public string startPointId;
        public long timestampUtcTicks;
        public float distanceMeters;
        public float durationSeconds;
    }

    [Serializable]
    public class HistoryData
    {
        public List<HistoryEntry> entries = new List<HistoryEntry>();
    }

    [Serializable]
    public class RecentSearchData
    {
        public List<string> queries = new List<string>();
    }

    /// <summary>Cloud backup payload for data a student expects to recover after reinstalling.</summary>
    [Serializable]
    public class UserBackupData
    {
        public int schemaVersion = 1;
        public string favoritesJson;
        public string historyJson;
        public string recentSearchesJson;
        public string settingsJson;
        public long savedAtUtcTicks;
    }

    [Serializable]
    public class SettingsBackupData
    {
        public int theme;
        public bool vibration;
        public bool onboardingComplete;
        public bool loginPromptComplete;
        public string startPointId;
        public bool preferStepFree;
        public bool cameraDirections;
        public bool cameraRationaleShown;
        public string language;
        public string guideCharacter;
        public string studentAvatar;
        public bool spookyEffects;
        public bool spokenGuide;
    }

    [Serializable]
    public class ScheduleDatabase
    {
        public string[] profiles = new string[0];
        public string defaultProfile;
        public string recurrence;
        public int durationMonths;
        public string note;
        public List<ScheduleEntry> entries = new List<ScheduleEntry>();
    }

    [Serializable]
    public class ScheduleEntry
    {
        public string id;
        public string profile;
        public string start;
        public string end;
        public string subject;
        public string destinationId;
        public string kind;
        public bool userAdded;
    }

    [Serializable]
    public class CustomScheduleData
    {
        public List<ScheduleEntry> customEntries = new List<ScheduleEntry>();
        public List<string> hiddenBuiltInKeys = new List<string>();
    }

    [Serializable]
    public class ClassroomSubjectOverride
    {
        public string destinationId;
        public string subject;
    }

    [Serializable]
    public class CustomClassroomRecord
    {
        public string id;
        public string roomNumber;
        public string subject;
        public string category;        // classroom | laboratory | facility
        public string placeKind;       // Classroom | Lab | Environment
        public string floorId;
        public string anchorNodeId;
        public string description;
        public string[] hashes = new string[0];
        public string mediaType;       // photo | video
        public string localPhotoPath;
        public string cloudMediaUrl;
        public int videoFrameCount;
        public long updatedAtUtcTicks;
        public string createdBy;
    }

    [Serializable]
    public class CustomDestinationsData
    {
        public List<ClassroomSubjectOverride> subjectOverrides = new List<ClassroomSubjectOverride>();
        public List<CustomClassroomRecord> customClassrooms = new List<CustomClassroomRecord>();
    }
}
