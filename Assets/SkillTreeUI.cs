using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>スキルツリー画面。Canvas（常に有効なオブジェクト）に付ける</summary>
public class SkillTreeUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Header("参照")]
    [SerializeField] private SkillTreeManager manager;
    [SerializeField] private PlayerProgress progress;
    [SerializeField] private SkillTreeStyle style;
    [SerializeField] private GameObject panel;       // ツリー画面全体（開閉する）
    [SerializeField] private RectTransform content;  // ノードを置く親（線もここに作る）

    [Header("表示（どれも任意）")]
    [SerializeField] private Text pointsText;
    [SerializeField] private Text detailText;
    [SerializeField] private Text messageText;
    [SerializeField] private Button resetButton;

    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;

    private class Link { public Image image; public SkillNodeUI from, to; }

    private readonly List<SkillNodeUI> nodes = new List<SkillNodeUI>();
    private readonly List<Link> links = new List<Link>();
    private SkillNodeUI hovered;
    private float prevTimeScale = 1f;
    private bool closeRequested;

    private void Start()
    {
        if (manager == null) manager = FindOne<SkillTreeManager>();
        if (progress == null) progress = FindOne<PlayerProgress>();

        content.GetComponentsInChildren(true, nodes);
        foreach (var n in nodes)
        {
            n.Init(this);
            manager.Register(n.Skill);
        }

        BuildLines();
        manager.Changed += RefreshAll;
        if (resetButton != null)
            resetButton.onClick.AddListener(() => { manager.ResetAll(); Say("すべての強化を取り消しました"); });

        panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (manager != null) manager.Changed -= RefreshAll;
    }

    private void OnDisable()
    {
        if (IsOpen) Close();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (IsOpen) closeRequested = true;
            else Open();
        }
        else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            closeRequested = true;
        }
    }

    // 閉じる処理は、他のスクリプトのUpdateが終わったあとに行う（EscでカーソルがはずれるのをFirstPersonControllerと競合させない）
    private void LateUpdate()
    {
        if (closeRequested)
        {
            closeRequested = false;
            if (IsOpen) Close();
        }
    }

    // ---------- 開閉 ----------

    private void Open()
    {
        IsOpen = true;
        panel.SetActive(true);

        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        hovered = null;
        LayoutLines();
        RefreshAll();
    }

    private void Close()
    {
        IsOpen = false;
        panel.SetActive(false);

        Time.timeScale = prevTimeScale;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ---------- ノードからの操作 ----------

    public void TryBuy(SkillNodeUI node)
    {
        if (manager.TryBuy(node.Skill, out string reason)) Say($"取得: {node.Skill.displayName}");
        else Say(reason);
    }

    public void TryRefund(SkillNodeUI node)
    {
        if (manager.TryRefund(node.Skill, out string reason)) Say($"取り消し: {node.Skill.displayName}");
        else Say(reason);
    }

    public void ShowDetail(SkillNodeUI node) { hovered = node; UpdateDetail(); }
    public void HideDetail(SkillNodeUI node) { if (hovered == node) { hovered = null; UpdateDetail(); } }

    // ---------- 表示の更新 ----------

    private void RefreshAll()
    {
        if (!IsOpen) return;

        foreach (var n in nodes) n.Refresh(manager, style);

        foreach (var l in links)
        {
            bool active = manager.GetLevel(l.from.Skill) >= l.to.Skill.prerequisiteLevel;
            l.image.color = style == null ? Color.white : (active ? style.lineActiveColor : style.lineColor);
        }

        if (pointsText != null) pointsText.text = $"ポイント: {progress.Points}";
        UpdateDetail();
    }

    private void UpdateDetail()
    {
        if (detailText == null) return;

        if (hovered == null)
        {
            detailText.text = "スキルにカーソルを合わせると説明が出ます\n左クリック: 取得　右クリック: 取り消し";
            return;
        }

        SkillData s = hovered.Skill;
        int lv = manager.GetLevel(s);
        string cost = lv >= s.MaxLevel ? "最大レベル" : $"次のコスト: {s.costs[lv]} pt";

        string req = "";
        if (s.prerequisites != null)
            foreach (var p in s.prerequisites)
                if (p != null) req += $"{p.displayName} Lv{s.prerequisiteLevel}  ";

        detailText.text = $"{s.displayName}　Lv {lv}/{s.MaxLevel}\n{s.description}\n{cost}"
                          + (req != "" ? $"\n前提: {req}" : "");
    }

    private void Say(string text)
    {
        if (messageText != null) messageText.text = text;
    }

    // ---------- 線 ----------

    /// <summary>前提の関係ごとに、線のImageを作る</summary>
    private void BuildLines()
    {
        var bySkill = new Dictionary<SkillData, SkillNodeUI>();
        foreach (var n in nodes)
            if (n.Skill != null) bySkill[n.Skill] = n;

        foreach (var to in nodes)
        {
            if (to.Skill == null || to.Skill.prerequisites == null) continue;

            foreach (var p in to.Skill.prerequisites)
            {
                if (p == null || !bySkill.TryGetValue(p, out var from)) continue;

                var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(content, false);
                go.transform.SetAsFirstSibling(); // ノードの後ろに描く

                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                if (style != null) img.material = style.lineMaterial;

                links.Add(new Link { image = img, from = from, to = to });
            }
        }
    }

    /// <summary>ノードの位置から、線の位置・長さ・角度を決める</summary>
    private void LayoutLines()
    {
        float width = style != null ? style.lineWidth : 4f;

        foreach (var l in links)
        {
            Vector2 a = content.InverseTransformPoint(l.from.Rect.TransformPoint(l.from.Rect.rect.center));
            Vector2 b = content.InverseTransformPoint(l.to.Rect.TransformPoint(l.to.Rect.rect.center));
            Vector2 d = b - a;

            var rt = (RectTransform)l.image.transform;
            rt.anchorMin = rt.anchorMax = content.pivot;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }

    private static T FindOne<T>() where T : Object
    {
#if UNITY_2023_1_OR_NEWER
        return FindFirstObjectByType<T>();
#else
        return FindObjectOfType<T>();
#endif
    }
}