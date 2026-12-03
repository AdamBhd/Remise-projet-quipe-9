using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SeaWolf.Voice
{
    /// <summary>Observes real loaded roots, not SelectedGame or command acceptance.</summary>
    [DisallowMultipleComponent]
    public sealed class PipecatPlayerContextPublisher : MonoBehaviour
    {
        private PipecatVoiceClient client;
        private bool dirty = true;
        private GameCatalog lastCatalog;
        private void OnEnable() => BeginObservation();
        public void BeginObservation()
        {
            client = GetComponent<PipecatVoiceClient>();
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneUnloaded -= Unloaded;
            PipecatContentLifecycle.Changed -= Invalidate;
            SceneManager.sceneLoaded += Loaded;
            SceneManager.sceneUnloaded += Unloaded;
            PipecatContentLifecycle.Changed += Invalidate;
            dirty = true;
            lastCatalog = null;
        }
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneUnloaded -= Unloaded;
            PipecatContentLifecycle.Changed -= Invalidate;
        }
        private void Loaded(Scene scene, LoadSceneMode mode) => Invalidate();
        private void Unloaded(Scene scene) => Invalidate();
        private void Invalidate() { dirty = true; }

        private void LateUpdate()
        {
            var catalog = client != null && client.Config != null ? client.Config.contextCatalog : null;
            if (catalog != lastCatalog) { lastCatalog = catalog; dirty = true; }
            if (PipecatContentLifecycle.TargetScene != null &&
                Time.realtimeSinceStartupAsDouble - PipecatContentLifecycle.StartedAt > 45) {
                Debug.LogWarning("[Pipecat] Content transition timed out; resolving observed scenes.");
                PipecatContentLifecycle.Fail(PipecatContentLifecycle.Generation);
            }
            if (!dirty || client == null) return;
            dirty = false;
            var scenes = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++) {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) scenes.Add(scene.name);
            }
            client.SetPlayerContext(Resolve(catalog, scenes, PipecatContentLifecycle.TargetScene,
                PipecatContentLifecycle.ConfirmedScene));
        }

        public static PlayerContextSnapshot Resolve(GameCatalog catalog, IReadOnlyCollection<string> loaded,
            string target = null, string confirmedContent = null)
        {
            if (catalog == null || !catalog.HasValidContextIds()) return new PlayerContextSnapshot();
            var games = new List<ContextGame>();
            foreach (var game in catalog.games)
                if (game != null && game.IsPlayable) games.Add(new ContextGame(game.gameId, game.sceneName));
            return PipecatPlayerContextResolver.Resolve(games, loaded, catalog.hubSceneName,
                catalog.menuSceneName, target, confirmedContent);
        }
    }
}
