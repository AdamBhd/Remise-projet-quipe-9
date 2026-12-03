using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SeaWolf.Voice
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum PipecatConnectionMode
    {
        [InspectorName("Same computer")] SameComputer = 0,
        [InspectorName("Quest to laptop (LAN)")] LocalNetwork = 1
    }

    [Serializable, JsonObject(MemberSerialization.OptIn)]
    public sealed class PipecatIceServer
    {
        [JsonProperty] public string[] urls = Array.Empty<string>();
        [JsonProperty] public string username = "";
        [JsonProperty] public string credential = "";
    }

    [CreateAssetMenu(menuName = "SeaWolf/Voice/Pipecat Configuration")]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class PipecatClientConfig : ScriptableObject
    {
        // A Unity object reference, deliberately excluded from runtime JSON overrides.
        public GameCatalog contextCatalog;
        public const int PairedPort = 7860;
        public const string PairedServerBaseUrl = "http://127.0.0.1:7860";
        public const string PairedOfferPath = "/api/offer";
        public const string PairedProtocolVersion = "2.1.0";

        [Tooltip("Choose explicitly: bot on this device, or bot on a separate laptop over the LAN.")]
        [JsonProperty] public PipecatConnectionMode connectionMode = PipecatConnectionMode.SameComputer;
        [Tooltip("LAN mode only: laptop IP or local hostname, without http:// or a port.")]
        [JsonProperty] public string lanServerAddress = "";
        private string configurationError;

        public static void ApplyLocalPairing(PipecatClientConfig config)
        {
            config.connectionMode = PipecatConnectionMode.SameComputer;
            ApplyConnectionMode(config);
        }

        public static void ApplyConnectionMode(PipecatClientConfig config)
        {
            config.offerPath = PairedOfferPath;
            config.autoConnect = true;
            config.rtviProtocolVersion = PairedProtocolVersion;
            config.iceServers = Array.Empty<PipecatIceServer>();
            if (config.connectionMode == PipecatConnectionMode.SameComputer)
                config.serverBaseUrl = PairedServerBaseUrl;
            else if (config.connectionMode == PipecatConnectionMode.LocalNetwork &&
                     TryGetLanBaseUri(config.lanServerAddress, out var lan, out _))
                config.serverBaseUrl = lan.GetLeftPart(UriPartial.Authority);
            else config.serverBaseUrl = "";
        }

        private static bool TryGetLanBaseUri(string address, out Uri endpoint, out string error)
        {
            endpoint = null;
            error = null;
            if (string.IsNullOrWhiteSpace(address))
                return Fail("Mode LAN : renseigner l'adresse IP ou le nom local du laptop Pipecat.", out error);
            string host = address.Trim();
            if (host.Contains("/") || host.Contains("\\") || host.Contains("@") || host.Contains("?") || host.Contains("#"))
                return Fail("Adresse LAN : utiliser uniquement un hôte, sans URL, port ou chemin.", out error);
            string unwrapped = host.Trim('[', ']');
            if (IPAddress.TryParse(unwrapped, out var ip))
            {
                if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
                if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                    return Fail("Mode LAN : localhost et les adresses d'écoute génériques ne désignent pas le laptop.", out error);
                host = ip.ToString();
            }
            else if (host.Contains(":") || Uri.CheckHostName(host) != UriHostNameType.Dns)
                return Fail("Adresse LAN invalide : utiliser un hôte sans port.", out error);
            if (IsLocalHost(host) || !IsLanHost(host))
                return Fail("Mode LAN : utiliser l'adresse privée ou le nom local du laptop, pas localhost.", out error);
            try { endpoint = new UriBuilder(Uri.UriSchemeHttp, host, PairedPort).Uri; }
            catch (UriFormatException) { return Fail("Adresse LAN invalide.", out error); }
            return true;
        }

        // Derived by the selected mode; retained for existing configurations and diagnostics.
        [JsonProperty] public string serverBaseUrl = PairedServerBaseUrl;
        [JsonProperty] public string offerPath = PairedOfferPath;
        [JsonProperty] public bool autoConnect = true;
        [JsonProperty] public string microphoneDeviceName = "";
        [Range(0, 1), JsonProperty] public float outputVolume = 1f;
        [JsonProperty] public float iceGatheringTimeoutSeconds = 15f;
        [JsonProperty] public float signalingTimeoutSeconds = 15f;
        [JsonProperty] public float peerConnectionTimeoutSeconds = 30f;
        [JsonProperty] public float agentReadyTimeoutSeconds = 90f;
        [JsonProperty] public float retryMaxDelaySeconds = 30f;
        [JsonProperty] public string rtviProtocolVersion = PairedProtocolVersion;
        [JsonProperty] public PipecatIceServer[] iceServers = Array.Empty<PipecatIceServer>();

        public static string OverridePath => Path.Combine(Application.persistentDataPath, "pipecat-client.json");

        public static PipecatClientConfig Load(out string warning) => LoadFromPath(OverridePath, out warning, false, true);

        /// <summary>Load a config from an explicit path, also allowing isolated validation without touching player settings.</summary>
        public static PipecatClientConfig LoadFromPath(string path, out string warning, bool useLocalPairing = false, bool useConnectionMode = false, PipecatClientConfig defaultTemplate = null)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A configuration path is required.", nameof(path));
            path = Path.GetFullPath(path);
            warning = null;
            var template = defaultTemplate != null ? defaultTemplate : Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
            var defaults = template != null ? Instantiate(template) : CreateInstance<PipecatClientConfig>();
            if (defaults.contextCatalog == null)
                defaults.contextCatalog = Resources.Load<PipecatContextCatalog>("Voice/PipecatContextCatalog")?.catalog;
            defaults.name = "Pipecat configuration (runtime)";
            ApplyLoadPolicy(defaults, useLocalPairing, useConnectionMode);
            if (!File.Exists(path))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
                    using (var writer = new StreamWriter(file))
                        writer.Write(InitialPreferences(defaults, useLocalPairing || useConnectionMode).ToString(Formatting.Indented));
                }
                catch (IOException) when (File.Exists(path)) { }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    warning = "Impossible de créer la configuration Pipecat : " + error.GetType().Name;
                }
                return defaults;
            }

            PipecatClientConfig candidate = null;
            try
            {
                var json = JObject.Parse(File.ReadAllText(path), new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (useConnectionMode && !useLocalPairing)
                    PreserveConnectionSelection(json, defaults);
                CheckOverrideTypes(json);
                candidate = Instantiate(defaults);
                JsonConvert.PopulateObject(json.ToString(Formatting.None), candidate, new JsonSerializerSettings
                {
                    MissingMemberHandling = MissingMemberHandling.Error,
                    ObjectCreationHandling = ObjectCreationHandling.Replace,
                    TypeNameHandling = TypeNameHandling.None
                });
                // Old JSON may name a different endpoint or disable auto-connect.
                // The paired branch owns these fields, before validation and connection.
                ApplyLoadPolicy(candidate, useLocalPairing, useConnectionMode);
                if (!candidate.TryGetOfferUri(out _, out var error))
                    throw new FormatException(error);
                DestroyRuntimeConfig(defaults);
                return candidate;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is JsonException || error is FormatException || error is ArgumentException)
            {
                if (candidate != null) DestroyRuntimeConfig(candidate);
                warning = "Configuration Pipecat invalide ; valeurs Inspector conservées. " +
                          (error is FormatException ? error.Message : error.GetType().Name);
                return defaults;
            }
        }

        /// <summary>Persist a deliberate runtime destination without changing packaged defaults or audio preferences.</summary>
        public static bool TrySaveConnectionSelection(string path, PipecatClientConfig current,
            PipecatConnectionMode mode, string host, out string error)
        {
            error = null;
            if (current == null) { error = "Le service vocal n'est pas encore prêt."; return false; }
            host = (host ?? "").Trim();
            if (mode == PipecatConnectionMode.LocalNetwork &&
                (!IPAddress.TryParse(host, out var address) ||
                 address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || address.ToString() != host))
                return Fail("Saisir une IPv4 complète, par exemple 192.168.1.50.", out error);
            PipecatClientConfig candidate = null;
            string temporaryPath = null;
            try
            {
                string fullPath = Path.GetFullPath(path);
                var json = File.Exists(fullPath)
                    ? JObject.Parse(File.ReadAllText(fullPath), new JsonLoadSettings {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error })
                    : InitialPreferences(current, true);
                json[nameof(connectionMode)] = mode.ToString();
                json[nameof(lanServerAddress)] = (host ?? "").Trim();
                CheckOverrideTypes(json);
                candidate = Instantiate(current);
                candidate.configurationError = null;
                JsonConvert.PopulateObject(json.ToString(Formatting.None), candidate, new JsonSerializerSettings {
                    MissingMemberHandling = MissingMemberHandling.Error,
                    ObjectCreationHandling = ObjectCreationHandling.Replace,
                    TypeNameHandling = TypeNameHandling.None });
                ApplyConnectionMode(candidate);
                if (!candidate.TryGetOfferUri(out var endpoint, out error)) return false;
                if (mode == PipecatConnectionMode.LocalNetwork)
                    json[nameof(lanServerAddress)] = endpoint.Host.Trim('[', ']');
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                temporaryPath = fullPath + ".tmp-" + Guid.NewGuid().ToString("N");
                using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false)))
                    writer.Write(json.ToString(Formatting.Indented));
                // Same-directory replacement keeps a failed write from truncating existing preferences.
                if (File.Exists(fullPath)) File.Replace(temporaryPath, fullPath, null);
                else File.Move(temporaryPath, fullPath);
                temporaryPath = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is JsonException || exception is FormatException || exception is ArgumentException || exception is NotSupportedException)
            {
                error = "Adresse non enregistrée : " + exception.GetType().Name;
                return false;
            }
            finally
            {
                if (candidate != null) DestroyRuntimeConfig(candidate);
                if (temporaryPath != null)
                {
                    try { File.Delete(temporaryPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static JObject InitialPreferences(PipecatClientConfig defaults, bool inheritConnectionSelection)
        {
            var json = JObject.FromObject(defaults);
            if (inheritConnectionSelection)
            {
                // A generated preferences file is not a deliberate destination override.
                // Let installed builds follow their packaged mode and host after upgrades.
                foreach (string field in new[] {
                    nameof(connectionMode), nameof(lanServerAddress), nameof(serverBaseUrl), nameof(offerPath),
                    nameof(autoConnect), nameof(rtviProtocolVersion), nameof(iceServers)
                }) json.Remove(field);
            }
            return json;
        }

        private static void ApplyLoadPolicy(PipecatClientConfig config, bool useLocalPairing, bool useConnectionMode)
        {
            if (useLocalPairing) ApplyLocalPairing(config);
            else if (useConnectionMode) ApplyConnectionMode(config);
        }

        // Invalid preferences must not change a deliberately selected LAN destination to localhost.
        private static void PreserveConnectionSelection(JObject json, PipecatClientConfig defaults)
        {
            if (json.TryGetValue(nameof(connectionMode), out var modeToken))
            {
                if (!TryReadMode(modeToken, out var mode))
                {
                    defaults.configurationError = "Mode de connexion Pipecat invalide.";
                    throw new FormatException(defaults.configurationError);
                }
                defaults.connectionMode = mode;
            }
            if (json.TryGetValue(nameof(lanServerAddress), out var hostToken))
            {
                if (hostToken.Type != JTokenType.String)
                {
                    defaults.configurationError = "L'adresse LAN doit être du texte.";
                    throw new FormatException(defaults.configurationError);
                }
                defaults.lanServerAddress = hostToken.Value<string>();
            }
            ApplyConnectionMode(defaults);
        }

        private static void DestroyRuntimeConfig(PipecatClientConfig config)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(config);
            else Destroy(config);
#else
            Destroy(config);
#endif
        }

        private static void CheckOverrideTypes(JObject json)
        {
            var textFields = new HashSet<string>(StringComparer.Ordinal)
            {
                nameof(serverBaseUrl), nameof(offerPath), nameof(microphoneDeviceName), nameof(rtviProtocolVersion), nameof(lanServerAddress)
            };
            foreach (var property in json.Properties())
            {
                if (property.Name == nameof(connectionMode))
                {
                    if (!TryReadMode(property.Value, out _)) throw new FormatException("Mode Pipecat invalide.");
                    continue;
                }
                if (textFields.Contains(property.Name) && property.Value.Type != JTokenType.String)
                    throw new FormatException(property.Name + " doit être du texte.");
                if (property.Name == nameof(autoConnect) && property.Value.Type != JTokenType.Boolean)
                    throw new FormatException("autoConnect doit être un booléen.");
                if (property.Name == nameof(iceServers) && property.Value.Type != JTokenType.Array)
                    throw new FormatException("iceServers doit être une liste.");
                if (!textFields.Contains(property.Name) && property.Name != nameof(autoConnect) &&
                    property.Name != nameof(iceServers) && property.Value.Type != JTokenType.Float &&
                    property.Value.Type != JTokenType.Integer)
                    throw new FormatException(property.Name + " doit être un nombre.");
            }
        }

        private static bool TryReadMode(JToken token, out PipecatConnectionMode mode)
        {
            mode = PipecatConnectionMode.SameComputer;
            if (token.Type != JTokenType.String && token.Type != JTokenType.Integer) return false;
            return Enum.TryParse(token.ToString(), true, out mode) && Enum.IsDefined(typeof(PipecatConnectionMode), mode);
        }

        public bool TryGetOfferUri(out Uri endpoint, out string error)
        {
            endpoint = null;
            error = null;
            if (!string.IsNullOrEmpty(configurationError)) return Fail(configurationError, out error);
            if (!Enum.IsDefined(typeof(PipecatConnectionMode), connectionMode)) return Fail("Mode Pipecat invalide.", out error);
            if (connectionMode == PipecatConnectionMode.LocalNetwork && !TryGetLanBaseUri(lanServerAddress, out _, out error)) return false;
            if (!Uri.TryCreate(serverBaseUrl, UriKind.Absolute, out var server) ||
                (server.Scheme != Uri.UriSchemeHttp && server.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(server.UserInfo) || !string.IsNullOrEmpty(server.Query) ||
                !string.IsNullOrEmpty(server.Fragment) || string.IsNullOrEmpty(server.Host))
                return Fail("Adresse HTTP(S) Pipecat invalide, sans identifiants ni paramètres.", out error);
            var host = server.Host.Trim('[', ']');
            if (host == "0.0.0.0" || host == "::" || host.Contains("*"))
                return Fail("Utiliser l'adresse LAN du serveur, pas une adresse d'écoute générique.", out error);
            if (Application.platform == RuntimePlatform.Android && !Application.isEditor && IsLocalHost(host))
                return Fail("Sur Quest, remplacer localhost par l'adresse LAN du serveur Pipecat.", out error);
            if (server.Scheme == Uri.UriSchemeHttp && !IsLanHost(host))
                return Fail("HTTP est réservé au réseau local ; utiliser HTTPS pour une adresse publique.", out error);
            if (string.IsNullOrWhiteSpace(offerPath) || !offerPath.StartsWith("/", StringComparison.Ordinal) ||
                offerPath.StartsWith("//", StringComparison.Ordinal) || offerPath.Contains("?") ||
                offerPath.Contains("#") || offerPath.Contains("\\"))
                return Fail("offerPath doit être un chemin local comme /api/offer.", out error);
            if (!TimeoutValid(iceGatheringTimeoutSeconds) || !TimeoutValid(signalingTimeoutSeconds) ||
                !TimeoutValid(peerConnectionTimeoutSeconds) || !TimeoutValid(agentReadyTimeoutSeconds) ||
                !TimeoutValid(retryMaxDelaySeconds))
                return Fail("Les délais Pipecat doivent être compris entre 1 et 600 secondes.", out error);
            if (float.IsNaN(outputVolume) || float.IsInfinity(outputVolume) || outputVolume < 0 || outputVolume > 1)
                return Fail("Le volume Pipecat doit être compris entre 0 et 1.", out error);
            if (!ProtocolVersionValid(rtviProtocolVersion))
                return Fail("La version RTVI doit être une version 2.x.x valide.", out error);
            if (iceServers == null)
                return Fail("iceServers doit être une liste, éventuellement vide.", out error);
            foreach (var ice in iceServers)
            {
                if (ice == null || ice.urls == null || ice.urls.Length == 0)
                    return Fail("Chaque serveur ICE doit contenir au moins une URL.", out error);
                foreach (var url in ice.urls)
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var iceUri) ||
                        (iceUri.Scheme != "stun" && iceUri.Scheme != "stuns" &&
                         iceUri.Scheme != "turn" && iceUri.Scheme != "turns"))
                        return Fail("Une URL ICE doit utiliser stun, stuns, turn ou turns.", out error);
            }
            if (!Uri.TryCreate(server.AbsoluteUri.TrimEnd('/') + "/" + offerPath.TrimStart('/'),
                UriKind.Absolute, out endpoint))
                return Fail("Impossible de construire l'adresse de signalisation Pipecat.", out error);
            return true;
        }

        public static bool IsLocalHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            host = host.Trim('[', ']').TrimEnd('.');
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return true;
            if (!IPAddress.TryParse(host, out var ip)) return false;
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            return IPAddress.IsLoopback(ip);
        }

        private static bool IsLanHost(string host)
        {
            if (IsLocalHost(host)) return true;
            if (IPAddress.TryParse(host, out var address))
            {
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                var bytes = address.GetAddressBytes();
                if (bytes.Length == 4)
                    return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                           (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254);
                return address.IsIPv6LinkLocal || (bytes[0] & 0xfe) == 0xfc;
            }
            return !host.Contains(".") || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith(".home", StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ProtocolVersionValid(string version)
        {
            if (version == null) return false;
            var parts = version.Split('.');
            return parts.Length == 3 && parts[0] == "2" &&
                   int.TryParse(parts[1], out var minor) && minor >= 0 &&
                   int.TryParse(parts[2], out var patch) && patch >= 0;
        }

        private static bool TimeoutValid(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 1 && value <= 600;
        private static bool Fail(string reason, out string error) { error = reason; return false; }
    }
}
