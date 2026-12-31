#if UNITY_EDITOR_OSX && UNITY_6000_3_28
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Afterfall.EditorTools
{
    /// <summary>Prepare the Apple silicon Editor plug-in on first import, including projects opened directly from Hub.</summary>
    internal static class MacEditorThreads
    {
        private const string Plugin = "Assets/_Afterfall/Scripts/Editor/AfterfallMonoExit.dylib";
        private const string Source = "tools/mac-editor/MonoThreadExit";

        [InitializeOnLoadMethod]
        private static void Prepare()
        {
            if (Application.unityVersion != "6000.3.28f1" || AssetDatabase.IsAssetImportWorkerProcess() ||
                RuntimeInformation.ProcessArchitecture != Architecture.Arm64) return;
            if (File.Exists(Plugin) && File.Exists(Plugin + ".meta") &&
                File.GetLastWriteTimeUtc(Plugin) >= File.GetLastWriteTimeUtc(Source + ".cpp") &&
                File.GetLastWriteTimeUtc(Plugin) >= File.GetLastWriteTimeUtc("tools/mac-editor/prepare.sh") &&
                File.GetLastWriteTimeUtc(Plugin + ".meta") >= File.GetLastWriteTimeUtc(Source + ".meta")) return;

            var start = new ProcessStartInfo("/bin/bash", "tools/mac-editor/prepare.sh \"" + EditorApplication.applicationContentsPath + "\"")
            {
                WorkingDirectory = Path.GetDirectoryName(Application.dataPath),
                UseShellExecute = false,
                RedirectStandardError = true
            };
            using var build = Process.Start(start);
            string errors = build.StandardError.ReadToEnd();
            build.WaitForExit();
            if (build.ExitCode != 0) Debug.LogError("[Afterfall] Mac Editor plug-in build failed. " + errors);
        }
    }
}
#endif
