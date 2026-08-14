using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EnemyInformation_ChildView : EditMenu_ChildView
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _informationText;

    //Viewport(RectMask2D)が「窓」、Contentがスクロールで動かす対象。上端pivotで anchoredPosition.y=0 が最上部
    [SerializeField] RectTransform _viewport;
    [SerializeField] RectTransform _content;
    [SerializeField] float _scrollSpeed = 400f;//px/秒

    int _scrollDirection;//-1:上 / 0:なし / 1:下
    float _maxScrollY;

    public override void Setup(IEditMenuElement element)
    {
        var enemyInformationElement = element as EnemyInformationElement;
        if (enemyInformationElement == null || enemyInformationElement._enemyDataAsset == null)
        {
            Debug.LogError($"EnemyInformation_ChildViewへのSetupが不正です: {element.GetType()}");
            return;
        }

        _iconImage.sprite = enemyInformationElement._enemyDataAsset.Icon;
        _informationText.text = enemyInformationElement._enemyDataAsset._informationText;

        ResetScroll();
    }

    public override void SetScrollDirection(int direction)
    {
        _scrollDirection = direction;
    }

    void Update()
    {
        if (_scrollDirection == 0 || _content == null || _viewport == null) return;

        float y = _content.anchoredPosition.y + _scrollDirection * _scrollSpeed * Time.deltaTime;
        y = Mathf.Clamp(y, 0f, _maxScrollY);
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, y);
    }

    void ResetScroll()
    {
        _scrollDirection = 0;

        if (_content == null || _viewport == null) return;

        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, 0f);

        //Setup直後はContentSizeFitterのレイアウトが未計算なため、高さを読む前に強制再計算する。
        //初回Instantiate直後は祖先のCanvas階層もまだ一度も更新パスを経ていないため、まずCanvas全体を強制更新してから_content単体を再計算する
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);

        _maxScrollY = Mathf.Max(0f, _content.rect.height - _viewport.rect.height);
    }
}
