using System;
using System.IO;
using System.Xml;
using SeaWolf.Voice;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

public sealed class PipecatVoiceBuildPolicy : IPreprocessBuildWithReport
{
    public int callbackOrder => 100;
    internal static bool AndroidDevelopmentBuildValidated { get; private set; }

    public void OnPreprocessBuild(BuildReport report)
    {
        AndroidDevelopmentBuildValidated = false;
        var template = Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
        if (template == null) return;
        var config = UnityEngine.Object.Instantiate(template);
        try
        {
            Uri endpoint = ValidateConfigurationForTarget(config, report.summary.platform);
            if (endpoint.Scheme == Uri.UriSchemeHttp && (report.summary.options & BuildOptions.Development) == 0)
                throw new BuildFailedException("These Pipecat test modes use HTTP. Enable Development Build; release builds require a separate trusted HTTPS deployment.");
            AndroidDevelopmentBuildValidated = report.summary.platform == BuildTarget.Android &&
                (report.summary.options & BuildOptions.Development) != 0;
        }
        finally { UnityEngine.Object.DestroyImmediate(config); }
    }

    public static Uri ValidateConfigurationForTarget(PipecatClientConfig config, BuildTarget target)
    {
        if (config == null) throw new BuildFailedException("Pipecat configuration is missing.");
        if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneLinux64 &&
            target != BuildTarget.StandaloneOSX && target != BuildTarget.Android)
            throw new BuildFailedException("Pipecat voice supports Windows x64, Linux x64, Apple Silicon macOS, and Android ARM64 builds. Unsupported target: " + target);
        if (target == BuildTarget.Android && config.connectionMode != PipecatConnectionMode.LocalNetwork)
            throw new BuildFailedException("Pipecat: select Quest to Laptop (LAN), then set the laptop address before building a standalone Quest app.");
        PipecatClientConfig.ApplyConnectionMode(config);
        if (!config.TryGetOfferUri(out Uri endpoint, out string error)) throw new BuildFailedException(error);
        return endpoint;
    }

    // Called by Android's Gradle hook, and callable independently for XML validation.
    public static void ApplyAndroidDevelopmentPolicy(string manifestPath, bool developmentBuild)
    {
        if (!developmentBuild)
            throw new BuildFailedException("Pipecat runtime LAN address selection requires a Development Build. Release builds need trusted HTTPS.");
        const string android = "http://schemas.android.com/apk/res/android";
        var manifest = new XmlDocument { XmlResolver = null };
        manifest.Load(manifestPath);
        var application = manifest.DocumentElement?.SelectSingleNode("application") as XmlElement;
        if (application == null) throw new BuildFailedException("Pipecat: generated Android manifest has no application element.");
        string existing = application.GetAttribute("networkSecurityConfig", android);
        const string reference = "@xml/pipecat_network_security_config";
        if (!string.IsNullOrEmpty(existing) && existing != reference)
            throw new BuildFailedException("Pipecat: an existing Android network security policy must be merged explicitly; it will not be replaced.");
        var attribute = manifest.CreateAttribute("android", "networkSecurityConfig", android);
        attribute.Value = reference;
        application.SetAttributeNode(attribute);
        // Android cannot express private-IP ranges in domain rules. This development-only
        // policy permits runtime host changes; PipecatClientConfig still validates LAN targets,
        // Unity keeps DevelopmentOnly HTTP, and preprocessing rejects release HTTP builds.
        string resourceFolder = Path.Combine(Path.GetDirectoryName(manifestPath), "res", "xml");
        Directory.CreateDirectory(resourceFolder);
        var policy = new XmlDocument { XmlResolver = null };
        var security = policy.CreateElement("network-security-config");
        policy.AppendChild(security);
        var baseline = policy.CreateElement("base-config");
        baseline.SetAttribute("cleartextTrafficPermitted", "true");
        security.AppendChild(baseline);
        policy.Save(Path.Combine(resourceFolder, "pipecat_network_security_config.xml"));
        manifest.Save(manifestPath);
    }
}

#if UNITY_ANDROID
public sealed class PipecatVoiceAndroidPolicy : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 1000;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var template = Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
        if (template == null) return;
        var config = UnityEngine.Object.Instantiate(template);
        try
        {
            Uri endpoint = PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, BuildTarget.Android);
            if (endpoint.Scheme == Uri.UriSchemeHttp)
                PipecatVoiceBuildPolicy.ApplyAndroidDevelopmentPolicy(Path.Combine(path, "src", "main", "AndroidManifest.xml"),
                    PipecatVoiceBuildPolicy.AndroidDevelopmentBuildValidated);
        }
        finally { UnityEngine.Object.DestroyImmediate(config); }
    }
}
#endif