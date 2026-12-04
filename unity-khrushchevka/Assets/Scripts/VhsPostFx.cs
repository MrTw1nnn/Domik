using UnityEngine;
using UnityEngine.Rendering;

// PS1/VHS look: the frame is rendered into a tiny buffer, upscaled with point
// filtering and processed by the Khr/VhsPS1 shader (dither, scanlines, tape
// noise, chroma shift, vignette).
//
// Uses a CommandBuffer instead of OnRenderImage so it also runs for manual
// Camera.Render() calls (editor previews, batch captures).
[RequireComponent(typeof(Camera))]
public class VhsPostFx : MonoBehaviour
{
    public Shader shader;
    public int width = 384;
    public int height = 216;

    public static int Calls;

    Camera cam;
    CommandBuffer cb;
    RenderTexture low;
    Material mat;

    void OnEnable()
    {
        Rebuild();
    }

    void OnDisable()
    {
        Teardown();
    }

    // Safe to call again after assigning the shader from an editor script.
    public void Rebuild()
    {
        Teardown();

        cam = GetComponent<Camera>();
        if (shader == null) shader = Shader.Find("Khr/VhsPS1");
        if (cam == null || shader == null || !shader.isSupported)
        {
            Debug.LogWarning("VhsPostFx: no camera/shader or shader unsupported");
            return;
        }

        cam.allowHDR  = false;
        cam.allowMSAA = false;

        mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mat.SetVector("_LowRes", new Vector4(width, height, 1f / width, 1f / height));

        low = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
        {
            filterMode = FilterMode.Point,
            name = "VhsLowRes",
            useMipMap = false,
            autoGenerateMips = false
        };
        low.Create();

        cb = new CommandBuffer { name = "PS1-VHS" };
        cb.Blit(BuiltinRenderTextureType.CurrentActive, low);
        cb.Blit(low, BuiltinRenderTextureType.CameraTarget, mat);
        cam.AddCommandBuffer(CameraEvent.BeforeImageEffects, cb);
        Calls++;
    }

    void Teardown()
    {
        if (cam != null && cb != null)
            cam.RemoveCommandBuffer(CameraEvent.AfterImageEffects, cb);
        cb = null;

        if (low != null)
        {
            low.Release();
            Cleanup(low);
            low = null;
        }
        if (mat != null)
        {
            Cleanup(mat);
            mat = null;
        }
    }

    static void Cleanup(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    void OnValidate()
    {
        if (mat != null)
            mat.SetVector("_LowRes", new Vector4(width, height, 1f / width, 1f / height));
    }
}
