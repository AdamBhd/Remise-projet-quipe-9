using UnityEngine;
using UnityEngine.XR;

/// <summary>Retours haptiques des manettes VR de Sea Wolf Hunt (tir de torpille à gauche, poisson attrapé à droite, touche par un missile ennemi des deux côtés).</summary>
public static class HuntHaptics
{
    public static void Pulse(XRNode hand, float amplitude, float duration)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(hand);
        if (device.isValid && device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
        {
            device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), duration);
        }
    }
}
