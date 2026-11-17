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
    }
}
