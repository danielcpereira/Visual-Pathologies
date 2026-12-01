using UnityEngine;
using UnityEngine.InputSystem;
using VisualPathologies.Vision;

namespace VisualPathologies.DebugTools
{
    // Editor shortcuts until we have menus:
    // M = macular, G = glaucoma, 0 = off, 1/2/3 = severity, N (hold) = normal view,
    // H = blur and distortion on / off
    public class VisionDebugKeys : MonoBehaviour
    {
        private void Update()
        {
            Keyboard kb = Keyboard.current;
            VisionEffectController vision = VisionEffectController.Instance;
            if (kb == null || vision == null)
                return;

            if (kb.mKey.wasPressedThisFrame) vision.SetCondition(VisionCondition.MacularDegeneration);
            if (kb.gKey.wasPressedThisFrame) vision.SetCondition(VisionCondition.Glaucoma);
            if (kb.digit0Key.wasPressedThisFrame) vision.SetCondition(VisionCondition.None);

            if (kb.digit1Key.wasPressedThisFrame) vision.SetSeverity(Severity.Mild);
            if (kb.digit2Key.wasPressedThisFrame) vision.SetSeverity(Severity.Moderate);
            if (kb.digit3Key.wasPressedThisFrame) vision.SetSeverity(Severity.Severe);

            if (kb.hKey.wasPressedThisFrame)
            {
                vision.DistortionEnabled = !vision.DistortionEnabled;
                Debug.Log("Blur and distortion " + (vision.DistortionEnabled ? "on" : "off"));
            }

            if (kb.nKey.wasReleasedThisFrame)
                Debug.Log($"Normal view used {vision.NormalViewCount} times");
        }
    }
}
