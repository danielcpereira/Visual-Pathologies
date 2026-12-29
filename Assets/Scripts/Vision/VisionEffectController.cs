using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VisualPathologies.Core;

namespace VisualPathologies.Vision
{
    public enum VisionCondition { None, MacularDegeneration, Glaucoma }
    public enum Severity { Mild, Moderate, Severe }

    // Puts a quad in front of the camera with the GazeMaskOverlay shader and keeps it
    // updated with the gaze, the condition and the severity. The shape of the defect
    // comes from a visual field map for each eye (see FieldMapFactory).
    // Also handles the "normal view" button (hold to see without the effect).
    public class VisionEffectController : MonoBehaviour
    {
        public static VisionEffectController Instance { get; private set; }

        [SerializeField] private Shader maskShader;
        [SerializeField] private Transform head; // Main Camera, found automatically if empty
        [SerializeField] private float quadDistance = 0.3f;

        [Header("State")]
        [SerializeField] private VisionCondition condition = VisionCondition.MacularDegeneration;
        [SerializeField] private Severity severity = Severity.Moderate;

        [Header("Blur and distortion of the rendered image")]
        [SerializeField] private bool distortionEnabled = true;
        [Tooltip("Turn on if the blurred zone shows up mirrored vertically compared to the veil")]
        [SerializeField] private bool flipDistortionY;

        [Header("Normal view (hold)")]
        [SerializeField] private InputAction normalViewAction = new InputAction("NormalView", InputActionType.Button);

        public int NormalViewCount { get; private set; }
        public bool IsNormalViewActive { get; private set; }

        // hides the effect without counting it as normal view (e.g. while the menu is open)
        public bool Suppressed { get; set; }
        public bool DistortionEnabled { get => distortionEnabled; set => distortionEnabled = value; }
        public VisionCondition Condition => condition;
        public Severity CurrentSeverity => severity;

        // for the metrics later
        public event Action NormalViewStarted;
        public event Action<float> NormalViewEnded; // duration in seconds
        public event Action<Severity, Severity> SeverityChanged; // from, to

        private static readonly int GazeDirId = Shader.PropertyToID("_GazeDir");
        private static readonly int FieldMapLId = Shader.PropertyToID("_FieldMapL");
        private static readonly int FieldMapRId = Shader.PropertyToID("_FieldMapR");
        private static readonly int FieldRangeId = Shader.PropertyToID("_FieldRange");
        private static readonly int VeilColorId = Shader.PropertyToID("_VeilColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int HazeId = Shader.PropertyToID("_Haze");
        private static readonly int NoiseAmountId = Shader.PropertyToID("_NoiseAmount");

        // globals read by the VisionDistortion full screen shader
        private static readonly int DistGazeDirId = Shader.PropertyToID("_DistGazeDir");
        private static readonly int DistZoneLId = Shader.PropertyToID("_DistZoneL");
        private static readonly int DistZoneRId = Shader.PropertyToID("_DistZoneR");
        private static readonly int DistRangeId = Shader.PropertyToID("_DistRange");
        private static readonly int DistBlurDegId = Shader.PropertyToID("_DistBlurDeg");
        private static readonly int DistWarpDegId = Shader.PropertyToID("_DistWarpDeg");
        private static readonly int DistDesatId = Shader.PropertyToID("_DistDesat");
        private static readonly int DistFlipYId = Shader.PropertyToID("_DistFlipY");

        private readonly Dictionary<int, FieldProfile> profiles = new Dictionary<int, FieldProfile>();
        private FieldProfile appliedProfile;
        private GameObject quad;
        private Material mat;
        private float normalViewStart;

        private void Awake()
        {
            Instance = this;
            if (head == null && Camera.main != null)
                head = Camera.main.transform;

            // default bindings: N in the editor, B on the right controller
            if (normalViewAction.bindings.Count == 0)
            {
                normalViewAction.AddBinding("<Keyboard>/n");
                normalViewAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            }

            BuildProfiles();
            CreateQuad();
        }

        private void OnEnable()
        {
            normalViewAction.started += OnNormalViewStarted;
            normalViewAction.canceled += OnNormalViewEnded;
            normalViewAction.Enable();
        }

        private void OnDisable()
        {
            normalViewAction.started -= OnNormalViewStarted;
            normalViewAction.canceled -= OnNormalViewEnded;
            normalViewAction.Disable();
        }

        private void LateUpdate()
        {
            if (quad == null)
                return;

            bool show = condition != VisionCondition.None && !IsNormalViewActive && !Suppressed;
            quad.SetActive(show);
            if (!show)
            {
                VisionDistortionFeature.Active = false;
                return;
            }

            Vector3 gazeDir = head.forward;
            if (GazeProvider.Instance != null && GazeProvider.Instance.Source != GazeSource.None)
                gazeDir = GazeProvider.Instance.Direction;

            FieldProfile p = GetProfile();
            if (p != appliedProfile)
                ApplyProfile(p);

            mat.SetVector(GazeDirId, gazeDir);

            bool distort = distortionEnabled && p != null && p.zoneLeft != null && (p.blurDeg > 0f || p.warpDeg > 0f);
            VisionDistortionFeature.Active = distort;
            if (distort)
            {
                Shader.SetGlobalVector(DistGazeDirId, gazeDir);
                Shader.SetGlobalFloat(DistFlipYId, flipDistortionY ? 1f : 0f);
            }
        }

        public void SetCondition(VisionCondition c) => condition = c;
        public void SetSeverity(Severity s)
        {
            if (s == severity)
                return;

            Severity from = severity;
            severity = s;
            SeverityChanged?.Invoke(from, s);
        }
        public void ResetNormalViewCount() => NormalViewCount = 0;

        private static int Key(VisionCondition c, Severity sev) => (int)c * 10 + (int)sev;

        // all maps are built once at start, so nothing is generated during a task
        private void BuildProfiles()
        {
            VisionCondition[] conditions = { VisionCondition.MacularDegeneration, VisionCondition.Glaucoma };
            Severity[] severities = { Severity.Mild, Severity.Moderate, Severity.Severe };

            foreach (VisionCondition c in conditions)
                foreach (Severity sev in severities)
                    profiles[Key(c, sev)] = FieldMapFactory.Build(c, sev);
        }

        private FieldProfile GetProfile()
        {
            profiles.TryGetValue(Key(condition, severity), out FieldProfile p);
            return p;
        }

        private void ApplyProfile(FieldProfile p)
        {
            appliedProfile = p;
            if (p == null)
                return;

            mat.SetTexture(FieldMapLId, p.leftMap);
            mat.SetTexture(FieldMapRId, p.rightMap);
            mat.SetFloat(FieldRangeId, FieldMapFactory.MapRange);
            mat.SetColor(VeilColorId, p.veilColor);
            mat.SetColor(CoreColorId, p.coreColor);
            mat.SetFloat(HazeId, p.haze);
            mat.SetFloat(NoiseAmountId, p.noiseAmount);

            if (p.zoneLeft != null)
            {
                Shader.SetGlobalTexture(DistZoneLId, p.zoneLeft);
                Shader.SetGlobalTexture(DistZoneRId, p.zoneRight);
                Shader.SetGlobalFloat(DistRangeId, FieldMapFactory.MapRange);
                Shader.SetGlobalFloat(DistBlurDegId, p.blurDeg);
                Shader.SetGlobalFloat(DistWarpDegId, p.warpDeg);
                Shader.SetGlobalFloat(DistDesatId, p.desat);
            }
        }

        private void CreateQuad()
        {
            if (maskShader == null || head == null)
            {
                Debug.LogError("VisionEffectController: mask shader or head missing");
                return;
            }

            mat = new Material(maskShader);

            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "GazeMaskQuad";
            Destroy(quad.GetComponent<Collider>()); // must not block raycasts

            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(0f, 0f, quadDistance);
            quad.transform.localRotation = Quaternion.identity;

            // big enough to cover the whole field of view
            float size = quadDistance * 8f;
            quad.transform.localScale = new Vector3(size, size, 1f);

            MeshRenderer r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnNormalViewStarted(InputAction.CallbackContext ctx)
        {
            IsNormalViewActive = true;
            NormalViewCount++;
            normalViewStart = Time.time;
            NormalViewStarted?.Invoke();
        }

        private void OnNormalViewEnded(InputAction.CallbackContext ctx)
        {
            if (!IsNormalViewActive)
                return;

            IsNormalViewActive = false;
            NormalViewEnded?.Invoke(Time.time - normalViewStart);
        }

        private void OnDestroy()
        {
            VisionDistortionFeature.Active = false;

            if (mat != null)
                Destroy(mat);

            foreach (FieldProfile p in profiles.Values)
            {
                if (p == null)
                    continue;
                Destroy(p.leftMap);
                Destroy(p.rightMap);
                Destroy(p.zoneLeft);
                Destroy(p.zoneRight);
            }

            if (Instance == this)
                Instance = null;
        }
    }
}
