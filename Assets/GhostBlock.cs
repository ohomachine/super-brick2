using System.Collections.Generic;
using UnityEngine;

/// <summary>正しい設置位置を示すゴースト。Collider は付けないこと（掴む判定の邪魔になる）</summary>
public class GhostBlock : MonoBehaviour
{
    public static readonly List<GhostBlock> All = new List<GhostBlock>();

    [SerializeField] private string acceptedType = "Block";
    [SerializeField] private float snapDistance = 0.6f;
    [SerializeField] private float supportTolerance = 0.05f;

    [Header("色")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color highlightColor = new Color(0.4f, 1f, 0.4f, 1f);

    public Grabbable Occupant { get; private set; }

    /// <summary>コードから生成したゴーストの設定用</summary>
    public void Setup(string type, float distance)
    {
        acceptedType = type;
        snapDistance = distance;
    }

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        SetHighlight(false);
    }

    private void OnEnable() { All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    /// <summary>種類・空き・距離の条件を満たすか</summary>
    public bool CanAccept(Grabbable g)
    {
        if (Occupant != null) return false;
        return (g.transform.position - transform.position).sqrMagnitude <= snapDistance * snapDistance;
    }

    /// <summary>このゴーストが並んでいる輪の中心（TowerGhostGenerator が設定する）</summary>
    public Transform RingCenter { get; set; }

    /// <summary>輪の中での位置（TowerGhostGenerator が設定する）</summary>
    public int Layer { get; set; }          // 何段目か
    public int IndexInLayer { get; set; }   // その段の何番目か（輪に沿って隣が+1、-1）
    public int CountInLayer { get; set; }   // その段のゴーストの総数

    /// <summary>まだブロックが置かれていないか</summary>
    public bool IsFree => Occupant == null;

    /// <summary>ゴーストの位置の真下に地面や他のブロックがあるか（宙に浮く設置を防ぐ）</summary>
    public bool HasSupport(Grabbable g)
    {
        var box = g.GetComponent<BoxCollider>();
        if (box == null) return true; // BoxCollider以外は判定しない

        Vector3 half = Vector3.Scale(box.size, g.transform.lossyScale) * 0.5f;
        Vector3 halfThin = new Vector3(half.x * 0.9f, 0.01f, half.z * 0.9f);

        var hits = Physics.BoxCastAll(transform.position, halfThin, Vector3.down, transform.rotation,
            half.y + supportTolerance, ~0, QueryTriggerInteraction.Ignore);

        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<Grabbable>() == g) continue; // 自分自身は除外
            return true;
        }
        return false;
    }

    /// <summary>ブロックが設置された／持ち上げられたときに呼ばれる</summary>
    public event System.Action<GhostBlock> Occupied;
    public event System.Action<GhostBlock> Vacated;

    public void Occupy(Grabbable g)
    {
        Occupant = g;
        SetVisible(false);
        Occupied?.Invoke(this);
    }

    public void Vacate()
    {
        Occupant = null;
        SetVisible(true);
        Vacated?.Invoke(this);
    }

    public void SetHighlight(bool on)
    {
        Color c = on ? highlightColor : normalColor;
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);

        foreach (var r in renderers)
        {
            if (r is LineRenderer lr) { lr.startColor = c; lr.endColor = c; }
            else r.SetPropertyBlock(block);
        }
    }

    private void SetVisible(bool visible)
    {
        foreach (var r in renderers) r.enabled = visible;
    }
}