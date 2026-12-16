using NUnit.Framework;
using UnityEngine;

// CharacterStatus.ApplyDamageは、HpStopperが未設定/解除済みなら下限0、発動中(未解除)ならStopHpを
// 下回らないようクランプする。このテストではHpStopperのランタイム状態そのものではなく、
// ApplyDamageがGetHpFloor()の値をどうHP反映へ使うかに焦点を当てて検証する。
public class CharacterStatus_Test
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

    // HpStopperが未設定(null)の場合、従来通りHPは0まで減少する
    [Test]
    public void ApplyDamage_HpStopper未設定なら0まで減少する()
    {
        var character = CreateCharacter(maxHp: 100);

        character.ApplyDamage(150);

        Assert.AreEqual(0, character.CurrentHp.CurrentValue);
    }

    // HpStopperが未解除の場合、ダメージが大きくてもStopHpを下回らない
    [Test]
    public void ApplyDamage_HpStopper未解除ならStopHpを下回らない()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "msg");

        character.ApplyDamage(1000);

        Assert.AreEqual(30, character.CurrentHp.CurrentValue);
    }

    // StopHpちょうどに達するダメージ(境界値)でも正しくStopHpで止まる
    [Test]
    public void ApplyDamage_ちょうどStopHpに達する場合も境界値として正しく止まる()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "msg");

        character.ApplyDamage(70); // 100 -> 30 ちょうど

        Assert.AreEqual(30, character.CurrentHp.CurrentValue);
    }

    // StopHpに達しない程度の小さいダメージでは、通常通りそのまま減少する(クランプが働かない)
    [Test]
    public void ApplyDamage_StopHpに達しない場合は通常通り減少する()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "msg");

        character.ApplyDamage(20);

        Assert.AreEqual(80, character.CurrentHp.CurrentValue);
    }

    // HpStopperが解除済み(IsReleased)の場合、下限は0に戻りStopHpを下回って減少できる
    [Test]
    public void ApplyDamage_HpStopper解除済みなら0まで減少できる()
    {
        var character = CreateCharacter(maxHp: 100);
        var stopper = new HpStopper(30, new[] { _condition }, "発動", "msg");
        _condition.Result = true;
        stopper.MarkPendingReleaseIfSatisfied(character, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));
        stopper.CommitPendingRelease();
        character.HpStopper = stopper;

        character.ApplyDamage(1000);

        Assert.AreEqual(0, character.CurrentHp.CurrentValue);
    }

    // 予約済み(HasPendingRelease)だが未確定(IsReleased=false)の段階では、
    // 解除の契機になった攻撃自体のダメージもまだStopHpで止まる(仕様通り)
    [Test]
    public void ApplyDamage_解除予約中でもまだ確定前はStopHpで止まる()
    {
        var character = CreateCharacter(maxHp: 100);
        var stopper = new HpStopper(30, new[] { _condition }, "発動", "msg");
        _condition.Result = true;
        stopper.MarkPendingReleaseIfSatisfied(character, new HpStopperAttackInfo(AttributeType.Fire, AttackType.Melee, 0, 0, 0, null, null));
        character.HpStopper = stopper;

        character.ApplyDamage(1000);

        Assert.AreEqual(30, character.CurrentHp.CurrentValue);
    }

    // 複数回に分けてダメージを与えても、StopHpで繰り返し止まり続ける(べき等性)
    [Test]
    public void ApplyDamage_複数回ダメージを与えてもStopHpで止まり続ける()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動", "msg");

        character.ApplyDamage(50); // 100 -> 30
        character.ApplyDamage(50); // 30のまま
        character.ApplyDamage(50); // 30のまま

        Assert.AreEqual(30, character.CurrentHp.CurrentValue);
    }

    // 現在HPが既にStopHpより低い状態(通常のゲームプレイでは発生しないがSetCurrentHpで再現)で
    // ダメージを与えても、下限候補に現在HPを含めているため、StopHpへ回復するような誤動作は起きない
    [Test]
    public void ApplyDamage_現在HPが既にStopHpより低い場合はStopHpへ回復しない()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(50, new[] { _condition }, "発動", "msg");
        character.SetCurrentHp(10); // StopHp(50)より低い状態を強制的に作る

        character.ApplyDamage(5);

        Assert.AreEqual(10, character.CurrentHp.CurrentValue, "現在HPを下限の候補に含めているため、StopHpまで回復してはいけない");
    }

    // StopHp=0(境界値)の場合、HpStopper未解除でも実質0クランプと同じ挙動になる
    [Test]
    public void ApplyDamage_StopHpが0の場合は実質0クランプと同じ挙動になる()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(0, new[] { _condition }, "発動", "msg");

        character.ApplyDamage(1000);

        Assert.AreEqual(0, character.CurrentHp.CurrentValue);
    }

    // HPが初めてStopHpに達した場合、HpStopper.HasActivatedがtrueになる
    [Test]
    public void ApplyDamage_HPが初めてStopHpに達するとHpStopperが発動する()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動！", "msg");

        character.ApplyDamage(70); // 100 -> 30 ちょうど

        Assert.IsTrue(character.HpStopper.HasActivated);
        Assert.IsTrue(character.HpStopper.HasPendingActivationNotice);
    }

    // StopHpを飛び越える大ダメージでクランプされる場合も、反映後のHPがStopHp以下になっているため発動として扱われる
    [Test]
    public void ApplyDamage_StopHpを飛び越える大ダメージでも発動する()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動！", "msg");

        character.ApplyDamage(1000);

        Assert.IsTrue(character.HpStopper.HasActivated);
    }

    // StopHpにまだ1届いていない場合(境界値)は発動しない
    [Test]
    public void ApplyDamage_StopHpに一歩届かない場合は発動しない()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動！", "msg");

        character.ApplyDamage(69); // 100 -> 31、StopHpにあと1届かない

        Assert.IsFalse(character.HpStopper.HasActivated);
    }

    // 既に発動済みの状態で反映後HPがStopHp以下のままApplyDamageを再度呼んでも、通知未処理フラグが再び立ったりはしない(冪等性)
    [Test]
    public void ApplyDamage_既に発動済みなら再度呼んでも通知未処理フラグは再度立たない()
    {
        var character = CreateCharacter(maxHp: 100);
        character.HpStopper = new HpStopper(30, new[] { _condition }, "発動！", "msg");
        character.ApplyDamage(70); // 発動
        character.HpStopper.ConsumePendingActivationNotice(); // 通知済みの状態にしておく

        character.ApplyDamage(0); // 既に発動済みの状態でもう一度呼ぶ(反映後HPはStopHp以下のまま)

        Assert.IsFalse(character.HpStopper.HasPendingActivationNotice, "既に発動済みなのでTryActivateは何もしないはず");
    }

    // HpStopperがnull(未設定)の場合、発動判定の分岐に入っても例外を投げない
    [Test]
    public void ApplyDamage_HpStopperがnullでも例外を投げない()
    {
        var character = CreateCharacter(maxHp: 100);

        Assert.DoesNotThrow(() => character.ApplyDamage(10));
    }

    // コンストラクタで生成した直後のModelPrefabは未設定(null)である
    [Test]
    public void ModelPrefab_生成直後はnull()
    {
        var character = CreateCharacter(maxHp: 100);

        Assert.IsNull(character.ModelPrefab);
    }

    // ModelPrefabはオブジェクト初期化子(setter)で設定でき、設定したインスタンスがそのまま取得できる
    [Test]
    public void ModelPrefab_オブジェクト初期化子で設定した値がそのまま取得できる()
    {
        var prefab = new GameObject("ModelPrefab");
        try
        {
            var character = new CharacterStatus("enemy", "Enemy", null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: 100)
            {
                ModelPrefab = prefab,
            };

            Assert.AreSame(prefab, character.ModelPrefab);
        }
        finally
        {
            Object.DestroyImmediate(prefab);
        }
    }

    static CharacterStatus CreateCharacter(int maxHp) =>
        new CharacterStatus("enemy", "Enemy", null, CharacterTeam.Enemy, speed: 10f, attack: 10f, defense: 0f, maxHp: maxHp);

    // 戻り値を外部から制御できるテスト用の解除条件
    class StubReleaseCondition : HpStopperReleaseCondition
    {
        public bool Result;

        public override bool ShouldRelease(CharacterStatus owner, HpStopperAttackInfo attack) => Result;
    }
}
