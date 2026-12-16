using UnityEngine;

namespace ElectricRide.Core
{
    /// <summary>
    /// Downloads the new APK with Android's download manager (progress in the notification
    /// bar too) and hands it to the system installer, which installs it over the game: same
    /// signing key, higher version number, the save is kept. Android always asks the player
    /// to confirm, and the first time to allow Electric Ride to install apps.
    /// Outside Android every call is a harmless no-op.
    /// </summary>
    public static class AndroidUpdateInstaller
    {
        public enum State { Idle, Running, Done, Failed }

        const string ApkMime = "application/vnd.android.package-archive";
        // android.app.DownloadManager constants
        const int StatusPending = 1, StatusRunning = 2, StatusPaused = 4, StatusSuccessful = 8, StatusFailed = 16;

        public static bool Supported => Application.platform == RuntimePlatform.Android;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject Activity => UnityEngine.Android.AndroidApplication.currentActivity;

        static AndroidJavaObject DownloadManager()
        {
            return Activity.Call<AndroidJavaObject>("getSystemService", "download");
        }

        static int SdkInt()
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                return version.GetStatic<int>("SDK_INT");
        }
#endif

        /// <summary>True when the game may open the system installer (always before Android 8).</summary>
        public static bool CanInstall()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (SdkInt() < 26) return true;
                using (var pm = Activity.Call<AndroidJavaObject>("getPackageManager"))
                    return pm.Call<bool>("canRequestPackageInstalls");
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] permission check failed: " + e.Message);
                return true;
            }
#else
            return true;
#endif
        }

        /// <summary>Opens the system page "Install unknown apps" for Electric Ride.</summary>
        public static void OpenInstallPermission()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.MANAGE_UNKNOWN_APP_SOURCES", uri))
                    Activity.Call("startActivity", intent);
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] cannot open the permission page: " + e.Message);
            }
#endif
        }

        /// <summary>Starts the download; returns its id (or -1).</summary>
        public static long StartDownload(string url, string fileName, string title)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                // a previous file of the same name would make the manager rename the new one
                using (var envClass = new AndroidJavaClass("android.os.Environment"))
                {
                    string dirName = envClass.GetStatic<string>("DIRECTORY_DOWNLOADS");
                    using (var dir = Activity.Call<AndroidJavaObject>("getExternalFilesDir", dirName))
                    {
                        if (dir != null)
                            using (var old = new AndroidJavaObject("java.io.File", dir, fileName))
                                if (old.Call<bool>("exists")) old.Call<bool>("delete");
                    }
                    using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                    using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", url))
                    using (var request = new AndroidJavaObject("android.app.DownloadManager$Request", uri))
                    {
                        request.Call<AndroidJavaObject>("setTitle", title);
                        request.Call<AndroidJavaObject>("setDescription", "Mise à jour d'Electric Ride");
                        request.Call<AndroidJavaObject>("setMimeType", ApkMime);
                        request.Call<AndroidJavaObject>("setNotificationVisibility", 1); // visible, and when done
                        request.Call<AndroidJavaObject>("setDestinationInExternalFilesDir", Activity, dirName, fileName);
                        using (var dm = DownloadManager())
                            return dm.Call<long>("enqueue", request);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] download failed to start: " + e.Message);
                return -1;
            }
#else
            return -1;
#endif
        }

        /// <summary>Where a download stands (progress 0..1).</summary>
        public static State Query(long id, out float progress)
        {
            progress = 0f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (id < 0) return State.Failed;
            try
            {
                using (var query = new AndroidJavaObject("android.app.DownloadManager$Query"))
                {
                    query.Call<AndroidJavaObject>("setFilterById", new long[] { id });
                    using (var dm = DownloadManager())
                    using (var cursor = dm.Call<AndroidJavaObject>("query", query))
                    {
                        if (cursor == null || !cursor.Call<bool>("moveToFirst")) return State.Failed;
                        int status = cursor.Call<int>("getInt", cursor.Call<int>("getColumnIndex", "status"));
                        long done = cursor.Call<long>("getLong", cursor.Call<int>("getColumnIndex", "bytes_so_far"));
                        long total = cursor.Call<long>("getLong", cursor.Call<int>("getColumnIndex", "total_size"));
                        cursor.Call("close");
                        if (total > 0) progress = Mathf.Clamp01((float)done / total);
                        if (status == StatusSuccessful) { progress = 1f; return State.Done; }
                        if (status == StatusFailed) return State.Failed;
                        return State.Running; // pending, running or paused (waiting for the network)
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] query failed: " + e.Message);
                return State.Failed;
            }
#else
            return State.Idle;
#endif
        }

        /// <summary>
        /// True when the downloaded APK is signed with the same key as the installed game
        /// (Android refuses to install over it otherwise). Unknown = true (the installer decides).
        /// </summary>
        public static bool SameSignature(string fileName)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var envClass = new AndroidJavaClass("android.os.Environment"))
                using (var dir = Activity.Call<AndroidJavaObject>("getExternalFilesDir", envClass.GetStatic<string>("DIRECTORY_DOWNLOADS")))
                using (var file = new AndroidJavaObject("java.io.File", dir, fileName))
                using (var pm = Activity.Call<AndroidJavaObject>("getPackageManager"))
                {
                    string path = file.Call<string>("getAbsolutePath");
                    const int GetSignatures = 0x40;
                    using (var archive = pm.Call<AndroidJavaObject>("getPackageArchiveInfo", path, GetSignatures))
                    using (var installed = pm.Call<AndroidJavaObject>("getPackageInfo", Activity.Call<string>("getPackageName"), GetSignatures))
                    {
                        if (archive == null || installed == null) return true;
                        var a = archive.Get<AndroidJavaObject[]>("signatures");
                        var b = installed.Get<AndroidJavaObject[]>("signatures");
                        if (a == null || b == null || a.Length == 0 || b.Length == 0) return true;
                        bool same = a[0].Call<string>("toCharsString") == b[0].Call<string>("toCharsString");
                        Debug.Log("[Update] signature of the new version: " + (same ? "same key" : "different key"));
                        return same;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] signature check skipped: " + e.Message);
                return true;
            }
#else
            return true;
#endif
        }

        /// <summary>Opens the system installer on the downloaded APK.</summary>
        public static bool Install(long id)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var dm = DownloadManager())
                using (var uri = dm.Call<AndroidJavaObject>("getUriForDownloadedFile", id))
                {
                    if (uri == null) return false;
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW"))
                    {
                        intent.Call<AndroidJavaObject>("setDataAndType", uri, ApkMime);
                        // FLAG_GRANT_READ_URI_PERMISSION | FLAG_ACTIVITY_NEW_TASK
                        intent.Call<AndroidJavaObject>("addFlags", 0x00000001 | 0x10000000);
                        Activity.Call("startActivity", intent);
                        return true;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[Update] installer failed: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
