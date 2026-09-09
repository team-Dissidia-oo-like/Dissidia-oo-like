using R3;

// 終了時合計ダメージポップアップ(DamagePopup_View、DamagePopupTotal.prefab)が現在画面に表示中かどうかを保持する。
// 全体攻撃時は対象ごとに複数件同時生成されうるため、表示中の件数で管理する。
// DamagePopup_ParentViewが生成/消滅のたびにNotifySpawned/NotifyDisappearedを呼び、
// Turn_ParentViewはIsVisibleがtrueの間、ターンアイコンの退場アニメーション開始を待つ(#134)
public class TotalDamagePopupState
{
    int _visibleCount;

    readonly ReactiveProperty<bool> _isVisible = new(false);
    public ReadOnlyReactiveProperty<bool> IsVisible => _isVisible;

    public void NotifySpawned()
    {
        _visibleCount++;
        _isVisible.Value = true;
    }

    public void NotifyDisappeared()
    {
        _visibleCount--;
        if (_visibleCount <= 0)
        {
            _visibleCount = 0;
            _isVisible.Value = false;
        }
    }
}
