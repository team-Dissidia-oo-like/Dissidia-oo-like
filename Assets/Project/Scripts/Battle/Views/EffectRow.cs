using UnityEngine;

// 対象の列に並べるエフェクトの部品(アースクエイクの岩の列など)のプレハブに付ける設定。
// AbilityEffect_ChildView.OnPlayEffectAcrossTargets が、対象の左右の端+余白の幅を覆う数だけ部品を並べる(D-162)
public class EffectRow : MonoBehaviour
{
    [SerializeField] float _segmentWidth = 10f;      // 部品1つの幅(並べる向き=ローカルX方向)
    [SerializeField] float _overlap = 1f;            // 隣の部品と重ねる幅。部品の間隔は(部品の幅 - 重ね幅)になる
    [SerializeField] float _edgeMargin = 8f;         // 列の両端で、いちばん外側の対象からさらに外へ広げる余白
    [SerializeField] float _backOffset = 4.5f;       // 列を対象の位置から後ろ(使い手から離れる方向)へずらす距離
    [SerializeField] float _intervalSeconds = 0.033f; // 中央の部品から外へ順に出すときの、1つごとの間隔(秒)

    public float SegmentWidth => _segmentWidth;
    public float Overlap => _overlap;
    public float EdgeMargin => _edgeMargin;
    public float BackOffset => _backOffset;
    public float IntervalSeconds => _intervalSeconds;
}
