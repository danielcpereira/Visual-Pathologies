using System;
using System.IO;
using UnityEngine;
using VisualPathologies.Core;
using VisualPathologies.Vision;

namespace VisualPathologies.Metrics
{
    // Summary of one task run, also used later by the results screen.
    [Serializable]
    public class TaskResult
    {
        public int run;                 // order of this task run in the session (1, 2, 3...)
        public string taskId;
        public string condition;
        public string severity;
        public bool completed;
        public float duration;
        public int hits;
        public int errors;
        public int normalViewCount;
        public float normalViewTime;
        public float headRotation;      // total degrees turned
        public float leftHandPath;      // meters
        public float rightHandPath;     // meters
        public float eyeTrackingRatio;  // 0..1, share of samples with eye tracking
        public float meanGazeDeviation; // degrees to the gaze target, -1 if none
        public string severityEnd;      // level at the end of the task ("" for a baseline run)
        public int severityChanges;     // times the level was changed during the task
        public float timeMild, timeModerate, timeSevere; // seconds spent at each level
        public bool severityAdjustable; // the hand menu could change the level in this run
    }

    // Records metrics for any task: StartTask -> RecordHit / RecordError / RecordEvent -> EndTask.
    // Writes tasks.csv (one row per task), events.csv and samples.csv (head, gaze, hands at a fixed rate).
    public class MetricsRecorder : MonoBehaviour
    {
        public static MetricsRecorder Instance { get; private set; }

        [SerializeField] private Transform head;       // Main Camera
        [SerializeField] private Transform leftHand;   // "Left Controller" if empty
        [SerializeField] private Transform rightHand;  // "Right Controller" if empty
        [SerializeField] private float sampleRate = 10f;

        // Head and hand movement are summed at the sample rate and only once the change since
        // the last counted pose passes these thresholds, so tracking jitter is not counted.
        [SerializeField] private float headThresholdDeg = 1f;
        [SerializeField] private float handThresholdM = 0.01f;

        public bool IsTaskRunning => current != null;

        // set by the hand menu: the participant can change the level during tasks
        public bool SeverityAdjustable { get; set; }

        // raised after each task is saved (used by the cloud upload and the results screen)
        public event Action<TaskResult> TaskEnded;

        private TaskResult current;
        private int runCounter;
        private float taskStart;
        private float normalViewStart;
        private Transform gazeTarget;

        private Quaternion lastHeadRot;
        private Vector3 lastLeft, lastRight;
        private float nextSample;
        private int samples, eyeSamples, deviationCount;
        private float deviationSum;

        private CsvFile tasksCsv, eventsCsv, samplesCsv;

        // time spent at each level during the running task
        private bool sevTracking;
        private Severity sevLevel;
        private float sevSince;
        private readonly float[] sevTime = new float[3];
        private string openFolder;

        private void Awake()
        {
            Instance = this;
            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (leftHand == null) leftHand = GameObject.Find("Left Controller")?.transform;
            if (rightHand == null) rightHand = GameObject.Find("Right Controller")?.transform;
        }

        private void Start()
        {
            if (VisionEffectController.Instance != null)
            {
                VisionEffectController.Instance.NormalViewStarted += OnNormalViewStarted;
                VisionEffectController.Instance.NormalViewEnded += OnNormalViewEnded;
                VisionEffectController.Instance.SeverityChanged += OnSeverityChanged;
            }
        }

        public void StartTask(string taskId, Transform target = null)
        {
            if (IsTaskRunning)
                EndTask(false);

            OpenFiles();

            VisionEffectController vision = VisionEffectController.Instance;
            bool baseline = vision == null || vision.Condition == VisionCondition.None;
            current = new TaskResult
            {
                run = ++runCounter,
                taskId = taskId,
                // no condition = baseline run, used for comparison
                condition = baseline ? "Baseline" : vision.Condition.ToString(),
                severity = baseline ? "" : vision.CurrentSeverity.ToString(),
                meanGazeDeviation = -1f
            };

            taskStart = Time.time;

            current.severityAdjustable = SeverityAdjustable;
            sevTracking = !baseline;
            System.Array.Clear(sevTime, 0, sevTime.Length);
            if (sevTracking)
            {
                sevLevel = vision.CurrentSeverity;
                sevSince = Time.time;
            }
            gazeTarget = target;
            samples = eyeSamples = deviationCount = 0;
            deviationSum = 0f;
            nextSample = 0f;

            if (head != null) lastHeadRot = head.rotation;
            if (leftHand != null) lastLeft = leftHand.position;
            if (rightHand != null) lastRight = rightHand.position;

            RecordEvent("task_start", $"{current.condition} {current.severity}");
        }

        public void SetGazeTarget(Transform target) => gazeTarget = target;

        public void RecordHit(string detail = "")
        {
            if (!IsTaskRunning) return;
            current.hits++;
            RecordEvent("hit", detail);
        }

        public void RecordError(string detail = "")
        {
            if (!IsTaskRunning) return;
            current.errors++;
            RecordEvent("error", detail);
        }

        public void RecordEvent(string type, string detail = "")
        {
            if (!IsTaskRunning) return;
            OpenFiles();
            eventsCsv?.WriteRow(SessionId, current.run, current.taskId, Time.time - taskStart, DateTime.Now.ToString("o"), type, detail);
        }

        public TaskResult EndTask(bool completed)
        {
            if (!IsTaskRunning) return null;

            // close an open normal view so its time counts
            if (VisionEffectController.Instance != null && VisionEffectController.Instance.IsNormalViewActive)
                current.normalViewTime += Time.time - normalViewStart;

            if (sevTracking)
            {
                AccumulateSeverityTime();
                current.severityEnd = sevLevel.ToString();
                current.timeMild = sevTime[0];
                current.timeModerate = sevTime[1];
                current.timeSevere = sevTime[2];
                sevTracking = false;
            }

            current.completed = completed;
            current.duration = Time.time - taskStart;
            current.eyeTrackingRatio = samples > 0 ? (float)eyeSamples / samples : 0f;
            if (deviationCount > 0) current.meanGazeDeviation = deviationSum / deviationCount;

            RecordEvent("task_end", completed ? "completed" : "aborted");

            OpenFiles();
            tasksCsv?.WriteRow(SessionId, ParticipantId, current.run, current.taskId, current.condition, current.severity,
                current.completed, current.duration, current.hits, current.errors,
                current.normalViewCount, current.normalViewTime, current.headRotation,
                current.leftHandPath, current.rightHandPath, current.eyeTrackingRatio, current.meanGazeDeviation,
                current.severityEnd, current.severityChanges, current.timeMild, current.timeModerate, current.timeSevere,
                current.severityAdjustable);

            TaskResult result = current;
            current = null;
            gazeTarget = null;
            TaskEnded?.Invoke(result);
            return result;
        }

        private void Update()
        {
            if (!IsTaskRunning)
                return;

            float t = Time.time - taskStart;
            if (t >= nextSample)
            {
                nextSample = t + 1f / sampleRate;
                WriteSample(t);
            }
        }

        private void AccumulateMovement()
        {
            if (head != null)
            {
                float a = Quaternion.Angle(lastHeadRot, head.rotation);
                if (a >= headThresholdDeg)
                {
                    current.headRotation += a;
                    lastHeadRot = head.rotation;
                }
            }
            if (leftHand != null)
            {
                float d = Vector3.Distance(lastLeft, leftHand.position);
                if (d >= handThresholdM)
                {
                    current.leftHandPath += d;
                    lastLeft = leftHand.position;
                }
            }
            if (rightHand != null)
            {
                float d = Vector3.Distance(lastRight, rightHand.position);
                if (d >= handThresholdM)
                {
                    current.rightHandPath += d;
                    lastRight = rightHand.position;
                }
            }
        }

        private void WriteSample(float t)
        {
            AccumulateMovement();

            GazeProvider gaze = GazeProvider.Instance;
            Vector3 gazeDir = gaze != null ? gaze.Direction : Vector3.zero;
            string source = gaze != null ? gaze.Source.ToString() : "None";

            samples++;
            if (gaze != null && gaze.Source == GazeSource.Eye)
                eyeSamples++;

            float deviation = -1f;
            if (gaze != null && gazeTarget != null)
            {
                deviation = Vector3.Angle(gazeDir, gazeTarget.position - gaze.Origin);
                deviationSum += deviation;
                deviationCount++;
            }

            Vector3 hp = head != null ? head.position : Vector3.zero;
            Vector3 hr = head != null ? head.eulerAngles : Vector3.zero;
            Vector3 lp = leftHand != null ? leftHand.position : Vector3.zero;
            Vector3 rp = rightHand != null ? rightHand.position : Vector3.zero;

            OpenFiles();
            samplesCsv?.WriteRow(SessionId, current.run, current.taskId, t,
                hp.x, hp.y, hp.z, hr.y, hr.x, hr.z,
                gazeDir.x, gazeDir.y, gazeDir.z, source, deviation,
                lp.x, lp.y, lp.z, rp.x, rp.y, rp.z, sevTracking ? sevLevel.ToString() : "");
        }

        private void AccumulateSeverityTime()
        {
            sevTime[(int)sevLevel] += Time.time - sevSince;
            sevSince = Time.time;
        }

        // the participant changed the level during a task (hand menu)
        private void OnSeverityChanged(Severity from, Severity to)
        {
            if (!IsTaskRunning || !sevTracking) return;

            AccumulateSeverityTime();
            sevLevel = to;
            current.severityChanges++;
            RecordEvent("severity_change", from + ">" + to);
        }

        private void OnNormalViewStarted()
        {
            if (!IsTaskRunning) return;
            current.normalViewCount++;
            normalViewStart = Time.time;
            RecordEvent("normal_view_start");
        }

        private void OnNormalViewEnded(float duration)
        {
            if (!IsTaskRunning) return;
            current.normalViewTime += duration;
            RecordEvent("normal_view_end", duration.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }

        private string SessionId => SessionManager.Instance != null ? SessionManager.Instance.SessionId : "no-session";
        private string ParticipantId => SessionManager.Instance != null ? SessionManager.Instance.ParticipantId : "";

        private void OpenFiles()
        {
            string folder = SessionManager.Instance != null
                ? SessionManager.Instance.SessionFolder
                : Path.Combine(SessionManager.DataRoot, "no-session");

            if (folder == openFolder && tasksCsv != null)
                return;

            if (folder != openFolder)
                runCounter = 0; // new session: runs start again at 1

            CloseFiles();
            Directory.CreateDirectory(folder);
            openFolder = folder;

            tasksCsv = new CsvFile(Path.Combine(folder, "tasks.csv"),
                "session_id", "participant_id", "run", "task_id", "condition", "severity",
                "completed", "duration_s", "hits", "errors",
                "normal_view_count", "normal_view_time_s", "head_rotation_deg",
                "left_hand_path_m", "right_hand_path_m", "eye_tracking_ratio", "mean_gaze_deviation_deg",
                "severity_end", "severity_changes", "time_mild_s", "time_moderate_s", "time_severe_s", "severity_adjustable");

            eventsCsv = new CsvFile(Path.Combine(folder, "events.csv"),
                "session_id", "run", "task_id", "time_s", "timestamp", "event", "detail");

            samplesCsv = new CsvFile(Path.Combine(folder, "samples.csv"),
                "session_id", "run", "task_id", "time_s",
                "head_x", "head_y", "head_z", "head_yaw", "head_pitch", "head_roll",
                "gaze_x", "gaze_y", "gaze_z", "gaze_source", "gaze_deviation_deg",
                "left_x", "left_y", "left_z", "right_x", "right_y", "right_z", "severity");
        }

        private void CloseFiles()
        {
            tasksCsv?.Dispose();
            eventsCsv?.Dispose();
            samplesCsv?.Dispose();
            tasksCsv = eventsCsv = samplesCsv = null;
            openFolder = null;
        }

        private void OnApplicationQuit()
        {
            if (IsTaskRunning)
                EndTask(false);
        }

        private void OnDisable()
        {
            // stopping Play in the middle of a task: save it as not completed
            if (IsTaskRunning)
                EndTask(false);
        }

        private void OnDestroy()
        {
            if (VisionEffectController.Instance != null)
            {
                VisionEffectController.Instance.NormalViewStarted -= OnNormalViewStarted;
                VisionEffectController.Instance.NormalViewEnded -= OnNormalViewEnded;
                VisionEffectController.Instance.SeverityChanged -= OnSeverityChanged;
            }
            CloseFiles();
            if (Instance == this)
                Instance = null;
        }
    }
}
