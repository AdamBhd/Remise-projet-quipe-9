using System;
using System.IO;
using System.Linq;
using SeaWolf.Voice;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>GitLab CI entry point for a standalone Quest development APK.</summary>
public static class QuestApkBuild
{
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Start Unity with -buildTarget Android.");

        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();
        if (scenes.Length == 0 || scenes.Any(scene => !File.Exists(scene)))
            throw new BuildFailedException("The enabled build scene list is empty or contains missing scenes.");

        string outputDirectory = Path.GetFullPath("Builds/Android");
        Directory.CreateDirectory(outputDirectory);
        string outputPath = Path.Combine(outputDirectory, "SeaWolf-Quest3.apk");

        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.buildApkPerCpuArchitecture = false;
        PlayerSettings.Android.splitApplicationBinary = false;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        EditorUserBuildSettings.development = true;

        string pipelineNumber = Environment.GetEnvironmentVariable("CI_PIPELINE_IID");
        if (!int.TryParse(pipelineNumber, out int versionCode) || versionCode <= 0)
            throw new BuildFailedException("CI_PIPELINE_IID must be a positive Android version code.");
        PlayerSettings.Android.bundleVersionCode = versionCode;
        ConfigureSigning();

        // The checked-in voice template defaults to PC localhost. A standalone
        // headset needs LAN mode; its address can also be changed in the game menu.
        var voice = Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
        if (voice == null)
            throw new BuildFailedException("The Pipecat voice configuration asset is missing.");
        string originalVoice = JsonUtility.ToJson(voice);
        try
        {
            voice.connectionMode = PipecatConnectionMode.LocalNetwork;
            voice.lanServerAddress = RequiredVariable("PIPECAT_LAN_SERVER_ADDRESS");
            PipecatClientConfig.ApplyConnectionMode(voice);
            PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(voice, BuildTarget.Android);
            EditorUtility.SetDirty(voice);
            AssetDatabase.SaveAssets();

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                // Existing voice policy allows HTTP LAN access only in development builds.
                options = BuildOptions.Development | BuildOptions.CompressWithLz4HC
            });
            if (report == null || report.summary.result != BuildResult.Succeeded ||
                !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                throw new BuildFailedException("Quest APK build failed. See Logs/quest-build.log.");

            File.WriteAllText(Path.Combine(outputDirectory, "build-info.txt"),
                $"Commit: {RequiredVariable("CI_COMMIT_SHA")}\n" +
                $"Pipeline: {RequiredVariable("CI_PIPELINE_URL")}\n" +
                $"Unity: {Application.unityVersion}\n" +
                $"Android version code: {versionCode}\n" +
                $"Target: Quest 3 / Android ARM64 / IL2CPP / development APK\n" +
                $"Voice LAN host: {voice.lanServerAddress}\n" +
                $"Scenes: {string.Join(", ", scenes)}\n");
            Debug.Log($"Quest APK built: {outputPath} ({report.summary.totalSize} bytes)");
        }
        finally
        {
            JsonUtility.FromJsonOverwrite(originalVoice, voice);
            EditorUtility.SetDirty(voice);
            AssetDatabase.SaveAssets();
        }
    }

    private static void ConfigureSigning()
    {
        string keystore = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_FILE");
        if (string.IsNullOrWhiteSpace(keystore))
        {
            PlayerSettings.Android.useCustomKeystore = false;
            Debug.Log("Using Unity's development signing key for sideloading.");
            return;
        }

        if (!File.Exists(keystore))
            throw new BuildFailedException("ANDROID_KEYSTORE_FILE does not point to a readable keystore.");
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
        PlayerSettings.Android.keystorePass = RequiredVariable("ANDROID_KEYSTORE_PASSWORD");
        PlayerSettings.Android.keyaliasName = RequiredVariable("ANDROID_KEY_ALIAS");
        PlayerSettings.Android.keyaliasPass = RequiredVariable("ANDROID_KEY_ALIAS_PASSWORD");
    }

    private static string RequiredVariable(string name)
    {
        string value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            throw new BuildFailedException("Missing CI/CD variable: " + name);
        return value;
    }
}
