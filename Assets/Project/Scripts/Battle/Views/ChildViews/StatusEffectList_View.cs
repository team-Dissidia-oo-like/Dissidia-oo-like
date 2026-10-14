using System.Collections.Generic;
using R3;
using UnityEngine;

// 味方枠・敵パネルの中に置く状態効果アイコン列。Bind時にアイコンを枠の上限数(StatusEffectManager.MaxSlotCount)ぶん生成して
// 非表示で待機させ、一覧が流れてくるたびに先頭からN個にSetして表示し、残りを非表示にする(生成し直さず使い回す)。
public class StatusEffectList_View : MonoBehaviour
{
    [SerializeField] StatusEffectIcon_ChildView _iconPrefab; // アイコン1個分のプレハブ
    [SerializeField] Transform _iconRoot; // 生成したアイコンの親(Horizontal/GridLayoutGroupで並べる)。未設定なら自分自身の直下に置く

    readonly List<StatusEffectIcon_ChildView> _icons = new();

    // 初期化時に1回だけ呼ぶ想定(2回目の呼び出しは考慮しない)
    public void Bind(Observable<IReadOnlyList<StatusEffectIconData>> effects)
    {
        var root = _iconRoot != null ? _iconRoot : transform;
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            var icon = Instantiate(_iconPrefab, root);
            icon.gameObject.SetActive(false);
            _icons.Add(icon);
        }

        effects.Subscribe(Refresh).AddTo(this);
    }

    // 上限を超える件数は想定していない(Model側で10枠を超えないため)。超えた分は表示しない
    void Refresh(IReadOnlyList<StatusEffectIconData> list)
    {
        if (this == null) return;

        for (var i = 0; i < _icons.Count; i++)
        {
            var icon = _icons[i];
            if (icon == null) continue;

            var isUsed = i < list.Count;
            if (isUsed) icon.Set(list[i]);
            icon.gameObject.SetActive(isUsed);
        }
    }
}
