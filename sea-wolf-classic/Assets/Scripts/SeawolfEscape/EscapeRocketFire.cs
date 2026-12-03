using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Effet de météorite du sous-marin en fusée (bidon d'huile) : boule de feu à la proue, flammes qui enveloppent la
/// coque et filent vers l'arrière, étincelles et traînée de fumée. Les flammes vivent en espace local (accrochées au
/// sous-marin, avec leur propre vitesse vers l'arrière) ; les systèmes en espace monde (étincelles, fumée) reculent
/// avec le décor (le sous-marin, lui, ne bouge pas) : leur vitesse est réglée à chaque image sur celle du défilement.
/// Enfant du modèle du sous-marin ; Play / Stop par EscapeSubmarine.
/// </summary>
public class EscapeRocketFire : MonoBehaviour
{
    [Tooltip("Systèmes de particules de l'effet (flammes, étincelles, fumée)")]
    [SerializeField] private List<ParticleSystem> systems = new List<ParticleSystem>();

    [Tooltip("Part de la vitesse de défilement donnée aux particules vers l'arrière, par système (1 par défaut)")]
    [SerializeField] private List<float> trailFactors = new List<float>();

    private bool playing;

    private void Awake()
    {
        foreach (ParticleSystem s in systems) if (s != null) s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void Play()
    {
        playing = true;
        foreach (ParticleSystem s in systems) if (s != null) s.Play(true);
    }

    public void Stop()
    {
        playing = false;
        foreach (ParticleSystem s in systems) if (s != null) s.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void LateUpdate()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        float speed = flow != null ? flow.Scroller.Speed : 0f;
        for (int i = 0; i < systems.Count; i++)
        {
            ParticleSystem s = systems[i];
            // Les systèmes en espace local (flammes accrochées à la coque) ont leur propre vitesse vers l'arrière
            if (s == null || s.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
            if (!playing && s.particleCount == 0) continue;
            float factor = i < trailFactors.Count ? trailFactors[i] : 1f;
            ParticleSystem.VelocityOverLifetimeModule v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f);
            v.y = new ParticleSystem.MinMaxCurve(0f);
            v.z = new ParticleSystem.MinMaxCurve(-speed * factor);
        }
    }
}
