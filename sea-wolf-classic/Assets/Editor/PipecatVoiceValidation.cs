using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using Newtonsoft.Json.Linq;
using SeaWolf.Voice;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>Explicit, device-free checks. Does not enter Play Mode, exit Unity, or edit player settings.</summary>
public static class PipecatVoiceValidation
{
    private static int passed;
    private static readonly List<string> failures = new List<string>();
    public static string ReportPath => Path.Combine(Application.temporaryCachePath, "PipecatVoiceValidation-report.txt");

    [MenuItem("SeaWolf/Voice/Run Configuration and Protocol Checks")]
    public static void Run()
    {
        passed = 0;
        failures.Clear();
        CheckAll();
    }

    private static void Release(PipecatClientConfig config)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(config);
        else UnityEngine.Object.DestroyImmediate(config);
    }

    private static void Expect(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Case(string name, Action action)
    {
        try { action(); passed++; }
        catch(Exception error) { failures.Add(name + ": " + error); }
    }
    private static bool Valid(string url, string path="/api/offer")
    {
        var config=ScriptableObject.CreateInstance<PipecatClientConfig>();
        config.serverBaseUrl=url; config.offerPath=path;
        var valid=config.TryGetOfferUri(out _, out _);
        Release(config); return valid;
    }
    private static void CheckAll()
    {
        var readyId="ready-123";
        var ready="{\"label\":\"rtvi-ai\",\"type\":\"bot-ready\",\"id\":\"ready-123\",\"data\":{\"version\":\"2.1.0\"}}";
        Case("Offer schema",()=> {var json=JObject.Parse(PipecatProtocol.Offer("v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n", "fr")); Expect((string)json["type"]=="offer" && json["pc_id"].Type==JTokenType.Null && (bool)json["restart_pc"]==false,"Wrong request fields");});
        Case("Valid audio answer",()=>Expect(PipecatProtocol.TryAnswer("{\"type\":\"answer\",\"sdp\":\"v=0\\r\\nm=audio 9 UDP/TLS/RTP/SAVPF 111\\r\\n\",\"pc_id\":\"peer-1\"}",out var sdp,out var id) && id=="peer-1" && sdp.Contains("audio"),"Answer not accepted"));
        Case("Malformed answer",()=>Expect(!PipecatProtocol.TryAnswer("<html>error</html>",out _,out _),"Malformed answer accepted"));
        Case("Rejected audio answer",()=>Expect(!PipecatProtocol.TryAnswer("{\"type\":\"answer\",\"sdp\":\"v=0\\nm=audio 0 UDP/TLS/RTP/SAVPF 111\\n\",\"pc_id\":\"x\"}",out _,out _),"Rejected audio accepted"));
        Case("Missing peer id",()=>Expect(!PipecatProtocol.TryAnswer("{\"type\":\"answer\",\"sdp\":\"v=0\\nm=audio 9 UDP/TLS/RTP/SAVPF 111\\n\"}",out _,out _),"Missing peer ID accepted"));
        Case("Track status",()=>{var status=JObject.Parse(PipecatProtocol.TrackStatus(false)); Expect((string)status["type"]=="signalling" && (int)status["message"]["receiver_index"]==0 && !(bool)status["message"]["enabled"],"Incorrect mute notification");});
        Case("Client-ready metadata",()=>{var json=JObject.Parse(PipecatProtocol.ClientReady(readyId,"2.1.0","unity")); Expect((string)json["id"]==readyId && (string)json["data"]["about"]["library"]=="seawolf-unity" && (string)json["data"]["version"]=="2.1.0","Wrong ready envelope");});
        Case("Correlated bot-ready",()=>Expect(PipecatProtocol.Classify(ready,readyId)==PipecatMessageKind.BotReady,"Ready rejected"));
        Case("Stale bot-ready ignored",()=>Expect(PipecatProtocol.Classify(ready,"different")==PipecatMessageKind.Ignore,"Stale ready accepted"));
        Case("Wrong RTVI major",()=>Expect(PipecatProtocol.Classify(ready.Replace("2.1.0","3.0.0"),readyId)==PipecatMessageKind.ProtocolError,"Incompatible major accepted"));
        Case("Recoverable agent error",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"error\",\"data\":{\"error\":\"temporary service error\",\"fatal\":false}}",readyId)==PipecatMessageKind.Warning,"Nonfatal error would restart a live conversation"));
        Case("Fatal agent error",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"error\",\"data\":{\"fatal\":true}}",readyId)==PipecatMessageKind.Error,"Fatal error ignored"));
        Case("Ambiguous agent error",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"error\",\"data\":{\"fatal\":\"false\"}}",readyId)==PipecatMessageKind.Error,"Malformed fatal flag treated as recoverable"));
        Case("Ready request error",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"error-response\",\"id\":\"ready-123\",\"data\":{\"error\":\"incompatible version\"}}",readyId)==PipecatMessageKind.ProtocolError,"Readiness rejection not classified as protocol failure"));
        Case("Unrelated request error ignored",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"error-response\",\"id\":\"stale-id\"}",readyId)==PipecatMessageKind.Ignore,"Unrelated request could reset the connection"));
        Case("Malformed messages ignored",()=>Expect(PipecatProtocol.Classify("not-json",readyId)==PipecatMessageKind.Ignore && PipecatProtocol.Classify("[]",readyId)==PipecatMessageKind.Ignore,"Bad JSON not ignored"));
        Case("Duplicate message properties",()=>Expect(PipecatProtocol.Classify("{\"type\":\"x\",\"type\":\"bot-ready\"}",readyId)==PipecatMessageKind.Ignore,"Ambiguous JSON accepted"));
        Case("Agent speaking classifier",()=>Expect(PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"bot-started-speaking\"}",readyId)==PipecatMessageKind.BotStartedSpeaking && PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"bot-stopped-speaking\"}",readyId)==PipecatMessageKind.BotStoppedSpeaking && PipecatProtocol.Classify("{\"label\":\"rtvi-ai\",\"type\":\"bot-interrupted\"}",readyId)==PipecatMessageKind.BotStoppedSpeaking,"Agent speech not detected"));
        Case("Foreign speaking event ignored",()=>Expect(PipecatProtocol.Classify("{\"label\":\"other\",\"type\":\"bot-started-speaking\"}",readyId)==PipecatMessageKind.Ignore,"Unlabelled speech event ducked the cabinet"));
        Case("Busy classifier",()=>Expect(PipecatProtocol.Classify("{\"label\":\"pixelpilot\",\"type\":\"busy\"}",readyId)==PipecatMessageKind.Busy,"Busy missed"));
        Case("Peer-left classifier",()=>Expect(PipecatProtocol.Classify("{\"type\":\"signalling\",\"message\":{\"type\":\"peerLeft\"}}",readyId)==PipecatMessageKind.PeerLeft,"Peer-left missed"));
        Case("Renegotiate classifier",()=>Expect(PipecatProtocol.Classify("{\"type\":\"signalling\",\"message\":{\"type\":\"renegotiate\"}}",readyId)==PipecatMessageKind.Renegotiate,"Renegotiation missed"));
        Case("Agent command parsed",()=>Expect(PipecatProtocol.TryCommand("{\"label\":\"rtvi-ai\",\"type\":\"server-message\",\"data\":{\"t\":\"seawolf-command\",\"id\":\"c1\",\"action\":\"set_volume\",\"mode\":\"set\",\"level\":40}}",out var command) && command.Id=="c1" && command.Action=="set_volume" && command.Text("mode")=="set" && command.Integer("level")==40,"Command not parsed"));
        Case("Foreign server message ignored",()=>Expect(!PipecatProtocol.TryCommand("{\"label\":\"rtvi-ai\",\"type\":\"server-message\",\"data\":{\"t\":\"other\",\"id\":\"c1\",\"action\":\"x\"}}",out _) && !PipecatProtocol.TryCommand("{\"label\":\"rtvi-ai\",\"type\":\"server-message\",\"data\":{\"t\":\"seawolf-command\",\"action\":\"x\"}}",out _),"Uncorrelated or foreign command accepted"));
        Case("Command result shape",()=>{ var result=Newtonsoft.Json.Linq.JObject.Parse(PipecatProtocol.CommandResult("c1",true,"ok")); Expect((string)result["type"]=="client-message" && (string)result["data"]["t"]=="seawolf-command-result" && (string)result["data"]["d"]["id"]=="c1" && (bool)result["data"]["d"]["ok"],"Result not correlated"); });
        Case("Ready all prerequisites",()=>Expect(PipecatProtocol.Ready(true,true,true,true,true,true),"Ready never true"));
        for(var missing=0;missing<6;missing++) {var index=missing; Case("Ready requires prerequisite "+index,()=>{var values=new[]{true,true,true,true,true,true}; values[index]=false; Expect(!PipecatProtocol.Ready(values[0],values[1],values[2],values[3],values[4],values[5]),"False green without "+index);});}
        Case("Backoff bounded",()=>Expect(PipecatProtocol.RetryDelay(1,30)==1 && PipecatProtocol.RetryDelay(2,30)==2 && PipecatProtocol.RetryDelay(999,30)==30,"Wrong retry sequence"));
        Case("Loopback detection",()=>Expect(PipecatClientConfig.IsLocalHost("127.0.0.1") && PipecatClientConfig.IsLocalHost("::1") && PipecatClientConfig.IsLocalHost("localhost") && !PipecatClientConfig.IsLocalHost("localhost.example.com"),"Loopback classification"));
        Case("LAN HTTP",()=>Expect(Valid("http://10.0.0.159:7860") && Valid("http://192.168.1.1:7860") && Valid("http://172.26.245.18:7860") && Valid("http://pixelpilot.local:7860"),"LAN URL rejected"));
        Case("HTTP public rejected",()=>Expect(!Valid("http://example.com:7860") && !Valid("http://8.8.8.8:7860"),"Public HTTP accepted"));
        Case("HTTPS supported",()=>Expect(Valid("https://example.com"),"HTTPS rejected"));
        Case("No wildcard destinations",()=>Expect(!Valid("http://0.0.0.0:7860") && !Valid("http://[::]:7860"),"Wildcard accepted"));
        Case("No credentials or query",()=>Expect(!Valid("http://u:p@localhost:7860") && !Valid("http://localhost:7860?key=x") && !Valid("http://localhost:7860#x"),"Unsafe URL form accepted"));
        Case("No alternate offer host",()=>Expect(!Valid("http://localhost:7860","//other/offer") && !Valid("http://localhost:7860","/api/offer?x=y"),"Offer host/path override accepted"));
        Case("Configuration ranges",()=>{var config=ScriptableObject.CreateInstance<PipecatClientConfig>(); config.outputVolume=float.NaN; Expect(!config.TryGetOfferUri(out _,out _),"NaN accepted"); config.outputVolume=1; config.agentReadyTimeoutSeconds=0; Expect(!config.TryGetOfferUri(out _,out _),"Zero timeout accepted"); config.agentReadyTimeoutSeconds=90; config.rtviProtocolVersion="3.0.0"; Expect(!config.TryGetOfferUri(out _,out _),"Wrong protocol accepted"); Release(config);});
        CheckLanguageProtocol();
        CheckFileOverrides();
        CheckLocalPairing();
        CheckConnectionModes();
        CheckRuntimeConnectionSelection();
        CheckConnectionModeBuildTargets();
        CheckAndroidHostPolicy();
        var details=(failures.Count==0?"PASS":"FAIL")+"\n"+passed+" cases passed; "+failures.Count+" failed.\n"+string.Join("\n",failures);
        Directory.CreateDirectory(Application.temporaryCachePath);
        File.WriteAllText(ReportPath,details);
        Debug.Log("SEAWOLF_PROTOCOL_CONFIG "+details+"Report: "+ReportPath);
        if (failures.Count != 0) throw new InvalidOperationException("Pipecat configuration/protocol checks failed. See " + ReportPath);
    }

    private static string LanguageReply(JObject request, string language, string status = null,
        string pendingLanguage = null, string code = null, bool reconnect = false)
    {
        var type = (string)request["data"]["t"];
        var result = new JObject { ["ok"] = code == null, ["language"] = language, ["pending_language"] = pendingLanguage };
        if (code == null)
        {
            result["status"] = status ?? (type == PipecatProtocol.SetLanguageType ? "applied" : "ready");
            if (type == PipecatProtocol.SetLanguageType) result["changed"] = false;
        }
        else
        {
            result["code"] = code;
            result["reconnect_required"] = reconnect;
        }

        return new JObject
        {
            ["label"] = "rtvi-ai", ["type"] = "server-response", ["id"] = (string)request["id"],
            ["data"] = new JObject { ["t"] = type, ["d"] = result }
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    private static string LanguageError(JObject request) => new JObject
    {
        ["label"] = "rtvi-ai", ["type"] = "error-response", ["id"] = (string)request["id"],
        ["data"] = new JObject { ["error"] = "Unsupported custom message" }
    }.ToString(Newtonsoft.Json.Formatting.None);

    private sealed class LanguagePeer
    {
        public readonly List<JObject> Requests = new List<JObject>();
        public readonly List<(string Code, bool Reconnect)> Errors = new List<(string, bool)>();
        public readonly PipecatLanguageSync Sync;

        public LanguagePeer()
        {
            Sync = new PipecatLanguageSync(json => { Requests.Add(JObject.Parse(json)); return true; },
                (code, reconnect) => Errors.Add((code, reconnect)));
        }

        public JObject Last => Requests[Requests.Count - 1];

        public void Ready(string language)
        {
            Sync.SetDesiredLanguage(language);
            Sync.OnBotReady(0);
            Sync.Tick(0, false);
            Expect(Sync.HandleResponse(LanguageReply(Last, language), 0), "Startup query was not accepted");
            Expect(Sync.IsSynchronized, "Startup state did not match the saved language");
        }
    }

    private static void CheckLanguageProtocol()
    {
        Case("Language startup and runtime wire shape", () =>
        {
            foreach (var language in new[] { ArcadeSettings.Language.English, ArcadeSettings.Language.French })
            {
                string code = language == ArcadeSettings.Language.English ? "en" : "fr";
                var offer = JObject.Parse(PipecatProtocol.Offer("v=0", PipecatProtocol.LanguageCode(language)));
                Expect((string)offer["request_data"]["language"] == code, "Offer omitted the canonical language");
            }
            var set = JObject.Parse(PipecatProtocol.SetLanguage("request", "fr"));
            var get = JObject.Parse(PipecatProtocol.GetLanguage("query"));
            Expect((string)set["label"] == "rtvi-ai" && (string)set["type"] == "client-message" &&
                (string)set["id"] == "request" && (string)set["data"]["t"] == "set-language" &&
                (string)set["data"]["d"]["language"] == "fr", "Set packet did not match the RTVI envelope");
            Expect((string)get["data"]["t"] == "get-language" && get["data"]["d"] is JObject body &&
                !body.HasValues, "State query did not include an empty data object");
        });

        Case("Latest selection before bot-ready is reconciled", () =>
        {
            var peer = new LanguagePeer();
            peer.Sync.SetDesiredLanguage("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(0, false);
            Expect(peer.Requests.Count == 0 && !peer.Sync.IsSynchronized, "Disconnected client tried to send");
            peer.Sync.OnBotReady(1);
            Expect(peer.Sync.State == VoiceLanguageState.Checking, "Startup incorrectly showed a language switch");
            peer.Sync.Tick(1, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "fr", "changing", "fr"), 1);
            Expect(!peer.Sync.IsSynchronized && peer.Sync.State == VoiceLanguageState.Switching,
                "Changing state did not block the microphone and show the switch");
            peer.Sync.Tick(3, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en"), 3);
            peer.Sync.Tick(3, false);
            Expect((string)peer.Last["data"]["d"]["language"] == "fr", "Pre-ready selection was lost");
            Expect(peer.Sync.HandleResponse(LanguageReply(peer.Last, "fr"), 3) &&
                peer.Sync.IsSynchronized, "Matching no-op acknowledgement was not accepted");
        });

        Case("Rapid toggles serialize changes and require a fresh grip", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            Expect(peer.Sync.AllowGrip(true), "Synchronized voice blocked a new press");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, true);
            Expect(peer.Requests.Count == 1, "Set sent before the old microphone turn finished");
            peer.Sync.AllowGrip(false);
            peer.Sync.Tick(2, false);
            var french = peer.Last;
            peer.Sync.SetDesiredLanguage("en");
            peer.Sync.Tick(3, false);
            Expect(peer.Requests.Count == 2 && !peer.Sync.AllowGrip(true), "Pending turn admitted input or sent a second set");

            var malformed = JObject.Parse(LanguageReply(french, "fr"));
            malformed["data"]["d"]["ok"] = "true";
            Expect(!peer.Sync.HandleResponse(malformed.ToString(), 3) &&
                !peer.Sync.HandleResponse(LanguageReply(french, "en"), 3), "Malformed or wrong-language response was accepted");
            var wrongType = JObject.Parse(LanguageReply(french, "fr"));
            wrongType["data"]["t"] = "get-language";
            Expect(!peer.Sync.HandleResponse(wrongType.ToString(), 3), "Wrong command acknowledged a set request");
            peer.Sync.HandleResponse(LanguageReply(french, "fr"), 4);
            Expect(!peer.Sync.IsSynchronized, "Old reply overwrote the newer desired language");
            peer.Sync.Tick(4, false);
            Expect((string)peer.Last["data"]["d"]["language"] == "en" &&
                !peer.Sync.HandleResponse(LanguageReply(french, "fr"), 4), "Stale ID affected the second request");
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en"), 5);
            Expect(peer.Sync.IsSynchronized && peer.Sync.State == VoiceLanguageState.Ready &&
                !peer.Sync.AllowGrip(true), "Status did not return to ready or a held grip resumed");
            peer.Sync.AllowGrip(false);
            Expect(peer.Sync.AllowGrip(true), "Release did not arm the next utterance");
        });

        Case("Missing acknowledgement queries before retrying the same request ID", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, false);
            var original = peer.Last;
            peer.Sync.Tick(317, false);
            Expect((string)peer.Last["data"]["t"] == "get-language", "Timed-out set skipped reconciliation");
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en"), 317);
            Expect(JToken.DeepEquals(original, peer.Last), "Retry changed the original ID or language");
            peer.Sync.HandleResponse(LanguageReply(original, "fr"), 318);
            Expect(!peer.Sync.IsSynchronized, "Cached reply was treated as the current state");
            peer.Sync.Tick(318, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "fr"), 319);
            Expect(peer.Sync.IsSynchronized, "State query did not resolve a lost acknowledgement");
        });

        Case("Busy requests wait for the server and retry at most once", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, false);
            var original = peer.Last;
            peer.Sync.HandleResponse(LanguageReply(original, "en", pendingLanguage: "fr",
                code: "language-change-in-progress"), 2);
            peer.Sync.Tick(2, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en", "changing", "fr"), 2);
            peer.Sync.Tick(3, false);
            Expect(peer.Requests.Count == 3 && !peer.Sync.IsSynchronized, "Busy server accepted new input or received another set");
            peer.Sync.Tick(4, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en"), 4);
            peer.Sync.Tick(4, false);
            Expect((string)peer.Last["data"]["t"] == "set-language" &&
                (string)peer.Last["id"] != (string)original["id"], "New intent did not get a new ID");
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en", code: "language-change-in-progress"), 5);
            peer.Sync.Tick(5, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en"), 5);
            peer.Sync.Tick(10, false);
            Expect(peer.Requests.Count == 6 && peer.Errors.Count == 2 &&
                !peer.Sync.IsSynchronized && peer.Sync.State == VoiceLanguageState.Unavailable,
                "Repeated busy failure looped, released the input gate, or left the switch indicator active");
        });

        Case("Reconnect discards pending replies and reuses the desired language", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, false);
            var old = peer.Last;
            peer.Sync.HandleResponse(LanguageReply(old, "en", code: "language-change-failed", reconnect: true), 2);
            Expect(peer.Errors.Count == 1 && peer.Errors[0].Reconnect && !peer.Sync.IsSynchronized,
                "Uncertain server update did not require reconnect");
            peer.Sync.OnBotReady(3);
            peer.Sync.Tick(3, false);
            Expect(peer.Sync.DesiredLanguage == "fr" && !peer.Sync.HandleResponse(LanguageReply(old, "fr"), 3),
                "Reconnect discarded the setting or accepted a stale set reply");
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "fr"), 4);
            Expect(peer.Sync.IsSynchronized, "Persisted language did not synchronize after reconnect");
        });

        Case("Silent older agent permits voice without inventing a confirmed language", () =>
        {
            var peer = new LanguagePeer();
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.OnBotReady(0);
            Expect(!peer.Sync.AllowGrip(true), "Startup probe admitted microphone input");
            foreach (int now in new[] { 0, 5, 10, 15, 20 }) peer.Sync.Tick(now, false);
            Expect(peer.Requests.Count == 3 && peer.Errors.Count == 0 &&
                peer.Sync.CanTransmit && !peer.Sync.IsSynchronized &&
                peer.Sync.State == VoiceLanguageState.Legacy,
                "Older agent blocked voice, looped, or claimed a confirmed language");
            Expect(!peer.Sync.AllowGrip(true), "Held grip resumed automatically after fallback");
            peer.Sync.AllowGrip(false);
            Expect(peer.Sync.AllowGrip(true), "Fresh press could not use the older agent");
            peer.Sync.SetDesiredLanguage("en");
            peer.Sync.Tick(30, false);
            Expect(peer.Requests.Count == 3 && peer.Sync.CanTransmit &&
                peer.Sync.State == VoiceLanguageState.Legacy, "A setting change sent unsupported commands");
            peer.Sync.Disconnect(true);
            Expect(!peer.Sync.CanTransmit, "Disconnected legacy peer still admitted input");
            peer.Sync.OnBotReady(40);
            peer.Sync.Tick(40, false);
            Expect(peer.Sync.State == VoiceLanguageState.Checking && peer.Requests.Count == 4,
                "Reconnect did not check the new agent's capabilities");
        });

        Case("Only a correlated startup rejection selects the older-agent fallback", () =>
        {
            var peer = new LanguagePeer();
            peer.Sync.SetDesiredLanguage("en");
            peer.Sync.OnBotReady(0);
            peer.Sync.Tick(0, false);
            var rejection = JObject.Parse(LanguageError(peer.Last));
            rejection["id"] = "unrelated";
            Expect(!peer.Sync.HandleResponse(rejection.ToString(), 1) && !peer.Sync.CanTransmit,
                "Unrelated error opened the microphone");
            rejection["id"] = peer.Last["id"];
            rejection["label"] = "unrelated";
            Expect(!peer.Sync.HandleResponse(rejection.ToString(), 1), "Wrong RTVI label was accepted");
            Expect(peer.Sync.HandleResponse(LanguageError(peer.Last), 1) && peer.Sync.CanTransmit &&
                !peer.Sync.IsSynchronized && peer.Errors.Count == 0,
                "Unsupported custom request did not preserve ordinary voice");
        });

        Case("A late capable reply restores normal language switching after fallback", () =>
        {
            var peer = new LanguagePeer();
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.OnBotReady(0);
            foreach (int now in new[] { 0, 5, 10, 15 }) peer.Sync.Tick(now, false);
            Expect(peer.Sync.CanTransmit, "Older-agent fallback was not reached");
            var query = peer.Last;
            Expect(peer.Sync.HandleResponse(LanguageReply(query, "en"), 16) && !peer.Sync.CanTransmit,
                "Late support reply failed to restore the input gate");
            peer.Sync.Tick(16, true);
            Expect(peer.Requests.Count == 3, "Late support interrupted an active utterance");
            peer.Sync.Tick(17, false);
            Expect((string)peer.Last["data"]["t"] == "set-language" && !peer.Sync.CanTransmit,
                "Saved language was not applied after late capability detection");
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "fr"), 18);
            Expect(peer.Sync.IsSynchronized && peer.Sync.CanTransmit &&
                peer.Sync.State == VoiceLanguageState.Ready, "Late capable agent remained in fallback");
        });

        Case("A supported agent never falls back during a failed language change", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, false);
            foreach (int now in new[] { 317, 322, 327, 332 }) peer.Sync.Tick(now, false);
            Expect(!peer.Sync.CanTransmit && !peer.Sync.IsSynchronized &&
                peer.Sync.State == VoiceLanguageState.Unavailable &&
                peer.Errors.Count == 1 && peer.Errors[0].Reconnect,
                "Unconfirmed switch fell back to ordinary input");
        });

        Case("A supported agent's rejected change remains an error", () =>
        {
            var peer = new LanguagePeer();
            peer.Ready("en");
            peer.Sync.SetDesiredLanguage("fr");
            peer.Sync.Tick(1, false);
            Expect(peer.Sync.HandleResponse(LanguageError(peer.Last), 2) &&
                !peer.Sync.CanTransmit && peer.Sync.State == VoiceLanguageState.Unavailable &&
                peer.Errors.Count == 1 && peer.Errors[0].Reconnect,
                "Rejected switch downgraded a capable agent");
        });

        Case("A changing startup state proves support even without a final state reply", () =>
        {
            var peer = new LanguagePeer();
            peer.Sync.SetDesiredLanguage("en");
            peer.Sync.OnBotReady(0);
            peer.Sync.Tick(0, false);
            peer.Sync.HandleResponse(LanguageReply(peer.Last, "en", "changing", "fr"), 1);
            foreach (int now in new[] { 3, 8, 13, 18 }) peer.Sync.Tick(now, false);
            Expect(!peer.Sync.CanTransmit && peer.Sync.State == VoiceLanguageState.Unavailable &&
                peer.Errors.Count == 1 && peer.Errors[0].Reconnect,
                "Known support was forgotten during startup reconciliation");
        });

        Case("Sending failure is a connection error rather than unsupported language", () =>
        {
            var errors = new List<bool>();
            var sync = new PipecatLanguageSync(_ => false, (_, reconnect) => errors.Add(reconnect));
            sync.SetDesiredLanguage("en");
            sync.OnBotReady(0);
            sync.Tick(0, false);
            Expect(!sync.CanTransmit && sync.State == VoiceLanguageState.Unavailable &&
                errors.Count == 1 && errors[0], "Broken transport enabled legacy input");
        });
    }

    private static void CheckLocalPairing()
    {
        Case("Paired endpoint contract and explicit default mode", () =>
        {
            Expect(PipecatClientConfig.PairedServerBaseUrl == "http://127.0.0.1:7860" &&
                PipecatClientConfig.PairedOfferPath == "/api/offer" &&
                PipecatClientConfig.PairedProtocolVersion == "2.1.0", "Paired endpoint contract drifted");
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try { Expect(config.connectionMode == PipecatConnectionMode.SameComputer, "A fresh configuration must use the explicit same-computer default"); }
            finally { Release(config); }
        });
        Case("Local pairing owns connection fields and preserves audio settings", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.serverBaseUrl = "https://previous.example.com:8123";
                config.offerPath = "/previous/offer";
                config.autoConnect = false;
                config.rtviProtocolVersion = "1.0.0";
                config.iceServers = new[] { new PipecatIceServer { urls = new[] { "stun:previous.example.com:3478" } } };
                config.outputVolume = 0.37f;
                config.microphoneDeviceName = "validation microphone";
                config.agentReadyTimeoutSeconds = 125f;
                config.signalingTimeoutSeconds = 23f;
                PipecatClientConfig.ApplyLocalPairing(config);
                ExpectPaired(config);
                Expect(Math.Abs(config.outputVolume - 0.37f) < 0.001f && config.microphoneDeviceName == "validation microphone" &&
                    config.agentReadyTimeoutSeconds == 125f && config.signalingTimeoutSeconds == 23f,
                    "Pairing changed audio preferences or timeouts");
            }
            finally { Release(config); }
        });
        var directory = Path.Combine(Path.GetTempPath(), "seawolf-paired-endpoint-validation-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "pipecat-client.json");
        Directory.CreateDirectory(directory);
        try
        {
            Case("Paired first run inherits connection defaults", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, true);
                try
                {
                    Expect(warning == null && File.Exists(path), "First paired run failed");
                    ExpectPaired(config);
                    var json = JObject.Parse(File.ReadAllText(path));
                    Expect(json["connectionMode"] == null && json["lanServerAddress"] == null &&
                        json["serverBaseUrl"] == null && json["offerPath"] == null && json["autoConnect"] == null &&
                        json["rtviProtocolVersion"] == null && json["iceServers"] == null && json["outputVolume"] != null,
                        "Generated preferences pin a destination instead of inheriting the packaged connection");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, new JObject {
                ["serverBaseUrl"] = "http://previous.example.com:9999", ["offerPath"] = "//previous.example.com/offer",
                ["autoConnect"] = false, ["rtviProtocolVersion"] = "1.0.0",
                ["iceServers"] = new JArray(new JObject { ["urls"] = new JArray("stun:previous.example.com:3478") }),
                ["outputVolume"] = 0.42, ["microphoneDeviceName"] = "preserved device", ["agentReadyTimeoutSeconds"] = 123
            }.ToString());
            Case("Stale connection overrides normalize before validation", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, true);
                try
                {
                    Expect(warning == null, "Stale connection-only settings incorrectly invalidated the override");
                    ExpectPaired(config);
                    Expect(Math.Abs(config.outputVolume - 0.42f) < 0.001f && config.microphoneDeviceName == "preserved device" &&
                        config.agentReadyTimeoutSeconds == 123f, "Valid audio preferences were discarded with the stale endpoint");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"serverBaseUrl\":\"http://192.168.1.50:8123\",\"offerPath\":\"/custom/offer\",\"autoConnect\":false,\"outputVolume\":0.61}");
            Case("Legacy raw loader keeps caller connection settings", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false);
                try
                {
                    Expect(warning == null && config.serverBaseUrl == "http://192.168.1.50:8123" &&
                        config.offerPath == "/custom/offer" && !config.autoConnect && Math.Abs(config.outputVolume - 0.61f) < 0.001f,
                        "Local pairing leaked into explicit LAN mode");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"serverBaseUrl\":\"http://previous.example.com:9999\",\"autoConnect\":false,\"outputVolume\":7}");
            Case("Invalid audio preferences still fall back to paired defaults", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, true);
                try { Expect(warning != null, "Invalid volume was accepted"); ExpectPaired(config); }
                finally { Release(config); }
            });
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
        }
    }

    private static void ExpectPaired(PipecatClientConfig config)
    {
        Expect(config.serverBaseUrl == PipecatClientConfig.PairedServerBaseUrl &&
            config.offerPath == PipecatClientConfig.PairedOfferPath && config.autoConnect &&
            config.rtviProtocolVersion == PipecatClientConfig.PairedProtocolVersion &&
            config.iceServers != null && config.iceServers.Length == 0,
            "A paired connection setting was overridden");
        Expect(config.TryGetOfferUri(out var endpoint, out _) && endpoint.AbsoluteUri == "http://127.0.0.1:7860/api/offer",
            "Paired offer URL does not target the branch's Pipecat server");
    }

    private static bool ModeValid(PipecatConnectionMode mode, string host, out string endpoint)
    {
        var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
        try
        {
            config.connectionMode = mode;
            config.lanServerAddress = host;
            PipecatClientConfig.ApplyConnectionMode(config);
            bool valid = config.TryGetOfferUri(out var uri, out _);
            endpoint = uri != null ? uri.AbsoluteUri : null;
            return valid;
        }
        finally { Release(config); }
    }

    private static void CheckConnectionModes()
    {
        Case("Explicit mode values", () => Expect((int)PipecatConnectionMode.SameComputer == 0 &&
            (int)PipecatConnectionMode.LocalNetwork == 1 && PipecatClientConfig.PairedPort == 7860,
            "Serialized mode or fixed signaling port changed"));
        Case("Same-computer mode ignores the saved LAN host", () =>
            Expect(ModeValid(PipecatConnectionMode.SameComputer, "192.168.1.50", out var endpoint) &&
                endpoint == "http://127.0.0.1:7860/api/offer", "Same-computer mode used a LAN destination"));
        Case("LAN mode uses laptop IPv4 and paired port", () =>
            Expect(ModeValid(PipecatConnectionMode.LocalNetwork, "192.168.1.50", out var endpoint) &&
                endpoint == "http://192.168.1.50:7860/api/offer", "LAN mode was forced to loopback or another port"));
        Case("LAN mode accepts a local hostname", () =>
            Expect(ModeValid(PipecatConnectionMode.LocalNetwork, "pixelpilot.local", out var endpoint) &&
                endpoint == "http://pixelpilot.local:7860/api/offer", "Local hostname was rejected"));
        Case("LAN mode rejects loopback including mapped IPv6", () =>
        {
            foreach (var host in new[] { "localhost", "localhost.", "127.0.0.1", "127.1", "::1", "[::1]", "::ffff:127.0.0.1" })
                Expect(!ModeValid(PipecatConnectionMode.LocalNetwork, host, out _), "LAN mode accepted loopback " + host);
        });
        Case("LAN mode rejects empty and wildcard destinations", () =>
        {
            foreach (var host in new[] { "", " ", "0.0.0.0", "::", "*" })
                Expect(!ModeValid(PipecatConnectionMode.LocalNetwork, host, out _), "LAN mode accepted missing/wildcard host " + host);
        });
        Case("LAN host accepts no URL path port or credentials", () =>
        {
            foreach (var host in new[] { "http://192.168.1.50", "192.168.1.50:7860", "laptop.local/offer", "user@laptop.local", "laptop.local?x=1", "bad host" })
                Expect(!ModeValid(PipecatConnectionMode.LocalNetwork, host, out _), "LAN host accepted an invalid host form " + host);
        });
        Case("Undefined connection mode is invalid", () =>
            Expect(!ModeValid((PipecatConnectionMode)99, "192.168.1.50", out _), "Undefined connection mode accepted"));
        Case("Mode switching retains the laptop address and audio preferences", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.connectionMode = PipecatConnectionMode.LocalNetwork;
                config.lanServerAddress = "192.168.1.50";
                config.outputVolume = .45f;
                config.microphoneDeviceName = "validation mic";
                config.agentReadyTimeoutSeconds = 117;
                PipecatClientConfig.ApplyConnectionMode(config);
                config.connectionMode = PipecatConnectionMode.SameComputer;
                PipecatClientConfig.ApplyConnectionMode(config);
                ExpectPaired(config);
                config.connectionMode = PipecatConnectionMode.LocalNetwork;
                PipecatClientConfig.ApplyConnectionMode(config);
                Expect(config.TryGetOfferUri(out var uri, out _) && uri.Host == "192.168.1.50" &&
                    config.lanServerAddress == "192.168.1.50" && Math.Abs(config.outputVolume - .45f) < .001f &&
                    config.microphoneDeviceName == "validation mic" && config.agentReadyTimeoutSeconds == 117,
                    "Switching scenarios discarded settings or retained the wrong endpoint");
            }
            finally { Release(config); }
        });

        var directory = Path.Combine(Path.GetTempPath(), "seawolf-connection-mode-validation-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "pipecat-client.json");
        Directory.CreateDirectory(directory);
        try
        {
            Case("Generated preferences follow an upgraded build destination", () =>
            {
                var template = ScriptableObject.CreateInstance<PipecatClientConfig>();
                try
                {
                    template.connectionMode = PipecatConnectionMode.LocalNetwork;
                    template.lanServerAddress = "192.168.1.50";
                    template.outputVolume = .35f;
                    var initial = PipecatClientConfig.LoadFromPath(path, out var initialWarning, false, true, template);
                    try { Expect(initialWarning == null && initial.TryGetOfferUri(out var uri, out _) &&
                        uri.Host == "192.168.1.50", "Initial packaged destination not used"); }
                    finally { Release(initial); }
                    template.lanServerAddress = "192.168.1.60";
                    template.outputVolume = .8f;
                    var upgraded = PipecatClientConfig.LoadFromPath(path, out var warning, false, true, template);
                    try { Expect(warning == null && upgraded.TryGetOfferUri(out var uri, out _) &&
                        uri.Host == "192.168.1.60" && Math.Abs(upgraded.outputVolume - .35f) < .001f,
                        "Generated JSON pinned the previous build's host or lost audio preferences"); }
                    finally { Release(upgraded); }
                    template.connectionMode = PipecatConnectionMode.SameComputer;
                    var localBuild = PipecatClientConfig.LoadFromPath(path, out var localWarning, false, true, template);
                    try { Expect(localWarning == null && localBuild.connectionMode == PipecatConnectionMode.SameComputer &&
                        Math.Abs(localBuild.outputVolume - .35f) < .001f, "Generated preferences pinned the previous mode");
                        ExpectPaired(localBuild); }
                    finally { Release(localBuild); }
                }
                finally { Release(template); }
            });
            Case("Deliberate destination override survives an upgraded build", () =>
            {
                File.WriteAllText(path, "{\"connectionMode\":\"LocalNetwork\",\"lanServerAddress\":\"192.168.1.50\"}");
                var template = ScriptableObject.CreateInstance<PipecatClientConfig>();
                template.connectionMode = PipecatConnectionMode.LocalNetwork;
                template.lanServerAddress = "192.168.1.60";
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true, template);
                try { Expect(warning == null && config.TryGetOfferUri(out var uri, out _) &&
                    uri.Host == "192.168.1.50", "A deliberate override was replaced by the new packaged host"); }
                finally { Release(config); Release(template); }
            });
            File.WriteAllText(path, new JObject {
                ["connectionMode"] = "LocalNetwork", ["lanServerAddress"] = "192.168.1.50",
                ["serverBaseUrl"] = "http://old.example.com:9999", ["offerPath"] = "//old.example.com/offer",
                ["autoConnect"] = false, ["rtviProtocolVersion"] = "1.0.0", ["outputVolume"] = .48,
                ["iceServers"] = new JArray(new JObject { ["urls"] = new JArray("stun:old.example.com:3478") })
            }.ToString());
            Case("Explicit LAN JSON wins over stale same-computer fields", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try
                {
                    Expect(warning == null && config.connectionMode == PipecatConnectionMode.LocalNetwork &&
                        config.TryGetOfferUri(out var uri, out _) && uri.AbsoluteUri == "http://192.168.1.50:7860/api/offer" &&
                        config.autoConnect && config.iceServers.Length == 0 && config.rtviProtocolVersion == "2.1.0" &&
                        Math.Abs(config.outputVolume - .48f) < .001f, "Explicit LAN scenario was redirected or valid preferences discarded");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"connectionMode\":\"SameComputer\",\"lanServerAddress\":\"192.168.1.50\",\"serverBaseUrl\":\"http://old.example.com\",\"autoConnect\":false}");
            Case("Explicit same-computer JSON selects loopback", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try { Expect(warning == null && config.connectionMode == PipecatConnectionMode.SameComputer, "Same-computer mode not loaded"); ExpectPaired(config); }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"connectionMode\":\"LocalNetwork\",\"lanServerAddress\":\"\"}");
            Case("Invalid LAN destination stays LAN and unavailable", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try
                {
                    Expect(warning != null && config.connectionMode == PipecatConnectionMode.LocalNetwork &&
                        !config.TryGetOfferUri(out _, out _), "Invalid LAN scenario silently fell back to a local connection");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"connectionMode\":\"LocalNetwork\",\"lanServerAddress\":\"192.168.1.50\",\"outputVolume\":7}");
            Case("Audio fallback preserves the explicitly selected LAN mode", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try
                {
                    Expect(warning != null && config.connectionMode == PipecatConnectionMode.LocalNetwork &&
                        config.lanServerAddress == "192.168.1.50" && config.TryGetOfferUri(out var uri, out _) &&
                        uri.AbsoluteUri == "http://192.168.1.50:7860/api/offer" && config.outputVolume >= 0 && config.outputVolume <= 1,
                        "Invalid audio preference changed the selected test scenario");
                }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"serverBaseUrl\":\"http://old.example.com:9999\",\"autoConnect\":false}");
            Case("Legacy JSON without a mode preserves the Inspector scenario", () =>
            {
                var template = Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
                var expected = template != null ? UnityEngine.Object.Instantiate(template) : ScriptableObject.CreateInstance<PipecatClientConfig>();
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try
                {
                    PipecatClientConfig.ApplyConnectionMode(expected);
                    Expect(warning == null && config.connectionMode == expected.connectionMode &&
                        config.lanServerAddress == expected.lanServerAddress && config.serverBaseUrl == expected.serverBaseUrl &&
                        config.autoConnect, "Legacy endpoint fields changed the explicitly selected Inspector scenario");
                }
                finally { Release(config); Release(expected); }
            });
            File.WriteAllText(path, "{\"connectionMode\":\"UnexpectedMode\"}");
            Case("Unknown JSON connection mode is rejected", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try { Expect(warning != null && !config.TryGetOfferUri(out _, out _), "Unknown mode silently selected a usable connection"); }
                finally { Release(config); }
            });
            File.WriteAllText(path, "{\"connectionMode\":99}");
            Case("Undefined numeric JSON mode is rejected", () =>
            {
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true);
                try { Expect(warning != null && !config.TryGetOfferUri(out _, out _), "Undefined numeric mode silently selected a usable connection"); }
                finally { Release(config); }
            });
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
        }
    }

    private static void CheckRuntimeConnectionSelection()
    {
        var directory = Path.Combine(Path.GetTempPath(), "seawolf-runtime-connection-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "preferences.json");
        Directory.CreateDirectory(directory);
        var current = ScriptableObject.CreateInstance<PipecatClientConfig>();
        try
        {
            current.outputVolume = 0.37f;
            current.microphoneDeviceName = "preserved microphone";
            current.agentReadyTimeoutSeconds = 123;
            Case("Runtime first selection preserves audio defaults", () =>
            {
                Expect(PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.LocalNetwork,
                    " 192.168.1.50 ", out var error), error);
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true, current);
                try { Expect(warning == null && config.serverBaseUrl == "http://192.168.1.50:7860" &&
                    Math.Abs(config.outputVolume - 0.37f) < 0.001f && config.microphoneDeviceName == "preserved microphone" &&
                    config.agentReadyTimeoutSeconds == 123, "First runtime selection discarded audio preferences"); }
                finally { Release(config); }
            });
            Case("Runtime address replacement persists and retains preferences", () =>
            {
                Expect(PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.LocalNetwork,
                    "10.0.0.42", out var error), error);
                var config = PipecatClientConfig.LoadFromPath(path, out var warning, false, true, current);
                try { Expect(warning == null && config.TryGetOfferUri(out var endpoint, out _) &&
                    endpoint.AbsoluteUri == "http://10.0.0.42:7860/api/offer" && Math.Abs(config.outputVolume - 0.37f) < 0.001f,
                    "Runtime selection did not survive reload"); }
                finally { Release(config); }
            });
            Case("Invalid runtime addresses leave preferences unchanged", () =>
            {
                string before = File.ReadAllText(path);
                foreach (string host in new[] { "", "127.0.0.1", "0.0.0.0", "8.8.8.8", "http://192.168.1.1", "192.168.1.1:7860", "192.168.1", "10.1", "010.0.0.1", "fd00::1" })
                    Expect(!PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.LocalNetwork,
                        host, out _) && File.ReadAllText(path) == before, "Invalid runtime address modified preferences: " + host);
                Expect(!PipecatClientConfig.TrySaveConnectionSelection(path, current, (PipecatConnectionMode)99, "10.0.0.1", out _) &&
                    File.ReadAllText(path) == before, "Undefined mode modified preferences");
            });
            Case("Desktop runtime selection can return to same-computer mode", () =>
            {
                Expect(PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.SameComputer,
                    "10.0.0.42", out var error), error);
                var config = PipecatClientConfig.LoadFromPath(path, out _, false, true, current);
                try { Expect(config.serverBaseUrl == PipecatClientConfig.PairedServerBaseUrl && config.lanServerAddress == "10.0.0.42",
                    "Changing test mode lost the LAN address or retained the wrong endpoint"); }
                finally { Release(config); }
            });
            Case("Malformed runtime preferences are preserved on save failure", () =>
            {
                File.WriteAllText(path, "not-json");
                Expect(!PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.LocalNetwork,
                    "10.0.0.42", out _) && File.ReadAllText(path) == "not-json", "A malformed preference file was overwritten");
            });
            Case("Invalid existing preference types fail without changing the session file", () =>
            {
                const string invalid = "{\"outputVolume\":\"loud\"}";
                File.WriteAllText(path, invalid);
                Expect(!PipecatClientConfig.TrySaveConnectionSelection(path, current, PipecatConnectionMode.LocalNetwork,
                    "10.0.0.42", out _) && File.ReadAllText(path) == invalid, "Invalid preference types escaped validation");
            });
            Case("Failed runtime write leaves no temporary preferences", () =>
            {
                File.WriteAllText(path, "{}");
                Expect(!PipecatClientConfig.TrySaveConnectionSelection(Path.Combine(path, "unwritable.json"), current,
                    PipecatConnectionMode.LocalNetwork, "10.0.0.42", out _), "A file was accepted as the output directory");
                Expect(Directory.GetFiles(directory, "*.tmp-*").Length == 0, "Failed save left temporary data behind");
            });
        }
        finally
        {
            Release(current);
            if (File.Exists(path)) File.Delete(path);
            if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
        }
    }

    private static void CheckConnectionModeBuildTargets()
    {
        Case("Unsupported native-plugin targets fail before building", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                foreach (var target in new[] { BuildTarget.WebGL, BuildTarget.WSAPlayer, BuildTarget.NoTarget })
                {
                    bool rejected = false;
                    try { PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, target); }
                    catch (BuildFailedException) { rejected = true; }
                    Expect(rejected, "A build accepted a target unsupported by the native voice client: " + target);
                }
            }
            finally { Release(config); }
        });
        Case("Native Quest rejects same-computer mode during Editor builds", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.connectionMode = PipecatConnectionMode.SameComputer;
                bool rejected = false;
                try { PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, BuildTarget.Android); }
                catch (BuildFailedException) { rejected = true; }
                Expect(rejected, "An Android build accepted loopback because validation ran in the Editor");
            }
            finally { Release(config); }
        });
        Case("Desktop build respects explicitly selected LAN mode", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.connectionMode = PipecatConnectionMode.LocalNetwork;
                config.lanServerAddress = "192.168.1.50";
                var endpoint = PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, BuildTarget.StandaloneWindows64);
                Expect(endpoint.AbsoluteUri == "http://192.168.1.50:7860/api/offer", "Desktop target silently forced same-computer mode");
            }
            finally { Release(config); }
        });
        Case("Native Quest build respects selected laptop host", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.connectionMode = PipecatConnectionMode.LocalNetwork;
                config.lanServerAddress = "192.168.1.50";
                var endpoint = PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, BuildTarget.Android);
                Expect(endpoint.AbsoluteUri == "http://192.168.1.50:7860/api/offer", "Quest target used another host or port");
            }
            finally { Release(config); }
        });
        Case("Desktop build supports selected same-computer mode", () =>
        {
            var config = ScriptableObject.CreateInstance<PipecatClientConfig>();
            try
            {
                config.connectionMode = PipecatConnectionMode.SameComputer;
                config.lanServerAddress = "192.168.1.50";
                var endpoint = PipecatVoiceBuildPolicy.ValidateConfigurationForTarget(config, BuildTarget.StandaloneWindows64);
                Expect(endpoint.AbsoluteUri == "http://127.0.0.1:7860/api/offer", "Desktop same-computer build used a LAN host");
            }
            finally { Release(config); }
        });
    }

    private static void CheckAndroidHostPolicy()
    {
        const string android = "http://schemas.android.com/apk/res/android";
        var directory = Path.Combine(Path.GetTempPath(), "seawolf-android-policy-validation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var manifestPath = Path.Combine(directory, "AndroidManifest.xml");
        var policyPath = Path.Combine(directory, "res", "xml", "pipecat_network_security_config.xml");
        var conflictDirectory = Path.Combine(directory, "conflict");
        var conflictManifestPath = Path.Combine(conflictDirectory, "AndroidManifest.xml");
        var customPolicyPath = Path.Combine(conflictDirectory, "res", "xml", "existing_security_config.xml");
        var conflictGeneratedPath = Path.Combine(conflictDirectory, "res", "xml", "pipecat_network_security_config.xml");
        const string manifestText = @"<manifest xmlns:android=""http://schemas.android.com/apk/res/android"" package=""com.seawolf.validation"">
  <uses-permission android:name=""android.permission.INTERNET"" />
  <uses-permission android:name=""android.permission.RECORD_AUDIO"" />
  <uses-feature android:name=""android.hardware.vr.headtracking"" android:required=""true"" />
  <application android:label=""@string/app_name"" android:allowBackup=""false"">
    <activity android:name=""com.unity3d.player.UnityPlayerGameActivity"" android:exported=""true"">
      <meta-data android:name=""com.oculus.vr.focusaware"" android:value=""true"" />
    </activity>
    <meta-data android:name=""com.oculus.supportedDevices"" android:value=""quest|quest2|quest3"" />
  </application>
</manifest>";
        try
        {
            File.WriteAllText(manifestPath, manifestText);
            Case("Android release policy is rejected without writes", () =>
            {
                string before = File.ReadAllText(manifestPath);
                bool rejected = false;
                try { PipecatVoiceBuildPolicy.ApplyAndroidDevelopmentPolicy(manifestPath, false); }
                catch (BuildFailedException) { rejected = true; }
                Expect(rejected && File.ReadAllText(manifestPath) == before && !File.Exists(policyPath),
                    "Release build acquired a cleartext policy");
            });
            Case("Android development policy supports runtime LAN address changes", () =>
            {
                PipecatVoiceBuildPolicy.ApplyAndroidDevelopmentPolicy(manifestPath, true);
                var policy = ReadXml(policyPath);
                var baseline = policy.SelectSingleNode("/network-security-config/base-config") as XmlElement;
                Expect(baseline != null && baseline.GetAttribute("cleartextTrafficPermitted") == "true" &&
                    policy.SelectNodes("/network-security-config/domain-config").Count == 0,
                    "Development policy still pins one built-in host");
                var application = ReadXml(manifestPath).SelectSingleNode("/manifest/application") as XmlElement;
                Expect(application.GetAttribute("networkSecurityConfig", android) == "@xml/pipecat_network_security_config" &&
                    application.GetAttribute("usesCleartextTraffic", android) != "true", "Manifest policy missing");
            });
            Case("Android manifest retains VR metadata permissions and attributes", () =>
            {
                var manifest = ReadXml(manifestPath);
                var application = manifest.SelectSingleNode("/manifest/application") as XmlElement;
                var activity = application.SelectSingleNode("activity") as XmlElement;
                var activityMetadata = activity.SelectSingleNode("meta-data") as XmlElement;
                var deviceMetadata = application.SelectSingleNode("meta-data") as XmlElement;
                var feature = manifest.SelectSingleNode("/manifest/uses-feature") as XmlElement;
                var permissions = manifest.SelectNodes("/manifest/uses-permission");
                var permissionNames = new HashSet<string>();
                foreach (XmlElement permission in permissions) permissionNames.Add(permission.GetAttribute("name", android));
                Expect(manifest.DocumentElement.GetAttribute("package") == "com.seawolf.validation" &&
                    application.GetAttribute("label", android) == "@string/app_name" &&
                    application.GetAttribute("allowBackup", android) == "false", "Existing manifest/application attributes changed");
                Expect(activity.GetAttribute("name", android) == "com.unity3d.player.UnityPlayerGameActivity" &&
                    activity.GetAttribute("exported", android) == "true" &&
                    activityMetadata.GetAttribute("name", android) == "com.oculus.vr.focusaware" &&
                    activityMetadata.GetAttribute("value", android) == "true" &&
                    deviceMetadata.GetAttribute("name", android) == "com.oculus.supportedDevices" &&
                    deviceMetadata.GetAttribute("value", android) == "quest|quest2|quest3", "VR activity/metadata was altered");
                Expect(permissions.Count == 2 && permissionNames.Contains("android.permission.INTERNET") &&
                    permissionNames.Contains("android.permission.RECORD_AUDIO") &&
                    feature.GetAttribute("name", android) == "android.hardware.vr.headtracking" &&
                    feature.GetAttribute("required", android) == "true", "Permissions or VR feature were altered");
            });
            Case("Android policy generation is idempotent", () =>
            {
                var manifestBefore = File.ReadAllText(manifestPath);
                var policyBefore = File.ReadAllText(policyPath);
                PipecatVoiceBuildPolicy.ApplyAndroidDevelopmentPolicy(manifestPath, true);
                Expect(File.ReadAllText(manifestPath) == manifestBefore && File.ReadAllText(policyPath) == policyBefore,
                    "Repeating policy generation changed its output");
            });
            Case("Android existing security policy is rejected without writes", () =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(customPolicyPath));
                File.WriteAllText(conflictManifestPath, manifestText.Replace("<application ",
                    "<application android:networkSecurityConfig='@xml/existing_security_config' "));
                File.WriteAllText(customPolicyPath, "<network-security-config><base-config cleartextTrafficPermitted='false'/></network-security-config>");
                var manifestBefore = Convert.ToBase64String(File.ReadAllBytes(conflictManifestPath));
                var customBefore = Convert.ToBase64String(File.ReadAllBytes(customPolicyPath));
                var rejected = false;
                try { PipecatVoiceBuildPolicy.ApplyAndroidDevelopmentPolicy(conflictManifestPath, true); }
                catch (BuildFailedException) { rejected = true; }
                Expect(rejected && Convert.ToBase64String(File.ReadAllBytes(conflictManifestPath)) == manifestBefore &&
                    Convert.ToBase64String(File.ReadAllBytes(customPolicyPath)) == customBefore && !File.Exists(conflictGeneratedPath),
                    "An existing network-security policy was overwritten or modified");
            });
        }
        finally
        {
            // Delete only files created in this invocation's GUID-specific temporary directory.
            foreach (var file in new[] { manifestPath, policyPath, conflictManifestPath, customPolicyPath, conflictGeneratedPath })
                if (File.Exists(file)) File.Delete(file);
            foreach (var folder in new[] { Path.GetDirectoryName(customPolicyPath), Path.GetDirectoryName(Path.GetDirectoryName(customPolicyPath)),
                conflictDirectory, Path.GetDirectoryName(policyPath), Path.GetDirectoryName(Path.GetDirectoryName(policyPath)), directory })
                if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
        }
    }

    private static XmlDocument ReadXml(string path)
    {
        var xml = new XmlDocument { XmlResolver = null };
        xml.Load(path);
        return xml;
    }

    private static void CheckFileOverrides()
    {
        // All file mutations stay in a unique temporary directory. OverridePath is never accessed.
        var directory = Path.Combine(Path.GetTempPath(), "seawolf-voice-validation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "pipecat-client.json");
        var template = Resources.Load<PipecatClientConfig>("Voice/PipecatClientConfig");
        var defaultUrl = template != null ? template.serverBaseUrl : "http://127.0.0.1:7860";
        var defaultVolume = template != null ? template.outputVolume : 1f;
        var defaultAutoConnect = template != null ? template.autoConnect : true;
        var existed=File.Exists(path); var original=existed?File.ReadAllBytes(path):null;
        try
        {
            if(existed) File.Delete(path);
            Case("First-run JSON and Inspector defaults",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning==null && File.Exists(path) && config.serverBaseUrl==defaultUrl && Math.Abs(config.outputVolume-defaultVolume)<0.001f,"First-run defaults wrong"); Release(config);});
            File.WriteAllText(path,"{\"serverBaseUrl\":\"http://10.0.0.159:7860\"}");
            Case("Partial JSON retains Inspector fields",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning==null && config.serverBaseUrl=="http://10.0.0.159:7860" && Math.Abs(config.outputVolume-defaultVolume)<0.001f,"Partial override lost defaults"); Release(config);});
            File.WriteAllText(path,"{\"outputVolume\":7}");
            Case("Invalid JSON values fallback",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning!=null && Math.Abs(config.outputVolume-defaultVolume)<0.001f,"Invalid values did not fallback"); Release(config);});
            File.WriteAllText(path,"{\"unexpectedProperty\":4}");
            Case("Unknown override rejected",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning!=null && config.serverBaseUrl==defaultUrl,"Unknown config accepted"); Release(config);});
            File.WriteAllText(path,"{\"autoConnect\":\"false\"}");
            Case("Incorrect JSON field type rejected",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning!=null && config.autoConnect==defaultAutoConnect,"String bool accepted"); Release(config);});
            File.WriteAllText(path,"not-json");
            Case("Malformed JSON fallback",()=>{var config=PipecatClientConfig.LoadFromPath(path, out var warning); Expect(warning!=null,"Malformed JSON accepted"); Release(config);});
        }
        finally
        {
            if(existed) File.WriteAllBytes(path,original);
            else if(File.Exists(path)) File.Delete(path);
            if (!existed && Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length == 0)
                Directory.Delete(directory);
        }
    }
}