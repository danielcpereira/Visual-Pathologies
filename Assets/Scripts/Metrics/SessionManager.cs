using System;
using System.IO;
using UnityEngine;

namespace VisualPathologies.Metrics
{
    [Serializable]
    public class SessionInfo
    {
        public string sessionId;
        public string participantId;
        public string startTime;
        public string deviceModel;
        public string appVersion;
        public string unityVersion;
    }

    // Creates a session ID and a folder for all the data of one participant.
    // Headset: /sdcard/Android/data/com.arvi.visualpathologies/files/SessionData/<id>/
    [DefaultExecutionOrder(-50)]
    public class SessionManager : MonoBehaviour
    {
        public static SessionManager Instance { get; private set; }

        [SerializeField] private string participantId = "P00";

        public string SessionId { get; private set; }
        public string ParticipantId => participantId;
        public string SessionFolder { get; private set; }

        public event Action SessionStarted;

        public static string DataRoot => Path.Combine(Application.persistentDataPath, "SessionData");

        private void Awake()
        {
            Instance = this;
            StartNewSession(participantId);
        }

        public void StartNewSession(string participant)
        {
            participantId = string.IsNullOrWhiteSpace(participant) ? "P00" : participant.Trim();
            SessionId = $"{DateTime.Now:yyyyMMdd-HHmmss}_{participantId}";
            SessionFolder = Path.Combine(DataRoot, SessionId);
            Directory.CreateDirectory(SessionFolder);

            SessionInfo info = new SessionInfo
            {
                sessionId = SessionId,
                participantId = participantId,
                startTime = DateTime.Now.ToString("o"),
                deviceModel = SystemInfo.deviceModel,
                appVersion = Application.version,
                unityVersion = Application.unityVersion
            };
            File.WriteAllText(Path.Combine(SessionFolder, "session.json"), JsonUtility.ToJson(info, true));

            Debug.Log($"[Session] {SessionId} -> {SessionFolder}");
            SessionStarted?.Invoke();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
