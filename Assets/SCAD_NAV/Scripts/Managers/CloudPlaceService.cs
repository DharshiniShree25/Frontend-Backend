using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Utilities;

namespace SCADNav.Managers
{
    /// <summary>
    /// Online sync service for user-captured classrooms, labs, and campus environments.
    /// Supports AWS (API Gateway + Lambda + S3 + DynamoDB) as well as Firebase Firestore shared sync
    /// and an offline local queue for automatic background retry.
    /// </summary>
    public class CloudPlaceService : MonoBehaviour
    {
        const string AwsEndpointKey = "scadnav.aws_places_api_url";
        const string PendingQueueFile = "pending_cloud_places.json";

        [Serializable]
        class PendingQueueData
        {
            public List<PendingUpload> items = new List<PendingUpload>();
        }

        [Serializable]
        class PendingUpload
        {
            public CustomClassroomRecord record;
            public string localPngPath;
        }

        [Serializable]
        class AwsPlaceListResponse
        {
            public List<CustomClassroomRecord> places = new List<CustomClassroomRecord>();
        }

        [Serializable]
        class AwsMediaUrlRequest
        {
            public string placeId;
            public string fileName;
            public string contentType;
        }

        [Serializable]
        class AwsMediaUrlResponse
        {
            public string uploadUrl;
            public string publicUrl;
        }

        [Serializable]
        class AwsPublishPayload
        {
            public CustomClassroomRecord place;
            public string photoBase64;
        }

        [Serializable]
        class AwsPublishResponse
        {
            public bool ok;
            public string mediaUrl;
            public string message;
        }

        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        public static CloudPlaceService Instance { get; private set; }
        public event Action Changed;

        public string AwsEndpointUrl
        {
            get { return PlayerPrefs.GetString(AwsEndpointKey, "").Trim().TrimEnd('/'); }
        }

        public bool HasAwsEndpoint { get { return !string.IsNullOrEmpty(AwsEndpointUrl); } }
        public string LastStatus { get; private set; } = "Ready for local + cloud capture";

        public static CloudPlaceService Create(Transform parent)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Cloud Place Service");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<CloudPlaceService>();
            return Instance;
        }

        void Start()
        {
            // Silently check for online updates on launch if AWS or Firebase is available
            if (Application.internetReachability != NetworkReachability.NotReachable)
                FetchOnlinePlaces(null);
        }

        public void SetAwsEndpointUrl(string url)
        {
            string clean = (url ?? "").Trim().TrimEnd('/');
            PlayerPrefs.SetString(AwsEndpointKey, clean);
            PlayerPrefs.Save();
            LastStatus = string.IsNullOrEmpty(clean)
                ? "AWS URL cleared (using Firebase / local sync)"
                : "AWS API configured: " + clean;
            if (Changed != null) Changed();
            if (!string.IsNullOrEmpty(clean)) FlushPendingQueue(null);
        }

        public static string CaptureDirectory()
        {
            string dir = Path.Combine(Application.persistentDataPath, "captured_places");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public string SaveLocalThumbnail(string placeId, byte[] pngBytes)
        {
            if (string.IsNullOrEmpty(placeId) || pngBytes == null || pngBytes.Length == 0) return "";
            try
            {
                string path = Path.Combine(CaptureDirectory(), placeId + ".png");
                File.WriteAllBytes(path, pngBytes);
                return path;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Could not save capture thumbnail: " + e.Message);
                return "";
            }
        }

        public void PublishCapturedPlace(CustomClassroomRecord record, byte[] pngBytes, Action<bool, string> done)
        {
            if (record == null) { if (done != null) done(false, "Nothing to publish."); return; }

            if (!string.IsNullOrEmpty(record.localPhotoPath) && (pngBytes == null || pngBytes.Length == 0) && File.Exists(record.localPhotoPath))
            {
                try { pngBytes = File.ReadAllBytes(record.localPhotoPath); } catch { }
            }

            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                EnqueuePending(record, record.localPhotoPath);
                LastStatus = "Saved on phone · queued for online upload";
                if (done != null) done(false, LastStatus);
                return;
            }

            PublishInternalAsync(record, pngBytes, done);
        }

        async void PublishInternalAsync(CustomClassroomRecord record, byte[] pngBytes, Action<bool, string> done)
        {
            bool uploadedAny = false;
            string detail = "";

            if (HasAwsEndpoint)
            {
                try
                {
                    string uploadedUrl = await TryUploadMediaToAwsS3Async(record.id, pngBytes);
                    if (!string.IsNullOrEmpty(uploadedUrl))
                    {
                        record.cloudMediaUrl = uploadedUrl;
                        AppManager.RunOnMainThread(() => AppManager.Destinations.UpdateCloudMediaUrl(record.id, uploadedUrl));
                    }

                    var payload = new AwsPublishPayload
                    {
                        place = record,
                        photoBase64 = string.IsNullOrEmpty(uploadedUrl) && pngBytes != null && pngBytes.Length > 0
                            ? Convert.ToBase64String(pngBytes)
                            : ""
                    };
                    string json = JsonUtility.ToJson(payload);
                    using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                    {
                        var resp = await Http.PostAsync(AwsEndpointUrl + "/places", content);
                        string body = await resp.Content.ReadAsStringAsync();
                        if (resp.IsSuccessStatusCode)
                        {
                            try
                            {
                                var parsed = JsonUtility.FromJson<AwsPublishResponse>(body);
                                if (parsed != null && !string.IsNullOrEmpty(parsed.mediaUrl))
                                {
                                    record.cloudMediaUrl = parsed.mediaUrl;
                                    AppManager.RunOnMainThread(() => AppManager.Destinations.UpdateCloudMediaUrl(record.id, parsed.mediaUrl));
                                }
                            }
                            catch { }
                            uploadedAny = true;
                            detail = "Published to AWS (DynamoDB + S3)";
                        }
                        else
                        {
                            detail = "AWS returned HTTP " + (int)resp.StatusCode;
                        }
                    }
                }
                catch (Exception e)
                {
                    detail = "AWS sync failed: " + e.Message;
                }
            }

            // Mirror to Firebase Firestore shared_places if available
            bool firestoreOk = await TrySaveToFirestoreAsync(record);
            if (firestoreOk)
            {
                uploadedAny = true;
                detail = HasAwsEndpoint && detail.StartsWith("Published")
                    ? "Published to AWS & Firebase"
                    : "Synced online via Firebase shared places";
            }

            AppManager.RunOnMainThread(() =>
            {
                if (uploadedAny)
                {
                    RemovePending(record.id);
                    LastStatus = detail;
                    if (Changed != null) Changed();
                    if (done != null) done(true, detail);
                }
                else
                {
                    EnqueuePending(record, record.localPhotoPath);
                    LastStatus = HasAwsEndpoint
                        ? (string.IsNullOrEmpty(detail) ? "Saved locally · queued for AWS retry" : detail)
                        : "Saved on phone! Add AWS API URL in Settings > Online & AWS to share across devices.";
                    if (Changed != null) Changed();
                    if (done != null) done(false, LastStatus);
                }
            });
        }

        async Task<string> TryUploadMediaToAwsS3Async(string placeId, byte[] pngBytes)
        {
            if (pngBytes == null || pngBytes.Length == 0) return "";
            try
            {
                string reqJson = JsonUtility.ToJson(new AwsMediaUrlRequest
                {
                    placeId = placeId,
                    fileName = placeId + ".png",
                    contentType = "image/png"
                });
                using (var reqContent = new StringContent(reqJson, Encoding.UTF8, "application/json"))
                {
                    var resp = await Http.PostAsync(AwsEndpointUrl + "/media-upload-url", reqContent);
                    if (!resp.IsSuccessStatusCode) return "";
                    string body = await resp.Content.ReadAsStringAsync();
                    var parsed = JsonUtility.FromJson<AwsMediaUrlResponse>(body);
                    if (parsed == null || string.IsNullOrEmpty(parsed.uploadUrl)) return "";

                    using (var putContent = new ByteArrayContent(pngBytes))
                    {
                        putContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                        var putResp = await Http.PutAsync(parsed.uploadUrl, putContent);
                        if (putResp.IsSuccessStatusCode) return parsed.publicUrl ?? "";
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] S3 presigned upload skipped: " + e.Message);
            }
            return "";
        }

        async Task<bool> TrySaveToFirestoreAsync(CustomClassroomRecord record)
        {
            try
            {
                var app = FirebaseApp.DefaultInstance;
                var auth = app != null ? FirebaseAuth.GetAuth(app) : null;
                var store = app != null ? FirebaseFirestore.GetInstance(app) : null;
                if (store == null || auth == null || auth.CurrentUser == null) return false;

                var doc = new Dictionary<string, object>
                {
                    { "id", record.id },
                    { "roomNumber", record.roomNumber ?? "" },
                    { "subject", record.subject ?? "" },
                    { "category", record.category ?? "classroom" },
                    { "placeKind", record.placeKind ?? "Classroom" },
                    { "floorId", record.floorId ?? "G" },
                    { "anchorNodeId", record.anchorNodeId ?? "" },
                    { "description", record.description ?? "" },
                    { "mediaType", record.mediaType ?? "" },
                    { "cloudMediaUrl", record.cloudMediaUrl ?? "" },
                    { "videoFrameCount", record.videoFrameCount },
                    { "hashesCsv", record.hashes != null ? string.Join(",", record.hashes) : "" },
                    { "updatedAtUtcTicks", record.updatedAtUtcTicks },
                    { "createdBy", auth.CurrentUser.UserId }
                };
                await store.Collection("shared_places").Document(record.id).SetAsync(doc);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Firestore shared_places write skipped: " + e.Message);
                return false;
            }
        }

        public async void FetchOnlinePlaces(Action<bool, int, string> done)
        {
            int added = 0;
            bool anyOk = false;

            if (HasAwsEndpoint && Application.internetReachability != NetworkReachability.NotReachable)
            {
                try
                {
                    var resp = await Http.GetAsync(AwsEndpointUrl + "/places");
                    if (resp.IsSuccessStatusCode)
                    {
                        string json = await resp.Content.ReadAsStringAsync();
                        var parsed = JsonUtility.FromJson<AwsPlaceListResponse>(json);
                        if (parsed != null && parsed.places != null)
                        {
                            anyOk = true;
                            var list = parsed.places;
                            AppManager.RunOnMainThread(() =>
                            {
                                foreach (var rec in list)
                                {
                                    if (rec == null || string.IsNullOrEmpty(rec.id)) continue;
                                    var existing = AppManager.Destinations.GetCustomRecord(rec.id);
                                    if (existing == null || rec.updatedAtUtcTicks > existing.updatedAtUtcTicks)
                                    {
                                        AppManager.Destinations.UpsertCustomRecord(rec);
                                        added++;
                                    }
                                }
                            });
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SCAD NAV] AWS fetch failed: " + e.Message);
                }
            }

            try
            {
                var app = FirebaseApp.DefaultInstance;
                var auth = app != null ? FirebaseAuth.GetAuth(app) : null;
                var store = app != null ? FirebaseFirestore.GetInstance(app) : null;
                if (store != null && auth != null && auth.CurrentUser != null)
                {
                    var snap = await store.Collection("shared_places").GetSnapshotAsync();
                    anyOk = true;
                    var remoteRecords = new List<CustomClassroomRecord>();
                    foreach (var doc in snap.Documents)
                    {
                        try
                        {
                            string hashesCsv = doc.ContainsField("hashesCsv") ? doc.GetValue<string>("hashesCsv") : "";
                            remoteRecords.Add(new CustomClassroomRecord
                            {
                                id = doc.Id,
                                roomNumber = doc.ContainsField("roomNumber") ? doc.GetValue<string>("roomNumber") : doc.Id,
                                subject = doc.ContainsField("subject") ? doc.GetValue<string>("subject") : "",
                                category = doc.ContainsField("category") ? doc.GetValue<string>("category") : "classroom",
                                placeKind = doc.ContainsField("placeKind") ? doc.GetValue<string>("placeKind") : "Classroom",
                                floorId = doc.ContainsField("floorId") ? doc.GetValue<string>("floorId") : "G",
                                anchorNodeId = doc.ContainsField("anchorNodeId") ? doc.GetValue<string>("anchorNodeId") : "",
                                description = doc.ContainsField("description") ? doc.GetValue<string>("description") : "",
                                mediaType = doc.ContainsField("mediaType") ? doc.GetValue<string>("mediaType") : "",
                                cloudMediaUrl = doc.ContainsField("cloudMediaUrl") ? doc.GetValue<string>("cloudMediaUrl") : "",
                                videoFrameCount = doc.ContainsField("videoFrameCount") ? doc.GetValue<int>("videoFrameCount") : 0,
                                hashes = string.IsNullOrEmpty(hashesCsv) ? new string[0] : hashesCsv.Split(','),
                                updatedAtUtcTicks = doc.ContainsField("updatedAtUtcTicks") ? doc.GetValue<long>("updatedAtUtcTicks") : 0L,
                                createdBy = doc.ContainsField("createdBy") ? doc.GetValue<string>("createdBy") : ""
                            });
                        }
                        catch { }
                    }
                    AppManager.RunOnMainThread(() =>
                    {
                        foreach (var rec in remoteRecords)
                        {
                            var existing = AppManager.Destinations.GetCustomRecord(rec.id);
                            if (existing == null || rec.updatedAtUtcTicks > existing.updatedAtUtcTicks)
                            {
                                AppManager.Destinations.UpsertCustomRecord(rec);
                                added++;
                            }
                        }
                    });
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Firestore shared_places fetch skipped: " + e.Message);
            }

            AppManager.RunOnMainThread(() =>
            {
                string msg = anyOk
                    ? ("Online sync complete (" + added + " updated)")
                    : (HasAwsEndpoint ? "Could not reach AWS endpoint right now" : "Configure AWS URL or sign in for cloud sync");
                LastStatus = msg;
                if (Changed != null) Changed();
                if (done != null) done(anyOk, added, msg);
            });
        }

        public async void DeleteOnlinePlace(string id, Action<bool, string> done)
        {
            RemovePending(id);
            if (string.IsNullOrEmpty(id)) { if (done != null) done(true, ""); return; }
            bool ok = true;
            if (HasAwsEndpoint && Application.internetReachability != NetworkReachability.NotReachable)
            {
                try
                {
                    var resp = await Http.DeleteAsync(AwsEndpointUrl + "/places/" + Uri.EscapeDataString(id));
                    ok &= resp.IsSuccessStatusCode;
                }
                catch { ok = false; }
            }
            try
            {
                var app = FirebaseApp.DefaultInstance;
                var auth = app != null ? FirebaseAuth.GetAuth(app) : null;
                var store = app != null ? FirebaseFirestore.GetInstance(app) : null;
                if (store != null && auth != null && auth.CurrentUser != null)
                    await store.Collection("shared_places").Document(id).DeleteAsync();
            }
            catch { }
            AppManager.RunOnMainThread(() => { if (done != null) done(ok, ok ? "Removed" : "Removed locally"); });
        }

        public void FlushPendingQueue(Action<string> done)
        {
            var queue = JsonStore.Load<PendingQueueData>(PendingQueueFile);
            if (queue.items == null || queue.items.Count == 0)
            {
                if (done != null) done("No pending captures to upload");
                return;
            }
            var first = queue.items[0];
            PublishCapturedPlace(first.record, null, (ok, msg) =>
            {
                if (ok) FlushPendingQueue(done);
                else if (done != null) done(msg);
            });
        }

        void EnqueuePending(CustomClassroomRecord record, string pngPath)
        {
            var queue = JsonStore.Load<PendingQueueData>(PendingQueueFile);
            if (queue.items == null) queue.items = new List<PendingUpload>();
            for (int i = queue.items.Count - 1; i >= 0; i--)
                if (queue.items[i].record != null && queue.items[i].record.id == record.id)
                    queue.items.RemoveAt(i);
            queue.items.Add(new PendingUpload { record = record, localPngPath = pngPath ?? "" });
            JsonStore.Save(PendingQueueFile, queue);
        }

        void RemovePending(string placeId)
        {
            var queue = JsonStore.Load<PendingQueueData>(PendingQueueFile);
            if (queue.items == null) return;
            int before = queue.items.Count;
            for (int i = queue.items.Count - 1; i >= 0; i--)
                if (queue.items[i].record != null && queue.items[i].record.id == placeId)
                    queue.items.RemoveAt(i);
            if (queue.items.Count != before) JsonStore.Save(PendingQueueFile, queue);
        }
    }
}
