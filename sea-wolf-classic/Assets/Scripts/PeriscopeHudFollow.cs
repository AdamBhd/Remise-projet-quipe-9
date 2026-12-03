using UnityEngine;

public class PeriscopeHudFollow : MonoBehaviour
{
    private void LateUpdate()
    {
        // Keep the HUD level while its parent follows the headset yaw.
        transform.localRotation = Quaternion.identity;
    }
}