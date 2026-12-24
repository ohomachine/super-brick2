using UnityEngine;

/// <summary>持てる素材に付ける。Rigidbody と Collider が必要</summary>
[RequireComponent(typeof(Rigidbody))]
public class Grabbable : MonoBehaviour
{
    [Tooltip("ゴーストと照合する種類名（例: Pillar, Plank）")]
    public string blockType = "Block";

    [Header("掴めるときの白い枠線")]
    [SerializeField] private Color outlineColor = Color.white;
    [SerializeField] private float outlineWidth = 0.02f;
    [SerializeField] private float outlinePadding = 1.02f; // 少し大きくしてブロックとの重なりを避ける

    public Rigidbody Body { get; private set; }

    /// <summary>今ゴーストに設置されているならそのゴースト</summary>
    public GhostBlock SnappedGhost { get; set; }

    /// <summary>正しい位置に設置済みで、もう掴めない</summary>
    public bool Locked { get; set; }

    private LineRenderer outline;
    private static Material outlineMaterial;

    private void Awake()
    {
        Body = GetComponent<Rigidbody>();
    }

    public void SetHighlighted(bool on)
    {
        if (on && outline == null) CreateOutline();   // 初めて視線を向けられたときに作る
        if (outline != null) outline.enabled = on;
    }

    private void CreateOutline()
    {
        if (!TryGetLocalBox(out Vector3 center, out Vector3 size)) return;

        if (outlineMaterial == null)
            outlineMaterial = new Material(Shader.Find("Sprites/Default"));

        var go = new GameObject("Outline");
        go.transform.SetParent(transform, false);

        outline = go.AddComponent<LineRenderer>();
        outline.useWorldSpace = false;
        outline.sharedMaterial = outlineMaterial;
        outline.startColor = outline.endColor = outlineColor;
        outline.startWidth = outline.endWidth = outlineWidth;
        outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        outline.receiveShadows = false;

        // 直方体の12本の辺を一筆書きでなぞる（一部は重なる）
        Vector3 h = size * 0.5f * outlinePadding;
        Vector3 b0 = center + new Vector3(-h.x, -h.y, -h.z);
        Vector3 b1 = center + new Vector3(h.x, -h.y, -h.z);
        Vector3 b2 = center + new Vector3(h.x, -h.y, h.z);
        Vector3 b3 = center + new Vector3(-h.x, -h.y, h.z);
        Vector3 t0 = center + new Vector3(-h.x, h.y, -h.z);
        Vector3 t1 = center + new Vector3(h.x, h.y, -h.z);
        Vector3 t2 = center + new Vector3(h.x, h.y, h.z);
        Vector3 t3 = center + new Vector3(-h.x, h.y, h.z);

        Vector3[] path =
        {
            b0, b1, b2, b3, b0,
            t0, t1, t2, t3, t0,
            t1, b1, b2, t2, t3, b3
        };
        outline.positionCount = path.Length;
        outline.SetPositions(path);
        outline.enabled = false;
    }

    /// <summary>枠線の元になる箱（BoxCollider、なければ同じオブジェクトのMeshFilter）</summary>
    private bool TryGetLocalBox(out Vector3 center, out Vector3 size)
    {
        var box = GetComponent<BoxCollider>();
        if (box != null)
        {
            center = box.center;
            size = box.size;
            return true;
        }

        var mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            center = mf.sharedMesh.bounds.center;
            size = mf.sharedMesh.bounds.size;
            return true;
        }

        center = size = Vector3.zero;
        return false;
    }
}