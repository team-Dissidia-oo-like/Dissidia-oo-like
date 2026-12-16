using UnityEngine;

// 使い手から対象へ伸ばすエフェクト(稲妻・地割れなど)のプレハブに付ける設定。
// AbilityEffect_ChildView.OnPlayEffectToTargets が、付け先から対象までの距離をこの長さで割って、生成したものを+Z方向に拡大する(D-161)
public class EffectReach : MonoBehaviour
{
    [SerializeField] float _length = 45f;       // 素材の長さ(+Z方向、拡大前)。対象までの距離がこの長さのとき拡大率が1になる
    [SerializeField] bool _dropToGround;        // trueなら生成位置を地面の高さへ下ろし、水平に対象の足元へ伸ばす(地割れなど)。falseなら付け先から対象のルートへまっすぐ伸ばす(稲妻など)

    public float Length => _length;
    public bool DropToGround => _dropToGround;
}
