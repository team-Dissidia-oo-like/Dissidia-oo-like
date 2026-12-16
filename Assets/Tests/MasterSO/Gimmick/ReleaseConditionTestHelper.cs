using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

// HPストッパーの解除条件(HpStopperReleaseCondition派生)のテスト共通の組み立て処理。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md「解除条件に渡る攻撃の情報」、設計判断 D-281
// 設計書に書かれていない以下を前提にしている(実装時にずれていたらここを合わせる):
// - HpStopperAttackInfo のコンストラクタは
//   new HpStopperAttackInfo(AttributeType attribute, AttackType attackType, int totalDamage, int hitCount,
//                           int cumulativeAttributeHitCount, ICharacterBuffState attackerBuffState, ICharacterBuffState ownerBuffState)
//   (設計書の表「属性・攻撃タイプ / 合計ダメージ・ヒット数 / 同じ属性の累計ヒット数 / 攻撃者・持ち主の状態効果」の順)
// - 読み取り用のフィールドは Attribute / AttackType / TotalDamage / HitCount / CumulativeAttributeHitCount / AttackerBuffState / OwnerBuffState
static class ReleaseConditionTestHelper
{
    // 指定した値だけを持つ攻撃の情報。状態効果を指定しなければ、バフ・デバフが1つも無いキャラとして扱う
    public static HpStopperAttackInfo Attack(
        AttributeType attribute = AttributeType.None,
        AttackType attackType = AttackType.Melee,
        int totalDamage = 0,
        int hitCount = 1,
        int cumulativeAttributeHitCount = 1,
        ICharacterBuffState attacker = null,
        ICharacterBuffState owner = null) =>
        new HpStopperAttackInfo(attribute, attackType, totalDamage, hitCount, cumulativeAttributeHitCount,
            attacker ?? new FakeBuffState(), owner ?? new FakeBuffState());

    // [SerializeField]のprivateフィールドへ、Inspector相当の値をリフレクションで設定する(既存の解除条件テストと同じ方針)
    public static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"private field '{fieldName}' が見つかりません");
        field.SetValue(target, value);
    }

    // 付いているバフ・デバフのIdと個数を外から決められる、読み取り専用の状態効果のビュー
    public class FakeBuffState : ICharacterBuffState
    {
        public readonly List<string> BuffIds = new();
        public readonly List<string> DebuffIds = new();

        public bool HasBuff(string buffId) => BuffIds.Contains(buffId);
        public bool HasDebuff(string debuffId) => DebuffIds.Contains(debuffId);
        public int BuffCount => BuffIds.Count;
        public int DebuffCount => DebuffIds.Count;
        public int CountBuffsByCategory(BuffCategory category) => 0;
        public int CountDebuffsByCategory(DebuffCategory category) => 0;
    }
}
