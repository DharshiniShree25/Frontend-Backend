using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;
using SCADNav.Core;
using SCADNav.Data;

namespace SCADNav.Managers
{
    /// <summary>Firebase account sign-in and per-user recovery backup for SCAD NAV.</summary>
    public class CloudAccountService : MonoBehaviour
    {
        public class FeedbackItem
        {
            public string id;
            public string userId;
            public string category;
            public string message;
            public string contactEmail;
            public string ownerReply;
            public long createdAtUtcTicks;
            public long repliedAtUtcTicks;
        }

        public static CloudAccountService Instance { get; private set; }
        public event Action Changed;

        FirebaseAuth _auth;
        FirebaseFirestore _store;
        string _verificationId;
        bool _ready;
        bool _syncing;
        bool _applyingRemote;
        string _status = "Connecting to secure account service…";

        public bool Ready { get { return _ready; } }
        public string Status { get { return _status; } }
        public FirebaseUser CurrentUser { get { return _auth != null ? _auth.CurrentUser : null; } }
        public bool IsSignedIn { get { return CurrentUser != null; } }
        public bool IsSupportAddress
        {
            get { return CurrentUser != null && string.Equals(CurrentUser.Email, FeedbackSupport.Email, StringComparison.OrdinalIgnoreCase); }
        }
        public bool IsFeedbackOwner
        {
            get
            {
                var user = CurrentUser;
                return IsSupportAddress && user.IsEmailVerified;
            }
        }

        public static CloudAccountService Create(Transform parent)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Cloud Account Service");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<CloudAccountService>();
            // AppManager is the persistent root; this child inherits its lifetime.
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                if (this == null) return;
                if (task.IsFaulted || task.IsCanceled || task.Result != DependencyStatus.Available)
                {
                    _status = "Firebase is not ready. Check the Unity Console and Android setup.";
                    Notify();
                    return;
                }
                try
                {
                    var app = FirebaseApp.DefaultInstance;
                    if (app == null || app.Options == null || string.IsNullOrEmpty(app.Options.AppId) || string.IsNullOrEmpty(app.Options.ProjectId))
                    {
                        _status = "Add your Firebase project configuration to enable accounts.";
                        Notify();
                        return;
                    }
                    _auth = FirebaseAuth.GetAuth(app);
                    _store = FirebaseFirestore.GetInstance(app);
                    _auth.StateChanged += OnAuthStateChanged;
                    _ready = true;
                    _status = _auth.CurrentUser == null ? "Sign in to back up your campus data." : "Account connected. Checking your backup…";
                    Notify();
                    if (_auth.CurrentUser != null) RestoreOrCreateBackup();
                }
                catch (Exception e)
                {
                    _status = "Firebase setup needs attention: " + Friendly(e);
                    Debug.LogWarning("[SCAD NAV] Firebase setup: " + e);
                    Notify();
                }
            }));
        }

        void OnDestroy()
        {
            if (_auth != null) _auth.StateChanged -= OnAuthStateChanged;
            if (Instance == this) Instance = null;
        }

        void OnAuthStateChanged(object sender, EventArgs args)
        {
            if (_auth == null) return;
            if (_auth.CurrentUser != null)
            {
                _status = "Account connected. Checking your backup…";
                RestoreOrCreateBackup();
            }
            else _status = "Signed out. Your local campus data is still on this device.";
            Notify();
        }

        public void CreateEmailAccount(string email, string password, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            _auth.CreateUserWithEmailAndPasswordAsync(email.Trim(), password).ContinueWith(task =>
            {
                if (task.IsFaulted || task.IsCanceled) { CompleteAuth(task, done, "Account created."); return; }
                task.Result.User.SendEmailVerificationAsync().ContinueWith(verifyTask => AppManager.RunOnMainThread(() =>
                    Finish(done, true, verifyTask.IsFaulted
                        ? "Account created. Could not send the verification email; try signing in and requesting it again."
                        : "Account created. Check your inbox and verify your email.")));
            });
        }

        public void SignInEmail(string email, string password, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            _auth.SignInWithEmailAndPasswordAsync(email.Trim(), password).ContinueWith(task =>
                CompleteAuth(task, done, "Signed in."));
        }

        public void SendPasswordReset(string email, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            _auth.SendPasswordResetEmailAsync(email.Trim()).ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                if (task.IsFaulted || task.IsCanceled) Finish(done, false, Friendly(task.Exception));
                else Finish(done, true, "Password reset email sent. Check your inbox.");
            }));
        }

        public void StartPhoneVerification(string phone, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            if (string.IsNullOrWhiteSpace(phone) || !phone.Trim().StartsWith("+"))
            {
                Finish(done, false, "Enter the phone number with its country code, for example +91…");
                return;
            }
            try
            {
                var provider = PhoneAuthProvider.GetInstance(_auth);
                provider.VerifyPhoneNumber(new PhoneAuthOptions
                {
                    PhoneNumber = phone.Trim(),
                    TimeoutInMilliseconds = 60000,
                    ForceResendingToken = null
                },
                credential =>
                {
                    _auth.SignInAndRetrieveDataWithCredentialAsync(credential).ContinueWith(task =>
                        CompleteAuth(task, done, "Phone verified and signed in."));
                },
                error => AppManager.RunOnMainThread(() => Finish(done, false, "Phone verification failed: " + error)),
                (verificationId, token) => AppManager.RunOnMainThread(() =>
                {
                    _verificationId = verificationId;
                    Finish(done, true, "Verification code sent by SMS. Enter it below. Standard SMS rates may apply.");
                }),
                verificationId => AppManager.RunOnMainThread(() =>
                {
                    _verificationId = verificationId;
                    Notify();
                }));
                Finish(done, true, "Requesting SMS verification…");
            }
            catch (Exception e) { Finish(done, false, "Phone verification failed: " + Friendly(e)); }
        }

        public void VerifyPhoneCode(string code, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            if (string.IsNullOrEmpty(_verificationId)) { Finish(done, false, "Request a verification code first."); return; }
            if (string.IsNullOrWhiteSpace(code)) { Finish(done, false, "Enter the SMS verification code."); return; }
            try
            {
                var credential = PhoneAuthProvider.GetInstance(_auth).GetCredential(_verificationId, code.Trim());
                _auth.SignInAndRetrieveDataWithCredentialAsync(credential).ContinueWith(task =>
                    CompleteAuth(task, done, "Phone verified and signed in."));
            }
            catch (Exception e) { Finish(done, false, "Could not verify that code: " + Friendly(e)); }
        }

        public void SignOut()
        {
            if (_auth == null) return;
            _auth.SignOut();
            _status = "Signed out. Your local campus data is still on this device.";
            Notify();
        }

        public void SyncNow(Action<bool, string> done)
        {
            if (!IsSignedIn || !_ready) { Finish(done, false, "Sign in before syncing your backup."); return; }
            PushLocal(done);
        }

        public void SubmitFeedback(string feedbackId, string category, string message, string contactEmail, long createdAtUtcTicks, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            if (!IsSignedIn || _store == null) { Finish(done, false, "Sign in to add this report to your in-app reply history."); return; }
            string id = string.IsNullOrEmpty(feedbackId) ? "fb_" + Guid.NewGuid().ToString("N") : feedbackId;
            var fields = new Dictionary<string, object>
            {
                { "userId", CurrentUser.UserId },
                { "category", category ?? "Feedback" },
                { "message", message ?? "" },
                { "contactEmail", contactEmail ?? "" },
                { "ownerReply", "" },
                { "createdAtUtcTicks", createdAtUtcTicks > 0 ? createdAtUtcTicks : DateTime.UtcNow.Ticks },
                { "repliedAtUtcTicks", 0L },
                { "status", "new" }
            };
            _store.Collection("feedback").Document(id).SetAsync(fields).ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                if (task.IsFaulted || task.IsCanceled) Finish(done, false, "Saved on this device, but cloud reply tracking failed. Check Firestore rules.");
                else Finish(done, true, "Feedback sent. You can follow owner replies in Feedback history.");
            }));
        }

        public void LoadFeedback(bool ownerInbox, Action<bool, List<FeedbackItem>, string> done)
        {
            if (!CanUse((ok, message) => { if (!ok && done != null) done(false, new List<FeedbackItem>(), message); })) return;
            if (!IsSignedIn || _store == null)
            {
                if (done != null) done(false, new List<FeedbackItem>(), "Sign in to sync feedback and replies.");
                return;
            }
            if (ownerInbox && !IsFeedbackOwner)
            {
                if (done != null) done(false, new List<FeedbackItem>(), "Only the verified SCAD NAV feedback owner can open the inbox.");
                return;
            }
            Query query = _store.Collection("feedback");
            if (!ownerInbox) query = query.WhereEqualTo("userId", CurrentUser.UserId);
            query.GetSnapshotAsync().ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                if (task.IsFaulted || task.IsCanceled)
                {
                    if (done != null) done(false, new List<FeedbackItem>(), "Could not load feedback history. Check Firestore rules and internet.");
                    return;
                }
                var results = new List<FeedbackItem>();
                foreach (var doc in task.Result.Documents)
                {
                    try
                    {
                        results.Add(new FeedbackItem
                        {
                            id = doc.Id,
                            userId = doc.GetValue<string>("userId"),
                            category = doc.GetValue<string>("category"),
                            message = doc.GetValue<string>("message"),
                            contactEmail = doc.GetValue<string>("contactEmail"),
                            ownerReply = doc.GetValue<string>("ownerReply"),
                            createdAtUtcTicks = doc.GetValue<long>("createdAtUtcTicks"),
                            repliedAtUtcTicks = doc.GetValue<long>("repliedAtUtcTicks")
                        });
                    }
                    catch (Exception e) { Debug.LogWarning("[SCAD NAV] Ignored invalid feedback record: " + e.Message); }
                }
                results.Sort((a, b) => b.createdAtUtcTicks.CompareTo(a.createdAtUtcTicks));
                if (done != null) done(true, results, "Feedback history updated.");
            }));
        }

        public void ReplyToFeedback(string feedbackId, string reply, Action<bool, string> done)
        {
            if (!CanUse(done)) return;
            if (!IsFeedbackOwner || _store == null) { Finish(done, false, "Replying requires the verified support account."); return; }
            if (string.IsNullOrWhiteSpace(feedbackId) || string.IsNullOrWhiteSpace(reply))
            {
                Finish(done, false, "Write a reply first.");
                return;
            }
            var updates = new Dictionary<string, object>
            {
                { "ownerReply", reply.Trim() },
                { "repliedAtUtcTicks", DateTime.UtcNow.Ticks },
                { "status", "replied" }
            };
            _store.Collection("feedback").Document(feedbackId).UpdateAsync(updates).ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                if (task.IsFaulted || task.IsCanceled) Finish(done, false, "Reply could not be saved. Check the owner-only Firestore rule.");
                else Finish(done, true, "Reply saved to the user's feedback history.");
            }));
        }

        public void ScheduleSync()
        {
            if (_applyingRemote || !IsSignedIn || !_ready) return;
            CancelInvoke("PushLocalIfSignedIn");
            Invoke("PushLocalIfSignedIn", 2f);
        }

        void PushLocalIfSignedIn() { if (IsSignedIn && !_applyingRemote) PushLocal(null); }

        void PushLocal(Action<bool, string> done)
        {
            if (_syncing) { if (done != null) Finish(done, false, "A backup sync is already running."); return; }
            if (!IsSignedIn || _store == null) { if (done != null) Finish(done, false, "Sign in before syncing your backup."); return; }
            _syncing = true;
            _status = "Saving your backup securely…";
            Notify();
            var user = _auth.CurrentUser;
            var refDoc = _store.Collection("users").Document(user.UserId).Collection("backups").Document("scadnav");
            var data = ExportBackup();
            var fields = new Dictionary<string, object> { { "schemaVersion", data.schemaVersion }, { "json", JsonUtility.ToJson(data) } };
            refDoc.SetAsync(fields).ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                _syncing = false;
                if (task.IsFaulted || task.IsCanceled)
                {
                    _status = "Backup could not be saved. Check your internet connection and Firestore rules.";
                    if (done != null) Finish(done, false, Friendly(task.Exception));
                }
                else
                {
                    _status = "Backup saved to your account.";
                    if (done != null) Finish(done, true, _status);
                }
                Notify();
            }));
        }

        void RestoreOrCreateBackup()
        {
            if (!IsSignedIn || _store == null || _syncing) return;
            _syncing = true;
            var refDoc = _store.Collection("users").Document(_auth.CurrentUser.UserId).Collection("backups").Document("scadnav");
            refDoc.GetSnapshotAsync().ContinueWith(task => AppManager.RunOnMainThread(() =>
            {
                _syncing = false;
                if (task.IsFaulted || task.IsCanceled)
                {
                    _status = "Signed in, but backup access failed. Check Firestore setup and security rules.";
                    Debug.LogWarning("[SCAD NAV] Backup restore failed: " + task.Exception);
                    Notify();
                    return;
                }
                var snapshot = task.Result;
                if (snapshot == null || !snapshot.Exists || !snapshot.ContainsField("json"))
                {
                    _status = "No cloud backup yet. Saving this device’s data to your account…";
                    Notify();
                    PushLocal(null);
                    return;
                }
                try
                {
                    var backup = JsonUtility.FromJson<UserBackupData>(snapshot.GetValue<string>("json"));
                    if (backup == null || backup.schemaVersion < 1) throw new InvalidOperationException("This backup format is not supported.");
                    backup = MergeWithLocal(backup, ExportBackup());
                    _applyingRemote = true;
                    if (AppManager.Favorites != null) AppManager.Favorites.ImportJson(backup.favoritesJson);
                    if (AppManager.History != null) AppManager.History.ImportJson(backup.historyJson);
                    if (AppManager.Search != null) AppManager.Search.ImportJson(backup.recentSearchesJson);
                    if (AppManager.Settings != null) AppManager.Settings.ImportJson(backup.settingsJson);
                    _applyingRemote = false;
                    _status = "Your campus data has been restored from your account.";
                    Notify();
                    PushLocal(null); // persist any local favourites/history/searches merged during recovery
                }
                catch (Exception e)
                {
                    _applyingRemote = false;
                    _status = "Could not restore this backup: " + Friendly(e);
                    Notify();
                }
            }));
        }

        UserBackupData ExportBackup()
        {
            return new UserBackupData
            {
                schemaVersion = 1,
                favoritesJson = AppManager.Favorites != null ? AppManager.Favorites.ExportJson() : "{}",
                historyJson = AppManager.History != null ? AppManager.History.ExportJson() : "{}",
                recentSearchesJson = AppManager.Search != null ? AppManager.Search.ExportJson() : "{}",
                settingsJson = AppManager.Settings != null ? AppManager.Settings.ExportJson() : "{}",
                savedAtUtcTicks = DateTime.UtcNow.Ticks
            };
        }

        static UserBackupData MergeWithLocal(UserBackupData remote, UserBackupData local)
        {
            var result = new UserBackupData
            {
                schemaVersion = 1,
                settingsJson = remote.settingsJson, // account settings are the source of truth across devices
                savedAtUtcTicks = DateTime.UtcNow.Ticks
            };
            var remoteFavorites = Parse<FavoritesData>(remote.favoritesJson);
            var localFavorites = Parse<FavoritesData>(local.favoritesJson);
            var favorites = new FavoritesData();
            AppendDistinct(favorites.destinationIds, remoteFavorites.destinationIds, StringComparer.Ordinal);
            AppendDistinct(favorites.destinationIds, localFavorites.destinationIds, StringComparer.Ordinal);
            result.favoritesJson = JsonUtility.ToJson(favorites);

            var remoteHistory = Parse<HistoryData>(remote.historyJson);
            var localHistory = Parse<HistoryData>(local.historyJson);
            var history = new HistoryData();
            var seenTicks = new HashSet<long>();
            if (remoteHistory.entries != null)
                foreach (var entry in remoteHistory.entries) AddHistory(history, seenTicks, entry);
            if (localHistory.entries != null)
                foreach (var entry in localHistory.entries) AddHistory(history, seenTicks, entry);
            history.entries.Sort((a, b) => b.timestampUtcTicks.CompareTo(a.timestampUtcTicks));
            if (history.entries.Count > 50) history.entries.RemoveRange(50, history.entries.Count - 50);
            result.historyJson = JsonUtility.ToJson(history);

            var remoteSearches = Parse<RecentSearchData>(remote.recentSearchesJson);
            var localSearches = Parse<RecentSearchData>(local.recentSearchesJson);
            var searches = new RecentSearchData();
            AppendDistinct(searches.queries, remoteSearches.queries, StringComparer.OrdinalIgnoreCase);
            AppendDistinct(searches.queries, localSearches.queries, StringComparer.OrdinalIgnoreCase);
            if (searches.queries.Count > 8) searches.queries.RemoveRange(8, searches.queries.Count - 8);
            result.recentSearchesJson = JsonUtility.ToJson(searches);
            return result;
        }

        static T Parse<T>(string json) where T : class, new()
        {
            try { return string.IsNullOrEmpty(json) ? new T() : (JsonUtility.FromJson<T>(json) ?? new T()); }
            catch (Exception) { return new T(); }
        }

        static void AppendDistinct(List<string> target, List<string> source, StringComparer comparer)
        {
            if (source == null) return;
            foreach (var value in source)
                if (!string.IsNullOrEmpty(value) && !target.Exists(existing => comparer.Equals(existing, value))) target.Add(value);
        }

        static void AddHistory(HistoryData target, HashSet<long> seen, HistoryEntry entry)
        {
            if (entry != null && seen.Add(entry.timestampUtcTicks)) target.entries.Add(entry);
        }

        void CompleteAuth(Task<AuthResult> task, Action<bool, string> done, string success)
        {
            AppManager.RunOnMainThread(() =>
            {
                if (task.IsFaulted || task.IsCanceled) Finish(done, false, Friendly(task.Exception));
                else Finish(done, true, success);
            });
        }

        bool CanUse(Action<bool, string> done)
        {
            if (!_ready) { Finish(done, false, string.IsNullOrEmpty(_status) ? "Account service is not ready." : _status); return false; }
            return true;
        }

        void Finish(Action<bool, string> done, bool success, string message)
        {
            _status = message;
            if (done != null) done(success, message);
            Notify();
        }

        void Notify() { if (Changed != null) Changed(); }

        static string Friendly(Exception e)
        {
            if (e == null) return "Please check your details and try again.";
            string m = e.GetBaseException().Message;
            if (m.IndexOf("email address is badly formatted", StringComparison.OrdinalIgnoreCase) >= 0) return "Enter a valid email address.";
            if (m.IndexOf("password is invalid", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("wrong-password", StringComparison.OrdinalIgnoreCase) >= 0) return "The email or password is incorrect.";
            if (m.IndexOf("network", StringComparison.OrdinalIgnoreCase) >= 0) return "Network error. Check your internet connection and try again.";
            return m;
        }
    }
}
