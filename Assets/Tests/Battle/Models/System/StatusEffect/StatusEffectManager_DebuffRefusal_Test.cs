using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 聖なる護りが付いているキャラに、新しいデバフが付かないことの検証(StatusEffectManagerの付与の入口)。
// 根拠: Spec-Documents(ticket/320、PR #73) システム/状態効果/README.md(デバフを受け付けない効果・入れ替えでの扱い・TryApplyが偽を返す理由)、
//       システム/状態効果/個別効果.md(付与済みのデバフは消えない・バフは付く・トラップも受け付けない・何も表示されない)、
//       設計判断/状態効果/README.md D-199(TryApplyの最初と入れ替えの受け取りで、受ける側の効果に断るかを尋ねる)
// 設計書から決めきれず、こう仮定した点:
// - 断られたときの TryApply は false を返し、一覧を変えず、EffectsChanged も流さない
// - 「枠の判定より前」に断るので、満杯で金枠のデバフが銀枠や無枠を押し出せる状況でも、押し出さずに断る
// - 同名のデバフを後から付けようとしても、上書きも持続ターンのリセットも、付与の副作用(OnApplied)の再実行もしない
public class StatusEffectManager_DebuffRefusal_Test
{
    ReductionBattleFixture _f;
    CharacterStatus _target;  // 護りを持つ側
    CharacterStatus _giver;   // 付与者(味方)
    CharacterStatus _enemy;   // デバフを付けようとする側

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 2);
        _target = _f.Players[0];
        _giver = _f.Players[1];
        _enemy = _f.Enemies[0];
        _f.AssertParticipants(_target, _giver, _enemy, _f.Enemies[1]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // ---- 基本 ----

    // 護りが付いているキャラに新しいデバフを付けようとすると、付与に失敗(false)する
    [Test]
    public void TryApply_護りが付いているとデバフは失敗する()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        var result = _f.Manager.TryApply(_target.Id, _f.CreateDebuff("攻撃力ダウン"), _enemy);

        Assert.IsFalse(result);
    }

    // 断られたデバフは、一覧に入らない(枠が空いていても)
    [Test]
    public void TryApply_断られたデバフは一覧に入らない()
    {
        var holy = _f.CreateHolyProtection();
        _f.Manager.TryApply(_target.Id, holy, _giver);

        _f.Manager.TryApply(_target.Id, _f.CreateDebuff("攻撃力ダウン"), _enemy);

        CollectionAssert.AreEqual(new[] { holy }, _f.Manager.GetActiveEffects(_target.Id).Select(e => e.Asset).ToArray());
    }

    // 断られたとき、一覧が変わっていないので EffectsChanged は流れない
    [Test]
    public void TryApply_断られたときEffectsChangedは流れない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var changed = new List<string>();
        using var subscription = _f.Manager.EffectsChanged.Subscribe(id => changed.Add(id));

        _f.Manager.TryApply(_target.Id, _f.CreateDebuff("攻撃力ダウン"), _enemy);

        CollectionAssert.IsEmpty(changed);
    }

    // バフは護りが付いていても通常どおり付く
    [Test]
    public void TryApply_護りが付いていてもバフは付く()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var buff = _f.CreateBuff("加速");

        var result = _f.Manager.TryApply(_target.Id, buff, _giver);

        Assert.IsTrue(result, "TryApplyの戻り値");
        Assert.IsTrue(_f.Has(_target, buff), "一覧に入っている");
    }

    // 護りが付いていないキャラ(護りを持つキャラ以外)には、デバフが通常どおり付く
    [Test]
    public void TryApply_護りを持たないキャラにはデバフが付く()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var debuff = _f.CreateDebuff("攻撃力ダウン");

        var result = _f.Manager.TryApply(_giver.Id, debuff, _enemy);

        Assert.IsTrue(result, "TryApplyの戻り値");
        Assert.IsTrue(_f.Has(_giver, debuff), "一覧に入っている");
    }

    // 護りを付ける前に付いていたデバフは、護りが付いても消えない
    [Test]
    public void TryApply_付与済みのデバフは護りが付いても残る()
    {
        var debuff = _f.CreateDebuff("攻撃力ダウン");
        _f.Manager.TryApply(_target.Id, debuff, _enemy);

        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        Assert.IsTrue(_f.Has(_target, debuff));
    }

    // 付与済みのデバフの持続ターンは、護りが付いたあとも通常どおり減っていく
    [Test]
    public void TurnEnded_付与済みのデバフの持続ターンは護りの間も減る()
    {
        var debuff = _f.CreateDebuff("攻撃力ダウン", duration: 3);
        _f.Manager.TryApply(_target.Id, debuff, _enemy);
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.TurnManager.EndTurn(_target);

        Assert.AreEqual(2, _f.Manager.GetActiveEffects(_target.Id).Single(e => e.Asset == debuff).RemainingTurns);
    }

    // ---- 同名の重ねがけ ----

    // 付与済みと同名のデバフを護りの間に付けようとしても、上書きされず(同じアセットのまま)、持続ターンもリセットされない
    [Test]
    public void TryApply_同名のデバフは上書きもリセットもされない()
    {
        var existing = _f.CreateDebuff("攻撃力ダウン", duration: 3);
        _f.Manager.TryApply(_target.Id, existing, _enemy);
        _f.TurnManager.EndTurn(_target); // 残り2
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var newer = _f.CreateDebuff("攻撃力ダウン", duration: 5);

        var result = _f.Manager.TryApply(_target.Id, newer, _enemy);

        Assert.IsFalse(result, "TryApplyの戻り値");
        var active = _f.Manager.GetActiveEffects(_target.Id).Single(e => e.Name == "攻撃力ダウン");
        Assert.AreSame(existing, active.Asset, "アセットが入れ替わっていない");
        Assert.AreEqual(2, active.RemainingTurns, "持続ターンがリセットされていない");
    }

    // 同名のデバフを断られても、付与の副作用(攻撃力の低下)は二重にかからない
    [Test]
    public void TryApply_同名のデバフを断られても副作用は二重にかからない()
    {
        _target.Attack = 20f;
        _f.Manager.TryApply(_target.Id, _f.CreateAttackDown("攻撃力ダウン", 5f), _enemy);
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.Manager.TryApply(_target.Id, _f.CreateAttackDown("攻撃力ダウン", 5f), _enemy);

        Assert.AreEqual(15f, _target.Attack);
    }

    // 副作用を持つデバフ自体を断られたときは、副作用が起きない(攻撃力が下がらない)
    [Test]
    public void TryApply_断られた副作用付きデバフの副作用は起きない()
    {
        _target.Attack = 20f;
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);

        _f.Manager.TryApply(_target.Id, _f.CreateAttackDown("攻撃力ダウン", 5f), _enemy);

        Assert.AreEqual(20f, _target.Attack);
    }

    // ---- 枠が満杯のとき ----

    // 10枠が埋まった状態でも、金枠のデバフは(本来は無枠を押し出せるが)押し出さずに断られ、一覧は変わらない
    [Test]
    public void TryApply_満杯でも断られたデバフは何も押し出さない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var fillers = new List<BuffDataAsset>();
        for (var i = 0; i < StatusEffectManager.MaxSlotCount - 1; i++)
        {
            var filler = _f.CreateBuff($"無枠バフ{i}", frame: EffectFrame.None);
            fillers.Add(filler);
            _f.Manager.TryApply(_target.Id, filler, _giver);
        }
        Assert.AreEqual(StatusEffectManager.MaxSlotCount, _f.Manager.GetActiveEffects(_target.Id).Count, "前提: 10枠が埋まっている");

        var result = _f.Manager.TryApply(_target.Id, _f.CreateDebuff("金枠のデバフ", EffectFrame.Gold), _enemy);

        Assert.IsFalse(result, "TryApplyの戻り値");
        Assert.AreEqual(StatusEffectManager.MaxSlotCount, _f.Manager.GetActiveEffects(_target.Id).Count, "枠の数");
        Assert.IsTrue(fillers.All(filler => _f.Has(_target, filler)), "押し出されたバフが無い");
    }

    // ---- 護りが切れたあと ----

    // 護りの持続ターン(2)が切れたあとは、デバフが通常どおり付く
    [Test]
    public void TryApply_護りが切れたあとはデバフが付く()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        _f.TurnManager.EndTurn(_target);
        _f.TurnManager.EndTurn(_target);
        var debuff = _f.CreateDebuff("攻撃力ダウン");

        var result = _f.Manager.TryApply(_target.Id, debuff, _enemy);

        Assert.IsTrue(result, "TryApplyの戻り値");
        Assert.IsTrue(_f.Has(_target, debuff), "一覧に入っている");
    }

    // 護りが残っている間(1ターン経過)は、まだデバフが付かない
    [Test]
    public void TryApply_護りが残っている間はデバフが付かない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        _f.TurnManager.EndTurn(_target);

        var result = _f.Manager.TryApply(_target.Id, _f.CreateDebuff("攻撃力ダウン"), _enemy);

        Assert.IsFalse(result);
    }

    // ---- トラップ ----

    // トラップ(デバフ)も受け付けない
    [Test]
    public void TryApply_トラップも付かない()
    {
        _f.Manager.TryApply(_enemy.Id, _f.CreateHolyProtection(), _giver);
        var trap = _f.CreateTrap("トラップ", TrapScope.Self, 40f, 0.5f);

        var result = _f.Manager.TryApply(_enemy.Id, trap, _target);

        Assert.IsFalse(result, "TryApplyの戻り値");
        Assert.IsFalse(_f.Has(_enemy, trap), "一覧に入っていない");
    }

    // トラップが付かなかったので、そのキャラの手番でトラップの要求は作られない
    [Test]
    public void CreateRequests_断られたトラップは発動しない()
    {
        _f.Manager.TryApply(_enemy.Id, _f.CreateHolyProtection(), _giver);
        _f.Manager.TryApply(_enemy.Id, _f.CreateTrap("トラップ", TrapScope.Self, 40f, 0.5f), _target);

        var requests = TrapExecutor.CreateRequests(_enemy, _f.Characters, _f.Manager);

        Assert.AreEqual(0, requests.Count);
    }

    // ---- アビリティの追加効果(TriggeredDebuffs) ----

    // アビリティのデバフ(TriggeredDebuffs)は護りを持つ対象に付かないが、ダメージは通常どおり与える
    [Test]
    public void Execute_護りを持つ対象にはデバフが付かないがダメージは入る()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var debuff = _f.CreateDebuff("攻撃力ダウン");
        var ability = _f.CreateAbility(AbilityTarget.Single, 30f);
        ability.TriggeredDebuffs = new[] { debuff };
        _enemy.Attack = 10f;
        var state = new AbilityMotionState();

        var request = _f.Execute(ability, _enemy, state, _target);
        state.NotifyHit();

        Assert.IsFalse(_f.Has(_target, debuff), "デバフは付かない");
        Assert.AreEqual(20, ReductionBattleFixture.DamageOf(request, 0, _target), "守備+20の分だけ減ったダメージ(30 + 10 - 20)");
        Assert.AreEqual(ReductionBattleFixture.Hp - 20, _target.CurrentHp.CurrentValue, "HPが減る");
    }

    // 全体攻撃のデバフは、護りを持つ対象にだけ付かず、持たない対象には付く
    [Test]
    public void Execute_全体攻撃のデバフは護りを持つ対象にだけ付かない()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var debuff = _f.CreateDebuff("攻撃力ダウン");
        var ability = _f.CreateAbility(AbilityTarget.All, 10f);
        ability.TriggeredDebuffs = new[] { debuff };

        _f.Execute(ability, _enemy, new AbilityMotionState());

        Assert.IsFalse(_f.Has(_target, debuff), "護りを持つ対象");
        Assert.IsTrue(_f.Has(_giver, debuff), "護りを持たない対象");
    }

    // ---- ミラージュスワップ(入れ替え) ----

    // 入れ替えで、敵のバフが護りを持つ味方へ移るのは通常どおり(バフは付く)
    [Test]
    public void ExchangeTeamEffects_護りを持つ味方にも敵のバフは移る()
    {
        _f.Manager.TryApply(_target.Id, _f.CreateHolyProtection(), _giver);
        var buff = _f.CreateBuff("加速");
        _f.Manager.TryApply(_enemy.Id, buff, _enemy);

        _f.Manager.ExchangeTeamEffects(new[] { _target.Id }, new[] { _enemy.Id });

        Assert.IsTrue(_f.Has(_target, buff));
    }

    // 入れ替えで、受け取る敵が聖なる護りを持っていれば、味方のデバフは入らず次の敵へ回る。
    // 注意: 入れ替えは先に「敵のバフを全部取り除く」(設計判断D-170)ため、敵が護りを持ったまま
    // デバフを受け取る状況が設計どおりでは作れない(護りは味方側へ移ってしまう)。設計書の記述
    // (システム/状態効果/README.md「入れ替え(ミラージュスワップ)で...受け取る敵が聖なる護りを持っていれば入れない」)と
    // D-170の取り除く順序が両立するかを、実装前に設計側で確認する必要がある。確認できるまで Ignore にして残す
    [Test]
    [Ignore("設計の矛盾の疑い: 入れ替えは先に敵のバフ(聖なる護りを含む)を全て取り除くので、護りを持つ敵がデバフを受け取る場面が成立しない。設計側の確認待ち")]
    public void ExchangeTeamEffects_護りを持つ敵にはデバフが入らず次の敵へ回る()
    {
        var enemy0 = _f.Enemies[0];
        var enemy1 = _f.Enemies[1];
        _f.Manager.TryApply(enemy0.Id, _f.CreateHolyProtection(), enemy0);
        var debuff = _f.CreateDebuff("攻撃力ダウン");
        _f.Manager.TryApply(_target.Id, debuff, _enemy);

        _f.Manager.ExchangeTeamEffects(new[] { _target.Id }, new[] { enemy0.Id, enemy1.Id });

        Assert.IsFalse(_f.Has(enemy0, debuff), "護りを持つ敵には入らない");
        Assert.IsTrue(_f.Has(enemy1, debuff), "次の敵に入る");
    }
}
