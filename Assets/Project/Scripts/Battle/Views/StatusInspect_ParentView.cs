using System.Collections.Generic;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

// バフ・デバフ確認画面(Dキー押下中)。枠(_panel)を右からスライドイン/アウトし、StatusInspect_ViewModelの行一覧が変わるたびに
// 行を作り直す(最大でもキャラ6体+効果10件程度のため、プールせず毎回Instantiate/Destroyする)。
// カーソル行のハイライトと、カーソル行が表示枠(_viewport)に収まるように中身(_content)を縦にずらすスクロールを担う。
// 確認を閉じると行一覧は即座に空になるが、スライドアウト中も中身が見えているよう、空の通知では行を消さずに残す。
public class StatusInspect_ParentView : MonoBehaviour
{
    [SerializeField] RectTransform _panel; // 確認画面の枠。表示中は_shownPosition、非表示中は_shownPosition+_slideOffsetに置く
    [SerializeField] Vector2 _shownPosition; // 表示中の枠の位置(anchoredPosition)
    [SerializeField] Vector2 _slideOffset = new(600f, 0f); // 非表示中に枠をどれだけ右へずらしておくか
    [SerializeField] float _slideDuration = 0.15f; // スライドイン/アウトにかける秒数
    [SerializeField] RectTransform _viewport; // 行を見せる範囲(RectMask2Dで切り抜く)。スクロールの基準の高さ
    [SerializeField] RectTransform _content; // 行を並べる親(VerticalLayoutGroup+ContentSizeFitter、上端基準)。スクロール時にY方向へずらす
    [SerializeField] StatusInspectCharacter_ChildView _characterRowPrefab; // キャラの行のプレハブ
    [SerializeField] StatusInspectEffect_ChildView _effectRowPrefab; // 効果の行のプレハブ
    [SerializeField] string _collapsedMark = "＋"; // キャラの行・効果の行で共通の、閉じているときの開閉の印(フォントに無い文字を指定すると□になるので注意)
    [SerializeField] string _expandedMark = "－"; // キャラの行・効果の行で共通の、開いているときの開閉の印

    StatusInspect_ViewModel _viewModel;

    // 現在並べている行(上から順)。キャラの行・効果の行のどちらかが入る
    readonly List<RowInstance> _rows = new();

    Tween _slideTween;

    [Inject]
    public void Construct(StatusInspect_ViewModel viewModel, BattleMenu_ViewModel battleMenuViewModel)
    {
        _viewModel = viewModel;

        _panel.anchoredPosition = _shownPosition + _slideOffset;
        _panel.gameObject.SetActive(false);

        battleMenuViewModel.IsInspectingStatus.Subscribe(Slide).AddTo(this);
        _viewModel.Rows.Subscribe(Rebuild).AddTo(this);
        _viewModel.CursorIndex.Subscribe(_ => UpdateSelection()).AddTo(this);
    }

    void Slide(bool isShowing)
    {
        _slideTween?.Kill();
        if (isShowing) _panel.gameObject.SetActive(true);

        var target = isShowing ? _shownPosition : _shownPosition + _slideOffset;
        _slideTween = _panel.DOAnchorPos(target, _slideDuration).SetEase(Ease.OutQuad).SetLink(gameObject);
        if (!isShowing) _slideTween.OnComplete(() => _panel.gameObject.SetActive(false));
    }

    void Rebuild(IReadOnlyList<StatusInspectRowData> rows)
    {
        // 閉じたときの空の通知では行を残し、スライドアウト中も中身を見せる(次に開いたとき作り直される)
        if (rows.Count == 0) return;

        // Destroyはフレームの終わりまで遅れるため、先に非表示にしてこの後のレイアウト計算(ScrollTo)から外す
        foreach (var row in _rows)
        {
            row.GameObject.SetActive(false);
            Destroy(row.GameObject);
        }
        _rows.Clear();

        for (int i = 0; i < rows.Count; i++)
        {
            var data = rows[i];
            if (data.IsCharacter)
            {
                // 開いているのに直後が効果の行でなければ、そのキャラには効果が1つも付いていない
                bool hasNoEffects = i + 1 >= rows.Count || rows[i + 1].IsCharacter;
                var view = Instantiate(_characterRowPrefab, _content);
                view.Setup(data, hasNoEffects, ResolveMark(data));
                _rows.Add(new RowInstance(view));
            }
            else
            {
                var view = Instantiate(_effectRowPrefab, _content);
                view.Setup(data, ResolveMark(data));
                _rows.Add(new RowInstance(view));
            }
        }

        UpdateSelection();
    }

    string ResolveMark(StatusInspectRowData data) => data.IsExpanded ? _expandedMark : _collapsedMark;

    // 差分を追わず毎回全行を塗り直し、カーソル行が表示枠に収まるようにスクロールする
    void UpdateSelection()
    {
        int cursor = _viewModel.CursorIndex.CurrentValue;
        for (int i = 0; i < _rows.Count; i++) _rows[i].SetSelected(i == cursor);
        if (cursor >= 0 && cursor < _rows.Count) ScrollTo(_rows[cursor].RectTransform);
    }

    // _contentは上端基準(pivot.y=1)で、anchoredPosition.yを増やすと中身が上へずれる
    void ScrollTo(RectTransform row)
    {
        // 行を作り直した直後はレイアウトがまだ確定していないため、位置を読む前に詰め直させる
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);

        float viewportHeight = _viewport.rect.height;
        float rowTop = -(row.anchoredPosition.y + row.rect.height * (1f - row.pivot.y));
        float rowBottom = rowTop + row.rect.height;

        float scroll = _content.anchoredPosition.y;
        if (rowTop < scroll) scroll = rowTop;
        else if (rowBottom > scroll + viewportHeight) scroll = rowBottom - viewportHeight;

        float maxScroll = Mathf.Max(0f, _content.rect.height - viewportHeight);
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, Mathf.Clamp(scroll, 0f, maxScroll));
    }

    // キャラの行・効果の行を同じ扱いで持つための薄い入れ物
    readonly struct RowInstance
    {
        public RowInstance(StatusInspectCharacter_ChildView character)
        {
            _character = character;
            _effect = null;
        }

        public RowInstance(StatusInspectEffect_ChildView effect)
        {
            _character = null;
            _effect = effect;
        }

        readonly StatusInspectCharacter_ChildView _character;
        readonly StatusInspectEffect_ChildView _effect;

        public GameObject GameObject => _character != null ? _character.gameObject : _effect.gameObject;
        public RectTransform RectTransform => _character != null ? _character.RectTransform : _effect.RectTransform;

        public void SetSelected(bool isSelected)
        {
            if (_character != null) _character.SetSelected(isSelected);
            else _effect.SetSelected(isSelected);
        }
    }
}
