// SPDX-License-Identifier: GPL-3.0-only
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.HighDefinition;

namespace AlanTeam.Watch;

// A feathered band around the projected subject. Reuse the game feed and the
// existing canvas so the HUD, other cameras and the central player stay sharp.
internal sealed class ForegroundVeil : RawImage
{
    private RenderTexture soft, detail;
    private Camera inset;
    private RawImage reveal;
    private Texture source;
    private Vector2 center, radius;
    private float strength;
    private bool blur;
    private int preparedFrame = -1;
    internal bool PreparedThisFrame => preparedFrame == Time.frameCount;
    internal bool IsDetail(Camera camera) => camera && camera == inset;

    private void CreateInset(Camera lens, int detailW, int detailH)
    {
        var root = new GameObject("Spectator local view");
        root.SetActive(false);
        inset = root.AddComponent<Camera>();
        inset.enabled = false;
        var cameraData = root.AddComponent<HDAdditionalCameraData>();
        var hd = lens.GetComponent<HDAdditionalCameraData>();
        if (hd) hd.CopyTo(cameraData);
        ModCompat.MarkCullFactorySkipCulling(inset);
        root.SetActive(true);
        detail = CreateDetailTexture(detailW, detailH);
        var layer = new GameObject("Spectator reveal", typeof(RectTransform));
        layer.transform.SetParent(rectTransform, false);
        reveal = layer.AddComponent<RevealImage>();
        reveal.raycastTarget = false;
        reveal.texture = detail;
    }

    private static RenderTexture CreateDetailTexture(int width, int height) =>
        new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = "Spectator detail", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };

    private void HideInset()
    {
        if (inset && inset.enabled) inset.enabled = false;
        if (reveal) reveal.canvasRenderer.SetAlpha(0);
    }

    protected override void OnDisable()
    {
        HideInset();
        base.OnDisable();
    }

    internal static ForegroundVeil Create(RawImage screen)
    {
        var go = new GameObject("Spectator foreground", typeof(RectTransform));
        go.transform.SetParent(screen.rectTransform, false);
        var image = go.AddComponent<ForegroundVeil>();
        image.raycastTarget = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
        image.transform.SetAsFirstSibling();
        return image;
    }

    internal void Hide()
    {
        if (strength <= 0) return;
        HideInset();
        strength = 0;
        canvasRenderer.SetAlpha(0f);
    }

    internal void Prepare(RawImage screen, Camera lens, Vector3 focus, Vector3 feet, float amount, bool soften, bool showDetail, float obstruction, float bodyScale = 1f)
    {
        source = screen.texture;
        var projected = lens.WorldToViewportPoint(focus);
        if (!source || projected.z < 0.8f || !gameObject.activeInHierarchy) return;
        blur = soften;
        int width = Mathf.Max(32, source.width / 6);
        int height = Mathf.Max(18, source.height / 6);
        if (blur && (!soft || soft.width != width || soft.height != height))
        {
            ReleaseBuffer();
            soft = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Spectator soft foreground",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture = soft;
        }
        uvRect = screen.uvRect;
        // Frame the ground contact as well as the torso. Use the actual projection
        // so a high station or a crouch cannot move the boots into the blurred rim.
        var ground = lens.WorldToViewportPoint(feet);
        float unit = .5f / (Mathf.Tan(.5f * lens.fieldOfView * Mathf.Deg2Rad) * projected.z);
        float drop = ground.z > 0 ? Mathf.Clamp(projected.y - ground.y, 0, 1.6f * unit) : unit;
        center = new Vector2(projected.x, projected.y - .30f * drop);
        float vertical = Mathf.Max(2.75f * unit, (.70f * drop + .48f * unit) / .50f);
        radius = new Vector2(Mathf.Clamp(3.6f * unit / lens.aspect, .28f, .85f),
                             Mathf.Clamp(vertical, .33f, .95f));
        strength = amount;
        enabled = true;
        canvasRenderer.SetAlpha(1f);
        SetVerticesDirty();

        preparedFrame = Time.frameCount;
        if (!showDetail) { HideInset(); return; }
        var (detailW, detailH) = Shots.DetailTextureSize(source.width, source.height);
        if (!inset) CreateInset(lens, detailW, detailH);
        else if (!detail || detail.width != detailW || detail.height != detailH)
        {
            if (inset) inset.targetTexture = null;
            if (detail) { detail.Release(); Destroy(detail); }
            detail = CreateDetailTexture(detailW, detailH);
            if (reveal) reveal.texture = detail;
        }
        // Crop the original frustum, keeping the same optical center. Only this
        // off-screen view clips to the subject. The main feed retains its walls.
        Vector2 halfSize = radius;
        inset.CopyFrom(lens);
        inset.transform.SetPositionAndRotation(lens.transform.position, lens.transform.rotation);
        inset.rect = new Rect(0,0,1,1);
        inset.depth = lens.depth - 1;
        inset.targetTexture = detail;
        inset.useOcclusionCulling = false;
        // Keep the floor between the occluder and the player where possible.
        // Avoid exposing the void under the floor by clipping at the wall first.
        float thicknessScale = Mathf.Clamp(bodyScale, 0.45f, 1.65f);
        float safeDepth = Mathf.Min(projected.z - .42f * thicknessScale, ground.z - .52f * thicknessScale);
        float wall = obstruction > lens.nearClipPlane + .04f ? obstruction + .42f * thicknessScale : safeDepth;
        inset.nearClipPlane = Mathf.Max(.04f, Mathf.Min(wall, safeDepth));
        float top = inset.nearClipPlane * Mathf.Tan(lens.fieldOfView * Mathf.Deg2Rad * .5f);
        float right = top * lens.aspect;
        inset.projectionMatrix = Matrix4x4.Frustum(
            (2*(center.x-halfSize.x)-1)*right,(2*(center.x+halfSize.x)-1)*right,
            (2*(center.y-halfSize.y)-1)*top,(2*(center.y+halfSize.y)-1)*top,
            inset.nearClipPlane, lens.farClipPlane);
        if (!inset.enabled) inset.enabled = true;
        var rt = reveal.rectTransform;
        rt.anchorMin = center - halfSize;
        rt.anchorMax = center + halfSize;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        reveal.canvasRenderer.SetAlpha(amount);
    }

    internal void Refresh()
    {
        if (!blur || strength <= 0f || !enabled || !source || !soft) return;
        var previous = RenderTexture.active;
        var half = RenderTexture.GetTemporary(soft.width * 2, soft.height * 2);
        try
        {
            half.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, half);
            Graphics.Blit(half, soft);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(half);
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!blur || radius.x <= 0f || radius.y <= 0f) return;
        var rect = rectTransform.rect;
        const int steps = 24;
        for (int y = 0; y <= steps; y++)
        for (int x = 0; x <= steps; x++)
        {
            // Sample around the moving subject so distant small masks do not
            // snap across a fixed full-screen grid.
            var point = center + Vector2.Scale(radius, new Vector2(
                (2f*x/steps-1)*1.84f, (2f*y/steps-1)*1.84f));
            point.x = Mathf.Clamp01(point.x);
            point.y = Mathf.Clamp01(point.y);
            var offset = point - center;
            float distance = new Vector2(offset.x / radius.x, offset.y / radius.y).magnitude;
            float alpha = Mathf.SmoothStep(0, 1, (distance - .62f) / .34f)
                * Mathf.SmoothStep(1, 0, (distance - .98f) / .85f);
            mesh.AddVert(Rect.NormalizedToPoint(rect, point), new Color(1, 1, 1, strength * alpha * 0.86f),
                Rect.NormalizedToPoint(uvRect, point));
            if (x == 0 || y == 0) continue;
            int i = mesh.currentVertCount - 1;
            mesh.AddTriangle(i - steps - 2, i - 1, i);
            mesh.AddTriangle(i - steps - 2, i, i - steps - 1);
        }
    }

    private void ReleaseBuffer()
    {
        if (!soft) return;
        soft.Release();
        Destroy(soft);
        soft = null;
    }

    protected override void OnDestroy()
    {
        HideInset();
        if (inset) { inset.targetTexture = null; Destroy(inset.gameObject); }
        if (detail) { detail.Release(); Destroy(detail); }
        ReleaseBuffer();
        base.OnDestroy();
    }
}

// Local radial mesh provides a soft boundary without a shader asset bundle.
internal sealed class RevealImage : RawImage
{
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        const int n = 24;
        var rect = rectTransform.rect;
        for (int row = 0; row <= n; ++row)
        for (int col = 0; col <= n; ++col)
        {
            Vector2 uv = new Vector2((float)col/n, (float)row/n);
            float r = (uv * 2 - Vector2.one).magnitude;
            float alpha = 1 - Mathf.SmoothStep(0,1,(r - .50f) / .50f);
            vh.AddVert(Rect.NormalizedToPoint(rect,uv),new Color(1,1,1,alpha),uv);
            if (row == 0 || col == 0) continue;
            int i = vh.currentVertCount - 1;
            vh.AddTriangle(i-n-2,i-1,i);
            vh.AddTriangle(i-n-2,i,i-n-1);
        }
    }
}
