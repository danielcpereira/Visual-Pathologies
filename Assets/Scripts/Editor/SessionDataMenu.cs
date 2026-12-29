using System.IO;
using UnityEditor;
using VisualPathologies.Metrics;

namespace VisualPathologies.EditorTools
{
    public static class SessionDataMenu
    {
        [MenuItem("Tools/Visual Pathologies/Open Session Data Folder")]
        private static void OpenFolder()
        {
            Directory.CreateDirectory(SessionManager.DataRoot);
            EditorUtility.RevealInFinder(SessionManager.DataRoot);
        }

        // editor only; on the headset the name resets when the app is uninstalled
        [MenuItem("Tools/Visual Pathologies/Reset Participant Name")]
        private static void ResetName()
        {
            if (EditorUtility.DisplayDialog("Reset participant name",
                    "The next session will start as \"default\" (editor only).", "Reset", "Cancel"))
                SessionManager.ResetName();
        }
    }
}
