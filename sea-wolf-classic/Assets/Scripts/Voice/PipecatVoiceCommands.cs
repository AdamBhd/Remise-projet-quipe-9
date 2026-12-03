using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SeaWolf.Voice
{
    /// <summary>
    /// Exécute les actions demandées par l'assistant vocal (outils du bot PixelPilot) : lancer un jeu du catalogue,
    /// revenir au menu, régler le volume général de la borne ou celui des musiques. Chaque commande renvoie un résultat lu par l'assistant,
    /// qui ne confirme l'action au joueur qu'après ce résultat.
    /// </summary>
    public static class PipecatVoiceCommands
    {
        private const float FadeDuration = 0.5f;

        public readonly struct Result
        {
            public readonly bool Ok;
            public readonly string Message;

            public Result(bool ok, string message)
            {
                Ok = ok;
                Message = message;
            }
        }

        public static Result Execute(VoiceCommand command)
        {
            try
            {
                switch (command.Action)
                {
                    case "set_language": return SetLanguage(command.Text("language"));
                    case "launch_game": return LaunchGame(command.Text("game"));
                    case "open_menu": return OpenMenu();
                    case "set_volume": return SetVolume(command.Text("mode"), command.Integer("level"));
                    case "set_music_volume": return SetMusicVolume(command.Text("mode"), command.Integer("level"));
                    default: return Fail("Action inconnue : " + command.Action);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                return Fail("La borne n'a pas pu exécuter l'action.");
            }
        }

        private static Result SetLanguage(string language)
        {
            if (!PipecatProtocol.IsLanguage(language)) return Fail("Langue non prise en charge.");
            var target = language == "en" ? ArcadeSettings.Language.English : ArcadeSettings.Language.French;
            ArcadeSettings.SetLanguage(target);
            return new Result(ArcadeSettings.CurrentLanguage == target, "");
        }

        private static Result LaunchGame(string title)
        {
            ArcadeGameManager manager = ArcadeGameManager.Instance;
            GameCatalog catalog = manager != null ? manager.Catalog : null;
            if (catalog == null) return Fail("Le lanceur de jeux n'est pas prêt.");

            int index = FindGame(catalog, title);
            GameEntry game = catalog.Get(index);
            if (game == null) return Fail($"Le jeu « {title} » n'est pas dans le catalogue.");
            if (!game.IsPlayable) return Fail($"{game.gameTitle} n'est pas encore disponible.");
            if (!Application.CanStreamedLevelBeLoaded(game.sceneName))
                return Fail($"{game.gameTitle} est introuvable dans ce build.");
            if (SceneManager.GetSceneByName(game.sceneName).isLoaded)
                return new Result(true, $"{game.gameTitle} est déjà lancé.");

            manager.SelectGame(index);
            if (game.immersive || PeriscopeView.Instance != null ||
                !Application.CanStreamedLevelBeLoaded(manager.PeriscopeViewSceneName))
            {
                // Périscope ouvert : le jeu s'y affiche ; jeu immersif : chargé seul
                ScreenFader.LoadSceneWithFade(game.sceneName, FadeDuration);
            }
            else
            {
                // Depuis la borne ou un jeu immersif : ouvre le périscope directement sur ce jeu
                PeriscopeView.RequestInitialScene(game.sceneName);
                ScreenFader.LoadSceneWithFade(manager.MenuSceneName, FadeDuration);
            }
            return new Result(true, $"Lancement de {game.gameTitle}.");
        }

        private static Result OpenMenu()
        {
            ArcadeGameManager manager = ArcadeGameManager.Instance;
            if (manager == null) return Fail("Le lanceur de jeux n'est pas prêt.");
            if (SceneManager.GetSceneByName(manager.MenuSceneName).isLoaded)
                return new Result(true, "Le menu des jeux est déjà affiché.");

            ScreenFader.LoadSceneWithFade(manager.MenuSceneName, FadeDuration);
            return new Result(true, "Retour au menu des jeux.");
        }

        // Volume général : tous les sons de la borne
        private static Result SetVolume(string mode, int? level)
        {
            if (!TryTarget(mode, level, ArcadeSettings.MasterVolume, out int target, out Result failure)) return failure;
            ArcadeSettings.SetMasterVolume(target / 100f, ArcadeSettings.PreciseVolumeStep);
            int applied = Mathf.RoundToInt(ArcadeSettings.MasterVolume * 100f);
            return new Result(true, applied == 0 ? "Son coupé (volume à 0 %)." : $"Volume réglé à {applied} %.");
        }

        // Volume des musiques seulement (les effets et la voix de l'agent ne changent pas)
        private static Result SetMusicVolume(string mode, int? level)
        {
            if (!TryTarget(mode, level, ArcadeSettings.MusicVolume, out int target, out Result failure)) return failure;
            ArcadeSettings.SetMusicVolume(target / 100f, ArcadeSettings.PreciseVolumeStep);
            int applied = Mathf.RoundToInt(ArcadeSettings.MusicVolume * 100f);
            return new Result(true, applied == 0 ? "Musique coupée (volume à 0 %)." : $"Musique réglée à {applied} %.");
        }

        // Niveau visé en pourcentage (0 à 100) : réglé, monté / baissé de « level » points (20 par défaut) ou coupé
        private static bool TryTarget(string mode, int? level, float volume, out int target, out Result failure)
        {
            int current = Mathf.RoundToInt(volume * 100f);
            int step = Mathf.RoundToInt(ArcadeSettings.VolumeStep * 100f);
            failure = default;
            switch (mode)
            {
                case "set":
                    if (level == null)
                    {
                        target = current;
                        failure = Fail("Niveau de volume manquant.");
                        return false;
                    }
                    target = level.Value;
                    break;
                case "up": target = current + (level ?? 2 * step); break;
                case "down": target = current - (level ?? 2 * step); break;
                case "mute": target = 0; break;
                default:
                    target = current;
                    failure = Fail("Réglage du volume inconnu : " + mode);
                    return false;
            }
            target = Mathf.Clamp(target, 0, 100);
            return true;
        }

        // Titre du catalogue, sans tenir compte de la casse, des espaces ni des tirets (« seawolf hunt » = « Sea Wolf Hunt »)
        private static int FindGame(GameCatalog catalog, string title)
        {
            string wanted = Normalize(title);
            if (wanted.Length == 0) return -1;
            for (int i = 0; i < catalog.Count; i++)
            {
                GameEntry game = catalog.Get(i);
                if (game != null && (Normalize(game.gameTitle) == wanted || Normalize(game.sceneName) == wanted)) return i;
            }
            return -1;
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var builder = new System.Text.StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
            }
            return builder.ToString();
        }

        private static Result Fail(string message) => new Result(false, message);
    }
}
