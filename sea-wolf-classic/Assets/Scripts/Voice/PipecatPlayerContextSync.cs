using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SeaWolf.Voice
{
    /// <summary>A full observed location; phase is deliberately not inferred from scene presence.</summary>
    public sealed class PlayerContextSnapshot
    {
        public string Location { get; }
        public string LauncherView { get; }
        public string GameId { get; }
        public string TargetGameId { get; }
        public string PreviousGameId { get; }

        public PlayerContextSnapshot(string location = "unknown", string launcherView = null,
            string gameId = null, string targetGameId = null, string previousGameId = null)
        {
            if (location != "unknown" && location != "launcher" && location != "in_game" && location != "transitioning")
                throw new ArgumentOutOfRangeException(nameof(location));
            if ((location == "in_game") != (gameId != null) ||
                (location == "launcher") != (launcherView != null) ||
                (launcherView != null && launcherView != "hub" && launcherView != "game_selection" && launcherView != "other") ||
                (location != "transitioning" && (targetGameId != null || previousGameId != null)) ||
                !IsGameOrNull(gameId) || !IsGameOrNull(targetGameId) || !IsGameOrNull(previousGameId))
                throw new ArgumentException("Inconsistent player context");
            Location = location; LauncherView = launcherView; GameId = gameId;
            TargetGameId = targetGameId; PreviousGameId = previousGameId;
        }

        public static bool IsGameOrNull(string id) => id == null || id == "sea_wolf_classic" ||
            id == "sea_wolf_reborn" || id == "sea_wolf_escape" || id == "sea_wolf_hunt";

        public JObject ToJson() => new JObject {
            ["location"] = Location, ["launcher_view"] = NullableText(LauncherView), ["game_id"] = NullableText(GameId),
            ["target_game_id"] = NullableText(TargetGameId), ["previous_game_id"] = NullableText(PreviousGameId),
            ["cause_command_id"] = JValue.CreateNull()
        };
        private static JToken NullableText(string value) => value == null ? JValue.CreateNull() : new JValue(value);
    }

    /// <summary>Bounded extension negotiation and latest-snapshot replication, without Unity/native objects.</summary>
    public sealed class PipecatPlayerContextSync
    {
        public const string CapabilityType = "player-context-capabilities";
        public const string ContextCapability = "player-context-v1";
        public const string LanguageCapability = "voice-language-request-v1";
        public string Epoch { get; private set; }
        public bool LanguageRequestsSupported { get; private set; }
        public bool ContextSupported { get; private set; }
        public double LanguageRequestTimeoutSeconds { get; private set; } = 360;
        public bool IsSynchronized => ContextSupported && confirmedRevision == revision;
        public string DiagnosticCode { get; private set; }
        public PlayerContextSnapshot Desired { get; private set; } = new PlayerContextSnapshot();
        private readonly Func<string, bool> send;
        private JObject request;
        private string kind;
        private int attempts;
        private double nextAt;
        private long revision;
        private long confirmedRevision = -1;
        private long sentRevision;
        private bool active;
        private bool exhausted;

        public PipecatPlayerContextSync(Func<string, bool> send) { this.send = send; }

        public static JObject ClientMessage(string type, JObject data, string id = null) => new JObject {
            ["label"] = "rtvi-ai", ["type"] = "client-message", ["id"] = id ?? Guid.NewGuid().ToString("N"),
            ["data"] = new JObject { ["t"] = type, ["d"] = data }
        };

        public static bool TryResponse(string json, out string id, out string type, out JObject data)
        {
            id = type = null; data = null;
            if (json == null || json.Length > 8192) return false;
            try {
                var message = JObject.Parse(json);
                if (Text(message["label"]) != "rtvi-ai" || Text(message["type"]) != "server-response" ||
                    message["id"]?.Type != JTokenType.String || message["data"] is not JObject body ||
                    body["t"]?.Type != JTokenType.String || body["d"] is not JObject payload) return false;
                id = (string)message["id"]; type = (string)body["t"]; data = payload;
                return !string.IsNullOrEmpty(id) && id.Length <= 128;
            } catch (JsonException) { return false; }
        }

        private static string Text(JToken token) => token?.Type == JTokenType.String ? (string)token : null;
        private static bool TryRevision(JToken token, out long value)
        {
            value = 0;
            return token?.Type == JTokenType.Integer && long.TryParse(token.ToString(), out value) &&
                value >= 0 && value <= 9007199254740991L;
        }

        public void SetDesired(PlayerContextSnapshot snapshot)
        {
            if (snapshot == null || JToken.DeepEquals(Desired.ToJson(), snapshot.ToJson())) return;
            Desired = snapshot;
            revision++;
            exhausted = false;
        }

        public void OnBotReady(double now)
        {
            Disconnect(); active = true; revision = 0;
            Begin(CapabilityType, new JObject { ["version"] = 1,
                ["supported"] = new JArray(LanguageCapability, ContextCapability) }, now);
        }

        public void Disconnect()
        {
            LanguageRequestTimeoutSeconds = 360;
            active = false; Epoch = null; request = null; kind = null;
            ContextSupported = LanguageRequestsSupported = false;
            confirmedRevision = -1; exhausted = false; DiagnosticCode = null;
        }

        private void Begin(string type, JObject data, double now)
        {
            kind = type; request = ClientMessage(type, data); attempts = 0; nextAt = now;
        }

        public void Tick(double now)
        {
            if (!active) return;
            if (request == null && ContextSupported && !IsSynchronized && !exhausted) {
                var packet = Desired.ToJson(); packet["version"] = 1; packet["context_epoch"] = Epoch;
                packet["revision"] = revision; sentRevision = revision;
                Begin("set-player-context", packet, now);
            }
            if (request == null || now < nextAt) return;
            int maximum = kind == CapabilityType ? 2 : kind == "get-player-context" ? 1 : 3;
            if (attempts >= maximum) {
                if (kind == "set-player-context") Begin("get-player-context", new JObject(), now);
                else {
                    DiagnosticCode = kind == CapabilityType ? "extension.unsupported" : "context.unconfirmed";
                    request = null; exhausted = true; return;
                }
            }
            attempts++; nextAt = now + 5;
            if (!send(request.ToString(Formatting.None))) DiagnosticCode = "extension.send-failed";
        }

        public bool HandleResponse(string json, double now)
        {
            if (request == null || !TryResponse(json, out var id, out var type, out var data) ||
                id != (string)request["id"] || type != kind) return false;
            if (data["ok"]?.Type != JTokenType.Boolean || !(bool)data["ok"]) {
                DiagnosticCode = "extension.rejected"; request = null; exhausted = true; return true;
            }
            if (kind == CapabilityType) {
                if (!TryRevision(data["version"], out long version) || version != 1 ||
                    data["context_epoch"]?.Type != JTokenType.String ||
                    string.IsNullOrEmpty((string)data["context_epoch"]) || ((string)data["context_epoch"]).Length > 128 ||
                    data["enabled"] is not JArray capabilities || capabilities.Count > 16) return true;
                foreach (var item in capabilities) if (item.Type != JTokenType.String) return true;
                var timeout = data["language_request_timeout_secs"];
                if (timeout != null) {
                    if (timeout.Type != JTokenType.Float && timeout.Type != JTokenType.Integer) return true;
                    double timeoutValue;
                    try { timeoutValue = (double)timeout; } catch (Exception) { return true; }
                    if (double.IsNaN(timeoutValue) || double.IsInfinity(timeoutValue) || timeoutValue <= 0 || timeoutValue > 900) return true;
                    LanguageRequestTimeoutSeconds = timeoutValue;
                }
                Epoch = (string)data["context_epoch"];
                foreach (var item in capabilities) {
                    ContextSupported |= (string)item == ContextCapability;
                    LanguageRequestsSupported |= (string)item == LanguageCapability;
                }
                request = null; exhausted = false; DiagnosticCode = null; return true;
            }
            if (Text(data["context_epoch"]) != Epoch || !TryRevision(data["revision"], out long value)) return true;
            if (kind == "set-player-context") {
                if (Text(data["status"]) != "applied" || value != sentRevision) return true;
                confirmedRevision = value;
            } else {
                if (Text(data["status"]) != "applied") return true;
                var state = Desired.ToJson();
                bool matches = value == revision;
                foreach (var property in state.Properties())
                    matches &= JToken.DeepEquals(property.Value, data[property.Name]);
                if (matches) confirmedRevision = revision;
                else { DiagnosticCode = "context.unconfirmed"; exhausted = true; }
            }
            request = null; return true;
        }
    }
}
