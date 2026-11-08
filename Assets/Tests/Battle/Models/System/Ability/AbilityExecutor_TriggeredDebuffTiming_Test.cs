using System.Linq;
using NUnit.Framework;

// 技自身のデバフ(TriggeredDebuffs)が、その技のダメージ計算より前に付き、その技自身のヒットから効くことの検証(ticket-395)。
// 根拠: Spec-Documents システム/アビリティ実行.md「技自身のデバフが効く時点」「属性弱点」「ランダムな相手への複数回攻撃」・登場クラス AbilityExecutor、
//       設計判断/アビリティ実行.md D-267(TriggeredDebuffs は予約と TriggeredBuffs の付与の後、ヒットの計算の前に付ける。RandomOpponent だけは計算の後)、
//       システム/状態効果/憑依斬のデバフ.md(憑依斬自身のヒットから効く)
// 比較のしかた: ダメージ値はリテラルで比べず、同じ前提のもう1つの対戦(_twin)で
// 「同じデバフを手で先に付けておいた相手に、デバフを持たない同じ技を撃ったときの値」を作り、それと一致することを確かめる。
// 設計書から決めきれず、こう仮定した点:
// - 「頭上のアイコンが出るのも同じ時点」はViewの見え方の話なので、ここでは検証しない(付与の通知 EffectsChanged の時点は従来どおり Execute の中)
public class AbilityExecutor_TriggeredDebuffTiming_Test
{
    TriggeredDebuffBattleFixture _f;    // 実際に技を撃つ対戦
    TriggeredDebuffBattleFixture _twin; // 比較相手(デバフを手で先に付けておく)を作る、同じ前提の対戦
    HyoizanDebuffTestAssets _hyoizan;

    [SetUp]
    public void SetUp()
    {
        _f = TriggeredDebuffBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _twin = TriggeredDebuffBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _hyoizan = new HyoizanDebuffTestAssets();
    }

    [TearDown]
    public void TearDown()
    {
        _hyoizan.Dispose();
        _twin.Dispose();
        _f.Dispose();
    }

    // ---- その技自身のヒットに効く ----

    // 守備力ダウンを付ける単体攻撃の1ヒット目は、守備力ダウンを手で先に付けた相手へデバフ無しの同じ技を撃ったときと同じダメージになる
    [Test]
    public void Execute_守備力ダウンは付けた技自身の1ヒット目から効く()
    {
        var debuff = _f.CreateDefenseDown();
        _twin.Give(_twin.Enemies[0], debuff, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);

        var actual = _f.Execute(_f.CreateAttack(debuffs: debuff), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // 守備力ダウンを付ける技のダメージは、デバフを持たない同じ技を同じ相手に撃ったときより大きい(その技から効いている)
    [Test]
    public void Execute_守備力ダウンを付ける技はデバフ無しの同じ技より大きいダメージになる()
    {
        var withoutDebuff = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);

        var actual = _f.Execute(_f.CreateAttack(debuffs: _f.CreateDefenseDown()), _f.Players[0], _f.Enemies[0]);

        Assert.Greater(
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0])[0],
            TriggeredDebuffBattleFixture.Damages(withoutDebuff, _twin.Enemies[0])[0]);
    }

    // 多段ヒットの技では、1ヒット目だけでなく全ヒットに、その技が付けた守備力ダウンが効く
    [Test]
    public void Execute_多段ヒットでは全ヒットにその技のデバフが効く()
    {
        var debuff = _f.CreateDefenseDown();
        _twin.Give(_twin.Enemies[0], debuff, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(attackCount: 3), _twin.Players[0], _twin.Enemies[0]);

        var actual = _f.Execute(_f.CreateAttack(attackCount: 3, debuffs: debuff), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // 憑依斬(濡鳥)のように水属性の3ヒットで濡鳥の怨念(水耐性ダウン)を付けると、3ヒットとも下がった水耐性で計算される
    [Test]
    public void Execute_濡鳥の怨念の水耐性ダウンは憑依斬自身の3ヒットに乗る()
    {
        var nureba = _hyoizan.CreateNureba();
        _twin.Give(_twin.Enemies[0], nureba, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(attackCount: 3, attribute: AttributeType.Water), _twin.Players[0], _twin.Enemies[0]);

        var actual = _f.Execute(_f.CreateAttack(attackCount: 3, attribute: AttributeType.Water, debuffs: nureba), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // 青龍の威圧の被ダメージ増加も、それを付けた技自身のヒットに掛かる(風耐性の影響を除くため無属性で撃つ)
    [Test]
    public void Execute_青龍の威圧の被ダメージ増加は付けた技自身のヒットに掛かる()
    {
        var seiryu = _hyoizan.CreateSeiryu();
        _twin.Give(_twin.Enemies[0], seiryu, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);

        var actual = _f.Execute(_f.CreateAttack(debuffs: seiryu), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // 全体攻撃では、当たった全員に付いたデバフが、それぞれのヒットに効く
    [Test]
    public void Execute_全体攻撃では当たった全員のヒットにその技のデバフが効く()
    {
        var debuff = _f.CreateDefenseDown();
        foreach (var enemy in _twin.Enemies)
        {
            _twin.Give(enemy, debuff, _twin.Players[0]);
        }
        var expected = _twin.Execute(_twin.CreateAttack(AbilityTarget.All), _twin.Players[0]);

        var actual = _f.Execute(_f.CreateAttack(AbilityTarget.All, debuffs: debuff), _f.Players[0]);

        CollectionAssert.AreEqual(
            _twin.Enemies.Select(e => TriggeredDebuffBattleFixture.Damages(expected, e)[0]).ToArray(),
            _f.Enemies.Select(e => TriggeredDebuffBattleFixture.Damages(actual, e)[0]).ToArray());
    }

    // 同じデバフが既に付いている相手に撃っても、同名の上書きになるので二重には効かない(1つ付いた状態のダメージと同じ)
    [Test]
    public void Execute_同じデバフが既に付いている相手には二重に効かない()
    {
        var debuff = _f.CreateDefenseDown();
        _twin.Give(_twin.Enemies[0], debuff, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);
        _f.Give(_f.Enemies[0], debuff, _f.Players[0]);

        var actual = _f.Execute(_f.CreateAttack(debuffs: debuff), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // ---- 弱点 ----

    // 耐性0の相手に、濡鳥の怨念を付ける水属性の技を撃つと、下がった耐性(0未満)で見るので、その技の全ヒットが弱点を突いたことになる
    [Test]
    public void Execute_耐性0の相手に水耐性を下げる水属性の技を撃つと全ヒットに弱点の印が付く()
    {
        Assert.IsFalse(_f.Enemies[0].IsWeakTo(AttributeType.Water), "前提: 撃つ前は水が弱点ではない");

        var actual = _f.Execute(_f.CreateAttack(attackCount: 3, attribute: AttributeType.Water, debuffs: _hyoizan.CreateNureba()), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(new[] { true, true, true }, TriggeredDebuffBattleFixture.WeaknessFlags(actual, _f.Enemies[0]));
    }

    // 技の属性とは別の属性の耐性を下げるデバフでは、その技は弱点を突いたことにならない(濡鳥の怨念は水だけを下げる)
    [Test]
    public void Execute_技の属性と別の属性を下げるデバフでは弱点の印が付かない()
    {
        var actual = _f.Execute(_f.CreateAttack(attribute: AttributeType.Fire, debuffs: _hyoizan.CreateNureba()), _f.Players[0], _f.Enemies[0]);

        CollectionAssert.AreEqual(new[] { false }, TriggeredDebuffBattleFixture.WeaknessFlags(actual, _f.Enemies[0]));
    }

    // ---- 付かない・追い出される ----

    // 聖なる護りでデバフを断られた相手には効かない(デバフを持たない同じ技を、同じく聖なる護りを持つ相手に撃ったときと同じダメージ)
    [Test]
    public void Execute_付与を断られた相手にはその技のデバフが効かない()
    {
        _twin.Give(_twin.Enemies[0], _twin.Base.CreateHolyProtection());
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);
        _f.Give(_f.Enemies[0], _f.Base.CreateHolyProtection());
        var debuff = _f.CreateDefenseDown();

        var actual = _f.Execute(_f.CreateAttack(debuffs: debuff), _f.Players[0], _f.Enemies[0]);

        Assert.IsFalse(_f.Has(_f.Enemies[0], debuff), "前提: デバフは断られて付いていないはず");
        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // 枠があふれて、その技のデバフが相手の気合(無枠)を追い出したら、その技のヒットにはもう気合の軽減が掛からない
    [Test]
    public void Execute_デバフで枠があふれて追い出された気合はその技のヒットに掛からない()
    {
        var marker = _f.Base.CreateDebuff("目印のデバフ", EffectFrame.None);
        // 比較相手: 同じ9つの埋め草と目印のデバフを持ち、気合を持たない相手に、デバフ無しの同じ技を撃つ
        FillSlots(_twin, _twin.Enemies[0], StatusEffectManager.MaxSlotCount - 1);
        _twin.Give(_twin.Enemies[0], marker, _twin.Players[0]);
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Players[0], _twin.Enemies[0]);
        // 実際: 9つの埋め草(銀枠)と、一番新しい無枠の気合で10枠が満杯の相手に、目印のデバフ(無枠)を付ける技を撃つ
        FillSlots(_f, _f.Enemies[0], StatusEffectManager.MaxSlotCount - 1);
        var focus = _f.Base.CreateReductionBuff("気合", 0.3f, true, 3);
        focus.Frame = EffectFrame.None;
        _f.Give(_f.Enemies[0], focus);
        Assert.AreEqual(StatusEffectManager.MaxSlotCount, _f.Manager.GetActiveEffects(_f.Enemies[0].Id).Count, "前提: 枠が満杯のはず");

        var actual = _f.Execute(_f.CreateAttack(debuffs: marker), _f.Players[0], _f.Enemies[0]);

        Assert.IsFalse(_f.Has(_f.Enemies[0], focus), "前提: 気合は追い出されているはず");
        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, _f.Enemies[0]));
    }

    // ---- かばう ----

    // 敵の単体攻撃が騎士にかばわれたとき、その技のデバフは騎士に付き、騎士が受けるヒットに効く
    [Test]
    public void Execute_かばわれたときはかばうキャラが受けるヒットにその技のデバフが効く()
    {
        var debuff = _f.CreateDefenseDown();
        var knight = _f.Players[1];
        _twin.Give(_twin.Players[1], debuff, _twin.Enemies[0]);
        var expected = _twin.Execute(_twin.CreateAttack(), _twin.Enemies[0], _twin.Players[1]);
        _f.Give(_f.Players[0], _f.Base.CreateBuff("かばう", BuffCategory.Cover), knight);

        var actual = _f.Execute(_f.CreateAttack(debuffs: debuff), _f.Enemies[0], _f.Players[0]);

        Assert.AreSame(knight, actual.Hits[0].TargetDamages.Single().Target, "前提: 騎士がかばっているはず");
        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, _twin.Players[1]),
            TriggeredDebuffBattleFixture.Damages(actual, knight));
    }

    // ---- 1発ごとに相手を選び直す技(RandomOpponent)だけは例外 ----

    // RandomOpponent の技のデバフは計算の後に付くので、その技自身のヒットには効かない(デバフ無しの同じ技と同じダメージ)
    [Test]
    public void Execute_RandomOpponentの技のデバフはその技自身のヒットには効かない()
    {
        // 相手が1人だけなら、どの発もその相手に当たる
        using var single = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        using var singleTwin = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var expected = singleTwin.Execute(singleTwin.CreateAttack(AbilityTarget.RandomOpponent, attackCount: 2), singleTwin.Players[0]);

        var actual = single.Execute(single.CreateAttack(AbilityTarget.RandomOpponent, attackCount: 2, debuffs: single.CreateDefenseDown()), single.Players[0]);

        CollectionAssert.AreEqual(
            TriggeredDebuffBattleFixture.Damages(expected, singleTwin.Enemies[0]),
            TriggeredDebuffBattleFixture.Damages(actual, single.Enemies[0]));
    }

    // RandomOpponent の技のデバフも、撃った後には当たった相手に付いている
    [Test]
    public void Execute_RandomOpponentの技のデバフは撃った後に当たった相手に付く()
    {
        using var single = TriggeredDebuffBattleFixture.Create(playerCount: 1, enemyCount: 1);
        var debuff = single.CreateDefenseDown();

        single.Execute(single.CreateAttack(AbilityTarget.RandomOpponent, attackCount: 2, debuffs: debuff), single.Players[0]);

        Assert.IsTrue(single.Has(single.Enemies[0], debuff));
    }

    // holder に、名前の違う銀枠のバフを count 個付けて枠を埋める
    static void FillSlots(TriggeredDebuffBattleFixture fixture, CharacterStatus holder, int count)
    {
        for (var i = 0; i < count; i++)
        {
            fixture.Give(holder, fixture.Base.CreateBuff($"埋め草{i}", frame: EffectFrame.Silver));
        }
    }
}
