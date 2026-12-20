using UnityEngine;

/// <summary>
/// 完成品の家（Grabbable のパーツを組んだもの）のルートに付ける。
/// 起動時に各パーツからゴーストを自動生成し、完成品は非表示にする。
/// </summary>
public class HouseBlueprint : MonoBehaviour
{
    [Header("ゴースト設定")]
    [SerializeField] private Material ghostMaterial;      // 半透明マテリアル
    [SerializeField] private float snapDistance = 0.6f;

    [Header("配置")]
    [Tooltip("指定するとゴースト家をこの位置・向きに置く。未指定なら完成品と同じ場所")]
    [SerializeField] private Transform placeAt;
    [SerializeField] private bool hideOriginal = true;

    /// <summary>生成したゴースト全体の親（動かしたいときはこれを動かす）</summary>
    public Transform GhostRoot { get; private set; }

    private void Start()
    {
        BuildGhosts();
        if (hideOriginal) gameObject.SetActive(false);
    }

    private void BuildGhosts()
    {
        Transform basePose = placeAt != null ? placeAt : transform;
        var rootObj = new GameObject(name + "_Ghosts");
        GhostRoot = rootObj.transform;
        GhostRoot.SetPositionAndRotation(basePose.position, basePose.rotation);

        foreach (var part in GetComponentsInChildren<Grabbable>(true))
        {
            // 完成品のルートからの相対姿勢をゴーストに写す
            Vector3 localPos = transform.InverseTransformPoint(part.transform.position);
            Quaternion localRot = Quaternion.Inverse(transform.rotation) * part.transform.rotation;

            var ghost = new GameObject("Ghost_" + part.name);
            ghost.transform.SetParent(GhostRoot, false);
            ghost.transform.localPosition = localPos;
            ghost.transform.localRotation = localRot;
            ghost.transform.localScale = part.transform.lossyScale;

            CopyMeshes(part.transform, ghost.transform);

            // メッシュを作り終えてから GhostBlock を付ける（Awake でRendererを集めるため）
            var gb = ghost.AddComponent<GhostBlock>();
            gb.Setup(part.blockType, snapDistance);
        }
    }

    /// <summary>パーツ配下の見た目（MeshFilter）をゴースト側に複製する</summary>
    private void CopyMeshes(Transform part, Transform ghost)
    {
        foreach (var mf in part.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            var child = new GameObject(mf.name);
            child.transform.SetParent(ghost, false);
            child.transform.localPosition = part.InverseTransformPoint(mf.transform.position);
            child.transform.localRotation = Quaternion.Inverse(part.rotation) * mf.transform.rotation;
            child.transform.localScale = DivideSafe(mf.transform.lossyScale, part.lossyScale);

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
}