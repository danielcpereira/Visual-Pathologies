using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VisualPathologies.Tasks;

namespace VisualPathologies.EditorTools
{
    public static class TaskSetup
    {
        [MenuItem("Tools/Visual Pathologies/Add Find Objects Task")]
        public static void AddFindObjectsTask()
        {
            if (Object.FindFirstObjectByType<FindObjectsTask>() != null)
            {
                Debug.Log("Find Objects task is already in the scene");
                return;
            }

            GameObject go = new GameObject("Task2_FindObjects");
            Undo.RegisterCreatedObjectUndo(go, "Add Find Objects Task");
            FindObjectsTask task = go.AddComponent<FindObjectsTask>();

            SerializedObject so = new SerializedObject(task);
            so.FindProperty("taskId").stringValue = "Task2_FindObjects";
            so.FindProperty("displayName").stringValue = "Encontrar objetos";
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("Find Objects task added to the scene");
        }

        [MenuItem("Tools/Visual Pathologies/Add Medication Task")]
        public static void AddMedicationTask()
        {
            if (Object.FindFirstObjectByType<MedicationTask>() != null)
            {
                Debug.Log("Medication task is already in the scene");
                return;
            }

            GameObject go = new GameObject("Task1_Medication");
            Undo.RegisterCreatedObjectUndo(go, "Add Medication Task");
            MedicationTask task = go.AddComponent<MedicationTask>();

            SerializedObject so = new SerializedObject(task);
            so.FindProperty("taskId").stringValue = "Task1_Medication";
            so.FindProperty("displayName").stringValue = "Preparar medicação";
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("Medication task added to the scene");
        }
    }
}
