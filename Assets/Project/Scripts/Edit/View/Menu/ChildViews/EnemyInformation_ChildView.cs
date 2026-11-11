using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EnemyInformation_ChildView : EditMenu_ChildView
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _informationText;//敵のフレーバーテキストを出すテキスト
    [SerializeField] TMP_Text _hpStopperText;//HPストッパーの位置と解除条件を出すテキスト

    //Viewport(RectMask2D)が「窓」、Contentがスクロールで動かす対象。上端pivotで、プレハブに置いたときのanchoredPosition.yが最上部(上の余白を含む)
    [SerializeField] RectTransform _viewport;
    [SerializeField] RectTransform _content;
    [SerializeField] float _scrollSpeed = 400f;//px/秒

    int _scrollDirection;//-1:上 / 0:なし / 1:下
    float _topY;//スクロールしていないときのContentのanchoredPosition.y(プレハブの値)
    bool _isTopYCached;//_topYを読み取り済みか。Setupは非アクティブ時にも呼ばれAwakeを待てないため、初回使用時に読む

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
        _hpStopperText.text = enemyInformationElement._enemyDataAsset._hpStopperText;

        ResetScroll();
    }

    public override void SetScrollDirection(int direction)
    {
        _scrollDirection = direction;
    }

    void Update()
    {
        if (_scrollDirection == 0 || _content == null || _viewport == null) return;

        //Setup時点(非アクティブな場合がある)ではContentSizeFitterの結果が確定していないため、キャッシュせずスクロール直前に都度計算する
        CacheTopY();

        //下端にも上と同じだけの余白(-_topY)を残すところまでスクロールできる
        float maxScrollY = Mathf.Max(_topY, _content.rect.height - _viewport.rect.height - _topY);

        float y = _content.anchoredPosition.y + _scrollDirection * _scrollSpeed * Time.deltaTime;
        y = Mathf.Clamp(y, _topY, maxScrollY);
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, y);
    }

    void ResetScroll()
    {
        _scrollDirection = 0;

        if (_content == null) return;

        CacheTopY();
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, _topY);
    }

    void CacheTopY()
    {
        if (_isTopYCached) return;

        _topY = _content.anchoredPosition.y;
        _isTopYCached = true;
    }
}
