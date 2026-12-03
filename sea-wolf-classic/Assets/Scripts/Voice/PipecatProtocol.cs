using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SeaWolf.Voice
{
    public enum VoiceConnectionState
    {
        Unconfigured, Connecting, Negotiating, WaitingForAgent, Ready,
        Reconnecting, Unavailable, Disposed
    }

    public enum PipecatMessageKind { Ignore, BotReady, Busy, Error, PeerLeft, Renegotiate, Warning, ProtocolError, BotStartedSpeaking, BotStoppedSpeaking }

    /// <summary>An arcade action requested by the voice agent (RTVI server-message, data.t = "seawolf-command").</summary>
    public sealed class VoiceCommand
    {
        public string Id;
        public string Action;
        public JObject Data;

        public string Text(string key) => Data?[key] != null && Data[key].Type == JTokenType.String ? Data[key].Value<string>() : null;

        public int? Integer(string key) => Data?[key] != null && Data[key].Type == JTokenType.Integer ? Data[key].Value<int>() : (int?)null;
    }

    public readonly struct PipecatLanguageResponse
    {
        public readonly string Id;
        public readonly string Type;
        public readonly bool Ok;
        public readonly string Status;
        public readonly string Language;
        public readonly string PendingLanguage;
        public readonly string Code;
        public readonly bool ReconnectRequired;

        internal PipecatLanguageResponse(string id, string type, bool ok, string status,
            string language, string pendingLanguage, string code, bool reconnectRequired)
        {
            Id = id;
            Type = type;
            Ok = ok;
            Status = status;
            Language = language;
            PendingLanguage = pendingLanguage;
            Code = code;
            ReconnectRequired = reconnectRequired;
        }
    }

    /// <summary>The SmallWebRTC wire contract, independent of Unity native objects.</summary>
    public static class PipecatProtocol
    {
        public const string CommandType = "seawolf-command";
        public const string CommandResultType = "seawolf-command-result";
        public const string GetLanguageType = "get-language";
        public const string SetLanguageType = "set-language";

        /// <summary>Recognizes an agent command; other messages are left to <see cref="Classify"/>.</summary>
        public static bool TryCommand(string json, out VoiceCommand command)
        {
            command = null;
            if (!TryObject(json, out var message) || Text(message["label"]) != "rtvi-ai" ||
                Text(message["type"]) != "server-message") return false;
            var data = message["data"] as JObject;
            if (data == null || Text(data["t"]) != CommandType) return false;
            var id = Text(data["id"]);
            var action = Text(data["action"]);
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128 || string.IsNullOrWhiteSpace(action)) return false;
            command = new VoiceCommand { Id = id, Action = action, Data = data };
            return true;
        }

        /// <summary>RTVI client-message answering a command, correlated by the command ID.</summary>
        public static string CommandResult(string commandId, bool ok, string message) => JsonConvert.SerializeObject(new
        {
            label = "rtvi-ai", type = "client-message", id = Guid.NewGuid().ToString("N"),
            data = new { t = CommandResultType, d = new { id = commandId, ok, message } }
        });

        public static string CommandResult(string commandId, JObject result)
        {
            var data = (JObject)result.DeepClone(); data["id"] = commandId;
            return PipecatPlayerContextSync.ClientMessage(CommandResultType, data).ToString(Formatting.None);
        }

        public static string LanguageCode(ArcadeSettings.Language language)
        {
            switch (language)
            {
                case ArcadeSettings.Language.English: return "en";
                case ArcadeSettings.Language.French: return "fr";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        public static bool IsLanguage(string language) => language == "en" || language == "fr";

        public static string Offer(string sdp, string language)
        {
            if (string.IsNullOrWhiteSpace(sdp)) throw new ArgumentException("An SDP offer is required.", nameof(sdp));
            if (!IsLanguage(language)) throw new ArgumentOutOfRangeException(nameof(language));
            return JsonConvert.SerializeObject(new
            {
                sdp, type = "offer", pc_id = (string)null, restart_pc = false,
                request_data = new { language }
            });
        }

        public static string GetLanguage(string id) => LanguageRequest(id, GetLanguageType, new JObject());

        public static string SetLanguage(string id, string language)
        {
            if (!IsLanguage(language)) throw new ArgumentOutOfRangeException(nameof(language));
            return LanguageRequest(id, SetLanguageType, new { language });
        }

        private static string LanguageRequest(string id, string command, object payload) =>
            JsonConvert.SerializeObject(new
            {
                label = "rtvi-ai", type = "client-message", id,
                data = new { t = command, d = payload }
            });

        public static bool IsErrorResponseFor(string json, string requestId) =>
            !string.IsNullOrWhiteSpace(requestId) && TryObject(json, out var message) &&
            Text(message["label"]) == "rtvi-ai" && Text(message["type"]) == "error-response" &&
            string.Equals(Text(message["id"]), requestId, StringComparison.Ordinal);

        public static bool TryLanguageResponse(string json, out PipecatLanguageResponse response)
        {
            response = default;
            if (!TryObject(json, out var message) || Text(message["label"]) != "rtvi-ai" ||
                Text(message["type"]) != "server-response" || !(message["data"] is JObject envelope))
                return false;

            string id = Text(message["id"]);
            string type = Text(envelope["t"]);
            if (string.IsNullOrWhiteSpace(id) || (type != GetLanguageType && type != SetLanguageType) ||
                !(envelope["d"] is JObject data) || data["ok"]?.Type != JTokenType.Boolean)
                return false;

            bool ok = data["ok"].Value<bool>();
            string status = Text(data["status"]);
            string language = Text(data["language"]);
            string pending = Text(data["pending_language"]);
            if (!IsLanguage(language) ||
                (data["pending_language"]?.Type != JTokenType.Null && !IsLanguage(pending)))
                return false;

            string code = Text(data["code"]);
            bool reconnect = false;
            if (!ok)
            {
                if (string.IsNullOrWhiteSpace(code) || data["reconnect_required"]?.Type != JTokenType.Boolean)
                    return false;
                reconnect = data["reconnect_required"].Value<bool>();
            }
            else if (type == SetLanguageType)
            {
                if (status != "applied" || pending != null || data["changed"]?.Type != JTokenType.Boolean)
                    return false;
            }
            else if (status != "ready" && status != "changing")
            {
                return false;
            }

            response = new PipecatLanguageResponse(id, type, ok, status, language, pending, code, reconnect);
            return true;
        }

        public static bool TryAnswer(string json, out string sdp, out string peerId)
        {
            sdp = null;
            peerId = null;
            if (!TryObject(json, out var message) || Text(message["type"]) != "answer") return false;
            var answer = Text(message["sdp"]);
            var id = Text(message["pc_id"]);
            if (string.IsNullOrWhiteSpace(answer) || !answer.StartsWith("v=0", StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(id) || id.Length > 512) return false;
            var lines = answer.Replace("\r\n", "\n").Split('\n');
            var hasAudio = false;
            foreach (var line in lines)
            {
                if (!line.StartsWith("m=audio ", StringComparison.Ordinal)) continue;
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 && int.TryParse(parts[1], out var port) && port > 0 && port <= 65535)
                    hasAudio = true;
            }
            if (!hasAudio) return false;
            sdp = answer;
            peerId = id;
            return true;
        }

        public static string TrackStatus(bool enabled) => JsonConvert.SerializeObject(new
        {
            type = "signalling",
            message = new { type = "trackStatus", receiver_index = 0, enabled }
        });

        public static string ClientReady(string id, string version, string platform)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A readiness correlation ID is required.", nameof(id));
            return JsonConvert.SerializeObject(new
            {
                label = "rtvi-ai", type = "client-ready", id,
                data = new
                {
                    version,
                    about = new { library = "seawolf-unity", library_version = "1.0.0", platform = platform ?? "unity" }
                }
            });
        }

        public static PipecatMessageKind Classify(string json, string readyId)
        {
            if (!TryObject(json, out var message)) return PipecatMessageKind.Ignore;
            var type = Text(message["type"]);
            if (type == "signalling")
            {
                var signal = message["message"] as JObject;
                switch (Text(signal?["type"]))
                {
                    case "peerLeft": return PipecatMessageKind.PeerLeft;
                    case "renegotiate": return PipecatMessageKind.Renegotiate;
                    default: return PipecatMessageKind.Ignore;
                }
            }
            var label = Text(message["label"]);
            if (label == "pixelpilot" && type == "busy") return PipecatMessageKind.Busy;
            if (label != "rtvi-ai") return PipecatMessageKind.Ignore;
            if (type == "error")
            {
                var fatal = (message["data"] as JObject)?["fatal"];
                return fatal != null && fatal.Type == JTokenType.Boolean && !fatal.Value<bool>()
                    ? PipecatMessageKind.Warning : PipecatMessageKind.Error;
            }
            if (type == "error-response")
                return !string.IsNullOrWhiteSpace(readyId) && string.Equals(Text(message["id"]), readyId, StringComparison.Ordinal)
                    ? PipecatMessageKind.ProtocolError : PipecatMessageKind.Ignore;
            // Envoyés par l'observateur RTVI de Pipecat : la borne atténue ses sons pendant que l'agent parle
            if (type == "bot-started-speaking") return PipecatMessageKind.BotStartedSpeaking;
            if (type == "bot-stopped-speaking" || type == "bot-interrupted") return PipecatMessageKind.BotStoppedSpeaking;
            if (type != "bot-ready" || string.IsNullOrWhiteSpace(readyId) ||
                !string.Equals(Text(message["id"]), readyId, StringComparison.Ordinal)) return PipecatMessageKind.Ignore;
            var version = Text((message["data"] as JObject)?["version"]);
            if (!Version.TryParse(version, out var parsed) || parsed.Major != 2 || parsed.Minor < 0 || parsed.Build < 0)
                return PipecatMessageKind.ProtocolError;
            return PipecatMessageKind.BotReady;
        }

        public static bool Ready(bool peerConnected, bool iceConnected, bool dataChannelOpen,
            bool botReady, bool microphonePrepared, bool remoteAudioPresent) =>
            peerConnected && iceConnected && dataChannelOpen && botReady && microphonePrepared && remoteAudioPresent;

        public static float RetryDelay(int failures, float max)
        {
            if (float.IsNaN(max) || float.IsInfinity(max) || max < 1f) max = 30f;
            var exponent = Math.Min(Math.Max(failures - 1, 0), 20);
            return Math.Min((float)Math.Pow(2, exponent), max);
        }

        private static string Text(JToken token) => token != null && token.Type == JTokenType.String ? token.Value<string>() : null;

        private static bool TryObject(string json, out JObject message)
        {
            message = null;
            if (string.IsNullOrWhiteSpace(json) || json.Length > 65536) return false;
            try
            {
                message = JObject.Parse(json, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                return true;
            }
            catch (JsonException) { return false; }
        }
    }
}
