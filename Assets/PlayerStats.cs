using System.Collections.Generic;
using UnityEngine;

/// <summary>強化の効果のキー名。独自のキーを足してもよい</summary>
public static class StatKeys
{
    public const string Capacity = "carry.capacity";   // 持てる数（加算）
    public const string Reach = "reach";            // 手の届く距離（加算、m）
    public const string BulkPlace = "unlock.bulkplace"; // 横方向の一括設置（0より大きければ解放）
    public const string Bucket = "unlock.bucket";
    public const string Cart = "unlock.cart";
    public const string Truck = "unlock.truck";
}

/// <summary>強化で変わる能力値。プレイヤーに付ける</summary>
public class PlayerStats : MonoBehaviour
{
    [SerializeField] private int baseCapacity = 1;
    [SerializeField] private float baseReach = 4f;

    private readonly Dictionary<string, float> bonuses = new Dictionary<string, float>();

    public int CarryCapacity => baseCapacity + Mathf.RoundToInt(Get(StatKeys.Capacity));
    public float ReachDistance => baseReach + Get(StatKeys.Reach);

    public float Get(string key) => bonuses.TryGetValue(key, out var v) ? v : 0f;
    public bool Has(string key) => Get(key) > 0f;
    public void Add(string key, float amount) => bonuses[key] = Get(key) + amount;
    public void ClearBonuses() => bonuses.Clear();
}