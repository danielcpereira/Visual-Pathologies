using Unity.XR.PXR;
using UnityEngine;

namespace VisualPathologies.Core
{
    // Turns on PICO passthrough. The camera background must be solid color with alpha 0.
    public class PassthroughController : MonoBehaviour
    {
        [SerializeField] private bool enableOnStart = true;

        private void Start()
        {
            if (enableOnStart)
                SetPassthrough(true);
        }

        // The system turns passthrough off when the app is paused
        private void OnApplicationPause(bool paused)
        {
            if (!paused && enableOnStart)
                SetPassthrough(true);
        }

        public void SetPassthrough(bool enabled)
        {
            PXR_Manager.EnableVideoSeeThrough = enabled;
        }
    }
}
