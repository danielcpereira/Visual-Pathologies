using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace VisualPathologies.Metrics
{
    [Serializable]
    public class TaskUpload
    {
        public string token;
        public string sessionId;
        public string participantId;
        public string device;
        public int run;
        public string taskId;
        public string condition;
        public string severity;
        public bool completed;
        public float duration;
        public int hits;
        public int errors;
        public int normalViewCount;
        public float normalViewTime;
        public float headRotation;
        public float leftHandPath;
        public float rightHandPath;
        public float eyeTrackingRatio;
        public float meanGazeDeviation;
        public string severityEnd;
        public int severityChanges;
        public float timeMild;
        public float timeModerate;
        public float timeSevere;
        public bool severityAdjustable;
    }

    [Serializable]
    internal class UploadQueue
    {
        public List<string> items = new List<string>();
    }

    // Sends each task summary to a Google Sheet (Apps Script web app).
    // Failed uploads are kept in pending_uploads.json and retried later.
    // The local CSV files are always written, so nothing is lost without internet.
    public class SheetUploader : MonoBehaviour
    {
        [SerializeField] private string webAppUrl = "";
        [SerializeField] private string token = "";
        [SerializeField] private float retryInterval = 20f;

        private UploadQueue queue = new UploadQueue();
        private bool sending;
        private float nextRetry;

        private static string QueuePath => Path.Combine(SessionManager.DataRoot, "pending_uploads.json");

        private void Start()
        {
            LoadQueue();
            if (MetricsRecorder.Instance != null)
                MetricsRecorder.Instance.TaskEnded += OnTaskEnded;
        }

        private void OnDestroy()
        {
            if (MetricsRecorder.Instance != null)
                MetricsRecorder.Instance.TaskEnded -= OnTaskEnded;
        }

        private void OnTaskEnded(TaskResult r)
        {
            SessionManager session = SessionManager.Instance;
            TaskUpload data = new TaskUpload
            {
                token = token,
                sessionId = session != null ? session.SessionId : "",
                participantId = session != null ? session.ParticipantId : "",
                device = SystemInfo.deviceModel,
                run = r.run,
                taskId = r.taskId,
                condition = r.condition,
                severity = r.severity,
                completed = r.completed,
                duration = r.duration,
                hits = r.hits,
                errors = r.errors,
                normalViewCount = r.normalViewCount,
                normalViewTime = r.normalViewTime,
                headRotation = r.headRotation,
                leftHandPath = r.leftHandPath,
                rightHandPath = r.rightHandPath,
                eyeTrackingRatio = r.eyeTrackingRatio,
                meanGazeDeviation = r.meanGazeDeviation,
                severityEnd = r.severityEnd ?? "",
                severityChanges = r.severityChanges,
                timeMild = r.timeMild,
                timeModerate = r.timeModerate,
                timeSevere = r.timeSevere,
                severityAdjustable = r.severityAdjustable
            };

            queue.items.Add(JsonUtility.ToJson(data));
            SaveQueue();
            nextRetry = 0f; // try now
        }

        private void Update()
        {
            if (sending || queue.items.Count == 0 || string.IsNullOrEmpty(webAppUrl))
                return;
            if (Time.unscaledTime < nextRetry)
                return;

            StartCoroutine(SendNext());
        }

        private IEnumerator SendNext()
        {
            sending = true;
            string json = queue.items[0];

            using (UnityWebRequest req = new UnityWebRequest(webAppUrl, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 15;

                yield return req.SendWebRequest();

                bool ok = req.result == UnityWebRequest.Result.Success && req.downloadHandler.text.Contains("\"ok\":true");
                if (ok)
                {
                    queue.items.RemoveAt(0);
                    SaveQueue();
                    Debug.Log($"[Sheet] uploaded, {queue.items.Count} pending");
                }
                else
                {
                    Debug.LogWarning($"[Sheet] upload failed ({req.error} {req.downloadHandler.text}), retrying in {retryInterval}s");
                    nextRetry = Time.unscaledTime + retryInterval;
                }
            }

            sending = false;
        }

        private void LoadQueue()
        {
            try
            {
                if (File.Exists(QueuePath))
                    queue = JsonUtility.FromJson<UploadQueue>(File.ReadAllText(QueuePath)) ?? new UploadQueue();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Sheet] could not read queue: {e.Message}");
                queue = new UploadQueue();
            }
        }

        private void SaveQueue()
        {
            Directory.CreateDirectory(SessionManager.DataRoot);
            File.WriteAllText(QueuePath, JsonUtility.ToJson(queue));
        }
    }
}
