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

        // editor only; on the headset the counter resets when the app is uninstalled
        [MenuItem("Tools/Visual Pathologies/Reset Participant Counter")]
        private static void ResetCounter()
        {
            if (EditorUtility.DisplayDialog("Reset participant counter",
                    "The next session will start again at P01 (editor only).", "Reset", "Cancel"))
                SessionManager.ResetCounter();
        }
    }
}
