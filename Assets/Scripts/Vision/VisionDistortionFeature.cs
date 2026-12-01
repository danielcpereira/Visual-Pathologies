using UnityEngine.Rendering.Universal;

namespace VisualPathologies.Vision
{
    // The stock full screen pass, but only enqueued while a vision effect needs it,
    // so the extra colour copy costs nothing the rest of the time.
    // The material and the injection point are set by VisionRendererSetup.
    public class VisionDistortionFeature : FullScreenPassRendererFeature
    {
        public static bool Active { get; set; }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Active)
                return;

            base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
