using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Helper to modify URP Volume overrides at runtime.
/// Add to the scene's Global Volume GameObject.
/// </summary>
public class PostProcessController : MonoBehaviour
{
    [SerializeField] private Volume volume;

    private Bloom            bloom;
    private Vignette         vignette;
    private ColorAdjustments colorAdj;
    private DepthOfField     dof;

    void Awake()
    {
        if (volume == null) volume = GetComponent<Volume>();

        volume.profile.TryGet(out bloom);
        volume.profile.TryGet(out vignette);
        volume.profile.TryGet(out colorAdj);
        volume.profile.TryGet(out dof);
    }

    // ─── Bloom ─────────────────────────────────────────────────────────────
    public void SetBloomIntensity(float intensity)
    {
        if (bloom != null) bloom.intensity.value = intensity;
    }

    // ─── Exposure Flash ────────────────────────────────────────────────────
    public void SetExposure(float ev)
    {
        if (colorAdj != null) colorAdj.postExposure.value = ev;
    }

    // ─── Vignette ──────────────────────────────────────────────────────────
    public void SetVignetteIntensity(float intensity)
    {
        if (vignette != null) vignette.intensity.value = intensity;
    }
}
