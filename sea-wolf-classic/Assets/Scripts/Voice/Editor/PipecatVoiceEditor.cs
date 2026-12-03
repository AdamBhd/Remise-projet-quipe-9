using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SeaWolf.Voice.Editor
{
    /// <summary>Explicit test-mode selection; the same Pipecat listener serves both modes.</summary>
    public static class PipecatVoiceEditor
    {
        private const string MenuRoot = "SeaWolf/Voice/";
        private const string SameComputerMenu = MenuRoot + "Connection Mode/Same Computer";
        private const string LanMenu = MenuRoot + "Connection Mode/Quest to Laptop (LAN)";
        private const string ConfigAssetPath = "Assets/Resources/Voice/PipecatClientConfig.asset";

        [MenuItem(SameComputerMenu, false, 1)]
        public static void SelectSameComputer() => SelectMode(PipecatConnectionMode.SameComputer);
        [MenuItem(LanMenu, false, 2)]
        public static void SelectLocalNetwork() => SelectMode(PipecatConnectionMode.LocalNetwork);

        [MenuItem(SameComputerMenu, true)]
        private static bool ValidateSameComputer() => UpdateModeCheck(SameComputerMenu, PipecatConnectionMode.SameComputer);
        [MenuItem(LanMenu, true)]
        private static bool ValidateLocalNetwork() => UpdateModeCheck(LanMenu, PipecatConnectionMode.LocalNetwork);

        private static bool UpdateModeCheck(string menu, PipecatConnectionMode mode)
        {
            var config = AssetDatabase.LoadAssetAtPath<PipecatClientConfig>(ConfigAssetPath);
            Menu.SetChecked(menu, config != null && config.connectionMode == mode);
            return config != null;
        }

        private static void SelectMode(PipecatConnectionMode mode)
        {
            var config = DefaultConfiguration();
            if (config == null) return;
            string host = config.lanServerAddress;
            if (mode == PipecatConnectionMode.LocalNetwork && string.IsNullOrWhiteSpace(host) &&
                !TryGetThisLaptopAddress(out host, out string error))
            {
                SaveConnectionSelection(config, mode, "");
                SelectConfiguration();
                EditorUtility.DisplayDialog("Pipecat LAN address", error + "\n\nLAN mode is selected. Enter the Pipecat laptop's LAN address in the configuration Inspector.", "OK");
                return;
            }
            SaveConnectionSelection(config, mode, host);
        }

        public static bool SaveConnectionSelection(PipecatClientConfig config, PipecatConnectionMode mode, string host)
        {
            var effective = UnityEngine.Object.Instantiate(config);
            try
            {
                effective.connectionMode = mode;
                effective.lanServerAddress = (host ?? "").Trim();
                PipecatClientConfig.ApplyConnectionMode(effective);
                // LAN selection can remain incomplete; the Inspector exposes its host for correction.
                // Runtime validation keeps an invalid LAN selection yellow instead of connecting locally.
                bool lanSelection = mode == PipecatConnectionMode.LocalNetwork;
                if (!effective.TryGetOfferUri(out _, out string error) && !lanSelection)
                {
                    EditorUtility.DisplayDialog("Pipecat connection mode", error, "OK");
                    return false;
                }
                // Explicit mode selection updates only these preferences, retaining audio settings.
                string path = PipecatClientConfig.OverridePath;
                var json = File.Exists(path) ? JObject.Parse(File.ReadAllText(path), new JsonLoadSettings {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                }) : new JObject();
                json["connectionMode"] = mode.ToString();
                json["lanServerAddress"] = effective.lanServerAddress;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                WriteJsonAtomically(path, json.ToString(Formatting.Indented));
                config.connectionMode = mode;
                config.lanServerAddress = effective.lanServerAddress;
                PipecatClientConfig.ApplyConnectionMode(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
                Debug.Log("[Pipecat] Connection mode: " + mode + "; endpoint: " + effective.serverBaseUrl + effective.offerPath);
                if (EditorApplication.isPlaying && PipecatVoiceClient.Instance != null)
                    PipecatVoiceClient.Instance.ReloadConfiguration();
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is JsonException || exception is ArgumentException || exception is NotSupportedException)
            {
                EditorUtility.DisplayDialog("Pipecat connection mode",
                    "The connection mode could not be saved: " + exception.GetType().Name, "OK");
                return false;
            }
            finally { UnityEngine.Object.DestroyImmediate(effective); }
        }

        private static void WriteJsonAtomically(string path, string json)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static bool TryGetThisLaptopAddress(out string address, out string error)
        {
            address = null;
            error = null;
            var candidates = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (network.OperationalStatus != OperationalStatus.Up ||
                        (network.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                         network.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)) continue;
                    var properties = network.GetIPProperties();
                    bool hasGateway = false;
                    foreach (var gateway in properties.GatewayAddresses)
                        if (gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !gateway.Address.Equals(IPAddress.Any) && !IPAddress.IsLoopback(gateway.Address)) hasGateway = true;
                    if (!hasGateway) continue;
                    foreach (var unicast in properties.UnicastAddresses)
                    {
                        var ip = unicast.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                        var bytes = ip.GetAddressBytes();
                        if (bytes[0] == 10 || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                            (bytes[0] == 192 && bytes[1] == 168)) candidates.Add(ip.ToString());
                    }
                }
            }
            catch (Exception exception) when (exception is NetworkInformationException || exception is PlatformNotSupportedException)
            {
                error = "The active LAN interface could not be inspected. Enter the laptop's LAN IPv4 address.";
                return false;
            }
            if (candidates.Count == 1)
            {
                foreach (string candidate in candidates) address = candidate;
                return true;
            }
            error = candidates.Count == 0
                ? "No active Ethernet/Wi-Fi LAN address with a gateway was found."
                : "More than one active LAN address was found. Select the Pipecat laptop's address explicitly.";
            return false;
        }

        [MenuItem(MenuRoot + "Select Pipecat Configuration", false, 10)]
        public static void SelectConfiguration()
        {
            PipecatClientConfig config = DefaultConfiguration();
            if (config == null) return;
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        [MenuItem(MenuRoot + "Open Runtime Configuration", false, 11)]
        public static void OpenRuntimeConfiguration()
        {
            string path = PipecatClientConfig.OverridePath;
            if (File.Exists(path)) EditorUtility.RevealInFinder(path);
            else
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                EditorUtility.RevealInFinder(Application.persistentDataPath);
                Debug.Log("[Pipecat] No runtime configuration exists yet. Enter Play Mode or select a connection mode. Expected path: " + path);
            }
        }

        [MenuItem(MenuRoot + "Write Runtime Configuration From Inspector", false, 12)]
        public static void WriteRuntimeConfiguration()
        {
            PipecatClientConfig config = Selection.activeObject as PipecatClientConfig;
            if (config == null) config = DefaultConfiguration();
            if (config == null) return;
            var effective = UnityEngine.Object.Instantiate(config);
            try
            {
                PipecatClientConfig.ApplyConnectionMode(effective);
                if (!effective.TryGetOfferUri(out _, out string error))
                {
                    EditorUtility.DisplayDialog("Pipecat configuration", error, "OK");
                    return;
                }
                string path = PipecatClientConfig.OverridePath;
                if (File.Exists(path) && !EditorUtility.DisplayDialog("Replace Pipecat runtime configuration?",
                        "Replace the existing local runtime configuration with the selected Inspector values?\n\n" + path,
                        "Replace", "Cancel")) return;
                Directory.CreateDirectory(Application.persistentDataPath);
                WriteJsonAtomically(path, JsonConvert.SerializeObject(effective, Formatting.Indented));
                Debug.Log("[Pipecat] Runtime configuration written: " + path);
                if (EditorApplication.isPlaying && PipecatVoiceClient.Instance != null)
                    PipecatVoiceClient.Instance.ReloadConfiguration();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is JsonException)
            {
                EditorUtility.DisplayDialog("Pipecat configuration", "The runtime configuration could not be written: " + exception.GetType().Name, "OK");
            }
            finally { UnityEngine.Object.DestroyImmediate(effective); }
        }

        [MenuItem(MenuRoot + "Reload Runtime Configuration", false, 13)]
        public static void ReloadRuntimeConfiguration()
        {
            if (EditorApplication.isPlaying && PipecatVoiceClient.Instance != null)
                PipecatVoiceClient.Instance.ReloadConfiguration();
        }
        [MenuItem(MenuRoot + "Reload Runtime Configuration", true)]
        private static bool CanReloadRuntimeConfiguration() => EditorApplication.isPlaying && PipecatVoiceClient.Instance != null;

        [MenuItem(MenuRoot + "Copy Quest Configuration Path", false, 20)]
        public static void CopyQuestConfigurationPath()
        {
            string package = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (string.IsNullOrWhiteSpace(package))
            {
                EditorUtility.DisplayDialog("Quest package identifier", "Set the Android Package Name in Player Settings before copying its runtime configuration path.", "OK");
                return;
            }
            string path = "/sdcard/Android/data/" + package + "/files/pipecat-client.json";
            GUIUtility.systemCopyBuffer = path;
            Debug.Log("[Pipecat] Quest configuration path copied from Android Player Settings: " + path);
        }

        private static PipecatClientConfig DefaultConfiguration()
        {
            PipecatClientConfig config = AssetDatabase.LoadAssetAtPath<PipecatClientConfig>(ConfigAssetPath);
            if (config == null) Debug.LogError("[Pipecat] Default configuration asset is missing: " + ConfigAssetPath);
            return config;
        }
    }

    [CustomEditor(typeof(PipecatClientConfig))]
    public sealed class PipecatClientConfigInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var config = (PipecatClientConfig)target;
            EditorGUILayout.LabelField("Connection test case", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Same Computer uses localhost. Quest to Laptop uses the laptop's LAN address; both use the same Pipecat command and port.", MessageType.Info);
            var mode = (PipecatConnectionMode)EditorGUILayout.EnumPopup("Connection mode", config.connectionMode);
            if (mode != config.connectionMode)
            {
                string host = config.lanServerAddress;
                if (mode == PipecatConnectionMode.LocalNetwork && string.IsNullOrWhiteSpace(host) &&
                    !PipecatVoiceEditor.TryGetThisLaptopAddress(out host, out string error))
                {
                    PipecatVoiceEditor.SaveConnectionSelection(config, mode, "");
                    EditorUtility.DisplayDialog("Pipecat LAN address", error + " Enter the laptop address below.", "OK");
                }
                else PipecatVoiceEditor.SaveConnectionSelection(config, mode, host);
            }
            if (config.connectionMode == PipecatConnectionMode.LocalNetwork)
            {
                string host = EditorGUILayout.DelayedTextField("Pipecat laptop LAN address", config.lanServerAddress);
                if (host != config.lanServerAddress)
                    PipecatVoiceEditor.SaveConnectionSelection(config, config.connectionMode, host);
                if (GUILayout.Button("Use this laptop's LAN address"))
                {
                    if (PipecatVoiceEditor.TryGetThisLaptopAddress(out string local, out string error))
                        PipecatVoiceEditor.SaveConnectionSelection(config, config.connectionMode, local);
                    else EditorUtility.DisplayDialog("Pipecat LAN address", error, "OK");
                }
                EditorGUILayout.HelpBox("Use the address of the computer running Pipecat, not the Quest. WSL routing and UDP media reachability must also work.", MessageType.None);
            }
            var effective = UnityEngine.Object.Instantiate(config);
            try
            {
                PipecatClientConfig.ApplyConnectionMode(effective);
                bool valid = effective.TryGetOfferUri(out _, out string error);
                if (!valid) EditorGUILayout.HelpBox(error, MessageType.Warning);
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.TextField("Effective endpoint", valid ? effective.serverBaseUrl + effective.offerPath : "Address required / invalid");
            }
            finally { UnityEngine.Object.DestroyImmediate(effective); }
            EditorGUILayout.Space();
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script", "connectionMode", "lanServerAddress", "serverBaseUrl", "offerPath", "autoConnect", "rtviProtocolVersion", "iceServers");
            serializedObject.ApplyModifiedProperties();
        }
    }
}