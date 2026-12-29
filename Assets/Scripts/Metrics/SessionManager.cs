using System;
using System.IO;
using System.Text;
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

    // The participant is identified by the name typed in the menu (default: "default").
    // The last name is kept on the device between launches. A new name starts a new session.
    // Each launch or name change creates a session folder:
    // headset: /sdcard/Android/data/com.arvi.visualpathologies/files/SessionData/<id>/
    [DefaultExecutionOrder(-50)]
    public class SessionManager : MonoBehaviour
    {
        public static SessionManager Instance { get; private set; }

        public const string DefaultName = "default";
        public const int MaxNameLength = 20;
        private const string NameKey = "VP_ParticipantName";

        public string SessionId { get; private set; }
        // the participant's name (kept under this name because the CSV files and the sheet use it)
        public string ParticipantId { get; private set; }
        public string SessionFolder { get; private set; }

        public event Action SessionStarted;

        public static string DataRoot => Path.Combine(Application.persistentDataPath, "SessionData");

        private void Awake()
        {
            Instance = this;

            // keep the current participant if the app is restarted
            StartSession(Clean(PlayerPrefs.GetString(NameKey, DefaultName)));
        }

        // returns false if the name is the same as the current one (no new session)
        public bool SetParticipantName(string raw)
        {
            string name = Clean(raw);
            if (name == ParticipantId)
                return false;

            PlayerPrefs.SetString(NameKey, name);
            PlayerPrefs.Save();
            StartSession(name);
            return true;
        }

        public static void ResetName()
        {
            PlayerPrefs.DeleteKey(NameKey);
            PlayerPrefs.Save();
        }

        // letters, digits, spaces and hyphens only, single spaces, at most MaxNameLength; empty = default
        public static string Clean(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return DefaultName;

            StringBuilder sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-')
                    sb.Append(c);
                else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != ' ')
                    sb.Append(' ');
            }

            string name = sb.ToString().Trim();
            if (name.Length > MaxNameLength)
                name = name.Substring(0, MaxNameLength).Trim();
            return name.Length == 0 ? DefaultName : name;
        }

        private void StartSession(string participant)
        {
            ParticipantId = participant;
            SessionId = $"{DateTime.Now:yyyyMMdd-HHmmss}_{participant.Replace(' ', '_')}";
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
