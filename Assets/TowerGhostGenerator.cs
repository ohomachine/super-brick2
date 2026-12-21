using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 円形に積み上げる塔のゴーストを生成する。
/// ゴーストは「置ける場所（最下段、または真下にブロックが設置済みの場所）」だけ表示する。
/// 空のオブジェクトを塔の足元の中心（地面の高さ）に置いて付ける。
/// </summary>
public class TowerGhostGenerator : MonoBehaviour
{
    public enum TangentAxis
    {
        LocalZ, // ブロックのZ軸（長い辺）を円周方向に向ける
        LocalX  // ブロックのX軸を円周方向に向ける（Z軸が外向きになる）
    }

    [Header("ブロック")]
    [Tooltip("運ぶ本物のブロックのプレハブ（Grabbable と BoxCollider が必要）")]
    [SerializeField] private Grabbable blockPrefab;
    [SerializeField] private Material ghostMaterial;
    [SerializeField] private float snapDistance = 0.4f;
    [SerializeField] private TangentAxis tangentAxis = TangentAxis.LocalZ;

    [Header("積み方")]
    [SerializeField] private int layerCount = 20;
    [Tooltip("最下段の半径（ブロックの中心まで）")]
    [SerializeField] private float startRadius = 3f;
    [Tooltip("1段上がるごとに細くする量")]
    [SerializeField] private float radiusStep = 0.05f;
    [SerializeField] private float minRadius = 1f;
    [Tooltip("1段上がるごとにずらす角度（度）")]
    [SerializeField] private float twistPerLayer = 1f;
    [Tooltip("オンなら、1段おきにレンガ半分ずらす（レンガ積みの目地）")]
    [SerializeField] private bool halfBrickStagger = false;

    [Header("1段のブロック数")]
    [Tooltip("オンなら円周の長さからブロック数を自動で決める（内側で重ならない数）")]
    [SerializeField] private bool autoBlockCount = true;
    [SerializeField] private int blocksPerLayer = 24;

    [SerializeField] private bool generateOnStart = true;

    /// <summary>ゴースト全体の親</summary>
    public Transform GhostRoot { get; private set; }

    /// <summary>ブロック1個ぶんの「置き場所」のデータ（ゴースト本体は必要になってから作る）</summary>
    private class Slot
    {
        public int layer;
        public Vector3 pos;
        public Quaternion rot;
        public readonly List<Slot> supporters = new List<Slot>();  // 真下で支えになる置き場所
        public readonly List<Slot> dependents = new List<Slot>();  // 自分の上に乗る置き場所
        public GhostBlock ghost;
        public bool occupied;
    }

    private readonly List<Slot> slots = new List<Slot>();

    private void Start()
    {
        if (generateOnStart) Generate();
    }

    public void Generate()
    {
        if (!TryGetBlockSize(out Vector3 size))
        {
            Debug.LogError("TowerGhostGenerator: blockPrefab（BoxCollider付き）を設定してください");
            return;
        }

        if (GhostRoot != null) Destroy(GhostRoot.gameObject);
        GhostRoot = new GameObject("TowerGhosts").transform;
        GhostRoot.SetParent(transform, false);

        BuildSlots(size);

        // 最下段だけ最初から出す
        foreach (var s in slots)
            if (s.layer == 0) CreateGhost(s);

        Debug.Log($"TowerGhostGenerator: 置き場所 {slots.Count} 個（必要なブロック数の目安）、最初に出すゴースト {CountLayer0()} 個");
    }

    private int CountLayer0()
    {
        int c = 0;
        foreach (var s in slots) if (s.layer == 0) c++;
        return c;
    }

    // ---------- 置き場所データの作成 ----------

    private void BuildSlots(Vector3 size)
    {
        slots.Clear();

        var byLayer = new List<List<Slot>>();
        foreach (var (layer, pos, rot) in Layout(size))
        {
            while (byLayer.Count <= layer) byLayer.Add(new List<Slot>());
            var s = new Slot { layer = layer, pos = pos, rot = rot };
            byLayer[layer].Add(s);
            slots.Add(s);
        }

        // 真下の段のうち、水平方向で近いものを「支え」とする
        float along = tangentAxis == TangentAxis.LocalZ ? size.z : size.x;
        float maxDist = along * 0.8f;

        for (int i = 1; i < byLayer.Count; i++)
        {
            foreach (var upper in byLayer[i])
            {
                foreach (var lower in byLayer[i - 1])
                {
                    Vector3 d = upper.pos - lower.pos;
                    d.y = 0f;
                    if (d.magnitude <= maxDist)
                    {
                        upper.supporters.Add(lower);
                        lower.dependents.Add(upper);
                    }
                }
            }
        }
    }

    // ---------- ゴーストの出し入れ ----------

    private void CreateGhost(Slot s)
    {
        var obj = new GameObject("Ghost");
        obj.transform.SetParent(GhostRoot, false);
        obj.transform.localPosition = s.pos;
        obj.transform.localRotation = s.rot;
        obj.transform.localScale = blockPrefab.transform.localScale;

        CopyMeshes(blockPrefab.transform, obj.transform);

        // メッシュを作り終えてから GhostBlock を付ける
        var gb = obj.AddComponent<GhostBlock>();
        gb.Setup(blockPrefab.blockType, snapDistance);
        gb.Occupied += _ => OnSlotOccupied(s);
        gb.Vacated += _ => OnSlotVacated(s);
        s.ghost = gb;
    }

    private void OnSlotOccupied(Slot s)
    {
        s.occupied = true;
        foreach (var d in s.dependents) RefreshSlot(d);   // 上の段のゴーストを出す
    }

    private void OnSlotVacated(Slot s)
    {
        s.occupied = false;
        RefreshSlot(s); // 自分の支えが無ければゴーストを隠す

        foreach (var d in s.dependents)
        {
            // 上に設置済みで、支えを失ったブロックは落とす。それ以外はゴーストの出し入れだけ
            if (d.occupied && !HasOccupiedSupporter(d)) DropBlock(d);
            else RefreshSlot(d);
        }
    }

    private static bool HasOccupiedSupporter(Slot s)
    {
        return s.layer == 0 || s.supporters.Exists(p => p.occupied);
    }

    /// <summary>設置済みのブロックを固定から外して、重力で落とす</summary>
    private void DropBlock(Slot s)
    {
        Grabbable g = s.ghost.Occupant;
        if (g == null) return;

        g.SnappedGhost = null;

        Rigidbody rb = g.Body;
        rb.isKinematic = false;
        rb.useGravity = true;

        // ゴーストを空きに戻す（これでさらに上のブロックの支え判定も連鎖して行われる）
        s.ghost.Vacate();
    }

    /// <summary>この置き場所のゴーストを、出す／隠す／作る</summary>
    private void RefreshSlot(Slot s)
    {
        if (s.occupied) return; // 設置済みは触らない

        bool available = s.layer == 0 || s.supporters.Exists(p => p.occupied);

        if (available)
        {
            if (s.ghost == null) CreateGhost(s);
            else s.ghost.gameObject.SetActive(true);
        }
        else if (s.ghost != null)
        {
            s.ghost.gameObject.SetActive(false);
        }
    }

    // ---------- 配置の計算 ----------

    /// <summary>各ブロックの段・位置・向き（このオブジェクトからの相対）を計算する</summary>
    private IEnumerable<(int layer, Vector3 pos, Quaternion rot)> Layout(Vector3 size)
    {
        // 円周方向の長さ(along)と、壁の厚み(across)
        float along = tangentAxis == TangentAxis.LocalZ ? size.z : size.x;
        float across = tangentAxis == TangentAxis.LocalZ ? size.x : size.z;

        for (int i = 0; i < layerCount; i++)
        {
            float radius = Mathf.Max(minRadius, startRadius - radiusStep * i);
            float y = size.y * (i + 0.5f);

            // 内側の面で隣のブロックと重ならない最大の数（外側にはすき間ができる）
            float innerRadius = Mathf.Max(0.01f, radius - across * 0.5f);
            int n = autoBlockCount
                ? Mathf.Max(3, Mathf.FloorToInt(2f * Mathf.PI * innerRadius / along))
                : Mathf.Max(3, blocksPerLayer);

            float twist = twistPerLayer * i;
            if (halfBrickStagger && i % 2 == 1) twist += 180f / n;

            for (int k = 0; k < n; k++)
            {
                float rad = (twist + 360f * k / n) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                Quaternion rot = tangentAxis == TangentAxis.LocalZ
                    ? Quaternion.LookRotation(tangent, Vector3.up)  // Z=円周方向, X=外向き
                    : Quaternion.LookRotation(radial, Vector3.up);  // Z=外向き, X=円周方向

                yield return (i, radial * radius + Vector3.up * y, rot);
            }
        }
    }

    private bool TryGetBlockSize(out Vector3 size)
    {
        size = Vector3.zero;
        if (blockPrefab == null) return false;
        var box = blockPrefab.GetComponent<BoxCollider>();
        if (box == null) return false;
        size = Vector3.Scale(box.size, blockPrefab.transform.localScale);
        return true;
    }

    /// <summary>プレハブ配下の見た目（MeshFilter）をゴースト側に複製する</summary>
    private void CopyMeshes(Transform src, Transform dst)
    {
        foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            var child = new GameObject(mf.name);
            child.transform.SetParent(dst, false);
            child.transform.localPosition = src.InverseTransformPoint(mf.transform.position);
            child.transform.localRotation = Quaternion.Inverse(src.rotation) * mf.transform.rotation;
            child.transform.localScale = DivideSafe(mf.transform.lossyScale, src.lossyScale);

            child.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = child.AddComponent<MeshRenderer>();

            var mats = new Material[mf.sharedMesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = ghostMaterial;
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static Vector3 DivideSafe(Vector3 a, Vector3 b)
    {
        return new Vector3(
            b.x != 0f ? a.x / b.x : 1f,
            b.y != 0f ? a.y / b.y : 1f,
            b.z != 0f ? a.z / b.z : 1f);
    }

    /// <summary>オブジェクトを選択している間、再生前でも全体の配置をワイヤーで確認できる</summary>
    private void OnDrawGizmosSelected()
    {
        if (!TryGetBlockSize(out Vector3 size)) return;

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        foreach (var (layer, pos, rot) in Layout(size))
        {
            Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.TRS(pos, rot, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}