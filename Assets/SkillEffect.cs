using UnityEngine;

/// <summary>強化の効果。これを継承したスクリプトを作れば、独自の効果を足せる</summary>
public abstract class SkillEffect : ScriptableObject
{
    /// <param name="level">そのスキルの現在のレベル（1以上）</param>
    public abstract void Apply(PlayerStats stats, int level);
}