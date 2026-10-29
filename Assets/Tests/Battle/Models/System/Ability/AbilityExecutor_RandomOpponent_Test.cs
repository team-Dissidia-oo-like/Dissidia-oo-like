using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// ランダムな対象への複数回攻撃(AbilityTarget.RandomOpponent)を AbilityExecutor.Execute が正しく展開することの検証。
// 根拠: チケット#322の実装方針、Spec-Documents システム/アビリティ実行.md「ランダムな相手への複数回攻撃」、
//       設計判断/アビリティ実行.md D-201(AbilityTargetに値を足す。選ぶのはExecuteが受け取るIRandomSource)・
//       D-202(発動時にダメージを積算して見積もり、実際のHPは見ない)、D-148・D-188・D-212〜D-214・D-225・D-227・D-228
// 設計書・実装方針から決めきれず、こう仮定した点:
// - AbilityTarget.RandomOpponent は末尾に足される新しい値(未実装のためコンパイルエラーになるのは想定内)
// - 1発ごとの選び方は random.Next(まだ倒れていない候補の数) の戻り値を、候補(相手チームの生存者を characters の並び順に並べたもの)の添字にする。
//   候補は発ごとに、見積もりで倒れた相手を除いて数え直す。クリティカルの判定は従来どおり Next(100)
//   (テストの乱数 PickAndRollRandomSource は、maxExclusive が100の呼び出しをクリティカル用、それ以外を相手選び用として別々の列から返す)
// - 見積もりで倒れる境界は「積算した残りHPが0以下」(D-202)。ちょうど0になる相手も外れる
// - 乱数を使い切った後の呼び出し(全員が倒れる見積もりになった後の発など)は、引くか引かないかが仕様に無いので、テストは引いたかどうかを問わない
// 共通の数値: 使用者の攻撃力20・威力20・対象の守備力0・耐性なし → 1発40(クリティカルなら60)。全員HP1000
public class AbilityExecutor_RandomOpponent_Test
{
    const int Damage = CriticalBattleFixture.NormalDamage;

    CriticalBattleFixture _f;
    ReductionBattleFixture _base;
    AbilityMotionState _state;
    CounterAssets _counterAssets;
    CharacterStatus _user;       // 使う側(敵0)
    List<CharacterStatus> _players; // 相手チームの候補(味方0〜2)。この並び順が候補の添字
    List<CharacterStatus> _enemies;

    [SetUp]
    public void SetUp()
    {
        _f = CriticalBattleFixture.Create(playerCount: 3, enemyCount: 3);
        _base = _f.Base;
        _state = new AbilityMotionState();
        _counterAssets = new CounterAssets();
        _enemies = _base.Enemies;
        _players = _base.Players;
        _user = _enemies[0];
        _user.Attack = CriticalBattleFixture.UserAttack;
    }

    [TearDown]
    public void TearDown()
    {
        _counterAssets.Dispose();
        _f.Dispose();
    }

    // ---- ヒット数と1人ずつの内訳 ----

    // ヒット数は攻撃回数と同じで、どのヒットの TargetDamages も1人ぶんだけ
    [TestCase(1)]
    [TestCase(4)]
    public void Execute_ヒット数は攻撃回数で各ヒットの対象は1人ずつ(int attackCount)
    {
        var request = Execute(Ability(attackCount), _user, new PickAndRollRandomSource()).Request;

        Assert.AreEqual(attackCount, request.Hits.Count);
        Assert.IsTrue(request.Hits.All(h => h.TargetDamages.Count == 1), "1発の内訳は1人ずつのはず");
    }

    // 1発のダメージは、選ばれた1人ぶんの通常の式(威力20+攻撃力20-守備力0=40)
    [Test]
    public void Execute_1発のダメージは選ばれた相手への通常の計算になる()
    {
        var request = Execute(Ability(2), _user, new PickAndRollRandomSource(picks: new[] { 1, 2 })).Request;

        CollectionAssert.AreEqual(new[] { Damage, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // ---- 相手の選び方(乱数の添字) ----

    // 乱数の返した添字は、生きている候補(相手チームを characters の並び順に並べたもの)の添字として使われる
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Execute_乱数の添字で候補の並び順の相手が選ばれる(int index)
    {
        var request = Execute(Ability(1), _user, new PickAndRollRandomSource(picks: new[] { index })).Request;

        Assert.AreSame(_players[index], HitTargets(request).Single());
    }

    // 1発ごとに乱数を引き直して選ぶ: 添字 2,0,1,0 は味方2,味方0,味方1,味方0の順になり、乱数は候補数(3)の範囲で毎発引かれる
    [Test]
    public void Execute_1発ごとに乱数を引いて選び直す()
    {
        var random = new PickAndRollRandomSource(picks: new[] { 2, 0, 1, 0 });

        var request = Execute(Ability(4), _user, random).Request;

        CollectionAssert.AreEqual(new[] { _players[2], _players[0], _players[1], _players[0] }, HitTargets(request));
        CollectionAssert.AreEqual(new[] { 3, 3, 3, 3 }, random.PickCalls);
    }

    // 相手チームの生存者の中から選ぶ: 使用者の味方(敵チーム)は候補に入らない(添字2は味方2であって、敵2ではない)
    [Test]
    public void Execute_使用者と同じチームのキャラは候補に入らない()
    {
        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 1, 2 })).Request;

        Assert.IsTrue(HitTargets(request).All(t => t.Team == CharacterTeam.Player));
    }

    // 味方が使うときは、候補は敵チーム(敵0〜2)になる
    [Test]
    public void Execute_味方が使うと候補は敵チームになる()
    {
        var player = _players[0];
        player.Attack = CriticalBattleFixture.UserAttack;

        var request = Execute(Ability(3), player, new PickAndRollRandomSource(picks: new[] { 1, 2, 0 })).Request;

        CollectionAssert.AreEqual(new[] { _enemies[1], _enemies[2], _enemies[0] }, HitTargets(request));
    }

    // ---- 重複あり ----

    // 同じ添字が続けば、同じ相手が連続して選ばれる(重複あり)。毎発40ダメージが同じ相手に付く
    [Test]
    public void Execute_同じ相手が連続して選ばれうる()
    {
        var request = Execute(Ability(4), _user, new PickAndRollRandomSource(picks: new[] { 1, 1, 1, 1 })).Request;

        Assert.IsTrue(HitTargets(request).All(t => t == _players[1]));
        CollectionAssert.AreEqual(new[] { Damage, Damage, Damage, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // ---- 戦闘不能の相手は最初から候補に入らない ----

    // 戦闘不能(HP0)の相手は最初から候補に入らない: 味方1が戦闘不能なら候補は[味方0, 味方2]の2人で、乱数は2の範囲で引かれる
    [Test]
    public void Execute_戦闘不能の相手は最初から候補に入らない()
    {
        _players[1].SetCurrentHp(0);
        var random = new PickAndRollRandomSource(picks: new[] { 1, 0, 1 });

        var request = Execute(Ability(3), _user, random).Request;

        CollectionAssert.AreEqual(new[] { _players[2], _players[0], _players[2] }, HitTargets(request));
        CollectionAssert.AreEqual(new[] { 2, 2, 2 }, random.PickCalls);
    }

    // ---- 生存者が1人・0人 ----

    // 生存者が1人だけなら、全発がその1人に当たる(候補は1人なので乱数の範囲は1)
    [Test]
    public void Execute_生存者が1人だけなら全発がその1人に当たる()
    {
        _players[0].SetCurrentHp(0);
        _players[1].SetCurrentHp(0);
        var random = new PickAndRollRandomSource();

        var request = Execute(Ability(3), _user, random).Request;

        Assert.IsTrue(HitTargets(request).All(t => t == _players[2]));
        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, random.PickCalls);
    }

    // 生存者が0人でも例外にならず、ヒット数は攻撃回数のまま、どのヒットも対象が空になる
    [Test]
    public void Execute_生存者が0人でも例外にならずヒット数はそのままで対象は空になる()
    {
        foreach (var player in _players)
        {
            player.SetCurrentHp(0);
        }

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource()).Request;

        Assert.AreEqual(3, request.Hits.Count);
        Assert.IsTrue(request.Hits.All(h => h.TargetDamages.Count == 0));
    }

    // ---- 倒れる見積もりの相手は以降の候補から外れる(D-202) ----

    // 積算した残りHPがちょうど0になる相手(HP40に40ダメージ)は、2発目の候補から外れる。
    // 1ダメージ残る相手(HP41)は外れず、同じ添字0でまた同じ相手が選ばれる。乱数の範囲も候補数に合わせて変わる
    [TestCase(40, 1, 2)]
    [TestCase(41, 0, 3)]
    [TestCase(1, 1, 2)]
    public void Execute_1発目で倒れる見積もりの相手は2発目の候補から外れる(int hp, int expectedSecondIndex, int expectedSecondCandidateCount)
    {
        _players[0].SetCurrentHp(hp);
        var random = new PickAndRollRandomSource(picks: new[] { 0, 0 });

        var request = Execute(Ability(2), _user, random).Request;

        CollectionAssert.AreEqual(new[] { _players[0], _players[expectedSecondIndex] }, HitTargets(request));
        CollectionAssert.AreEqual(new[] { 3, expectedSecondCandidateCount }, random.PickCalls);
    }

    // 残りHPは発ごとに積算する: HP50の相手は1発目(残り10)では外れず、2発目(残り-30)で当たった後に外れる。3発目の添字0は次の候補(味方1)になる
    [Test]
    public void Execute_ダメージを積算して倒れた発の次から候補を外す()
    {
        _players[0].SetCurrentHp(50);

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 0 })).Request;

        CollectionAssert.AreEqual(new[] { _players[0], _players[0], _players[1] }, HitTargets(request));
    }

    // 積算に使うのは軽減後のダメージ: HP30の相手に気合(30%軽減。40→28)が付いていれば1発目で倒れず(残り2)、2発目も同じ相手に当たる
    [Test]
    public void Execute_倒れる見積もりは軽減後のダメージで積算する()
    {
        _players[0].SetCurrentHp(30);
        _f.Give(_players[0], _base.CreateFocus());

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 0 })).Request;

        CollectionAssert.AreEqual(new[] { _players[0], _players[0], _players[1] }, HitTargets(request));
        CollectionAssert.AreEqual(new[] { 28, Damage, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // 倒れる見積もりの相手は、倒れたその発のダメージは満額の見積もりで付く(HPが足りなくても40のまま)
    [Test]
    public void Execute_倒れる発のダメージは残りHPで頭打ちにならない()
    {
        _players[0].SetCurrentHp(10);

        var request = Execute(Ability(1), _user, new PickAndRollRandomSource(picks: new[] { 0 })).Request;

        Assert.AreEqual(Damage, request.Hits[0].TargetDamages.Single().Damage);
    }

    // ---- 全員倒れる見積もりになった後 ----

    // 全員が倒れる見積もりになった後の発は TargetDamages が空で、ヒット数は攻撃回数のまま。
    // 味方0,1,2(HP40)を順に倒すと、4・5発目は誰にも当たらない
    [Test]
    public void Execute_全員倒れる見積もりの後の発は対象が空でヒット数は変わらない()
    {
        foreach (var player in _players)
        {
            player.SetCurrentHp(40);
        }

        var request = Execute(Ability(5), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 0 })).Request;

        Assert.AreEqual(5, request.Hits.Count);
        CollectionAssert.AreEqual(new CharacterStatus[] { _players[0], _players[1], _players[2], null, null }, HitTargets(request));
    }

    // 生存者が1人でHP40なら、1発目で倒れる見積もりになり、2発目以降は空
    [Test]
    public void Execute_生存者が1人で1発目に倒れる見積もりなら2発目以降は空()
    {
        _players[0].SetCurrentHp(0);
        _players[1].SetCurrentHp(0);
        _players[2].SetCurrentHp(40);

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource()).Request;

        CollectionAssert.AreEqual(new CharacterStatus[] { _players[2], null, null }, HitTargets(request));
    }

    // ---- 実際のHPは Execute では減らない ----

    // Execute の後でも、実際のHPは減っていない(見積もりで倒れた相手のHPも、ヒットの反映までそのまま)
    [Test]
    public void Execute_実際のHPは減らない()
    {
        foreach (var player in _players)
        {
            player.SetCurrentHp(40);
        }

        Execute(Ability(4), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 0, 0 }));

        Assert.IsTrue(_players.All(p => p.CurrentHp.CurrentValue == 40), "ExecuteではHPを変えないはず");
    }

    // ヒットの反映(NotifyHit)で初めて、その発に当たった相手のHPが減る
    [Test]
    public void NotifyHit_当たった相手のHPだけ減る()
    {
        Execute(Ability(2), _user, new PickAndRollRandomSource(picks: new[] { 2, 2 }));

        _state.NotifyHit();

        Assert.AreEqual(ReductionBattleFixture.Hp - Damage, _players[2].CurrentHp.CurrentValue);
        Assert.AreEqual(ReductionBattleFixture.Hp, _players[0].CurrentHp.CurrentValue);
        Assert.AreEqual(ReductionBattleFixture.Hp, _players[1].CurrentHp.CurrentValue);
    }

    // ---- 狙う相手(FocusTarget) ----

    // 狙う相手は1発目に選ばれた相手(2発目以降に別の相手が選ばれても変わらない)
    [Test]
    public void Execute_狙う相手は1発目に選ばれた相手になる()
    {
        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 2, 0, 1 })).Request;

        Assert.AreSame(_players[2], request.FocusTarget);
    }

    // ---- デバフ・追加効果の対象 ----

    // デバフは実際に当たった相手だけに付く(重複なし)。当たらなかった相手(味方2)には付かない
    [Test]
    public void Execute_デバフは当たった相手だけに付いて当たらなかった相手には付かない()
    {
        var debuff = _base.CreateDebuff("テストデバフ");
        var ability = Ability(4);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { debuff };

        Execute(ability, _user, new PickAndRollRandomSource(picks: new[] { 1, 1, 0, 1 }));

        Assert.IsTrue(_base.Has(_players[0], debuff));
        Assert.IsTrue(_base.Has(_players[1], debuff));
        Assert.IsFalse(_base.Has(_players[2], debuff), "当たらなかった相手には付かないはず");
        Assert.AreEqual(1, _base.Manager.GetActiveEffects(_players[1].Id).Count(e => e.Asset == debuff), "2回当たっても1つだけのはず");
    }

    // デバフを付ける順は、1発目に選ばれた相手が先頭(味方1 → 味方0)
    [Test]
    public void Execute_デバフは1発目に選ばれた相手から先に付く()
    {
        var debuff = _base.CreateDebuff("テストデバフ");
        var ability = Ability(3);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { debuff };

        Execute(ability, _user, new PickAndRollRandomSource(picks: new[] { 1, 0, 1 }));

        var first = _base.Manager.GetActiveEffects(_players[1].Id).Single(e => e.Asset == debuff);
        var second = _base.Manager.GetActiveEffects(_players[0].Id).Single(e => e.Asset == debuff);
        Assert.Less(first.AppliedOrder, second.AppliedOrder);
    }

    // 倒れる見積もりになった相手も、実際に当たったのでデバフは付く
    [Test]
    public void Execute_倒れる見積もりの相手にもデバフは付く()
    {
        var debuff = _base.CreateDebuff("テストデバフ");
        var ability = Ability(2);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { debuff };
        _players[0].SetCurrentHp(40);

        Execute(ability, _user, new PickAndRollRandomSource(picks: new[] { 0, 0 }));

        Assert.IsTrue(_base.Has(_players[0], debuff));
    }

    // 全員倒れる見積もりの後の空の発は、誰にもデバフを増やさない(当たった相手だけ)
    [Test]
    public void Execute_誰にも当たらなかった相手にはデバフが付かない()
    {
        var debuff = _base.CreateDebuff("テストデバフ");
        var ability = Ability(3);
        ability.TriggeredDebuffs = new DebuffDataAsset[] { debuff };
        _players[0].SetCurrentHp(0);
        _players[1].SetCurrentHp(0);
        _players[2].SetCurrentHp(40);

        Execute(ability, _user, new PickAndRollRandomSource());

        Assert.IsTrue(_base.Has(_players[2], debuff));
        Assert.IsFalse(_base.Has(_players[0], debuff));
        Assert.IsFalse(_base.Has(_players[1], debuff));
    }

    // 追加効果の対象も、実際に当たった相手(重複なし、1発目の相手が先頭)。味方1,味方1,味方0 なら [味方1, 味方0]
    [Test]
    public void Execute_追加効果の対象は当たった相手で重複なし1発目の相手が先頭()
    {
        var ability = _f.Track(ScriptableObject.CreateInstance<TrackingAbilityDataAsset>());
        ability.Name = "追加効果つき";
        ability.Power = CriticalBattleFixture.Power;
        ability.AttackCount = 3;
        ability.Target = AbilityTarget.RandomOpponent;

        var request = Execute(ability, _user, new PickAndRollRandomSource(picks: new[] { 1, 1, 0 })).Request;
        Assert.IsNotNull(request.AdditionalEffect, "追加効果を持つアビリティなので要求に入るはず");
        request.AdditionalEffect.Invoke();

        Assert.AreEqual(1, ability.CallCount);
        CollectionAssert.AreEqual(new[] { _players[1].Id, _players[0].Id }, ability.LastTargetIds);
    }

    // ---- かばう ----

    // かばうは Single だけ: かばうが付いた相手が選ばれても、騎士にすり替わらず、かばう組も入らない。ダメージは選ばれた相手の守備力で計算される
    [Test]
    public void Execute_かばうが付いていてもかばわれない()
    {
        var covered = _players[0];
        var coverer = _players[2];
        covered.Defense = 10f;
        _f.Give(covered, _f.CreateCoverBuff(), coverer);

        var request = Execute(Ability(1), _user, new PickAndRollRandomSource(picks: new[] { 0 })).Request;

        Assert.AreSame(covered, request.Hits[0].TargetDamages.Single().Target);
        Assert.AreEqual(Damage - 10, request.Hits[0].TargetDamages.Single().Damage, "かばわれたなら騎士の守備力0で40になるはず");
        Assert.IsNull(request.Cover);
        Assert.AreSame(covered, request.FocusTarget);
    }

    // ---- クリティカル・軽減・弱点(選ばれた相手ごとに既存と同じ計算) ----

    // クリティカルは1発ごとに、選ばれた1人に対して判定する(Next(100)を1発に1回)。判定を通った発だけ1.5倍(60)でIsCriticalが立つ
    [Test]
    public void Execute_クリティカルは選ばれた相手に対して1発ごとに判定される()
    {
        _f.Give(_user, _f.CreateCriticalRateBuff("率", 0.4f, onlyWhenTargetHasNoBuffs: false));
        var random = new PickAndRollRandomSource(picks: new[] { 0, 1 }, criticalRolls: new[] { 0, 99 });

        var request = Execute(Ability(2), _user, random).Request;

        var hits = request.Hits.Select(h => h.TargetDamages.Single()).ToArray();
        CollectionAssert.AreEqual(new[] { CriticalBattleFixture.CriticalDamage, Damage }, hits.Select(h => h.Damage).ToArray());
        CollectionAssert.AreEqual(new[] { true, false }, hits.Select(h => h.IsCritical).ToArray());
        CollectionAssert.AreEqual(new[] { 100, 100 }, random.CriticalCalls);
    }

    // クリティカル率は選ばれた相手ごとに決まる(天性の銃使い: バフが1つも付いていない相手にだけ+40%)。
    // バフ持ちの味方0への発は率0%で通常、バフの無い味方1への発は判定を通ればクリティカルになる
    [Test]
    public void Execute_クリティカル率は選ばれた相手ごとに決まる()
    {
        _f.Give(_user, _f.CreateTenseiGunner());
        _f.Give(_players[0], _base.CreateBuff("相手のバフ"));
        var random = new PickAndRollRandomSource(picks: new[] { 0, 1, 1 }, criticalRolls: new[] { 0, 99 });

        var request = Execute(Ability(3), _user, random).Request;

        var hits = request.Hits.Select(h => h.TargetDamages.Single()).ToArray();
        CollectionAssert.AreEqual(new[] { false, true, false }, hits.Select(h => h.IsCritical).ToArray());
        CollectionAssert.AreEqual(new[] { Damage, CriticalBattleFixture.CriticalDamage, Damage }, hits.Select(h => h.Damage).ToArray());
    }

    // 被ダメージ軽減は選ばれた相手ごとに掛かる: 気合(30%軽減。次の1ヒットだけ)の味方1は、1回目が28、同じ相手に2回目が当たると外れて40。気合の無い味方0は40
    [Test]
    public void Execute_気合は選ばれた相手の最初の1発だけに掛かる()
    {
        _f.Give(_players[1], _base.CreateFocus());

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 1, 1, 0 })).Request;

        CollectionAssert.AreEqual(new[] { 28, Damage, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // 解除されない軽減(反撃の構え5%)は、選ばれた相手が持っていれば毎発掛かる(40 → 38)。持っていない相手は40
    [Test]
    public void Execute_反撃の構えの軽減は選ばれた相手の毎発に掛かる()
    {
        _f.Give(_players[0], _base.CreateCounterStance());

        var request = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 1 })).Request;

        CollectionAssert.AreEqual(new[] { 38, 38, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // 弱点は選ばれた相手の耐性で決まる: 火が弱点(耐性-0.5)の味方1に当たった発だけ、ダメージ60でIsWeaknessが立つ
    [Test]
    public void Execute_弱点は選ばれた相手の耐性で決まる()
    {
        WeaknessTestHelper.SetResistance(_players[1], AttributeType.Fire, -0.5f);
        var ability = _base.CreateAbility(AbilityTarget.RandomOpponent, CriticalBattleFixture.Power, attackCount: 2, attribute: AttributeType.Fire);

        var request = Execute(ability, _user, new PickAndRollRandomSource(picks: new[] { 0, 1 })).Request;

        var hits = request.Hits.Select(h => h.TargetDamages.Single()).ToArray();
        CollectionAssert.AreEqual(new[] { false, true }, hits.Select(h => h.IsWeakness).ToArray());
        CollectionAssert.AreEqual(new[] { Damage, 60 }, hits.Select(h => h.Damage).ToArray());
    }

    // 守備力・耐性は選ばれた相手のものを使う(守備10の味方0は30、守備0の味方1は40)
    [Test]
    public void Execute_守備力は選ばれた相手のものが使われる()
    {
        _players[0].Defense = 10f;

        var request = Execute(Ability(2), _user, new PickAndRollRandomSource(picks: new[] { 0, 1 })).Request;

        CollectionAssert.AreEqual(new[] { Damage - 10, Damage }, request.Hits.Select(h => h.TargetDamages.Single().Damage).ToArray());
    }

    // ---- 乱数を渡さない(null) ----

    // random が null でも動く: 各発は生きている相手1人に当たり、戦闘不能の相手には当たらない(本番用の乱数で選ばれる)
    [Test]
    public void Execute_乱数がnullでも生きている相手1人ずつに当たる()
    {
        _players[1].SetCurrentHp(0);

        var request = Execute(Ability(20), _user, random: null).Request;

        Assert.AreEqual(20, request.Hits.Count);
        Assert.IsTrue(request.Hits.All(h => h.TargetDamages.Count == 1), "1発の内訳は1人ずつのはず");
        Assert.IsTrue(HitTargets(request).All(t => t == _players[0] || t == _players[2]), "戦闘不能の相手には当たらないはず");
    }

    // ---- 予約(反撃・トラップの誘発) ----

    // 反撃の予約は実際に当たった相手だけに取る(1人1件。同じ相手に2発当たっても1件)。当たらなかった反撃の構えの持ち主は予約されない
    [Test]
    public void Execute_反撃の予約は当たった相手に1人1件取られる()
    {
        GiveCounterStance(_players[0]);
        GiveCounterStance(_players[1]);
        GiveCounterStance(_players[2]);

        var reservations = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 1 })).Reservations;

        CollectionAssert.AreEquivalent(new[] { _players[0], _players[1] }, reservations.Counters.Select(c => c.Counterer).ToArray());
        Assert.IsTrue(reservations.Counters.All(c => c.Attacker == _user));
    }

    // 反撃の構えを持たない相手に当たっても予約は入らない
    [Test]
    public void Execute_反撃の構えを持たない相手に当たっても反撃の予約は入らない()
    {
        GiveCounterStance(_players[0]);

        var reservations = Execute(Ability(2), _user, new PickAndRollRandomSource(picks: new[] { 1, 2 })).Reservations;

        Assert.AreEqual(0, reservations.Counters.Count);
    }

    // 倒れる見積もりの相手も、実際に当たったので反撃の予約は取られる(ダメージ量は問わない。D-228)
    [Test]
    public void Execute_倒れる見積もりの相手にも反撃の予約は取られる()
    {
        _players[0].SetCurrentHp(1);
        GiveCounterStance(_players[0]);

        var reservations = Execute(Ability(2), _user, new PickAndRollRandomSource(picks: new[] { 0, 0 })).Reservations;

        CollectionAssert.AreEqual(new[] { _players[0] }, reservations.Counters.Select(c => c.Counterer).ToArray());
    }

    // 絶対の大魔導士を持つ使用者のトラップの誘発の予約は、実際に当たった相手のトラップだけ(トラップ1つにつき1件)。当たらなかった相手のトラップは入らない
    [Test]
    public void Execute_トラップの誘発の予約は当たった相手のトラップだけ()
    {
        _f.Give(_user, CreateTrapTriggerBuff());
        var trap0 = _base.CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 10f, powerMultiplier: 1f);
        var trap2 = _base.CreateTrap("（トラップ）コメット", TrapScope.AllOfTeam, basePower: 10f, powerMultiplier: 1f);
        _f.Give(_players[0], trap0, _user);
        _f.Give(_players[2], trap2, _user);

        var reservations = Execute(Ability(3), _user, new PickAndRollRandomSource(picks: new[] { 0, 0, 1 })).Reservations;

        Assert.AreEqual(1, reservations.TrapTriggers.Count);
        Assert.AreSame(_players[0], reservations.TrapTriggers[0].Bearer);
        Assert.AreSame(trap0, reservations.TrapTriggers[0].Trap.Asset);
    }

    // ---- helpers ----

    AbilityDataAsset Ability(int attackCount) =>
        _base.CreateAbility(AbilityTarget.RandomOpponent, CriticalBattleFixture.Power, attackCount);

    (AbilityReservations Reservations, AbilityMotionRequest Request) Execute(
        AbilityDataAsset ability, CharacterStatus user, IRandomSource random, CharacterStatus selectedTarget = null)
    {
        AbilityMotionRequest? received = null;
        using var subscription = _state.OnMotionRequested.Subscribe(r => received = r);
        var reservations = AbilityExecutor.Execute(
            ability, user, _base.Characters, _base.Manager, _base.SpecialParameterManager, _base.TurnOrderCalculator, _state, selectedTarget, random);
        Assert.IsTrue(received.HasValue, "RequestMotionが呼ばれていない");
        return (reservations, received.Value);
    }

    // 発ごとの対象(1人ずつ)。誰にも当たらない発は null
    static CharacterStatus[] HitTargets(AbilityMotionRequest request) =>
        request.Hits.Select(h => h.TargetDamages.Count == 0 ? null : h.TargetDamages.Single().Target).ToArray();

    void GiveCounterStance(CharacterStatus owner) =>
        _f.Give(owner, _counterAssets.CreateCounterStance(_counterAssets.CreateCounterAbility()));

    TrapTriggerBuffDataAsset CreateTrapTriggerBuff()
    {
        var asset = _f.Track(ScriptableObject.CreateInstance<TrapTriggerBuffDataAsset>());
        asset.Name = "絶対の大魔導士";
        asset.DurationTurns = 5;
        asset.Frame = EffectFrame.Gold;
        return asset;
    }

    // 相手選び用(Next(100)以外)とクリティカル判定用(Next(100))の乱数を、別々の列から返す。
    // 列を使い切った後は、相手選びは0、クリティカルは99(外れ)を返す。範囲外の値を返すように指定されたらテストを失敗させる
    class PickAndRollRandomSource : IRandomSource
    {
        readonly Queue<int> _picks;
        readonly Queue<int> _criticalRolls;

        // 相手選びで Next が呼ばれたときの maxExclusive(= そのときの候補数)を順に記録したもの
        public List<int> PickCalls { get; } = new();
        // クリティカル判定で Next(100) が呼ばれた回数ぶんの maxExclusive
        public List<int> CriticalCalls { get; } = new();

        public PickAndRollRandomSource(int[] picks = null, int[] criticalRolls = null)
        {
            _picks = new Queue<int>(picks ?? Array.Empty<int>());
            _criticalRolls = new Queue<int>(criticalRolls ?? Array.Empty<int>());
        }

        public double NextDouble() => throw new NotSupportedException();

        public int Next(int maxExclusive)
        {
            if (maxExclusive == 100)
            {
                CriticalCalls.Add(maxExclusive);
                return _criticalRolls.Count > 0 ? _criticalRolls.Dequeue() : 99;
            }

            PickCalls.Add(maxExclusive);
            if (_picks.Count == 0)
            {
                return 0;
            }
            var value = _picks.Dequeue();
            Assert.That(value, Is.InRange(0, maxExclusive - 1), "テストが返す添字が、そのときの候補数の範囲外");
            return value;
        }
    }

    // 追加効果の呼び出し回数と、渡された対象のIDを記録するアビリティ
    class TrackingAbilityDataAsset : AbilityDataAsset
    {
        public int CallCount { get; private set; }
        public List<string> LastTargetIds { get; private set; }

        public override void ApplyAdditionalEffect(
            string userId,
            IReadOnlyList<string> targetIds,
            StatusEffectManager statusEffectManager,
            TurnOrderCalculator turnOrderCalculator,
            IReadOnlyList<CharacterStatus> characters,
            IRandomSource random)
        {
            CallCount++;
            LastTargetIds = targetIds.ToList();
        }
    }
}
