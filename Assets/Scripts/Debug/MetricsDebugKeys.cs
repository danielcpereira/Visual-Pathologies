using UnityEngine;
using UnityEngine.InputSystem;
using VisualPathologies.Metrics;

namespace VisualPathologies.DebugTools
{
    // Fake task to test the metrics in the editor (on a Mac use fn + F5...F8):
    // F5 = start, F6 = hit, F7 = error, F8 = end
    public class MetricsDebugKeys : MonoBehaviour
    {
        [SerializeField] private string gazeTargetName = "Apple";

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            MetricsRecorder rec = MetricsRecorder.Instance;
            if (kb == null || rec == null)
                return;

            if (kb.f5Key.wasPressedThisFrame)
            {
                GameObject target = GameObject.Find(gazeTargetName);
                rec.StartTask("DebugTask", target != null ? target.transform : null);
                Debug.Log("[Metrics] task started");
            }

            if (kb.f6Key.wasPressedThisFrame) { rec.RecordHit("debug"); Debug.Log("[Metrics] hit"); }
            if (kb.f7Key.wasPressedThisFrame) { rec.RecordError("debug"); Debug.Log("[Metrics] error"); }

            if (kb.f8Key.wasPressedThisFrame)
            {
                TaskResult r = rec.EndTask(true);
                if (r != null)
                    Debug.Log($"[Metrics] {r.taskId}: {r.duration:0.0}s, hits {r.hits}, errors {r.errors}, " +
                              $"normal view {r.normalViewCount}x, head {r.headRotation:0}°, gaze dev {r.meanGazeDeviation:0.0}°");
            }
        }
    }
}
