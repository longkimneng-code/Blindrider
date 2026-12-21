using UnityEngine;

[RequireComponent(typeof(Camera))]
public class BokehBlurRenderer : MonoBehaviour {
    [Range(0f, 20f)] public float blurRadius = 10.0f;      // Size of bokeh orbs
    [Range(0f, 1f)] public float bokehThreshold = 0.3f;     // Brightness trigger for glow
    private Material blurMaterial;
    
    void Awake() {
        var shader = Shader.Find("Hidden/BokehBlur");
        if (shader == null) { Debug.LogError("BokehBlur shader missing!"); return; }
        blurMaterial = new Material(shader);
    }
    
    void OnRenderImage(RenderTexture src, RenderTexture dest) {
        if (blurMaterial != null) {
            blurMaterial.SetFloat("_BlurRadius", blurRadius);
            blurMaterial.SetFloat("_BokehThreshold", bokehThreshold);
            Graphics.Blit(src, dest, blurMaterial);
        } else { Graphics.Blit(src, dest); }
    }
    
    void OnDestroy() { if (blurMaterial != null) Destroy(blurMaterial); }
}