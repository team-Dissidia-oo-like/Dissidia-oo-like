using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using R3;
using UnityEngine;

// 状態効果アイコン列。Bind時にアイコンを枠の上限数(StatusEffectManager.MaxSlotCount)ぶん生成して非表示で待機させ、
// 一覧が流れてくるたびに前回の一覧とKey(付与1回ごとに一意)で比べる。新しく現れたKeyのアイコンはフェードイン、
// 消えたKeyのアイコンはフェードアウトしてから非表示に戻し、Keyが続くアイコンはフェードせず表示だけ更新する。
// フェードアウト中のアイコンは消え終わるまで元の位置に残るため、空きが足りないときだけアイコンを追加で生成する。
public class StatusEffectList_View : MonoBehaviour
{
    [SerializeField] StatusEffectIcon_ChildView _iconPrefab; // アイコン1個分のプレハブ
    [SerializeField] Transform _iconRoot; // 生成したアイコンの親(Horizontal/GridLayoutGroupで並べる)。未設定なら自分自身の直下に置く
    [SerializeField] float _fadeSeconds = 0.25f; // 付与時のフェードイン・解除時のフェードアウトにかける秒数

    readonly List<StatusEffectIcon_ChildView> _icons = new(); // 生成済みのアイコン(待機中・表示中・フェードアウト中のすべて)
    readonly Dictionary<int, StatusEffectIcon_ChildView> _shownByKey = new(); // 今の一覧に含まれるKeyと、それを表示しているアイコン
    readonly Dictionary<StatusEffectIcon_ChildView, int> _keyByIcon = new(); // 表示中・フェードアウト中のアイコンが表しているKey(並び順の決定に使う)
    readonly HashSet<StatusEffectIcon_ChildView> _fadingOut = new(); // フェードアウト中のアイコン(消え終わるまで使い回しの対象にしない)
    Transform _root;

    // 初期化時に1回だけ呼ぶ想定(2回目の呼び出しは考慮しない)
    public void Bind(Observable<IReadOnlyList<StatusEffectIconData>> effects)
    {
        _root = _iconRoot != null ? _iconRoot : transform;
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            CreateIcon();
        }

        effects.Subscribe(Refresh).AddTo(this);
    }

    void OnDestroy()
    {
        foreach (var icon in _icons)
        {
            if (icon != null) GetCanvasGroup(icon).DOKill();
        }
    }

    void Refresh(IReadOnlyList<StatusEffectIconData> list)
    {
        if (this == null) return;

        var keys = new HashSet<int>(list.Select(data => data.Key));

        // 今回の一覧から消えたKeyのアイコンをフェードアウトさせる
        foreach (var (key, icon) in _shownByKey.Where(pair => !keys.Contains(pair.Key)).ToList())
        {
            _shownByKey.Remove(key);
            if (icon != null) FadeOut(icon);
        }

        foreach (var data in list)
        {
            if (_shownByKey.TryGetValue(data.Key, out var shown))
            {
                // 前回もあったKeyはフェードせず表示だけ更新する(残りターンが減った場合など)
                if (shown != null) shown.Set(data);
                continue;
            }

            var icon = TakeFreeIcon();
            _shownByKey[data.Key] = icon;
            _keyByIcon[icon] = data.Key;
            icon.Set(data);
            FadeIn(icon);
        }

        SortShownIcons();
    }

    void FadeIn(StatusEffectIcon_ChildView icon)
    {
        var canvasGroup = GetCanvasGroup(icon);
        canvasGroup.DOKill();
        icon.gameObject.SetActive(true);
        canvasGroup.alpha = 0f;
        canvasGroup.DOFade(1f, _fadeSeconds);
    }

    // フェードアウトが終わるまでは表示したまま元の位置に残し、終わったら非表示に戻して使い回しの待機に入れる
    void FadeOut(StatusEffectIcon_ChildView icon)
    {
        _fadingOut.Add(icon);
        var canvasGroup = GetCanvasGroup(icon);
        canvasGroup.DOKill();
        canvasGroup.DOFade(0f, _fadeSeconds).OnComplete(() =>
        {
            _fadingOut.Remove(icon);
            _keyByIcon.Remove(icon);
            if (icon != null) icon.gameObject.SetActive(false);
        });
    }

    // 待機中(非表示かつフェードアウト中でない)のアイコンを1つ返す。空きが無ければ追加で生成する
    StatusEffectIcon_ChildView TakeFreeIcon()
    {
        foreach (var icon in _icons)
        {
            if (icon != null && !icon.gameObject.activeSelf && !_fadingOut.Contains(icon)) return icon;
        }
        return CreateIcon();
    }

    // Keyは付与順の通し番号なので、Keyの昇順に並べれば一覧の順(付与順)になる。
    // フェードアウト中のアイコンも自分のKeyの位置に並べるため、消え終わるまで元の位置に残る
    void SortShownIcons()
    {
        var ordered = _keyByIcon
            .Where(pair => pair.Key != null)
            .OrderBy(pair => pair.Value)
            .Select(pair => pair.Key)
            .ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].transform.SetSiblingIndex(i);
        }
    }

    StatusEffectIcon_ChildView CreateIcon()
    {
        var icon = Instantiate(_iconPrefab, _root);
        GetCanvasGroup(icon);
        icon.gameObject.SetActive(false);
        _icons.Add(icon);
        return icon;
    }

    static CanvasGroup GetCanvasGroup(StatusEffectIcon_ChildView icon)
    {
        var canvasGroup = icon.GetComponent<CanvasGroup>();
        return canvasGroup != null ? canvasGroup : icon.gameObject.AddComponent<CanvasGroup>();
    }
}
