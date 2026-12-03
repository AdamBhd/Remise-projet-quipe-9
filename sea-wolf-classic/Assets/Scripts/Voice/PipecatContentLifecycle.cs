using System;
using UnityEngine;

namespace SeaWolf.Voice
{
    /// <summary>Actual content transition ownership; helper scene events cannot complete it.</summary>
    public static class PipecatContentLifecycle
    {
        public static event Action Changed;
        public static string TargetScene { get; private set; }
        public static string ConfirmedScene { get; private set; }
        public static double StartedAt { get; private set; }
        public static long Generation { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Changed = null; TargetScene = ConfirmedScene = null; Generation = 0; }

        public static long Begin(string scene)
        {
            TargetScene = scene; StartedAt = Time.realtimeSinceStartupAsDouble;
            Generation++; Changed?.Invoke(); return Generation;
        }

        public static void Complete(long generation, string scene)
        {
            if (generation != Generation) return;
            ConfirmedScene = scene; TargetScene = null; Changed?.Invoke();
        }

        public static void Fail(long generation)
        {
            if (generation != Generation) return;
            TargetScene = ConfirmedScene = null; Changed?.Invoke();
        }
    }
}
