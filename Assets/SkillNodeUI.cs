using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>ツリーのノード（手で配置したImageに付ける）。左クリックで取得、右クリックで取り消し</summary>
public class SkillNodeUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private SkillData skill;
    [SerializeField] private Image background;  // 状態に応じて色やマテリアルが変わる
    [SerializeField] private Image iconImage;   // 任意
    [SerializeField] private Text label;        // 任意

    public SkillData Skill => skill;
    public RectTransform Rect => (RectTransform)transform;

    private SkillTreeUI owner;

    public void Init(SkillTreeUI ui)
    {
        owner = ui;
        if (iconImage != null && skill != null && skill.icon != null)
            iconImage.sprite = skill.icon;
    }

    public void Refresh(SkillTreeManager manager, SkillTreeStyle style)
    {
        if (skill == null) return;

        if (background != null && style != null)
        {
            var st = style.Get(manager.GetState(skill));
            background.color = st.color;
            background.material = st.material; // nullなら標準マテリアル
            if (st.sprite != null) background.sprite = st.sprite;
        }

        if (label != null)
            label.text = $"{skill.displayName}\nLv {manager.GetLevel(skill)}/{skill.MaxLevel}";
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