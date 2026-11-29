using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static ReleaseConditionTestHelper;

// 解除条件「攻撃したキャラに、指定したデバフが付いていない」(AttackerDebuffAbsentReleaseCondition)の判定を検証する。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md の表、
//       ゲームデータ モリコー(Hard)1段目(粘性オイルが付いていない味方で近接物理)
// 設計書に無い前提:
// - 設定項目「デバフ」は [SerializeField] DebuffDataAsset _debuff
// - 判定は HpStopperAttackInfo.AttackerBuffState.HasDebuff(_debuff.Id) で行う(ICharacterBuffStateの既存の問い合わせ方)
public class AttackerDebuffAbsentReleaseCondition_Test
{
    AttackerDebuffAbsentReleaseCondition _condition;
    DebuffDataAsset _oil;
    DebuffDataAsset _otherDebuff;

    [SetUp]
    public void SetUp()
    {
        _oil = CreateDebuff("粘性オイル");
        _otherDebuff = CreateDebuff("守備力ダウン");
        _condition = ScriptableObject.CreateInstance<AttackerDebuffAbsentReleaseCondition>();
        SetPrivateField(_condition, "_debuff", _oil);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
        Object.DestroyImmediate(_oil);
        Object.DestroyImmediate(_otherDebuff);
    }

    // 攻撃者にデバフが1つも付いていなければ満たす
    [Test]
    public void ShouldRelease_攻撃者にデバフが無ければ満たす()
    {
        var result = _condition.ShouldRelease(null, Attack(attacker: new FakeBuffState()));

        Assert.IsTrue(result);
    }

    // 攻撃者に指定したデバフが付いていれば満たさない
    [Test]
    public void ShouldRelease_攻撃者に指定のデバフが付いていれば満たさない()
    {
        var attacker = new FakeBuffState();
        attacker.DebuffIds.Add(_oil.Id);

        var result = _condition.ShouldRelease(null, Attack(attacker: attacker));

        Assert.IsFalse(result);
    }

    // 攻撃者に付いているのが指定以外のデバフだけなら満たす
    [Test]
    public void ShouldRelease_指定以外のデバフだけなら満たす()
    {
        var attacker = new FakeBuffState();
        attacker.DebuffIds.Add(_otherDebuff.Id);

        var result = _condition.ShouldRelease(null, Attack(attacker: attacker));

        Assert.IsTrue(result);
    }

    // 指定のデバフが他のデバフと一緒に付いていても満たさない
    [Test]
    public void ShouldRelease_指定のデバフが他のデバフと一緒でも満たさない()
    {
        var attacker = new FakeBuffState();
        attacker.DebuffIds.Add(_otherDebuff.Id);
        attacker.DebuffIds.Add(_oil.Id);

        var result = _condition.ShouldRelease(null, Attack(attacker: attacker));

        Assert.IsFalse(result);
    }

    // 見るのは攻撃者だけ: 持ち主(敵)に指定のデバフが付いていても(ミラージュスワップで移した等)、攻撃者に無ければ満たす
    [Test]
    public void ShouldRelease_持ち主のデバフは見ない()
    {
        var owner = new FakeBuffState();
        owner.DebuffIds.Add(_oil.Id);

        var result = _condition.ShouldRelease(null, Attack(attacker: new FakeBuffState(), owner: owner));

        Assert.IsTrue(result);
    }

    // 「攻撃を受けたこと」自体を見ないので、属性・攻撃タイプに関係なく満たす(単独で設定すると最初の攻撃で解除される仕様)
    [TestCase(AttributeType.Fire, AttackType.Magic)]
    [TestCase(AttributeType.None, AttackType.Ranged)]
    public void ShouldRelease_属性と攻撃タイプを問わない(AttributeType attribute, AttackType attackType)
    {
        var result = _condition.ShouldRelease(null, Attack(attribute, attackType, attacker: new FakeBuffState()));

        Assert.IsTrue(result);
    }

    static DebuffDataAsset CreateDebuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        EnsureId(asset);
        return asset;
    }

    // OnValidateはCreateInstanceでは呼ばれずIdが空のままになるため、明示的に呼んでIdを振る
    static void EnsureId(StatusEffectDataAsset asset)
    {
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
