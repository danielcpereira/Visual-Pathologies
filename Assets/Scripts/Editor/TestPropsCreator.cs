using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VisualPathologies.EditorTools
{
    // Menu: Tools > Visual Pathologies > Create Test Table
    // Temporary table with a few objects to check the vision effects in the editor.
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
            CreateProp(root, PrimitiveType.Sphere, "Apple", new Vector3(-0.3f, 0.775f, 0.7f), Vector3.one * 0.1f, "Red", new Color(0.85f, 0.1f, 0.1f));
            CreateProp(root, PrimitiveType.Cylinder, "Cup", new Vector3(0.3f, 0.805f, 0.7f), new Vector3(0.08f, 0.08f, 0.08f), "Blue", new Color(0.1f, 0.35f, 0.85f));
            CreateProp(root, PrimitiveType.Cube, "Box", new Vector3(0f, 0.75f, 0.95f), new Vector3(0.12f, 0.05f, 0.08f), "Yellow", new Color(0.95f, 0.8f, 0.1f));

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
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
