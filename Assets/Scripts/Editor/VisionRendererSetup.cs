using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VisualPathologies.Vision;

namespace VisualPathologies.EditorTools
{
    // Adds the distortion pass (VisionDistortionFeature) to every Universal Renderer in the
    // project, with its material. Runs by itself after a recompile and does nothing when
    // everything is already set. Also in the menu: Tools > Visual Pathologies > Setup Distortion Pass
    public static class VisionRendererSetup
    {
        private const string MaterialPath = "Assets/Materials/VisionDistortion.mat";
        private const string ShaderName = "VisualPathologies/VisionDistortion";

        [InitializeOnLoadMethod]
        private static void AutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                    Setup(false);
            };
        }

        [MenuItem("Tools/Visual Pathologies/Setup Distortion Pass")]
        private static void SetupFromMenu()
        {
            Setup(true);
        }

        private static void Setup(bool verbose)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                if (verbose)
                    Debug.LogWarning("VisionRendererSetup: shader " + ShaderName + " not found");
                return;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                    AssetDatabase.CreateFolder("Assets", "Materials");

                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }

            bool changed = false;
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null && AddFeature(data, mat))
                {
                    Debug.Log("VisionRendererSetup: distortion pass added to " + data.name);
                    changed = true;
                }
            }

            if (changed)
                AssetDatabase.SaveAssets();
            else if (verbose)
                Debug.Log("VisionRendererSetup: nothing to do, the pass is already set up");
        }

        private static bool AddFeature(UniversalRendererData data, Material mat)
        {
            foreach (ScriptableRendererFeature f in data.rendererFeatures)
            {
                VisionDistortionFeature existing = f as VisionDistortionFeature;
                if (existing == null)
                    continue;

                if (existing.passMaterial == mat)
                    return false;

                existing.passMaterial = mat;
                EditorUtility.SetDirty(existing);
                return true;
            }

            VisionDistortionFeature feature = ScriptableObject.CreateInstance<VisionDistortionFeature>();
            feature.name = "VisionDistortion";
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;
            feature.passMaterial = mat;
            feature.passIndex = 0;

            // same steps as the "Add Renderer Feature" button in the inspector
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string featureGuid, out long localId);

            SerializedObject so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");

            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            return true;
        }
    }
}
