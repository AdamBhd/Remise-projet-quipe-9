using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SeaWolf.Voice
{
    /// <summary>Two-stage language operation: save promptly, confirm only verified runtime completion.</summary>
    public sealed class PipecatVoiceLanguageRequests
    {
        private sealed class Operation
        {
            public string Id, Language, RuntimeId, NotificationId, Status, Code;
            public long Revision;
            public double Deadline, NextSend;
            public int Attempts;
            public JObject Notification;
        }

        private readonly Func<string, bool> send;
        private readonly PipecatLanguageSync sync;
        private readonly Dictionary<string, (string body, JObject result)> completed = new();
        private readonly Queue<string> completedOrder = new();
        private string epoch, observed;
        private long sequence, revision;
        private bool applying;
        private double timeoutSeconds = 360;
        private Operation operation;
        public string DiagnosticCode { get; private set; }

        public PipecatVoiceLanguageRequests(Func<string, bool> send, PipecatLanguageSync sync)
        {
            this.send = send; this.sync = sync;
        }

        public void Configure(string contextEpoch, double operationTimeoutSeconds = 360)
        {
            if (contextEpoch == epoch) return;
            Disconnect(); epoch = contextEpoch; observed = sync.DesiredLanguage;
            timeoutSeconds = operationTimeoutSeconds > 0 && operationTimeoutSeconds <= 900 ? operationTimeoutSeconds : 360;
        }

        public void Disconnect()
        {
            epoch = null; sequence = revision = 0; operation = null;
            completed.Clear(); completedOrder.Clear(); DiagnosticCode = null;
        }

        public void ObserveDesiredLanguage(string language, double now)
        {
            if (observed == language) return;
            observed = language;
            if (applying) return;
            revision++;
            Supersede(now);
        }

        private void Supersede(double now)
        {
            if (operation == null) return;
            operation.Status = "superseded"; operation.Code = "newer-language-intent";
            PrepareNotification(now);
        }

        public JObject Execute(VoiceCommand command, double now, Func<bool> applyPreference)
        {
            var canonical = new JObject();
            foreach (string key in new[] { "action", "language", "context_epoch", "sequence" })
                canonical[key] = command.Data[key]?.DeepClone();
            string body = canonical.ToString(Formatting.None);
            foreach (var property in command.Data.Properties())
                if (property.Name != "t" && property.Name != "id" && property.Name != "action" &&
                    property.Name != "language" && property.Name != "context_epoch" && property.Name != "sequence")
                    return Failure("invalid-language-command");
            if (completed.TryGetValue(command.Id, out var cached))
                return cached.body == body ? (JObject)cached.result.DeepClone() : Failure("request-id-conflict");
            string language = command.Text("language");
            if (epoch == null || command.Text("context_epoch") != epoch) return Failure("unsupported-capability");
            if (!PipecatProtocol.IsLanguage(language) || command.Data["sequence"]?.Type != JTokenType.Integer)
                return Failure("invalid-language-command");
            long incoming;
            try { incoming = (long)command.Data["sequence"]; } catch (Exception) { return Failure("invalid-sequence"); }
            if (incoming <= sequence || incoming > 9007199254740991L) return Failure("expired-command");
            sequence = incoming;
            bool accepted;
            applying = true;
            try { accepted = applyPreference(); }
            catch (Exception) { accepted = false; }
            finally { applying = false; }
            if (!accepted) return Remember(command.Id, body, Failure("setting-failed"));
            Supersede(now);
            revision++;
            observed = language;
            operation = new Operation { Id = command.Id, Language = language, Revision = revision,
                Deadline = now + timeoutSeconds, Status = "waiting" };
            sync.SetDesiredLanguage(language);
            sync.RequireRuntimeVerification(); // Also produces a real request for a same-language setter.
            return Remember(command.Id, body, new JObject { ["ok"] = true,
                ["status"] = "setting-accepted", ["language"] = language,
                ["settings_revision"] = revision, ["message"] = "" });
        }

        private static JObject Failure(string code) => new JObject {
            ["ok"] = false, ["status"] = "failed", ["code"] = code, ["message"] = ""
        };

        private JObject Remember(string id, string body, JObject result)
        {
            completed[id] = (body, (JObject)result.DeepClone()); completedOrder.Enqueue(id);
            while (completedOrder.Count > 32) completed.Remove(completedOrder.Dequeue());
            return result;
        }

        public void ReportFailure(string code, double now)
        {
            if (operation == null) return;
            operation.Status = "failed"; operation.Code = code; PrepareNotification(now);
        }

        private void PrepareNotification(double now)
        {
            var op = operation;
            op.NotificationId = Guid.NewGuid().ToString("N");
            op.Notification = PipecatPlayerContextSync.ClientMessage("voice-language-result", new JObject {
                ["command_id"] = op.Id, ["context_epoch"] = epoch, ["settings_revision"] = op.Revision,
                ["language"] = op.Language, ["status"] = op.Status,
                ["runtime_request_id"] = op.RuntimeId, ["code"] = op.Code
            }, op.NotificationId);
            op.Attempts = 0; op.NextSend = now;
            SendNotification(now);
        }

        private void SendNotification(double now)
        {
            operation.Attempts++; operation.NextSend = now + 5;
            if (!send(operation.Notification.ToString(Formatting.None))) DiagnosticCode = "language-result.send-failed";
        }

        public void Tick(double now)
        {
            if (operation == null || epoch == null) return;
            var op = operation;
            if (now >= op.Deadline) { DiagnosticCode = "language-request.unconfirmed"; operation = null; return; }
            if (op.Notification == null && sync.IsSynchronized && sync.DesiredLanguage == op.Language &&
                sync.LastRuntimeLanguage == op.Language && sync.LastRuntimeRequestId != null) {
                op.RuntimeId = sync.LastRuntimeRequestId; op.Status = "applied"; PrepareNotification(now);
            } else if (op.Notification != null && op.Attempts < 3 && now >= op.NextSend) SendNotification(now);
        }

        public bool HandleResponse(string json)
        {
            if (operation == null || !PipecatPlayerContextSync.TryResponse(json, out var id, out var type, out var data) ||
                type != "voice-language-result" || id != operation.NotificationId) return false;
            if (data["ok"]?.Type != JTokenType.Boolean) return true;
            string status = data["status"]?.Type == JTokenType.String ? (string)data["status"] : null;
            if ((bool)data["ok"] && status != "confirmation-queued" && status != "superseded" && status != "failed") return true;
            DiagnosticCode = (bool)data["ok"] ? null : "language-request.unconfirmed";
            operation = null;
            return true;
        }
    }
}
