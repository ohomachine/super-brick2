using UnityEngine;

[CreateAssetMenu(menuName = "Skill/Skill Data", fileName = "NewSkill")]
public class SkillData : ScriptableObject
{
    public string displayName = "新しいスキル";
    [TextArea] public string description;
    public Sprite icon;

    [Tooltip("レベルごとの必要ポイント。要素0=1レベル目。配列の長さが最大レベル")]
    public int[] costs = { 5 };

    [Header("前提")]
    public SkillData[] prerequisites;
    [Tooltip("前提のスキルが、このレベル以上になっている必要がある")]
    public int prerequisiteLevel = 1;

    [Header("効果")]
    [Tooltip("取得すると適用される効果。自作のSkillEffectも入れられる")]
    public SkillEffect[] effects;

    public int MaxLevel => costs != null ? costs.Length : 0;
}