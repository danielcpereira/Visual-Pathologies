using UnityEngine;
using VisualPathologies.Core;

namespace VisualPathologies.DebugTools
{
    // Small sphere that follows the gaze. Green = eye tracking, yellow = head, red = none.
    [RequireComponent(typeof(Renderer))]
    public class GazeDebugCursor : MonoBehaviour
    {
        [SerializeField] private float defaultDistance = 1f;
        [SerializeField] private float maxDistance = 5f;

        private Renderer rend;

        private void Awake()
        {
            rend = GetComponent<Renderer>();

            // otherwise the raycast hits the sphere itself
            Collider col = GetComponent<Collider>();
            if (col != null)
                col.enabled = false;
        }

        private void LateUpdate()
        {
            GazeProvider gaze = GazeProvider.Instance;
            if (gaze == null)
            {
                rend.material.color = Color.red;
                return;
            }

            Ray ray = new Ray(gaze.Origin, gaze.Direction);
            transform.position = Physics.Raycast(ray, out RaycastHit hit, maxDistance)
                ? hit.point
                : gaze.GetPointAt(defaultDistance);

            if (gaze.Source == GazeSource.Eye) rend.material.color = Color.green;
            else if (gaze.Source == GazeSource.Head) rend.material.color = Color.yellow;
            else rend.material.color = Color.red;
        }
    }
}
