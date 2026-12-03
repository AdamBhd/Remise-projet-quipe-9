using System;
using UnityEngine;

/// <summary>
/// Réglages de la borne, conservés entre les sessions (PlayerPrefs) et appliqués dès le lancement,
/// avant le chargement de la première scène.
/// - Volume global : AudioListener.volume, qui agit sur tous les sons de toutes les scènes.
/// - Volume de la musique : multiplie seulement les musiques des jeux (en plus du volume global) ; les effets et
///   la voix de l'agent n'en dépendent pas.
/// - Langue : choix enregistré (français / anglais). Les textes sont traduits par Loc.
/// </summary>
public static class ArcadeSettings
{
    public enum Language
    {
        French,
        English
    }

    private const string VolumeKey = "Arcade.MasterVolume";
    private const string MusicVolumeKey = "Arcade.MusicVolume";
    private const string LanguageKey = "Arcade.Language";

    /// <summary>Pas de réglage du volume (10 %).</summary>
    public const float VolumeStep = 0.1f;

    public static float MasterVolume { get; private set; } = 1f;

    /// <summary>Volume des musiques (0 à 1) choisi par le joueur, relatif au volume global.</summary>
    public static float MusicVolume { get; private set; } = 1f;

    /// <summary>
    /// Gain à appliquer aux musiques pour que le pourcentage corresponde au volume ressenti : l'oreille perçoit un son
    /// deux fois moins fort tous les -10 dB, d'où gain = réglage^1,66 (50 % ≈ -10 dB, 30 % ≈ -17 dB, 10 % ≈ -33 dB).
    /// Un réglage linéaire laissait la musique forte même à 10 % (-20 dB, environ 25 % ressenti).
    /// Les volumes de base des musiques sont égalisés à -31 LUFS en partie (voir RemasteredAudio, EscapeMusic, HuntAudio).
    /// </summary>
    public static float MusicGain => Mathf.Pow(MusicVolume, PerceivedLoudnessExponent);

    // 10 / (20 · log10(2)) : exposant pour lequel chaque moitié du réglage fait -10 dB
    private const float PerceivedLoudnessExponent = 1.661f;

    /// <summary>Précision des réglages demandés à la voix (« mets la musique à 3 % ») : 1 %.</summary>
    public const float PreciseVolumeStep = 0.01f;

    /// <summary>Gain des sons de la borne pendant que l'agent vocal parle : -6 dB, une légère atténuation.</summary>
    public const float VoiceDuckingGain = 0.5f;

    /// <summary>Atténuation en cours (1 = aucune), appliquée à AudioListener.volume avec le volume global.</summary>
    public static float Ducking { get; private set; } = 1f;

    /// <summary>
    /// Atténue temporairement tous les sons de la borne (pendant que l'agent parle) sans changer le réglage enregistré.
    /// La voix de l'agent ignore AudioListener.volume : elle n'est pas atténuée.
    /// </summary>
    public static void SetDucking(float gain)
    {
        gain = Mathf.Clamp01(gain);
        if (Mathf.Approximately(gain, Ducking)) return;
        Ducking = gain;
        AudioListener.volume = MasterVolume * Ducking;
    }
    public static Language CurrentLanguage { get; private set; } = Language.French;

    /// <summary>Un réglage a changé.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Changed = null;
        Ducking = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        AudioListener.volume = MasterVolume;
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
        CurrentLanguage = PlayerPrefs.GetInt(LanguageKey, (int)Language.French) == (int)Language.English
            ? Language.English
            : Language.French;
    }

    // Arrondi au pas (10 % au joystick, 1 % à la voix) pour éviter les 0,30000001 après plusieurs crans
    private static float Snap(float volume, float step) => Mathf.Clamp01(Mathf.Round(volume / step) * step);

    /// <param name="step">Pas d'arrondi : VolumeStep au joystick, PreciseVolumeStep pour un niveau demandé à la voix.</param>
    public static void SetMusicVolume(float volume, float step = VolumeStep)
    {
        volume = Snap(volume, step);
        if (Mathf.Approximately(volume, MusicVolume)) return;

        MusicVolume = volume;
        PlayerPrefs.SetFloat(MusicVolumeKey, volume);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <param name="step">Pas d'arrondi : VolumeStep au joystick, PreciseVolumeStep pour un niveau demandé à la voix.</param>
    public static void SetMasterVolume(float volume, float step = VolumeStep)
    {
        volume = Snap(volume, step);
        if (Mathf.Approximately(volume, MasterVolume)) return;

        MasterVolume = volume;
        AudioListener.volume = volume * Ducking;
        PlayerPrefs.SetFloat(VolumeKey, volume);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void SetLanguage(Language language)
    {
        if (language == CurrentLanguage) return;

        CurrentLanguage = language;
        PlayerPrefs.SetInt(LanguageKey, (int)language);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static string LanguageName(Language language) => language == Language.English ? "English" : "Français";
}
