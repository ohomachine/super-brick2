using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 円形に積み上げる塔のゴーストを生成する。
/// 空のオブジェクトを塔の足元の中心（地面の高さ）に置いて付ける。
/// </summary>
public class TowerGhostGenerator : MonoBehaviour
{
    public enum TangentAxis
    {
        LocalZ, // ブロックのZ軸（長い辺0.775）を円周方向に向ける（壁が薄く、レンガ積みらしい並び）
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

    /// <summary>生成したゴースト全体の親</summary>
    public Transform GhostRoot { get; private set; }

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

        int count = 0;
        foreach (var (pos, rot) in Layout(size))
        {
            var ghost = new GameObject("Ghost");
            ghost.transform.SetParent(GhostRoot, false);
            ghost.transform.localPosition = pos;
            ghost.transform.localRotation = rot;
            ghost.transform.localScale = blockPrefab.transform.localScale;

            CopyMeshes(blockPrefab.transform, ghost.transform);

            // メッシュを作り終えてから GhostBlock を付ける
            ghost.AddComponent<GhostBlock>().Setup(blockPrefab.blockType, snapDistance);
            count++;
        }

        Debug.Log($"TowerGhostGenerator: ゴーストを {count} 個生成しました（必要なブロック数の目安）");
    }

    /// <summary>各ブロックの位置と向き（このオブジェクトからの相対）を段ごとに計算する</summary>
    private IEnumerable<(Vector3 pos, Quaternion rot)> Layout(Vector3 size)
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

                yield return (radial * radius + Vector3.up * y, rot);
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

    /// <summary>オブジェクトを選択している間、再生前でも配置をワイヤーで確認できる</summary>
    private void OnDrawGizmosSelected()
    {
        if (!TryGetBlockSize(out Vector3 size)) return;

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        foreach (var (pos, rot) in Layout(size))
        {
            Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.TRS(pos, rot, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}