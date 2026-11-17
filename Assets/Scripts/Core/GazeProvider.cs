using Unity.XR.PXR;
using UnityEngine;

namespace VisualPathologies.Core
{
    public enum GazeSource { None, Eye, Head }

    // Where the user is looking: eye tracking if available, otherwise head direction.
    [DefaultExecutionOrder(-100)]
    public class GazeProvider : MonoBehaviour
    {
        public static GazeProvider Instance { get; private set; }

        [SerializeField] private Transform head; // Main Camera, found automatically if empty
        [SerializeField] private bool preferEyeTracking = true;

        public Vector3 Origin { get; private set; }
        public Vector3 Direction { get; private set; } = Vector3.forward;
        public GazeSource Source { get; private set; } = GazeSource.None;

        private void Awake()
        {
            Instance = this;
            if (head == null && Camera.main != null)
                head = Camera.main.transform;
        }

        private void Update()
        {
            if (head == null)
            {
                Source = GazeSource.None;
                return;
            }

            Origin = head.position;

            if (preferEyeTracking && TryGetEyeDirection(out Vector3 eyeDir))
            {
                Direction = eyeDir;
                Source = GazeSource.Eye;
            }
            else
            {
                Direction = head.forward;
                Source = GazeSource.Head;
            }
        }

        public Vector3 GetPointAt(float distance)
        {
            return Origin + Direction * distance;
        }

        private bool TryGetEyeDirection(out Vector3 worldDir)
        {
            worldDir = Vector3.zero;

            // no eye tracker in the editor
            if (Application.isEditor || PXR_Manager.Instance == null)
                return false;

            if (!PXR_EyeTracking.GetCombineEyeGazeVector(out Vector3 localDir) || localDir.sqrMagnitude < 1e-6f)
                return false;

            // PICO gives the vector relative to the head
            worldDir = head.TransformDirection(localDir).normalized;
            return true;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
