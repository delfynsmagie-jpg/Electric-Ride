using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ElectricRide.Core
{
    /// <summary>
    /// Looks for a newer version on the project's GitHub releases at launch. The game is
    /// signed with the same key on every build, so the new APK installs over the old one
    /// (no uninstall, the save is kept); Android still asks the player to confirm.
    /// </summary>
    public static class UpdateService
    {
        public const string Repository = "delfynsmagie-jpg/Electric-Ride";
        public const string ReleasesApi = "https://api.github.com/repos/" + Repository + "/releases?per_page=6";

        [Serializable]
        public class Asset
        {
            public string name;
            public string browser_download_url;
            public long size;
        }

        [Serializable]
        public class Release
        {
            public string tag_name;
            public string html_url;
            public string body;
            public bool draft;
            public Asset[] assets;
        }

        [Serializable]
        class ReleaseList
        {
            public Release[] items;
        }

        /// <summary>A newer version the player can install.</summary>
        public sealed class Info
        {
            public string version, notes, downloadUrl, pageUrl, fileName;
            public long sizeBytes;
            public string SizeText => sizeBytes > 0 ? Mathf.RoundToInt(sizeBytes / 1048576f) + " Mo" : "";
        }

        /// <summary>"v0.2.31" or "0.2.31" -> comparable numbers; null when not a version.</summary>
        public static int[] Parse(string version)
        {
            if (string.IsNullOrEmpty(version)) return null;
            string v = version.Trim().TrimStart('v', 'V');
            var parts = v.Split('.');
            var nums = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                // "31-beta" -> 31
                string digits = "";
                foreach (char ch in parts[i])
                {
                    if (ch < '0' || ch > '9') break;
                    digits += ch;
                }
                if (digits.Length == 0 || !int.TryParse(digits, out nums[i])) return null;
            }
            return nums;
        }

        /// <summary>&gt; 0 when a is newer than b.</summary>
        public static int Compare(string a, string b)
        {
            var x = Parse(a);
            var y = Parse(b);
            if (x == null || y == null) return 0;
            int n = Mathf.Max(x.Length, y.Length);
            for (int i = 0; i < n; i++)
            {
                int xi = i < x.Length ? x[i] : 0, yi = i < y.Length ? y[i] : 0;
                if (xi != yi) return xi > yi ? 1 : -1;
            }
            return 0;
        }

        /// <summary>The newest release with a file for this platform, if newer than <paramref name="current"/>.</summary>
        public static Info Pick(string releasesJson, string current, bool android)
        {
            if (string.IsNullOrEmpty(releasesJson)) return null;
            ReleaseList list;
            try { list = JsonUtility.FromJson<ReleaseList>("{\"items\":" + releasesJson + "}"); }
            catch (Exception) { return null; }
            if (list == null || list.items == null) return null;
            Info best = null;
            foreach (var r in list.items)
            {
                if (r == null || r.draft || r.assets == null || Compare(r.tag_name, current) <= 0) continue;
                if (best != null && Compare(r.tag_name, best.version) <= 0) continue;
                foreach (var a in r.assets)
                {
                    if (a == null || string.IsNullOrEmpty(a.name)) continue;
                    bool match = android ? a.name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
                                         : a.name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
                    if (!match) continue;
                    best = new Info
                    {
                        version = r.tag_name.TrimStart('v', 'V'),
                        notes = Notes(r.body),
                        downloadUrl = a.browser_download_url,
                        pageUrl = r.html_url,
                        fileName = a.name,
                        sizeBytes = a.size,
                    };
                    break;
                }
            }
            return best;
        }

        /// <summary>The "Nouveautés :" line of the release notes, if there is one.</summary>
        public static string Notes(string body)
        {
            if (string.IsNullOrEmpty(body)) return "";
            foreach (var raw in body.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("Nouveautés", StringComparison.OrdinalIgnoreCase))
                {
                    int colon = line.IndexOf(':');
                    string text = colon >= 0 ? line.Substring(colon + 1).Trim() : line;
                    return text.Length > 260 ? text.Substring(0, 257) + "…" : text;
                }
            }
            return "";
        }

        /// <summary>Asks GitHub for the releases; calls back with a newer version or null (offline, up to date).</summary>
        public static IEnumerator Check(string current, bool android, Action<Info> done)
        {
            using (var req = UnityWebRequest.Get(ReleasesApi))
            {
                req.timeout = 12;
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("User-Agent", "ElectricRide/" + current);
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.Log("[Update] no answer: " + req.error);
                    done?.Invoke(null);
                    yield break;
                }
                var info = Pick(req.downloadHandler.text, current, android);
                Debug.Log(info != null ? "[Update] v" + info.version + " available (this is v" + current + ")" : "[Update] up to date (v" + current + ")");
                done?.Invoke(info);
            }
        }
    }
}
