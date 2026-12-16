using NUnit.Framework;

// HpStopperManagerが、解除条件へ渡す攻撃の情報(HpStopperAttackInfo)を対象ごとに正しく組み立てるかを検証する。
// 合計ダメージ・ヒット数、止まってからの同じ属性の累計ヒット数(累計はHpStopperが持つ。D-282)、攻撃者・持ち主の状態効果(D-281)。
// 根拠: Spec-Documents システム/Battle/敵ギミック/HPストッパーの解除条件.md「ゲームとしての仕様」「解除条件に渡る攻撃の情報」「気をつける点」、
//       システム/Battle/敵ギミック/HPストッパー.md「全体の流れ」(発動済みの段だけ、ヒット数を累計してから解除条件を評価)
// 組み立ての前提(フィールド名・コンストラクタ)は HpStopperBattleFixture と ReleaseConditionTestHelper の冒頭コメントを参照。
// 敵はHP1000・止まるHP500。600の一撃で止まる(この一撃の評価はまだ止まる前なので行われない)
public class HpStopperManager_AttackInfo_Test
{
    HpStopperBattleFixture _f;
    RecordingReleaseCondition _recorder;

    [SetUp]
    public void SetUp()
    {
        _f = new HpStopperBattleFixture();
        _recorder = _f.CreateRecorder(false);
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, _recorder));
    }

    [TearDown]
    public void TearDown()
    {
        _f.Dispose();
    }

    void ActivateStopper() => _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600);

    // 合計ダメージは、この攻撃でこの敵が受けたヒットのダメージの合計になる
    [Test]
    public void 合計ダメージはこの攻撃で受けたヒットのダメージの合計()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 70, 80, 60);

        Assert.AreEqual(210, _recorder.LastAttack.TotalDamage);
    }

    // ヒット数は、この攻撃でこの敵が受けたヒットの数になる
    [Test]
    public void ヒット数はこの攻撃で受けたヒットの数()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 70, 80, 60);

        Assert.AreEqual(3, _recorder.LastAttack.HitCount);
    }

    // 合計ダメージは止められた分も含めた計算上のダメージ: HPが止まっていて減らなくても、要求に載ったダメージの合計がそのまま入る
    [Test]
    public void 合計ダメージはHPストッパーで止められた分も含む()
    {
        ActivateStopper();
        Assert.AreEqual(500, _f.Enemy.CurrentHp.CurrentValue, "前提: HPが止まるHPで止まっていない");

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 300);

        Assert.AreEqual(300, _recorder.LastAttack.TotalDamage);
        Assert.AreEqual(500, _f.Enemy.CurrentHp.CurrentValue, "前提: 解除条件を満たしていないのにHPが減った");
    }

    // 同じヒットで別の対象(プレイヤー)が受けたダメージは、この敵の合計・ヒット数に入らない
    [Test]
    public void 別の対象が受けたダメージは合計に入らない()
    {
        ActivateStopper();

        _f.Play(new AbilityMotionRequest(_f.Player.Id, "全体攻撃", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 30), new AbilityHitTargetDamage(_f.Player, 50) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Player, 40) }),
        }, AttributeType.None, AttackType.Ranged));

        Assert.AreEqual(30, _recorder.LastAttack.TotalDamage);
        Assert.AreEqual(1, _recorder.LastAttack.HitCount);
    }

    // 回復のヒットは合計ダメージにもヒット数にも入らない
    [Test]
    public void 回復のヒットは合計ダメージとヒット数に入らない()
    {
        ActivateStopper();

        _f.Play(new AbilityMotionRequest(_f.Player.Id, "攻撃", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 40, isHeal: true) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 30) }),
        }, AttributeType.Water, AttackType.Magic));

        Assert.AreEqual(30, _recorder.LastAttack.TotalDamage);
        Assert.AreEqual(1, _recorder.LastAttack.HitCount);
    }

    // 回復のヒットは同じ属性の累計ヒット数にも入らない
    [Test]
    public void 回復のヒットは累計ヒット数に入らない()
    {
        ActivateStopper();

        _f.Play(new AbilityMotionRequest(_f.Player.Id, "攻撃", "motion", new[]
        {
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 40, isHeal: true) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(_f.Enemy, 30) }),
        }, AttributeType.Water, AttackType.Magic));

        Assert.AreEqual(1, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 累計ヒット数は評価の前に進む: 止まってから最初の攻撃(水2ヒット)の評価では、その攻撃の分を足した2が載る
    [Test]
    public void 累計ヒット数はこの攻撃の分を足した後の値()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);

        Assert.AreEqual(2, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 累計ヒット数は技をまたいで足される: 水2ヒット(水刃)の後に水2ヒットで、2回目の評価には4が載る
    [Test]
    public void 累計ヒット数は技をまたいで足される()
    {
        ActivateStopper();
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);

        Assert.AreEqual(4, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 累計は属性ごと: 水2ヒットの後の火1ヒットの評価には、火の累計(1)が載る
    [Test]
    public void 累計ヒット数は属性ごとに数える_別の属性の評価にはその属性の累計が載る()
    {
        ActivateStopper();
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);

        _f.PlayerAttacksEnemy(AttributeType.Fire, AttackType.Magic, 10);

        Assert.AreEqual(1, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 累計は属性ごと: 間に火属性のヒットを挟んでも、水の累計は水のヒットだけで進む(水2→火1→水1で水の累計3)
    [Test]
    public void 累計ヒット数は属性ごとに数える_別の属性を挟んでも同じ属性の累計は続く()
    {
        ActivateStopper();
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);
        _f.PlayerAttacksEnemy(AttributeType.Fire, AttackType.Magic, 10);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.AreEqual(3, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 止まる前に受けた水のヒットは累計に入らない: 止まる前に水1ヒット→600で止める→水1ヒットで累計1
    [Test]
    public void 止まる前に受けたヒットは累計に入らない()
    {
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.AreEqual(1, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 止めた攻撃自身のヒットは数えない: 水属性の一撃で止めた後、水1ヒットの評価には1が載る(止めた一撃の分を含まない)
    [Test]
    public void 止めた攻撃自身のヒットは累計に入らない()
    {
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 600);

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.AreEqual(1, _recorder.LastAttack.CumulativeAttributeHitCount);
    }

    // 止まる前の攻撃では解除条件そのものを評価しない(止めた一撃も含む)
    [Test]
    public void 止まる前の攻撃では解除条件を評価しない()
    {
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);
        ActivateStopper();

        Assert.AreEqual(0, _recorder.CallCount);
    }

    // 攻撃の属性・攻撃タイプは技の属性・攻撃タイプがそのまま載る
    [Test]
    public void 属性と攻撃タイプは技の値が載る()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.Thunder, AttackType.Ranged, 10);

        Assert.AreEqual(AttributeType.Thunder, _recorder.LastAttack.Attribute);
        Assert.AreEqual(AttackType.Ranged, _recorder.LastAttack.AttackType);
    }

    // 攻撃者の状態効果: 攻撃したキャラ(要求の行為者)に付いているデバフが、攻撃者の状態効果のビューから見える
    [Test]
    public void 攻撃者の状態効果は行為者に付いているものが見える()
    {
        ActivateStopper();
        var oil = _f.CreateEffect<DebuffDataAsset>("粘性オイル");
        _f.Effects.TryApply(_f.Player.Id, oil);
        _recorder.WatchedDebuffId = oil.Id;

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        Assert.IsTrue(_recorder.LastAttackerHadWatchedDebuff);
    }

    // 攻撃者にデバフが付いていなければ、攻撃者の状態効果のビューにもデバフは無い
    [Test]
    public void 攻撃者にデバフが無ければビューにも無い()
    {
        ActivateStopper();

        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 10);

        Assert.AreEqual(0, _recorder.LastAttackerDebuffCount);
    }

    // 持ち主の状態効果: ストッパーを持つ敵自身に付いているバフが、持ち主の状態効果のビューから見える
    [Test]
    public void 持ち主の状態効果は敵自身に付いているものが見える()
    {
        ActivateStopper();
        _f.Effects.TryApply(_f.Enemy.Id, _f.CreateEffect<BuffDataAsset>("追い風"));

        _f.PlayerAttacksEnemy(AttributeType.Wind, AttackType.Magic, 10);

        Assert.AreEqual(1, _recorder.LastOwnerBuffCount);
    }

    // 持ち主の状態効果と攻撃者の状態効果は取り違えない: 攻撃者(プレイヤー)に付いたバフは持ち主のビューに出ない
    [Test]
    public void 攻撃者に付いたバフは持ち主のビューに出ない()
    {
        ActivateStopper();
        _f.Effects.TryApply(_f.Player.Id, _f.CreateEffect<BuffDataAsset>("加速"));

        _f.PlayerAttacksEnemy(AttributeType.Wind, AttackType.Magic, 10);

        Assert.AreEqual(0, _recorder.LastOwnerBuffCount);
    }

    // 解除された段の累計は次の段に引き継がない: 1段目で水3ヒット累計して解除→2段目で止まった後の水1ヒットには1が載る
    [Test]
    public void 解除された段の累計は次の段に引き継がない()
    {
        _f.Dispose();
        _f = new HpStopperBattleFixture();
        var first = _f.CreateRecorder(false);
        var second = _f.CreateRecorder(false);
        _f.Build(1000, 100f, HpStopperBattleFixture.Stage(500, first), HpStopperBattleFixture.Stage(250, second));
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 600); // 1段目で止める
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10, 10);
        first.Result = true;
        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10); // 1段目の解除を予約(水の累計3)
        _f.Manager.CommitPendingReleases();
        _f.PlayerAttacksEnemy(AttributeType.None, AttackType.Melee, 300); // 2段目で止める

        _f.PlayerAttacksEnemy(AttributeType.Water, AttackType.Melee, 10);

        Assert.AreEqual(1, second.LastAttack.CumulativeAttributeHitCount);
    }
}
