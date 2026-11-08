using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 敵AIの予測(PredictDamagePerHit・PredictTotalDamage)が、その技が付けるデバフ(TriggeredDebuffs)を付けた後の対象で計算され、
// 実際に撃ったときのダメージとずれないこと、そして予測しても本物の状態を変えないことの検証(ticket-395)。
// 根拠: Spec-Documents システム/アビリティ実行.md「技自身のデバフが効く時点」(敵AIの「倒せる」判定の予測にも、その技が付けるデバフを含める。
//       断る・同名の上書き・枠・相互排他も実際の付与と同じに通し、実際の状態は変えない)・登場クラス AbilityExecutor/IAbilityContext・やらないこと、
//       設計判断/アビリティ実行.md D-269(写しへ本物の TryApply で付ける)・ゲートで落とした候補(予測でも RandomOpponent の技はデバフを含めない)、
//       システム/敵AI/発動条件.md(そのアビリティが相手に付けるデバフも、付けた後の状態で予測する)
// 比較のしかた: 予測値はリテラルで比べず、同じ状態から実際に Execute したときの要求に載ったダメージと比べる。
// 予測は状態を変えない前提なので、同じ対戦で「予測 → Execute」の順に呼べば、どちらも撃つ前の状態から計算したものになる。
// 設計書から決めきれず、こう仮定した点:
// - PredictDamagePerHit・PredictTotalDamage のシグネチャは従来のまま(AbilityDataAsset, CharacterStatus user, CharacterStatus target, IAbilityContext)。
//   デバフを付けた後の対象は、渡した IAbilityContext(本物の AbilityContext)の PredictTarget から内部で得る
// - 敵AIの判定を想定し、使用者は敵・対象は味方
public class AbilityExecutor_PredictTriggeredDebuff_Test
{
    TriggeredDebuffBattleFixture _f;
    HyoizanDebuffTestAssets _hyoizan;
    CharacterStatus _enemy;  // 予測する側(使用者)
    CharacterStatus _target; // デバフを付けられる側

    [SetUp]
    public void SetUp()
    {
        _f = TriggeredDebuffBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _hyoizan = new HyoizanDebuffTestAssets();
        _enemy = _f.Enemies[0];
        _target = _f.Players[0];
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _f.Dispose();
    }

    // ---- 予測と実際が一致する ----

    // 守備力ダウンを付ける技の1発の予測は、実際に撃ったときの1発目のダメージと一致する
    [Test]
    public void PredictDamagePerHit_守備力ダウンを付ける技は実際の1発目と一致する()
    {
        var ability = _f.CreateAttack(debuffs: _f.CreateDefenseDown());

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target)[0], predicted);
    }

    // 守備力ダウンを付ける技の予測は、デバフを持たない同じ技の予測より大きい(予測にデバフが入っている)
    [Test]
    public void PredictDamagePerHit_守備力ダウンを付ける技はデバフ無しの同じ技より大きく予測される()
    {
        var context = _f.CreateContext(_enemy);

        var withDebuff = AbilityExecutor.PredictDamagePerHit(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _enemy, _target, context);
        var withoutDebuff = AbilityExecutor.PredictDamagePerHit(_f.CreateAttack(), _enemy, _target, context);

        Assert.Greater(withDebuff, withoutDebuff);
    }

    // 多段ヒットの技の合計の予測は、実際に撃ったときの全ヒットの合計と一致する
    [Test]
    public void PredictTotalDamage_守備力ダウンを付ける多段ヒットの技は実際の合計と一致する()
    {
        var ability = _f.CreateAttack(attackCount: 3, debuffs: _f.CreateDefenseDown());

        var predicted = AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target).Sum(), predicted);
    }

    // 耐性ダウン(水)を付ける水属性の技の予測は、下がった耐性で計算され、実際の1発目と一致する
    [Test]
    public void PredictDamagePerHit_耐性ダウンを付ける技は下がった耐性で計算され実際と一致する()
    {
        var ability = _f.CreateAttack(attribute: AttributeType.Water, debuffs: _f.CreateResistanceDown(AttributeType.Water));

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target)[0], predicted);
    }

    // 被ダメージを増やすデバフ(青龍の威圧)を付ける技の予測は、その倍率を含み、実際の1発目と一致する
    [Test]
    public void PredictDamagePerHit_被ダメージを増やすデバフを付ける技は実際と一致する()
    {
        var ability = _f.CreateAttack(debuffs: _hyoizan.CreateSeiryu());

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target)[0], predicted);
    }

    // ---- 付与の規則も実際と同じに通す ----

    // 聖なる護りでデバフを断る相手への予測は、デバフを含めない(デバフ無しの同じ技の予測と同じ)
    [Test]
    public void PredictDamagePerHit_付与を断る相手にはデバフを含めない()
    {
        _f.Give(_target, _f.Base.CreateHolyProtection());
        var context = _f.CreateContext(_enemy);

        var withDebuff = AbilityExecutor.PredictDamagePerHit(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _enemy, _target, context);
        var withoutDebuff = AbilityExecutor.PredictDamagePerHit(_f.CreateAttack(), _enemy, _target, context);

        Assert.AreEqual(withoutDebuff, withDebuff);
    }

    // 同じデバフが既に付いている相手への予測は、同名の上書きとして扱い二重に数えない(実際の1発目と一致する)
    [Test]
    public void PredictDamagePerHit_同じデバフが既に付いている相手には二重に数えない()
    {
        var debuff = _f.CreateDefenseDown();
        _f.Give(_target, debuff, _enemy);
        var ability = _f.CreateAttack(debuffs: debuff);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target)[0], predicted);
    }

    // 相互排他: 青龍の威圧を持つ相手に濡鳥の怨念を付ける技の予測は、青龍の威圧が消えた後の状態で計算され、実際と一致する
    [Test]
    public void PredictDamagePerHit_相互排他で消える側の効果を外した状態で予測する()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _enemy);
        var ability = _f.CreateAttack(attribute: AttributeType.Wind, debuffs: nureba);

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.IsFalse(_f.Has(_target, seiryu), "前提: 実際に撃つと青龍の威圧は消えるはず");
        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target)[0], predicted);
    }

    // 枠あふれ: その技のデバフが気合(無枠)を追い出す相手への合計の予測は、気合を含めない(実際の合計と一致する)
    [Test]
    public void PredictTotalDamage_デバフで追い出される気合は予測に含めない()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount - 1; i++)
        {
            _f.Give(_target, _f.Base.CreateBuff($"埋め草{i}", frame: EffectFrame.Silver));
        }
        var focus = _f.Base.CreateReductionBuff("気合", 0.3f, true, 3);
        focus.Frame = EffectFrame.None;
        _f.Give(_target, focus);
        var ability = _f.CreateAttack(debuffs: _f.Base.CreateDebuff("目印のデバフ", EffectFrame.None));

        var predicted = AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, _f.CreateContext(_enemy));
        var actual = _f.Execute(ability, _enemy, _target);

        Assert.IsFalse(_f.Has(_target, focus), "前提: 実際に撃つと気合は追い出されるはず");
        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, _target).Sum(), predicted);
    }

    // ---- RandomOpponent は例外 ----

    // 1発ごとに相手を選び直す技(RandomOpponent)は、実際にもその技のヒットにデバフが効かないので、予測にも含めない(実際の1発目と一致する)
    [Test]
    public void PredictDamagePerHit_RandomOpponentの技はデバフを含めず実際と一致する()
    {
        using var single = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var enemy = single.Enemies[0];
        var target = single.Players[0];
        var ability = single.CreateAttack(AbilityTarget.RandomOpponent, debuffs: single.CreateDefenseDown());

        var predicted = AbilityExecutor.PredictDamagePerHit(ability, enemy, target, single.CreateContext(enemy));
        var actual = single.Execute(ability, enemy);

        Assert.AreEqual(TriggeredDebuffBattleFixture.Damages(actual, target)[0], predicted);
    }

    // ---- 本物の状態を変えない ----

    // 予測しても、本物の対象にデバフは付かない
    [Test]
    public void PredictTotalDamage_本物の対象にデバフを付けない()
    {
        var debuff = _f.CreateDefenseDown();

        AbilityExecutor.PredictTotalDamage(_f.CreateAttack(debuffs: debuff), _enemy, _target, _f.CreateContext(_enemy));

        Assert.IsFalse(_f.Has(_target, debuff));
    }

    // 予測しても、本物の対象の守備力は変わらない
    [Test]
    public void PredictTotalDamage_本物の対象の守備力を変えない()
    {
        var before = _target.Defense;

        AbilityExecutor.PredictTotalDamage(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _enemy, _target, _f.CreateContext(_enemy));

        Assert.AreEqual(before, _target.Defense);
    }

    // 予測しても、本物の対象の属性耐性は変わらない
    [Test]
    public void PredictTotalDamage_本物の対象の耐性を変えない()
    {
        var before = _target.GetAttributeResistance(AttributeType.Water);

        AbilityExecutor.PredictTotalDamage(
            _f.CreateAttack(attribute: AttributeType.Water, debuffs: _hyoizan.CreateNureba()), _enemy, _target, _f.CreateContext(_enemy));

        Assert.AreEqual(before, _target.GetAttributeResistance(AttributeType.Water));
    }

    // 相互排他で消える側の効果(青龍の威圧)も、予測では本物から消えない
    [Test]
    public void PredictTotalDamage_相互排他で消える側の効果を本物から消さない()
    {
        var (nureba, seiryu) = _hyoizan.CreatePair();
        _f.Give(_target, seiryu, _enemy);

        AbilityExecutor.PredictTotalDamage(_f.CreateAttack(debuffs: nureba), _enemy, _target, _f.CreateContext(_enemy));

        Assert.IsTrue(_f.Has(_target, seiryu));
    }

    // 枠あふれで追い出される効果(気合)も、予測では本物から消えない
    [Test]
    public void PredictTotalDamage_枠あふれで追い出される効果を本物から消さない()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount - 1; i++)
        {
            _f.Give(_target, _f.Base.CreateBuff($"埋め草{i}", frame: EffectFrame.Silver));
        }
        var focus = _f.Base.CreateReductionBuff("気合", 0.3f, true, 3);
        focus.Frame = EffectFrame.None;
        _f.Give(_target, focus);

        AbilityExecutor.PredictTotalDamage(_f.CreateAttack(debuffs: _f.Base.CreateDebuff("目印のデバフ", EffectFrame.None)), _enemy, _target, _f.CreateContext(_enemy));

        Assert.IsTrue(_f.Has(_target, focus));
    }

    // 予測しても、効果一覧が変わったことの通知(EffectsChanged)は流れない
    [Test]
    public void PredictTotalDamage_効果一覧の変更通知を流さない()
    {
        var notified = new List<string>();
        using var subscription = _f.Manager.EffectsChanged.Subscribe(notified.Add);

        AbilityExecutor.PredictTotalDamage(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _enemy, _target, _f.CreateContext(_enemy));

        CollectionAssert.IsEmpty(notified);
    }

    // 同じ予測を2回続けて呼んでも同じ値になる(1回目の予測のデバフが残って2回目に重ならない)
    [Test]
    public void PredictTotalDamage_続けて呼んでも同じ値になる()
    {
        var ability = _f.CreateAttack(attackCount: 2, debuffs: _f.CreateDefenseDown());
        var context = _f.CreateContext(_enemy);

        var first = AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, context);
        var second = AbilityExecutor.PredictTotalDamage(ability, _enemy, _target, context);

        Assert.AreEqual(first, second);
    }

    // ---- 「倒せる」判定(CanDefeatConditionDataAsset) ----

    // 守備力ダウンを付ける技は、実際に撃ったときの合計とちょうど同じ現在HPの相手を倒せると判定する(デバフ無しの合計では足りない相手)
    [Test]
    public void CanDefeat_デバフを付けた後の合計がちょうど現在HPなら倒せる()
    {
        var ability = _f.CreateAttack(attackCount: 2, debuffs: _f.CreateDefenseDown());
        var (actualTotal, plainTotal) = MeasureTotalsOnTwin(ability);
        Assert.Greater(actualTotal, plainTotal, "前提: デバフを付けた後の合計の方が大きいはず");
        _target.SetCurrentHp(actualTotal);

        Assert.IsTrue(IsCanDefeatSatisfied(ability));
    }

    // 実際に撃ったときの合計より現在HPが1多い相手は、倒せないと判定する(境界)
    [Test]
    public void CanDefeat_デバフを付けた後の合計より現在HPが1多ければ倒せない()
    {
        var ability = _f.CreateAttack(attackCount: 2, debuffs: _f.CreateDefenseDown());
        var (actualTotal, _) = MeasureTotalsOnTwin(ability);
        _target.SetCurrentHp(actualTotal + 1);

        Assert.IsFalse(IsCanDefeatSatisfied(ability));
    }

    bool IsCanDefeatSatisfied(AbilityDataAsset ability)
    {
        var condition = UnityEngine.ScriptableObject.CreateInstance<CanDefeatConditionDataAsset>();
        try
        {
            var aliveOpponents = _f.Players.Where(p => p.IsAlive).ToList();
            return condition.IsSatisfied(new AbilityActivationContext(_enemy, ability, aliveOpponents, _f.CreateContext(_enemy)));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(condition);
        }
    }

    // 同じ前提の別の対戦で ability とデバフ無しの同じ技を実際に撃ち、それぞれの全ヒットの合計を返す(_f の状態には触れない)
    (int actualTotal, int plainTotal) MeasureTotalsOnTwin(AbilityDataAsset ability)
    {
        using var twin = TriggeredDebuffBattleFixture.Create(playerCount: 2, enemyCount: 1);
        var plain = twin.Execute(twin.CreateAttack(attackCount: ability.AttackCount), twin.Enemies[0], twin.Players[0]);
        var plainTotal = TriggeredDebuffBattleFixture.Damages(plain, twin.Players[0]).Sum();
        var actual = twin.Execute(ability, twin.Enemies[0], twin.Players[1]);
        var actualTotal = TriggeredDebuffBattleFixture.Damages(actual, twin.Players[1]).Sum();
        return (actualTotal, plainTotal);
    }
}
