using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

[RequireComponent(typeof(Camera), typeof(UniversalAdditionalCameraData))]
public sealed class BlindDriverPostProcess : MonoBehaviour
{
    [SerializeField] private Shader contourShader;
    private Material contourMaterial;
    private ContourPass contourPass;
    private Camera driverCamera;
    private UniversalAdditionalCameraData cameraData;
    private int driverLayer;
    private LayerMask originalMask;

    private void OnEnable()
    {
        driverCamera = GetComponent<Camera>();
        cameraData = GetComponent<UniversalAdditionalCameraData>();
        if (contourShader != null)
        {
            contourMaterial = CoreUtils.CreateEngineMaterial(contourShader);
            contourPass = new ContourPass(contourMaterial);
        }
        driverLayer = LayerMask.GetMask("BlindDriverView");
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
    }

    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != driverCamera) return;

        // The Scene view copies the main camera's mask between renders.
        if (contourPass != null) cameraData.scriptableRenderer.EnqueuePass(contourPass);
        originalMask = cameraData.volumeLayerMask;
        cameraData.volumeLayerMask = originalMask.value | driverLayer;
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera == driverCamera)
            cameraData.volumeLayerMask = originalMask;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        CoreUtils.Destroy(contourMaterial);
        contourPass = null;
    }

    private sealed class ContourPass : ScriptableRenderPass
    {
        private readonly Material material;

        public ContourPass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            var descriptor = graph.GetTextureDesc(resources.activeColorTexture);
            descriptor.name = "Driver contours";
            descriptor.clearBuffer = false;
            var destination = graph.CreateTexture(descriptor);
            var blit = new RenderGraphUtils.BlitMaterialParameters(resources.cameraDepthTexture, destination, material, 0);
            graph.AddBlitPass(blit, passName: "Driver contours");
            resources.cameraColor = destination;
        }
    }
}
