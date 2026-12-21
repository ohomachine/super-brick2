using UnityEngine;

/// <summary>点線の直方体の枠を作る</summary>
public static class DashedBox
{
    // 直方体の12本の辺を、同じ辺を二重に描かない4本の折れ線でなぞる
    // （頂点番号は Create 内の c の並び。0〜3が下の面、4〜7が上の面）
    private static readonly int[][] Trails =
    {
        new[] { 0, 1, 2, 6 },
        new[] { 2, 3, 7, 4 },
        new[] { 3, 0, 4, 5 },
        new[] { 1, 5, 6, 7 },
    };

    /// <summary>点線用のマテリアル。dashLength は線1本の長さ（すき間も同じ長さ）</summary>
    public static Material CreateMaterial(float dashLength)
    {
        // Tile モードでは、テクスチャは1m進むごとに1回繰り返される。
        // Sprites/Default はタイリング設定を無視するので、1mぶんの点線の模様をテクスチャに直接描く。
        int periods = Mathf.Clamp(Mathf.RoundToInt(1f / (dashLength * 2f)), 1, 1000);
        const int pixelsPerHalf = 2;
        int width = periods * pixelsPerHalf * 2;

        var pixels = new Color32[width];
        for (int x = 0; x < width; x++)
        {
            bool on = (x / pixelsPerHalf) % 2 == 0;   // 線とすき間を交互に
            pixels[x] = new Color32(255, 255, 255, on ? (byte)255 : (byte)0);
        }

        var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        var mat = new Material(Shader.Find("Sprites/Default"));
        mat.mainTexture = tex;
        return mat;
    }

    /// <summary>parent の子として、中心が原点・大きさ size の点線の箱を作る</summary>
    public static void Create(Transform parent, Vector3 size, Material material, float lineWidth)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c =
        {
            new Vector3(-h.x, -h.y, -h.z), // 0
            new Vector3( h.x, -h.y, -h.z), // 1
            new Vector3( h.x, -h.y,  h.z), // 2
            new Vector3(-h.x, -h.y,  h.z), // 3
            new Vector3(-h.x,  h.y, -h.z), // 4
            new Vector3( h.x,  h.y, -h.z), // 5
            new Vector3( h.x,  h.y,  h.z), // 6
            new Vector3(-h.x,  h.y,  h.z), // 7
        };

        foreach (var trail in Trails)
        {
            var go = new GameObject("DashedEdge");
            go.transform.SetParent(parent, false);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.textureMode = LineTextureMode.Tile;
            lr.sharedMaterial = material;
            lr.startWidth = lr.endWidth = lineWidth;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            lr.positionCount = trail.Length;
            for (int i = 0; i < trail.Length; i++) lr.SetPosition(i, c[trail[i]]);
        }
    }
}