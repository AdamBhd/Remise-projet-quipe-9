using System.Collections.Generic;

namespace SeaWolf.Voice
{
    public readonly struct ContextGame
    {
        public readonly string Id, Scene;
        public ContextGame(string id, string scene) { Id = id; Scene = scene; }
    }

    /// <summary>Scene resolution without Unity native state, shared by production and device-free checks.</summary>
    public static class PipecatPlayerContextResolver
    {
        public const int RegistryVersion = 1;
        public static PlayerContextSnapshot Resolve(IReadOnlyCollection<ContextGame> catalog,
            IReadOnlyCollection<string> loaded, string hub, string menu,
            string target = null, string confirmedContent = null)
        {
            var ids = new HashSet<string>();
            var scenes = new Dictionary<string, string>();
            foreach (var game in catalog) {
                if (string.IsNullOrEmpty(game.Id) || !PlayerContextSnapshot.IsGameOrNull(game.Id) ||
                    string.IsNullOrEmpty(game.Scene) || !ids.Add(game.Id) || scenes.ContainsKey(game.Scene))
                    return new PlayerContextSnapshot();
                scenes.Add(game.Scene, game.Id);
            }
            if (scenes.Count == 0) return new PlayerContextSnapshot();
            string Find(string scene) => scene != null && scenes.TryGetValue(scene, out var id) ? id : null;
            bool Contains(string name) { foreach (string scene in loaded) if (scene == name) return true; return false; }
            if (target != null) return new PlayerContextSnapshot("transitioning", targetGameId: Find(target));
            if (confirmedContent != null && Contains(confirmedContent)) {
                var game = Find(confirmedContent);
                if (game != null) return new PlayerContextSnapshot("in_game", gameId: game);
                if (confirmedContent == menu) return new PlayerContextSnapshot("launcher", "game_selection");
                if (confirmedContent == hub) return new PlayerContextSnapshot("launcher", "hub");
            }
            string current = null;
            foreach (string scene in loaded) {
                var game = Find(scene);
                if (game == null) continue;
                if (current != null) return new PlayerContextSnapshot();
                current = game;
            }
            if (current != null) return new PlayerContextSnapshot("in_game", gameId: current);
            if (Contains(menu)) return new PlayerContextSnapshot("launcher", "game_selection");
            if (Contains(hub)) return new PlayerContextSnapshot("launcher", "hub");
            return new PlayerContextSnapshot();
        }
    }
}
