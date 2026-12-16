using NUnit.Framework;
using UnityEngine;

// HpStopperは「予約(HasPendingRelease)」→「確定(IsReleased)」の2段階の状態遷移を持つ。
// 解除条件そのものの判定ロジックはHpStopperReleaseCondition派生クラス側の責務のため、
// ここでは呼び出し回数・引数・戻り値を制御できるStub実装を使い、HpStopper自身の状態遷移のみを検証する。
public class HpStopper_Test
{
    StubReleaseCondition _condition;

    [SetUp]
    public void SetUp()
    {
        _condition = ScriptableObject.CreateInstance<StubReleaseCondition>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_condition);
    }

    // コンストラクタで渡したStopHp/ReleaseMessageがそのままプロパティへ反映される
    [Test]
    public void Constructor_StopHpとReleaseMessageがそのまま反映される()
    {
        var stopper = new HpStopper(5, new[] { _condition }, "発動", "解除された！");

        Assert.AreEqual(5, stopper.StopHp);
        Assert.AreEqual("解除された！", stopper.ReleaseMessage);
        Assert.IsFalse(stopper.IsReleased);
        Assert.IsFalse(stopper.HasPendingRelease);
    }

    // 解除条件を満たす場合、MarkPendingReleaseIfSatisfiedはHasPendingReleaseをtrueにするが、IsReleasedはまだfalseのまま
    [Test]
    public void MarkPendingReleaseIfSatisfied_条件を満たす場合は予約されるがまだ確定しない()
    {
        _condition.Result = true;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        var owner = CreateOwner();
        var attack = new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null);

        stopper.MarkPendingReleaseIfSatisfied(owner, attack);

        Assert.IsTrue(stopper.HasPendingRelease);
        Assert.IsFalse(stopper.IsReleased);
    }

    // 解除条件を満たさない場合、HasPendingReleaseはfalseのまま変化しない
    [Test]
    public void MarkPendingReleaseIfSatisfied_条件を満たさない場合は予約されない()
    {
        _condition.Result = false;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");

        stopper.MarkPendingReleaseIfSatisfied(CreateOwner(), new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        Assert.IsFalse(stopper.HasPendingRelease);
    }

    // owner・attackがそのまま解除条件のShouldReleaseへ渡される(値の受け渡しの検証)
    [Test]
    public void MarkPendingReleaseIfSatisfied_ownerとattackがそのまま条件へ渡される()
    {
        _condition.Result = false;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        var owner = CreateOwner();
        var attack = new HpStopperAttackInfo(AttributeType.Water, AttackType.Magic, 0, 0, 0, null, null);

        stopper.MarkPendingReleaseIfSatisfied(owner, attack);

        Assert.AreSame(owner, _condition.LastOwner);
        Assert.AreEqual(AttributeType.Water, _condition.LastAttack.Attribute);
        Assert.AreEqual(AttackType.Magic, _condition.LastAttack.AttackType);
    }

    // 既に予約済み(HasPendingRelease=true)の状態で再度呼んでも、条件は再評価されない(冪等性)
    [Test]
    public void MarkPendingReleaseIfSatisfied_予約済みなら再評価しない()
    {
        _condition.Result = true;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        var owner = CreateOwner();
        var attack = new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null);

        stopper.MarkPendingReleaseIfSatisfied(owner, attack);
        var callCountAfterFirst = _condition.CallCount;
        stopper.MarkPendingReleaseIfSatisfied(owner, attack);

        Assert.AreEqual(callCountAfterFirst, _condition.CallCount, "予約済みの時点で早期returnし、ShouldReleaseは再度呼ばれないはず");
    }

    // 既に確定済み(IsReleased=true)の状態で呼んでも、条件は評価されずHasPendingReleaseもtrueにならない
    [Test]
    public void MarkPendingReleaseIfSatisfied_確定済みなら評価しない()
    {
        _condition.Result = true;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        var owner = CreateOwner();
        var attack = new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null);
        stopper.MarkPendingReleaseIfSatisfied(owner, attack);
        stopper.CommitPendingRelease();

        var callCountAfterCommit = _condition.CallCount;
        stopper.MarkPendingReleaseIfSatisfied(owner, attack);

        Assert.AreEqual(callCountAfterCommit, _condition.CallCount);
        Assert.IsFalse(stopper.HasPendingRelease);
    }

    // 予約済みの状態でCommitPendingReleaseを呼ぶと、確定(IsReleased=true)しtrueを返し、予約フラグは下りる
    [Test]
    public void CommitPendingRelease_予約済みなら確定してtrueを返す()
    {
        _condition.Result = true;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        stopper.MarkPendingReleaseIfSatisfied(CreateOwner(), new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        var result = stopper.CommitPendingRelease();

        Assert.IsTrue(result);
        Assert.IsTrue(stopper.IsReleased);
        Assert.IsFalse(stopper.HasPendingRelease);
    }

    // 予約が無い状態でCommitPendingReleaseを呼んでもfalseを返し、何も変化しない
    [Test]
    public void CommitPendingRelease_予約が無ければfalseを返し何もしない()
    {
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");

        var result = stopper.CommitPendingRelease();

        Assert.IsFalse(result);
        Assert.IsFalse(stopper.IsReleased);
    }

    // 確定を2回続けて呼んだ場合(二重確定)、2回目はfalseを返し状態も変化しない(べき等性)
    [Test]
    public void CommitPendingRelease_二回続けて呼ぶと二回目はfalseを返す()
    {
        _condition.Result = true;
        var stopper = new HpStopper(1, new[] { _condition }, "発動", "msg");
        stopper.MarkPendingReleaseIfSatisfied(CreateOwner(), new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));
        stopper.CommitPendingRelease();

        var secondResult = stopper.CommitPendingRelease();

        Assert.IsFalse(secondResult);
        Assert.IsTrue(stopper.IsReleased, "一度確定した状態は維持されるはず");
    }

    // 未解除の間、GetHpFloorはコンストラクタで渡したStopHpを返す
    [Test]
    public void GetHpFloor_未解除の間はStopHpを返す()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動", "msg");

        Assert.AreEqual(7, stopper.GetHpFloor());
    }

    // 解除確定後、GetHpFloorは0を返す(下限が撤廃される)
    [Test]
    public void GetHpFloor_解除確定後は0を返す()
    {
        _condition.Result = true;
        var stopper = new HpStopper(7, new[] { _condition }, "発動", "msg");
        stopper.MarkPendingReleaseIfSatisfied(CreateOwner(), new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));
        stopper.CommitPendingRelease();

        Assert.AreEqual(0, stopper.GetHpFloor());
    }

    // 予約されただけ(まだ確定していない)の状態では、GetHpFloorはまだStopHpのままで下限が撤廃されない
    // (解除の契機になった攻撃自体のダメージもStopHpで止めるための仕様)
    [Test]
    public void GetHpFloor_予約段階ではまだStopHpのまま()
    {
        _condition.Result = true;
        var stopper = new HpStopper(7, new[] { _condition }, "発動", "msg");
        stopper.MarkPendingReleaseIfSatisfied(CreateOwner(), new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));

        Assert.AreEqual(7, stopper.GetHpFloor());
    }

    // StopHp=0(境界値)でも例外を投げず、未解除時のGetHpFloorは0を返す
    [Test]
    public void GetHpFloor_StopHpが0でも例外を投げない()
    {
        var stopper = new HpStopper(0, new[] { _condition }, "発動", "msg");

        Assert.DoesNotThrow(() => stopper.GetHpFloor());
        Assert.AreEqual(0, stopper.GetHpFloor());
    }

    // コンストラクタで渡したActivationMessageがそのまま反映される
    [Test]
    public void Constructor_ActivationMessageがそのまま反映される()
    {
        var stopper = new HpStopper(5, new[] { _condition }, "発動した！", "解除された！");

        Assert.AreEqual("発動した！", stopper.ActivationMessage);
    }

    // TryActivateの初回呼び出しはtrueを返し、HasActivated/HasPendingActivationNoticeがtrueになる
    [Test]
    public void TryActivate_初回はtrueを返しHasActivatedとHasPendingActivationNoticeがtrueになる()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動した！", "解除された！");

        var result = stopper.TryActivate();

        Assert.IsTrue(result);
        Assert.IsTrue(stopper.HasActivated);
        Assert.IsTrue(stopper.HasPendingActivationNotice);
    }

    // 二回目以降のTryActivateはfalseを返し、状態も変化しない(冪等性)
    [Test]
    public void TryActivate_二回目以降はfalseを返し状態も変化しない()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動した！", "解除された！");
        stopper.TryActivate();
        stopper.ConsumePendingActivationNotice();

        var secondResult = stopper.TryActivate();

        Assert.IsFalse(secondResult);
        Assert.IsTrue(stopper.HasActivated, "一度発動した状態は維持されるはず");
        Assert.IsFalse(stopper.HasPendingActivationNotice, "二回目の呼び出しで通知未処理フラグが再度立ってはいけない");
    }

    // 発動直後(通知未処理)の状態でConsumePendingActivationNoticeを呼ぶと、trueを返しHasPendingActivationNoticeがfalseに戻る
    [Test]
    public void ConsumePendingActivationNotice_通知未処理ならtrueを返しフラグが下りる()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動した！", "解除された！");
        stopper.TryActivate();

        var result = stopper.ConsumePendingActivationNotice();

        Assert.IsTrue(result);
        Assert.IsFalse(stopper.HasPendingActivationNotice);
    }

    // そもそも発動していない状態でConsumePendingActivationNoticeを呼んでもfalseを返す
    [Test]
    public void ConsumePendingActivationNotice_そもそも未発動ならfalseを返す()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動した！", "解除された！");

        var result = stopper.ConsumePendingActivationNotice();

        Assert.IsFalse(result);
    }

    // 一度消費済みの状態で再度ConsumePendingActivationNoticeを呼んでもfalseを返す(冪等性)
    [Test]
    public void ConsumePendingActivationNotice_既に消費済みならfalseを返す()
    {
        var stopper = new HpStopper(7, new[] { _condition }, "発動した！", "解除された！");
        stopper.TryActivate();
        stopper.ConsumePendingActivationNotice();

        var secondResult = stopper.ConsumePendingActivationNotice();

        Assert.IsFalse(secondResult);
    }

    static CharacterStatus CreateOwner() =>
        new CharacterStatus("enemy", "Enemy", null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: 100);

    // HpStopper.MarkPendingReleaseIfSatisfiedへ渡された呼び出し回数・引数を記録し、
    // 戻り値を外部から制御できるテスト用の解除条件
    class StubReleaseCondition : HpStopperReleaseCondition
    {
        public bool Result;
        public int CallCount;
        public CharacterStatus LastOwner;
        public HpStopperAttackInfo LastAttack;

        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack)
        {
            CallCount++;
            LastOwner = owner;
            LastAttack = attack;
            return Result;
        }
    }
}
