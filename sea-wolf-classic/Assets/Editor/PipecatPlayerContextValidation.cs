using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SeaWolf.Voice;
using UnityEditor;
using UnityEngine;

/// <summary>Production setter/persistence and catalog-reference checks. Requires a licensed editor.</summary>
public static class PipecatPlayerContextValidation
{
    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("SeaWolf/Voice/Validate Player Context and Language Actions")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run in Edit Mode without a live voice session.");
        bool hadLanguage = PlayerPrefs.HasKey("Arcade.Language");
        int savedLanguage = PlayerPrefs.GetInt("Arcade.Language");
        var original = ArcadeSettings.CurrentLanguage;
        string directory = Path.Combine(Path.GetTempPath(), "seawolf-context-editor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        PipecatClientConfig template = null;
        try {
            foreach (var code in new[] { "en", "fr" }) {
                var command = new VoiceCommand { Id = Guid.NewGuid().ToString("N"), Action = "set_language",
                    Data = new JObject { ["language"] = code } };
                Expect(PipecatVoiceCommands.Execute(command).Ok, "Production language setter failed");
                int value = code == "en" ? (int)ArcadeSettings.Language.English : (int)ArcadeSettings.Language.French;
                Expect((int)ArcadeSettings.CurrentLanguage == value && PlayerPrefs.GetInt("Arcade.Language") == value,
                    "Canonical memory/persisted setting disagree");
                Expect(PipecatVoiceCommands.Execute(command).Ok, "Same-language no-op must be accepted");
            }
            var invalid = new VoiceCommand { Id = "invalid", Action = "set_language", Data = new JObject { ["language"] = "es" } };
            Expect(!PipecatVoiceCommands.Execute(invalid).Ok, "Unsupported language was accepted");
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Arcade/GameCatalog.asset");
            Expect(catalog != null && catalog.HasValidContextIds(), "Catalog IDs are invalid");
            foreach (var game in catalog.games) {
                if (game == null || !game.IsPlayable) continue;
                var state = PipecatPlayerContextPublisher.Resolve(catalog, new[] { game.sceneName });
                Expect(state.GameId == game.gameId, "Scene/catalog mapping mismatch");
            }
            template = ScriptableObject.CreateInstance<PipecatClientConfig>();
            template.contextCatalog = catalog;
            string path = Path.Combine(directory, "client.json");
            foreach (var content in new string[] { null, "{}", "{\"outputVolume\":null}" }) {
                if (content != null) File.WriteAllText(path, content);
                else if (File.Exists(path)) File.Delete(path);
                var config = PipecatClientConfig.LoadFromPath(path, out _, defaultTemplate: template);
                try {
                    Expect(config.contextCatalog == catalog, "Config clone/override lost the catalog reference");
                    Expect(!JsonConvert.SerializeObject(config).Contains("contextCatalog"), "Unity object leaked into runtime JSON");
                } finally { UnityEngine.Object.DestroyImmediate(config); }
            }
            string result = "PASS: production language setter, PlayerPrefs readback, no-op, invalid language, catalog and config-reference checks.\n" +
                "Scope: Edit Mode only; no scene transitions, restart, microphone or headset test.\n";
            File.WriteAllText(Path.Combine(directory, "result.txt"), result);
            Debug.Log(result + "Evidence: " + directory);
        } finally {
            ArcadeSettings.SetLanguage(original);
            if (hadLanguage) PlayerPrefs.SetInt("Arcade.Language", savedLanguage);
            else PlayerPrefs.DeleteKey("Arcade.Language");
            PlayerPrefs.Save();
            if (template != null) UnityEngine.Object.DestroyImmediate(template);
        }
    }
}
