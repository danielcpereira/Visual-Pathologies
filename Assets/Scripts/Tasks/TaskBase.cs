using UnityEngine;
using VisualPathologies.Metrics;

namespace VisualPathologies.Tasks
{
    // Base for every task. The menu lists the tasks found in the scene and starts them.
    // A task finishes by itself: call Complete() when the goal is reached.
    // Metrics: call Hit() / Error() during the task; the rest is recorded automatically.
    public abstract class TaskBase : MonoBehaviour
    {
        [SerializeField] private string taskId = "Task1";
        [SerializeField] private string displayName = "Tarefa 1";

        public string TaskId => taskId;
        public string DisplayName => displayName;
        public bool IsRunning { get; private set; }

        // called by the menu
        public void Begin()
        {
            IsRunning = true;
            gameObject.SetActive(true);
            OnBegin();
        }

        // called by the menu when the task ends (completed or cancelled)
        public void End()
        {
            if (!IsRunning) return;
            IsRunning = false;
            OnEnd();
        }

        protected abstract void OnBegin();
        protected virtual void OnEnd() { }

        // right / wrong answer: recorded and with a sound (rising notes / low buzz)
        protected void Hit(string detail = "")
        {
            MetricsRecorder.Instance?.RecordHit(detail);
            FeedbackSound.PlayGood();
        }

        protected void Error(string detail = "")
        {
            MetricsRecorder.Instance?.RecordError(detail);
            FeedbackSound.PlayBad();
        }

        // the goal was reached: ends the task, saves it and shows the result
        protected void Complete()
        {
            if (IsRunning)
                MetricsRecorder.Instance?.EndTask(true);
        }

        // the task ran out of time or cannot continue: ends it as not completed
        protected void Fail()
        {
            if (IsRunning)
                MetricsRecorder.Instance?.EndTask(false);
        }
    }
}
