using UnityEngine;

// 使用者が特定のバフをまとっているときだけ、撃ち終わった後にもう一度発動するアビリティ(例: 天性の銃使い中のアクアバレット。D-256)。
// 2回目の実行はBattleLoopが呼ぶ。攻撃回数・ステート名・表示名は土台のまま変えない
[CreateAssetMenu(fileName = "FollowUpAbilityData", menuName = "Scriptable Objects/Ability/FollowUpAbilityDataAsset")]
public class FollowUpAbilityDataAsset : AbilityDataAsset
{
    // 使用者がこのバフをまとっているときに追撃する
    public BuffDataAsset RequiredBuff;

    public override bool HasFollowUp(IAbilityContext context)
    {
        if (RequiredBuff == null)
        {
            Debug.LogWarning($"{nameof(FollowUpAbilityDataAsset)}({name}): RequiredBuffが未設定です。追撃しないものとして扱います。");
            return false;
        }
        return context.Self.HasBuff(RequiredBuff.Id);
    }
}
