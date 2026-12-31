using UnityEngine;

[CreateAssetMenu(menuName = "Skill/Effect/Stat", fileName = "StatEffect")]
public class StatEffect : SkillEffect
{
    [Tooltip("—á: carry.capacity / reach / unlock.bulkplace / unlock.bucket / unlock.cart / unlock.truck")]
    public string key = StatKeys.Capacity;

    [Tooltip("1ƒŒƒxƒ‹‚ ‚½‚è‚Ì‰ÁŽZ—Ê")]
    public float amountPerLevel = 1f;

    public override void Apply(PlayerStats stats, int level)
    {
        stats.Add(key, amountPerLevel * level);
    }
}