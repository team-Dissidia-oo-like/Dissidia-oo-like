using UnityEngine;

// 付いたキャラの手番の最初に攻撃が発生するデバフ(トラップ)。
// 発動させるのはBattleLoopで、要求を作るのはTrapExecutor(D-159)。このアセットは発動の中身(威力・範囲・演出)だけを持つ。
// ダメージは、付与したキャラ(ActiveStatusEffect.Source)の発動時点の能力値と、元のアビリティの威力・属性・攻撃種別で
// 1発分を計算し、PowerMultiplierを掛けたもの(D-160)
[CreateAssetMenu(fileName = "TrapDebuffData", menuName = "Scriptable Objects/TrapDebuffDataAsset")]
public class TrapDebuffDataAsset : DebuffDataAsset
{
    public AbilityDataAsset BaseAbility; // 元のアビリティ。威力・属性・攻撃種別をここから取る(元のアビリティの調整にトラップも追従させるため)
    public float PowerMultiplier = 0.7f; // 元のアビリティの1発分のダメージに掛ける倍率(元より少し弱くする)
    public int AttackCount = 1;          // 発動1回あたりの攻撃回数(演出プレハブのTrapEffect_Viewに置くヒット数と一致させる)
    public TrapScope Scope;              // 当たる範囲(本人だけ / 本人の陣営の生存者全員)
    public GameObject EffectPrefab;      // 発動時の演出のプレハブ(TrapEffect_Viewを付ける)。未設定なら演出なしで当たりだけ通知する
}
