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

    // Participant codes are numbered automatically (P01, P02...) and the counter is kept
    // on the device between launches. "New participant" in the menu moves to the next code.
    // Each launch or new participant creates a session folder:
    // headset: /sdcard/Android/data/com.arvi.visualpathologies/files/SessionData/<id>/
    [DefaultExecutionOrder(-50)]
    public class SessionManager : MonoBehaviour
    {
        public static SessionManager Instance { get; private set; }

        private const string CounterKey = "VP_ParticipantCounter";

        public string SessionId { get; private set; }
        public string ParticipantId { get; private set; }
        public string SessionFolder { get; private set; }

        public event Action SessionStarted;

        public static string DataRoot => Path.Combine(Application.persistentDataPath, "SessionData");

        private void Awake()
        {
            Instance = this;

            // keep the current participant if the app is restarted
            int counter = PlayerPrefs.GetInt(CounterKey, 0);
            if (counter < 1)
            {
                counter = 1;
                PlayerPrefs.SetInt(CounterKey, counter);
                PlayerPrefs.Save();
            }
            StartSession(Format(counter));
        }

        public void NewParticipant()
        {
            int counter = PlayerPrefs.GetInt(CounterKey, 0) + 1;
            PlayerPrefs.SetInt(CounterKey, counter);
            PlayerPrefs.Save();
            StartSession(Format(counter));
        }

        public static void ResetCounter()
        {
            PlayerPrefs.DeleteKey(CounterKey);
            PlayerPrefs.Save();
        }

        private static string Format(int n) => $"P{n:00}";

        private void StartSession(string participant)
        {
            ParticipantId = participant;
            SessionId = $"{DateTime.Now:yyyyMMdd-HHmmss}_{participant}";
            SessionFolder = Path.Combine(DataRoot, SessionId);
            Directory.CreateDirectory(SessionFolder);

            SessionInfo info = new SessionInfo
            {
                sessionId = SessionId,
                participantId = participant,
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
