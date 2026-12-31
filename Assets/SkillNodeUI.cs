using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ツリーのノード。手で置いたものが1レベル目で、2レベル目以降は SkillTreeUI が縦に複製して並べる。
/// 左クリックで次のレベルを取得、右クリックで1レベル取り消し。
/// </summary>
public class SkillNodeUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private SkillData skill;
    [SerializeField] private Image background;  // 状態に応じて色やマテリアルが変わる
    [SerializeField] private Image iconImage;   // 任意
    [SerializeField] private Text label;        // 任意（スキル名とコストの表示。現在のレベル表示の元にもなる）

    public SkillData Skill => skill;
    public RectTransform Rect => (RectTransform)transform;

    /// <summary>0 = 手で置いたノード（1レベル目）</summary>
    public int LevelIndex { get; private set; }

    private SkillTreeUI owner;
    private Text sideText;

    public void Init(SkillTreeUI ui, int levelIndex)
    {
        owner = ui;
        LevelIndex = levelIndex;
        if (iconImage != null && skill != null && skill.icon != null)
            iconImage.sprite = skill.icon;
    }

    public void Refresh(SkillTreeManager manager, SkillTreeStyle style)
    {
        if (skill == null) return;

        if (background != null && style != null)
        {
            var st = style.Get(manager.GetNodeState(skill, LevelIndex));
            background.color = st.color;
            background.material = st.material; // nullなら標準マテリアル
            if (st.sprite != null) background.sprite = st.sprite;
        }

        if (label != null)
        {
            int cost = LevelIndex < skill.MaxLevel ? skill.costs[LevelIndex] : 0;
            string head = LevelIndex == 0 ? skill.displayName + "\n" : "";
            label.text = $"{head}Lv{LevelIndex + 1}　{cost}pt";
        }
    }

    /// <summary>ノードの横に、現在のレベルを表示する文字を作る</summary>
    public void CreateSideText(Vector2 offset)
    {
        GameObject go;
        if (label != null)
        {
            go = Instantiate(label.gameObject, transform); // ラベルと同じフォントや色になる
        }
        else
        {
            go = new GameObject("SideLevel", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var t = go.GetComponent<Text>();
            t.font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Arial" }, 20);
            t.fontSize = 20;
            t.color = Color.white;
        }

        go.name = "SideLevel";
        sideText = go.GetComponent<Text>();
        sideText.alignment = TextAnchor.MiddleLeft;
        sideText.horizontalOverflow = HorizontalWrapMode.Overflow;
        sideText.raycastTarget = false; // クリックを邪魔しない

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(200f, 40f);
    }

    public void SetSideText(string text)
    {
        if (sideText != null) sideText.text = text;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (owner == null || skill == null) return;
        if (e.button == PointerEventData.InputButton.Left) owner.TryBuy(this);
        else if (e.button == PointerEventData.InputButton.Right) owner.TryRefund(this);
    }

    public void OnPointerEnter(PointerEventData e) { if (owner != null) owner.ShowDetail(this); }
    public void OnPointerExit(PointerEventData e) { if (owner != null) owner.HideDetail(this); }
}