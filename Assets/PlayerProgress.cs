using System;
using UnityEngine;

/// <summary>ポイントの管理。プレイヤーに付ける</summary>
public class PlayerProgress : MonoBehaviour
{
    [SerializeField] private int startPoints = 0;
    [Tooltip("ゴーストの正しい位置にブロックを1個置くともらえるポイント")]
    [SerializeField] private int pointsPerBlock = 1;

    public int Points { get; private set; }

    /// <summary>今持っている数（BlockGrabber が更新する。表示用）</summary>
    public int CarriedCount { get; set; }

    public event Action Changed;

    private PlayerStats stats;
    private GUIStyle style;

    private void Awake()
    {
        Points = startPoints;
        stats = GetComponent<PlayerStats>();
    }

    public void AddBlockPoints()
    {
        Points += pointsPerBlock;
        Changed?.Invoke();
    }

    public bool TrySpend(int cost)
    {
        if (Points < cost) return false;
        Points -= cost;
        Changed?.Invoke();
        return true;
    }

    public void Refund(int amount)
    {
        Points += amount;
        Changed?.Invoke();
    }

    // 仮のHUD（スキルツリーを開いている間は隠す）
    private void OnGUI()
    {
        if (SkillTreeUI.IsOpen) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            style.normal.textColor = Color.white;
        }

        int capacity = stats != null ? stats.CarryCapacity : 1;
        GUI.Box(new Rect(10, 10, 340, 92), GUIContent.none);
        GUI.Label(new Rect(20, 14, 320, 28), $"ポイント: {Points}", style);
        GUI.Label(new Rect(20, 40, 320, 28), $"持っている数: {CarriedCount} / {capacity}", style);
        GUI.Label(new Rect(20, 66, 320, 28), "[Tab] スキルツリー", style);
    }
}