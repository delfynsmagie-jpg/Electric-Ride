// Copied by CI into a throw-away project to let Unity resolve the package versions that
// match the installed editor. The resulting Packages/manifest.json is then committed.
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class PackageResolver
{
    static AddAndRemoveRequest request;

    static readonly string[] Required =
    {
        "com.unity.render-pipelines.universal",
        "com.unity.inputsystem",
        "com.unity.ugui",
        "com.unity.test-framework"
    };

    public static void Run()
    {
        Debug.Log("[Resolver] Unity " + Application.unityVersion);
        request = Client.AddAndRemove(Required, null);
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (request == null || !request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Success)
        {
            foreach (var p in request.Result)
                Debug.Log("[Resolver] " + p.name + "@" + p.version);
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError("[Resolver] " + (request.Error != null ? request.Error.message : "unknown error"));
            EditorApplication.Exit(1);
        }
    }
}
