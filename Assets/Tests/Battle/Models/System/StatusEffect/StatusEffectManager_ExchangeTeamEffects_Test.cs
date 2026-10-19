using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using R3;
using UnityEngine;

// StatusEffectManagerのチーム間の入れ替え(ExchangeTeamEffects。ミラージュスワップ)を、設計書に沿って検証する。
// 根拠: Spec-Documents システム/状態効果/README.md「ゲームとしての仕様」「気をつける点」、
//       設計判断/状態効果/README.md D-170(配り方・押し出さない)・D-171(残りターンの引き継ぎ)
// 設計書に無い前提(シグネチャ): void ExchangeTeamEffects(IReadOnlyList<string> allyIds, IReadOnlyList<string> enemyIds)
//   enemyIds(敵全体)のバフをallyIds(味方全体)へ、allyIdsのデバフをenemyIdsへ移す。「並び順」は渡したリストの順。
//   戦闘不能のキャラはIDが渡されてもStatusEffectManager側で除外する。
public class StatusEffectManager_ExchangeTeamEffects_Test
{
    List<Object> _created;
    StatusEffectManager _manager;
    List<CharacterStatus> _allies;
    List<CharacterStatus> _enemies;
    readonly List<System.IDisposable> _disposables = new();

    [SetUp]
    public void SetUp()
    {
        _created = new List<Object>();
        (_manager, _allies, _enemies) = CreateManager(allyCount: 3, enemyCount: 3, _created);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var d in _disposables)
        {
            d.Dispose();
        }
        _disposables.Clear();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
    }

    // ---- 移る向き ----

    // 敵のバフは味方へ移り、敵からは無くなる
    [Test]
    public void ExchangeTeamEffects_敵のバフが味方へ移る()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[0], "加速"));
        Assert.IsFalse(HasEffect(_enemies[0], "加速"));
    }

    // 味方のデバフは敵へ移り、味方からは無くなる
    [Test]
    public void ExchangeTeamEffects_味方のデバフが敵へ移る()
    {
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_enemies[0], "攻撃力ダウン"));
        Assert.IsFalse(HasEffect(_allies[0], "攻撃力ダウン"));
    }

    // 敵が持つデバフは移らず、敵に残る
    [Test]
    public void ExchangeTeamEffects_敵のデバフは敵に残る()
    {
        _manager.TryApply(_enemies[0].Id, CreateDebuff("守備力ダウン"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_enemies[0], "守備力ダウン"));
        Assert.IsFalse(HasEffect(_allies[0], "守備力ダウン"));
    }

    // 味方が持つバフは移らず、味方に残る
    [Test]
    public void ExchangeTeamEffects_味方のバフは味方に残る()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("攻撃力アップ"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[0], "攻撃力アップ"));
        Assert.IsFalse(HasEffect(_enemies[0], "攻撃力アップ"));
    }

    // 複数の敵が持つバフは、どの敵のものも味方側へ移る(使用者1人と狙った敵1体の間だけではない)
    [Test]
    public void ExchangeTeamEffects_複数の敵のバフがすべて味方側へ移る()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _manager.TryApply(_enemies[1].Id, CreateBuff("攻撃力アップ"));
        _manager.TryApply(_enemies[2].Id, CreateBuff("守備力アップ"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0], _enemies[1], _enemies[2]));

        Assert.AreEqual(0, _enemies.Sum(e => _manager.GetActiveEffects(e.Id).Count));
        Assert.AreEqual(3, _manager.GetActiveEffects(_allies[0].Id).Count + _manager.GetActiveEffects(_allies[1].Id).Count);
    }

    // ---- 配り方 ----

    // 移る効果は、受け取る側のうちその時点で効果の数が一番少ない相手へ行く
    [Test]
    public void ExchangeTeamEffects_効果の数が一番少ない味方が受け取る()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("味方0のバフA"));
        _manager.TryApply(_allies[0].Id, CreateBuff("味方0のバフB"));
        _manager.TryApply(_allies[2].Id, CreateBuff("味方2のバフ"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1], _allies[2]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[1], "加速"));
    }

    // デバフも同じく、効果の数が一番少ない敵へ行く
    [Test]
    public void ExchangeTeamEffects_効果の数が一番少ない敵がデバフを受け取る()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("敵0のバフ"));
        _manager.TryApply(_enemies[0].Id, CreateDebuff("敵0のデバフ"));
        _manager.TryApply(_enemies[1].Id, CreateDebuff("敵1のデバフA"));
        _manager.TryApply(_enemies[1].Id, CreateDebuff("敵1のデバフB"));
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));

        // 先に敵0のバフが取り除かれるため、受け取る時点の数は 敵0=1・敵1=2・敵2=0
        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0], _enemies[1], _enemies[2]));

        Assert.IsTrue(HasEffect(_enemies[2], "攻撃力ダウン"));
    }

    // 効果の数が同じなら、並び順(渡したリストの順)が先の相手が受け取る
    [Test]
    public void ExchangeTeamEffects_同数なら並び順が先の味方が受け取る()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[0], "加速"));
        Assert.IsFalse(HasEffect(_allies[1], "加速"));
    }

    // 並び順はキャラの生成順ではなく渡したリストの順で決まる(リストを逆にすれば受け取る相手も逆になる)
    [Test]
    public void ExchangeTeamEffects_同数ならリストを逆にすると受け取る味方も逆になる()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[1], _allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[1], "加速"));
        Assert.IsFalse(HasEffect(_allies[0], "加速"));
    }

    // 1つ移すごとに「その時点の数」で数え直すので、同数の2人に2つ移すと1つずつに分かれる
    [Test]
    public void ExchangeTeamEffects_1つ移すごとに数え直して分散する()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("攻撃力アップ"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0]));

        Assert.AreEqual(1, _manager.GetActiveEffects(_allies[0].Id).Count);
        Assert.AreEqual(1, _manager.GetActiveEffects(_allies[1].Id).Count);
    }

    // 付与順の古いものから先に移す(敵のリスト順ではなく付与順。空きが1つしか無ければ古い方だけが入る)
    [Test]
    public void ExchangeTeamEffects_付与順の古い効果から先に移す()
    {
        _manager.TryApply(_enemies[1].Id, CreateBuff("古いバフ"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("新しいバフ"));
        FillWithBuffs(_allies[0], 9, EffectFrame.Silver);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0], _enemies[1]));

        Assert.IsTrue(HasEffect(_allies[0], "古いバフ"));
        Assert.IsFalse(HasEffect(_allies[0], "新しいバフ"));
    }

    // 古い順に配られるので、古いバフが同数の先頭の相手へ、次のバフが次の相手へ行く
    [Test]
    public void ExchangeTeamEffects_古いバフが並び順の先の味方へ行く()
    {
        _manager.TryApply(_enemies[1].Id, CreateBuff("古いバフ"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("新しいバフ"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0], _enemies[1]));

        Assert.IsTrue(HasEffect(_allies[0], "古いバフ"));
        Assert.IsTrue(HasEffect(_allies[1], "新しいバフ"));
    }

    // ---- 同名の上書き ----

    // 受け取る相手に同名の効果があれば上書きし、残りターンは移ってきた側の値になる
    [Test]
    public void ExchangeTeamEffects_同名を上書きすると移ってきた側の残りターンになる()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("加速", duration: 5));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速", duration: 5));
        SetRemainingTurns(_enemies[0], "加速", 2);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        var effects = _manager.GetActiveEffects(_allies[0].Id).Where(e => e.Name == "加速").ToList();
        Assert.AreEqual(1, effects.Count);
        Assert.AreEqual(2, effects[0].RemainingTurns);
    }

    // 同名を上書きしたとき、付けたキャラ(Source)は移ってきた側の値になる
    [Test]
    public void ExchangeTeamEffects_同名を上書きすると移ってきた側のSourceになる()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("加速"), _allies[0]);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"), _enemies[1]);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreSame(_enemies[1], _manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "加速").Source);
    }

    // 同名の上書きが起きたときだけ、バフとデバフの総数が1つ減る
    [Test]
    public void ExchangeTeamEffects_同名の上書きでは総数が1つ減る()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("加速"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("攻撃力アップ"));
        var before = TotalCount();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(before - 1, TotalCount());
    }

    // ---- 満杯・誰にも入らない ----

    // 受け取る相手が満杯でも押し出しをしない(TryApplyなら押し出される無枠の効果も残る)
    [Test]
    public void ExchangeTeamEffects_満杯の味方からは押し出さない()
    {
        FillWithBuffs(_allies[0], 10, EffectFrame.None);
        var before = _manager.GetActiveEffects(_allies[0].Id).Select(e => e.Name).ToList();
        _manager.TryApply(_enemies[0].Id, CreateBuff("金枠のバフ", frame: EffectFrame.Gold));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.AreEquivalent(before, _manager.GetActiveEffects(_allies[0].Id).Select(e => e.Name).ToList());
    }

    // 受け取る相手が全員満杯なら、その効果は誰にも入らず消える(元の持ち主にも戻らない)
    [Test]
    public void ExchangeTeamEffects_誰にも入らない効果は消える()
    {
        FillWithBuffs(_allies[0], 10, EffectFrame.Silver);
        FillWithBuffs(_allies[1], 10, EffectFrame.Silver);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0]));

        Assert.IsFalse(HasEffect(_allies[0], "加速"));
        Assert.IsFalse(HasEffect(_allies[1], "加速"));
        Assert.IsFalse(HasEffect(_enemies[0], "加速"));
    }

    // 先に味方のデバフをまとめて取り除くので、満杯だった味方にもデバフが抜けた空きへ敵のバフが入る
    [Test]
    public void ExchangeTeamEffects_味方から抜けたデバフの空きに敵のバフが入る()
    {
        FillWithBuffs(_allies[0], 9, EffectFrame.Silver);
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[0], "加速"));
        Assert.IsTrue(HasEffect(_enemies[0], "攻撃力ダウン"));
    }

    // ---- 総数 ----

    // 同名の上書きも満杯も無ければ、入れ替えの前後でバフとデバフの総数は変わらない
    [Test]
    public void ExchangeTeamEffects_総数が変わらない()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("味方のバフ"));
        _manager.TryApply(_allies[0].Id, CreateDebuff("デバフ1"));
        _manager.TryApply(_allies[0].Id, CreateDebuff("デバフ2"));
        _manager.TryApply(_allies[1].Id, CreateDebuff("デバフ3"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("バフ1"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("バフ2"));
        _manager.TryApply(_enemies[0].Id, CreateDebuff("敵のデバフ"));
        _manager.TryApply(_enemies[1].Id, CreateBuff("バフ3"));
        var before = TotalCount();

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0], _enemies[1]));

        Assert.AreEqual(before, TotalCount());
    }

    // 入れ替えた後は、生きている敵にバフが、生きている味方にデバフが1つも残らない(受け取りに空きがある場合)
    [Test]
    public void ExchangeTeamEffects_敵にバフも味方にデバフも残らない()
    {
        _manager.TryApply(_allies[0].Id, CreateDebuff("デバフ1"));
        _manager.TryApply(_allies[1].Id, CreateDebuff("デバフ2"));
        _manager.TryApply(_enemies[0].Id, CreateBuff("バフ1"));
        _manager.TryApply(_enemies[1].Id, CreateBuff("バフ2"));

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0], _enemies[1]));

        Assert.IsFalse(new[] { _enemies[0], _enemies[1] }.Any(e => _manager.GetActiveEffects(e.Id).Any(x => x.Asset is BuffDataAsset)));
        Assert.IsFalse(new[] { _allies[0], _allies[1] }.Any(a => _manager.GetActiveEffects(a.Id).Any(x => x.Asset is DebuffDataAsset)));
    }

    // ---- 残りターン・付けたキャラ・付与順(D-171) ----

    // 移った効果は、元の持ち主のときの残りターンのまま付く(持続ターンにリセットされない)
    [Test]
    public void ExchangeTeamEffects_移った効果は残りターンを引き継ぐ()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速", duration: 5));
        SetRemainingTurns(_enemies[0], "加速", 1);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(1, _manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "加速").RemainingTurns);
    }

    // 味方から敵へ移ったデバフも、残りターンを引き継ぐ
    [Test]
    public void ExchangeTeamEffects_移ったデバフも残りターンを引き継ぐ()
    {
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン", duration: 5));
        SetRemainingTurns(_allies[0], "攻撃力ダウン", 2);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(2, _manager.GetActiveEffects(_enemies[0].Id).Single(e => e.Name == "攻撃力ダウン").RemainingTurns);
    }

    // 移った効果の付けたキャラ(Source)は元のまま
    [Test]
    public void ExchangeTeamEffects_移った効果はSourceを引き継ぐ()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"), _enemies[2]);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreSame(_enemies[2], _manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "加速").Source);
    }

    // 移った効果の付与順(AppliedOrder)は新しい番号になり、受け取った側の既存の効果より新しい
    [Test]
    public void ExchangeTeamEffects_移った効果の付与順は新しい番号になる()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        _manager.TryApply(_allies[0].Id, CreateBuff("味方のバフ"));
        var ownOrder = _manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "味方のバフ").AppliedOrder;

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.Greater(_manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "加速").AppliedOrder, ownOrder);
    }

    // ---- 戦闘不能 ----

    // 戦闘不能の敵のバフは取り除かれず、その敵に残る
    [Test]
    public void ExchangeTeamEffects_戦闘不能の敵のバフは移らない()
    {
        _manager.TryApply(_enemies[1].Id, CreateBuff("加速"));
        _enemies[1].SetCurrentHp(0);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0], _enemies[1]));

        Assert.IsTrue(HasEffect(_enemies[1], "加速"));
        Assert.IsFalse(HasEffect(_allies[0], "加速"));
    }

    // 戦闘不能の味方のデバフは取り除かれず、その味方に残る
    [Test]
    public void ExchangeTeamEffects_戦闘不能の味方のデバフは移らない()
    {
        _manager.TryApply(_allies[1].Id, CreateDebuff("攻撃力ダウン"));
        _allies[1].SetCurrentHp(0);

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[1], "攻撃力ダウン"));
        Assert.IsFalse(HasEffect(_enemies[0], "攻撃力ダウン"));
    }

    // 戦闘不能の味方は効果が一番少なくてもバフを受け取らず、生きている味方が受け取る
    [Test]
    public void ExchangeTeamEffects_戦闘不能の味方はバフを受け取らない()
    {
        FillWithBuffs(_allies[0], 3, EffectFrame.Silver);
        _allies[1].SetCurrentHp(0);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[1], _allies[0]), Ids(_enemies[0]));

        Assert.IsFalse(HasEffect(_allies[1], "加速"));
        Assert.IsTrue(HasEffect(_allies[0], "加速"));
    }

    // 戦闘不能の敵は効果が一番少なくてもデバフを受け取らず、生きている敵が受け取る
    [Test]
    public void ExchangeTeamEffects_戦闘不能の敵はデバフを受け取らない()
    {
        _manager.TryApply(_enemies[0].Id, CreateDebuff("敵0のデバフA"));
        _manager.TryApply(_enemies[0].Id, CreateDebuff("敵0のデバフB"));
        _enemies[1].SetCurrentHp(0);
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[1], _enemies[0]));

        Assert.IsFalse(HasEffect(_enemies[1], "攻撃力ダウン"));
        Assert.IsTrue(HasEffect(_enemies[0], "攻撃力ダウン"));
    }

    // ---- EffectsChanged ----

    // バフを取り除かれた敵のIDが流れる
    [Test]
    public void ExchangeTeamEffects_取り除かれた敵のIDが流れる()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.Contains(received, _enemies[0].Id);
    }

    // バフを受け取った味方のIDが流れる
    [Test]
    public void ExchangeTeamEffects_受け取った味方のIDが流れる()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.Contains(received, _allies[0].Id);
    }

    // デバフを取り除かれた味方と、受け取った敵の両方のIDが流れる
    [Test]
    public void ExchangeTeamEffects_デバフを取り除かれた味方と受け取った敵のIDが流れる()
    {
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.Contains(received, _allies[0].Id);
        CollectionAssert.Contains(received, _enemies[0].Id);
    }

    // 敵にバフも味方にデバフも無く、取り除くものが0件なら何も流れない
    [Test]
    public void ExchangeTeamEffects_取り除くものが無ければ何も流れない()
    {
        _manager.TryApply(_allies[0].Id, CreateBuff("味方のバフ"));
        _manager.TryApply(_enemies[0].Id, CreateDebuff("敵のデバフ"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.IsEmpty(received);
    }

    // 誰にも入らず消えた効果では、受け取る側のIDは流れない(取り除かれた側のIDは流れる)
    [Test]
    public void ExchangeTeamEffects_誰にも入らなかったとき受け取る側のIDは流れない()
    {
        FillWithBuffs(_allies[0], 10, EffectFrame.Silver);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.DoesNotContain(received, _allies[0].Id);
        CollectionAssert.Contains(received, _enemies[0].Id);
    }

    // 通知が流れた時点で、受け取った味方のGetActiveEffectsは受け取り後の一覧になっている
    [Test]
    public void ExchangeTeamEffects_通知時点で受け取り後の一覧になっている()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var hasAtNotification = new List<bool>();
        using var subscription = _manager.EffectsChanged
            .Where(id => id == _allies[0].Id)
            .Subscribe(_ => hasAtNotification.Add(HasEffect(_allies[0], "加速")));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsNotEmpty(hasAtNotification);
        Assert.IsTrue(hasAtNotification.Last());
    }

    // ---- OnApplied / OnRemoved ----

    // 取り除かれた効果のOnRemovedが、元の持ち主を対象に呼ばれる
    [Test]
    public void ExchangeTeamEffects_取り除いた効果のOnRemovedが元の持ち主で呼ばれる()
    {
        var buff = CreateTrackingBuff("加速");
        _manager.TryApply(_enemies[0].Id, buff);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(1, buff.RemovedCount);
        Assert.AreSame(_enemies[0], buff.LastRemovedTarget);
    }

    // 移った効果のOnAppliedが、受け取った相手を対象に呼ばれる
    [Test]
    public void ExchangeTeamEffects_移った効果のOnAppliedが受け取った相手で呼ばれる()
    {
        var buff = CreateTrackingBuff("加速");
        _manager.TryApply(_enemies[0].Id, buff);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(2, buff.AppliedCount); // 準備のTryApplyで1回 + 入れ替えで1回
        Assert.AreSame(_allies[0], buff.LastAppliedTarget);
    }

    // 同名の上書きで消える受け手側の効果にも、OnRemovedが呼ばれる(通常の付与での上書きと同じ)
    [Test]
    public void ExchangeTeamEffects_同名で上書きされた効果のOnRemovedが呼ばれる()
    {
        var overwritten = CreateTrackingBuff("加速");
        _manager.TryApply(_allies[0].Id, overwritten);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(1, overwritten.RemovedCount);
        Assert.AreSame(_allies[0], overwritten.LastRemovedTarget);
    }

    // 誰にも入らず消えた効果は、OnRemovedは呼ばれるがOnAppliedは再度呼ばれない
    [Test]
    public void ExchangeTeamEffects_誰にも入らなかった効果はOnAppliedが呼ばれない()
    {
        FillWithBuffs(_allies[0], 10, EffectFrame.Silver);
        var buff = CreateTrackingBuff("加速");
        _manager.TryApply(_enemies[0].Id, buff);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(1, buff.RemovedCount);
        Assert.AreEqual(1, buff.AppliedCount); // 準備のTryApplyの1回だけ
    }

    // ---- 満杯と同名の上書きの優先(ユーザー判断: 同名の上書きは満杯でも優先する) ----

    // 受け取る相手が10個埋まっていても、同名の効果を持っていれば上書きして受け取る(TryApplyと同じく同名が優先)
    [Test]
    public void ExchangeTeamEffects_満杯でも同名があれば上書きして受け取る()
    {
        FillWithBuffs(_allies[0], 9, EffectFrame.Silver);
        _manager.TryApply(_allies[0].Id, CreateBuff("加速", duration: 5));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速", duration: 5));
        SetRemainingTurns(_enemies[0], "加速", 2);

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.AreEqual(10, _manager.GetActiveEffects(_allies[0].Id).Count);
        Assert.AreEqual(2, _manager.GetActiveEffects(_allies[0].Id).Single(e => e.Name == "加速").RemainingTurns);
    }

    // 全員満杯で、先の候補が同名を持たず後の味方が同名を持っていれば、後の味方が上書きで受け取る
    [Test]
    public void ExchangeTeamEffects_全員満杯なら同名を持つ後の味方が上書きで受け取る()
    {
        FillWithBuffs(_allies[0], 10, EffectFrame.Silver);
        var before = _manager.GetActiveEffects(_allies[0].Id).Select(e => e.Name).ToList();
        FillWithBuffs(_allies[1], 9, EffectFrame.Silver);
        _manager.TryApply(_allies[1].Id, CreateBuff("加速", duration: 5));
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速", duration: 5));
        SetRemainingTurns(_enemies[0], "加速", 2);

        _manager.ExchangeTeamEffects(Ids(_allies[0], _allies[1]), Ids(_enemies[0]));

        Assert.AreEqual(2, _manager.GetActiveEffects(_allies[1].Id).Single(e => e.Name == "加速").RemainingTurns);
        CollectionAssert.AreEquivalent(before, _manager.GetActiveEffects(_allies[0].Id).Select(e => e.Name).ToList());
    }

    // ---- 片方のチームに生きているキャラがいない ----

    // 生きている味方が1人もいなければ、敵のバフは取り除かれず敵に残る
    [Test]
    public void ExchangeTeamEffects_生きている味方がいなければ敵のバフは残る()
    {
        _allies[0].SetCurrentHp(0);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_enemies[0], "加速"));
    }

    // 味方のIDが1つも渡されなければ、敵のバフは取り除かれず敵に残る
    [Test]
    public void ExchangeTeamEffects_味方の一覧が空なら敵のバフは残る()
    {
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));

        _manager.ExchangeTeamEffects(new List<string>(), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_enemies[0], "加速"));
    }

    // 生きている敵が1人もいなければ、味方のデバフは取り除かれず味方に残る
    [Test]
    public void ExchangeTeamEffects_生きている敵がいなければ味方のデバフは残る()
    {
        _enemies[0].SetCurrentHp(0);
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        Assert.IsTrue(HasEffect(_allies[0], "攻撃力ダウン"));
    }

    // 敵のIDが1つも渡されなければ、味方のデバフは取り除かれず味方に残る
    [Test]
    public void ExchangeTeamEffects_敵の一覧が空なら味方のデバフは残る()
    {
        _manager.TryApply(_allies[0].Id, CreateDebuff("攻撃力ダウン"));

        _manager.ExchangeTeamEffects(Ids(_allies[0]), new List<string>());

        Assert.IsTrue(HasEffect(_allies[0], "攻撃力ダウン"));
    }

    // 生きている味方がいないために何も取り除かれなければ、EffectsChangedは流れない
    [Test]
    public void ExchangeTeamEffects_生きている味方がいなければ何も流れない()
    {
        _allies[0].SetCurrentHp(0);
        _manager.TryApply(_enemies[0].Id, CreateBuff("加速"));
        var received = Subscribe();

        _manager.ExchangeTeamEffects(Ids(_allies[0]), Ids(_enemies[0]));

        CollectionAssert.IsEmpty(received);
    }

    // ---- helpers ----

    List<string> Subscribe()
    {
        var received = new List<string>();
        var subscription = _manager.EffectsChanged.Subscribe(id => received.Add(id));
        _disposables.Add(subscription);
        return received;
    }

    static List<string> Ids(params CharacterStatus[] characters) => characters.Select(c => c.Id).ToList();

    bool HasEffect(CharacterStatus character, string name) => _manager.GetActiveEffects(character.Id).Any(e => e.Name == name);

    int TotalCount() => _allies.Concat(_enemies).Sum(c => _manager.GetActiveEffects(c.Id).Count);

    void SetRemainingTurns(CharacterStatus character, string name, int remainingTurns) =>
        _manager.GetActiveEffects(character.Id).Single(e => e.Name == name).RemainingTurns = remainingTurns;

    void FillWithBuffs(CharacterStatus character, int count, EffectFrame frame)
    {
        for (var i = 0; i < count; i++)
        {
            _manager.TryApply(character.Id, CreateBuff($"{character.Name}の埋め{i}", frame: frame));
        }
    }

    BuffDataAsset CreateBuff(string name, int duration = 3, EffectFrame frame = EffectFrame.Silver)
    {
        var asset = ScriptableObject.CreateInstance<BuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    DebuffDataAsset CreateDebuff(string name, int duration = 3, EffectFrame frame = EffectFrame.None)
    {
        var asset = ScriptableObject.CreateInstance<DebuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = duration;
        asset.Frame = frame;
        _created.Add(asset);
        return asset;
    }

    TrackingBuffDataAsset CreateTrackingBuff(string name)
    {
        var asset = ScriptableObject.CreateInstance<TrackingBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.Frame = EffectFrame.Silver;
        _created.Add(asset);
        return asset;
    }

    // OnApplied/OnRemovedの呼び出し回数と対象を記録するテスト用バフ
    class TrackingBuffDataAsset : BuffDataAsset
    {
        public int AppliedCount { get; private set; }
        public int RemovedCount { get; private set; }
        public CharacterStatus LastAppliedTarget { get; private set; }
        public CharacterStatus LastRemovedTarget { get; private set; }

        public override void OnApplied(CharacterStatus target, StatusEffectManager statusEffectManager)
        {
            AppliedCount++;
            LastAppliedTarget = target;
        }

        public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
        {
            RemovedCount++;
            LastRemovedTarget = target;
        }
    }

    static (StatusEffectManager, List<CharacterStatus> allies, List<CharacterStatus> enemies) CreateManager(int allyCount, int enemyCount, List<Object> created)
    {
        var playerPairs = new List<PlayerDataPositionPair>();
        for (var i = 0; i < allyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<PlayerDataAsset>();
            asset.Name = $"味方{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            EnsureId(asset);
            created.Add(asset);
            playerPairs.Add(new PlayerDataPositionPair(asset, i));
        }

        var enemyPairs = new List<EnemyDataPositionPair>();
        for (var i = 0; i < enemyCount; i++)
        {
            var asset = ScriptableObject.CreateInstance<EnemyDataAsset>();
            asset.Name = $"敵{i}";
            asset.Speed = 10f;
            asset.HP = 100;
            EnsureId(asset);
            created.Add(asset);
            enemyPairs.Add(new EnemyDataPositionPair(asset, i));
        }

        var battleSetupData = new BattleSetupData();
        battleSetupData.Set(playerPairs, enemyPairs);
        var battleMemberManager = new BattleMemberManager(battleSetupData);
        var turnManager = new TurnManager(battleMemberManager, new TurnOrderCalculator());
        var manager = new StatusEffectManager(turnManager, battleMemberManager);

        var allies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Player).ToList();
        var enemies = battleMemberManager.Characters.Where(c => c.Team == CharacterTeam.Enemy).ToList();
        return (manager, allies, enemies);
    }

    // OnValidateはUnity Editor専用のコールバックでCreateInstanceでは自動実行されず、
    // CharacterDataAsset.Idが空のままだとキャラIDとして使えないため、明示的に呼び出す。
    static void EnsureId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
