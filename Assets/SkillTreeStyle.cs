using System;
using UnityEngine;

public enum NodeState { Locked, Unaffordable, Available, Owned, Maxed }

[CreateAssetMenu(menuName = "Skill/Tree Style", fileName = "SkillTreeStyle")]
public class SkillTreeStyle : ScriptableObject
{
    [Serializable]
    public class StateStyle
    {
        public Color color = Color.white;
        [Tooltip("空ならUIの標準マテリアル")] public Material material;
        [Tooltip("空ならノードに設定したスプライトのまま")] public Sprite sprite;
    }

    [Header("ノードの状態ごとの見た目")]
    public StateStyle locked = new StateStyle { color = new Color(0.30f, 0.30f, 0.30f, 1f) };
    public StateStyle unaffordable = new StateStyle { color = new Color(0.60f, 0.50f, 0.30f, 1f) };
    public StateStyle available = new StateStyle { color = new Color(0.40f, 0.80f, 1.00f, 1f) };
    public StateStyle owned = new StateStyle { color = new Color(0.50f, 0.90f, 0.50f, 1f) };
    public StateStyle maxed = new StateStyle { color = new Color(1.00f, 0.85f, 0.30f, 1f) };

    [Header("つなぐ線")]
    public Color lineColor = new Color(1f, 1f, 1f, 0.25f);
    public Color lineActiveColor = new Color(1f, 1f, 1f, 0.9f);
    public Material lineMaterial;
    public float lineWidth = 4f;

    public StateStyle Get(NodeState s)
    {
        switch (s)
        {
            case NodeState.Locked: return locked;
            case NodeState.Unaffordable: return unaffordable;
            case NodeState.Available: return available;
            case NodeState.Owned: return owned;
            default: return maxed;
        }
    }
}