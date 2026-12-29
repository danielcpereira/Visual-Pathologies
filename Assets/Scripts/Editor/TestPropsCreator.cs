using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VisualPathologies.EditorTools
{
    // Menu: Tools > Visual Pathologies > Create Test Table
    // Temporary table to check the vision effects and the tasks in the editor.
    public static class TestPropsCreator
    {
        private const string MaterialFolder = "Assets/Materials/Test";

        [MenuItem("Tools/Visual Pathologies/Create Test Table")]
        private static void CreateTestTable()
        {
            GameObject old = GameObject.Find("TestProps");
            if (old != null)
                Undo.DestroyObjectImmediate(old);

            GameObject root = new GameObject("TestProps");
            Undo.RegisterCreatedObjectUndo(root, "Create Test Table");

            CreateProp(root, PrimitiveType.Cube, "Table", new Vector3(0f, 0.7f, 0.8f), new Vector3(1.2f, 0.05f, 0.8f), "Wood", new Color(0.55f, 0.38f, 0.22f));

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        [MenuItem("Tools/Visual Pathologies/Remove Test Objects From Table")]
        private static void RemoveTestObjects()
        {
            GameObject root = GameObject.Find("TestProps");
            if (root == null)
            {
                Debug.Log("No TestProps object in the scene");
                return;
            }

            int removed = 0;
            foreach (string name in new[] { "Apple", "Cup", "Box" })
            {
                Transform child = root.transform.Find(name);
                if (child == null)
                    continue;

                Undo.DestroyObjectImmediate(child.gameObject);
                removed++;
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Removed " + removed + " test objects from the table");
        }

        private static void CreateProp(GameObject parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, string materialName, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = GetMaterial(materialName, color);
        }

        private static Material GetMaterial(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "Test");

            string path = $"{MaterialFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
