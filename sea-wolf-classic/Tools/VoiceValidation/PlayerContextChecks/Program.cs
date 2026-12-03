using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SeaWolf.Voice;

// Only the enum used by the real encoder is stubbed. No persistence/scene test is claimed here.
public static class ArcadeSettings { public enum Language { French, English } }

internal static class Program
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        passed++;
    }
    private static string Reply(JObject request, JObject data) => new JObject {
        ["label"] = "rtvi-ai", ["type"] = "server-response", ["id"] = request["id"],
        ["data"] = new JObject { ["t"] = request["data"]["t"], ["d"] = data }
    }.ToString(Formatting.None);
    private static JObject Language(string code, bool changed = false) => new JObject {
        ["ok"] = true, ["status"] = changed ? "applied" : "ready", ["language"] = code,
        ["pending_language"] = null, ["changed"] = changed
    };
    private static PipecatLanguageSync Ready(List<JObject> sent, string code)
    {
        var sync = new PipecatLanguageSync(json => { sent.Add(JObject.Parse(json)); return true; },
            (error, reconnect) => throw new InvalidOperationException(error));
        sync.SetDesiredLanguage(code); sync.OnBotReady(0); sync.Tick(0, false);
        sync.HandleResponse(Reply(sent.Last(), Language(code)), 0.1);
        Check(sync.IsSynchronized, "Initial language confirmed"); return sync;
    }
    private static void ContextProtocol()
    {
        var sent = new List<JObject>();
        var sync = new PipecatPlayerContextSync(json => { sent.Add(JObject.Parse(json)); return true; });
        sync.OnBotReady(0); sync.Tick(0); var caps = sent.Last();
        sync.HandleResponse(Reply(caps, new JObject { ["ok"] = true, ["version"] = 1,
            ["context_epoch"] = "epoch", ["language_request_timeout_secs"] = 720, ["enabled"] = new JArray(
                PipecatPlayerContextSync.ContextCapability, PipecatPlayerContextSync.LanguageCapability) }), 0.1);
        Check(sync.ContextSupported && sync.LanguageRequestsSupported && sync.LanguageRequestTimeoutSeconds == 720, "Capabilities and operation budget negotiate");
        sync.Tick(0.1); var first = sent.Last();
        sync.SetDesired(new PlayerContextSnapshot("in_game", gameId: "sea_wolf_escape"));
        sync.SetDesired(new PlayerContextSnapshot("launcher", "game_selection"));
        JObject Applied(int revision, string epoch = "epoch") => new JObject {
            ["ok"] = true, ["status"] = "applied", ["revision"] = revision, ["context_epoch"] = epoch };
        sync.HandleResponse(Reply(first, Applied(0)), 0.2);
        Check(!sync.IsSynchronized, "Old ACK cannot confirm latest desired");
        sync.Tick(0.2); var latest = sent.Last();
        Check((string)latest["data"]["d"]["location"] == "launcher" &&
            (long)latest["data"]["d"]["revision"] == 2, "Coalesces full snapshots with gaps");
        sync.Tick(5.3);
        Check((string)sent.Last()["id"] == (string)latest["id"], "Retry keeps same ID");
        sync.HandleResponse(Reply(latest, Applied(2, "old")), 5.4);
        Check(!sync.IsSynchronized, "Old epoch rejected");
        sync.HandleResponse(Reply(latest, Applied(2)), 5.5);
        Check(sync.IsSynchronized, "Latest snapshot confirmed");
        sync.Disconnect(); sync.OnBotReady(10);
        Check(sync.Desired.Location == "launcher" && !sync.IsSynchronized && sync.LanguageRequestTimeoutSeconds == 360, "Reconnect retains observation and resets negotiated budget");
        Check(!sync.HandleResponse(Reply(latest, Applied(2)), 10), "Old response ignored");
        sent.Clear(); sync.Tick(10); sync.Tick(16); sync.Tick(22); sync.Tick(30);
        Check(sent.Count == 2 && sync.DiagnosticCode == "extension.unsupported", "Old agent probe bounded");
        Check(!PipecatPlayerContextSync.TryResponse("{\"label\":{},\"type\":\"server-response\"}", out _, out _, out _), "Malformed response ignored");
    }
    private static VoiceCommand Command(string id, long sequence, string code = "en") => new VoiceCommand {
        Id = id, Action = "set_language", Data = new JObject {
            ["t"] = "seawolf-command", ["id"] = id, ["action"] = "set_language",
            ["language"] = code, ["context_epoch"] = "epoch", ["sequence"] = sequence }
    };
    private static void VoiceRequests()
    {
        var sent = new List<JObject>(); var sync = Ready(sent, "fr");
        var requests = new PipecatVoiceLanguageRequests(json => { sent.Add(JObject.Parse(json)); return true; }, sync);
        requests.Configure("epoch"); int mutations = 0;
        Func<bool> apply = () => { mutations++; sync.SetDesiredLanguage("en"); requests.ObserveDesiredLanguage("en", 1); return true; };
        var command = Command("voice-one", 1); var result = requests.Execute(command, 1, apply);
        Check((string)result["status"] == "setting-accepted" && mutations == 1, "Preference accepted promptly");
        requests.Tick(1);
        Check((string)sent.Last()["data"]["t"] != "voice-language-result", "Acceptance is not speech completion");
        requests.Execute(command, 1.1, apply);
        Check(mutations == 1, "Duplicate does not mutate");
        Check((string)requests.Execute(Command("voice-one", 1, "fr"), 1.2, apply)["code"] == "request-id-conflict", "Conflicting ID rejected");
        sync.Tick(1.2, false); var runtime = sent.Last();
        Check((string)runtime["data"]["t"] == "set-language", "Existing runtime setter reused");
        sync.HandleResponse(Reply(runtime, Language("en", true)), 1.3);
        requests.Tick(1.4); var final = sent.Last();
        Check((string)final["data"]["d"]["status"] == "applied" &&
            (string)final["data"]["d"]["runtime_request_id"] == (string)runtime["id"], "Final cites runtime evidence");
        requests.ObserveDesiredLanguage("fr", 1.5);
        Check((string)sent.Last()["data"]["d"]["status"] == "superseded", "New UI intent supersedes");
        Check(!requests.HandleResponse(Reply(final, new JObject { ["ok"] = true, ["status"] = "confirmation-queued" })), "Stale decision cannot settle new notification");
        for (int i = 2; i <= 36; i++) requests.Execute(Command("voice-"+i, i), 2+i, apply);
        int before = mutations;
        Check((string)requests.Execute(command, 42, apply)["code"] == "expired-command" && mutations == before, "Cache turnover cannot replay mutation");
        requests.Disconnect();
        Check(!(bool)requests.Execute(Command("new-peer", 100), 43, apply)["ok"], "Unnegotiated peer rejected");
        sent.Clear(); sync = Ready(sent, "en");
        requests = new PipecatVoiceLanguageRequests(json => { sent.Add(JObject.Parse(json)); return true; }, sync);
        requests.Configure("epoch"); requests.Execute(Command("no-op", 1), 1, () => true);
        sync.Tick(1, false); runtime = sent.Last();
        Check((string)runtime["data"]["t"] == "set-language", "No-op obtains actual runtime result");
        sync.Tick(317, false); var query = sent.Last();
        sync.HandleResponse(Reply(query, Language("en")), 317.1); requests.Tick(317.2);
        Check((string)sent.Last()["data"]["d"]["runtime_request_id"] == (string)runtime["id"], "Lost ACK recovery retains correlation");
        requests.Tick(362);
        Check(requests.DiagnosticCode == "language-request.unconfirmed", "Absolute deadline not extended");
    }
    private static void Scenes()
    {
        var games = new[] { new ContextGame("sea_wolf_classic", "Seawolf_Classic"),
            new ContextGame("sea_wolf_reborn", "Seawolf_Remastered"), new ContextGame("sea_wolf_escape", "SeawolfEscape"),
            new ContextGame("sea_wolf_hunt", "SeaWolf_Hunt") };
        PlayerContextSnapshot Resolve(string[] loaded, string target = null, string confirmed = null) =>
            PipecatPlayerContextResolver.Resolve(games, loaded, "Hub_Arcade", "Periscope_Menu", target, confirmed);
        foreach (var game in games) {
            Check(Resolve(new[] { game.Scene }).GameId == game.Id, "Direct play " + game.Id);
            Check(Resolve(new[] { "PeriscopeView", game.Scene }, confirmed: game.Scene).GameId == game.Id, "Periscope " + game.Id);
            Check(Resolve(new[] { "Periscope_Menu" }, target: game.Scene).Location == "transitioning", "Loading not playing " + game.Id);
        }
        Check(Resolve(new[] { "PeriscopeView", "SeawolfEscape", "SeawolfEscape_Attract", "SeawolfEscape_Game" }).GameId == "sea_wolf_escape", "Helpers retain Escape root");
        Check(Resolve(new[] { "PeriscopeView" }).Location == "unknown", "Temporary host not launcher");
        Check(Resolve(new[] { "Periscope_Menu" }).LauncherView == "game_selection", "Menu clears game");
        Check(Resolve(new[] { "Hub_Arcade" }).LauncherView == "hub", "Hub observed");
        Check(Resolve(new[] { "Seawolf_Classic", "SeaWolf_Hunt" }).Location == "unknown", "Ambiguous roots unknown");
        Check(Resolve(new[] { "unregistered" }).Location == "unknown", "Unknown scene not guessed");
    }
    private static void SharedFixtures()
    {
        var fixture = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "protocol-fixtures.json")));
        foreach (JObject packet in (JArray)fixture["contexts"]) {
            var snapshot = new PlayerContextSnapshot((string)packet["location"], (string)packet["launcher_view"],
                (string)packet["game_id"], (string)packet["target_game_id"], (string)packet["previous_game_id"]);
            var expected = (JObject)packet.DeepClone();
            expected.Remove("version"); expected.Remove("revision"); expected.Remove("context_epoch");
            Check(JToken.DeepEquals(snapshot.ToJson(), expected), "Shared context fixture " + packet["revision"] +
                " actual=" + snapshot.ToJson().ToString(Formatting.None) + " expected=" + expected.ToString(Formatting.None));
        }
        Check(PipecatProtocol.TryCommand(fixture["language_command"].ToString(), out var command) &&
            command.Text("language") == "en", "Shared language command");
        var result = (JObject)fixture["setting_result"]["data"]["d"];
        var encoded = JObject.Parse(PipecatProtocol.CommandResult(command.Id, result));
        Check(JToken.DeepEquals(encoded["data"]["d"], result), "Structured acceptance fixture preserved");
    }
    private static int Main()
    {
        try { SharedFixtures(); ContextProtocol(); VoiceRequests(); Scenes(); Console.WriteLine("PASS: "+passed+" production protocol/state checks"); return 0; }
        catch (Exception error) { Console.Error.WriteLine("FAIL after "+passed+" checks: "+error); return 1; }
    }
}
