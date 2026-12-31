using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>スキルの取得・取り消し・効果の反映。プレイヤーに付ける</summary>
[RequireComponent(typeof(PlayerProgress), typeof(PlayerStats))]
public class SkillTreeManager : MonoBehaviour
{
    private PlayerProgress progress;
    private PlayerStats stats;
    private readonly List<SkillData> skills = new List<SkillData>();
    private readonly Dictionary<SkillData, int> levels = new Dictionary<SkillData, int>();

    public event Action Changed;

    private void Awake()
    {
        progress = GetComponent<PlayerProgress>();
        stats = GetComponent<PlayerStats>();
        progress.Changed += () => Changed?.Invoke();
    }

    /// <summary>画面に置かれたスキルを登録する（UI側が呼ぶ）</summary>
    public void Register(SkillData s)
    {
        if (s == null || levels.ContainsKey(s)) return;
        levels[s] = 0;
        skills.Add(s);
    }

    public int GetLevel(SkillData s) => levels.TryGetValue(s, out var l) ? l : 0;

    public bool PrerequisitesMet(SkillData s)
    {
        if (s.prerequisites == null) return true;
        foreach (var p in s.prerequisites)
            if (p != null && GetLevel(p) < s.prerequisiteLevel) return false;
        return true;
    }

    public NodeState GetState(SkillData s)
    {
        int lv = GetLevel(s);
        if (lv >= s.MaxLevel) return NodeState.Maxed;
        if (!PrerequisitesMet(s)) return NodeState.Locked;
        if (lv > 0) return NodeState.Owned;
        return progress.Points >= s.costs[lv] ? NodeState.Available : NodeState.Unaffordable;
    }

    /// <summary>縦に並んだ index 番目（0始まり）のノードの状態</summary>
    public NodeState GetNodeState(SkillData s, int index)
    {
        int lv = GetLevel(s);
        if (index < lv) return lv >= s.MaxLevel ? NodeState.Maxed : NodeState.Owned;
        if (index > lv || !PrerequisitesMet(s)) return NodeState.Locked;
        return progress.Points >= s.costs[index] ? NodeState.Available : NodeState.Unaffordable;
    }

    public bool TryBuy(SkillData s, out string reason)
    {
        reason = "";
        int lv = GetLevel(s);
        if (lv >= s.MaxLevel) { reason = "最大レベルです"; return false; }
        if (!PrerequisitesMet(s)) { reason = "前提のスキルが足りません"; return false; }

        int cost = s.costs[lv];
        if (!progress.TrySpend(cost)) { reason = $"ポイントが足りません（必要 {cost}）"; return false; }

        levels[s] = lv + 1;
        Recalculate();
        Changed?.Invoke();
        return true;
    }

    /// <summary>1レベル取り消して、そのレベルのコストを返す</summary>
    public bool TryRefund(SkillData s, out string reason)
    {
        reason = "";
        int lv = GetLevel(s);
        if (lv <= 0) { reason = "まだ取得していません"; return false; }

        // 取り消したことで前提を満たさなくなる、取得済みのスキルがないか確かめる
        levels[s] = lv - 1;
        foreach (var other in skills)
        {
            if (GetLevel(other) > 0 && !PrerequisitesMet(other))
            {
                levels[s] = lv;
                reason = $"「{other.displayName}」の前提になっています";
                return false;
            }
        }

        progress.Refund(s.costs[lv - 1]);
        Recalculate();
        Changed?.Invoke();
        return true;
    }

    public void ResetAll()
    {
        int refund = 0;
        foreach (var s in skills)
        {
            for (int i = 0; i < GetLevel(s); i++) refund += s.costs[i];
            levels[s] = 0;
        }
        progress.Refund(refund);
        Recalculate();
        Changed?.Invoke();
    }

    /// <summary>取得済みのスキルの効果を、最初から全部かけ直す</summary>
    private void Recalculate()
    {
        stats.ClearBonuses();
        foreach (var s in skills)
        {
            int lv = GetLevel(s);
            if (lv <= 0 || s.effects == null) continue;
            foreach (var e in s.effects)
                if (e != null) e.Apply(stats, lv);
        }
    }
}