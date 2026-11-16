using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;
using UnityEngine;

// キャラが戦闘不能(HP0以下)になった瞬間に、StatusEffectManagerがそのキャラに付いている効果をすべて解除することの検証(ticket-403)。
// 根拠: Notionチケット#403「背景」「実装方針」
// - 本来のコンストラクタで戦闘メンバー全員のCurrentHpを購読し、HPが0以下になった瞬間にそのキャラの効果をすべて解除する
// - 解除する効果それぞれについてOnRemovedを呼ぶ(状態効果として付くトラップも対象)
// - 効果が1つ以上あったときはEffectsChangedでそのキャラIDを流す。効果が無ければ流さない
// - 解除後はGetActiveEffectsが空、GetBuffStateのバフ・デバフは0件
// - HPが残っているキャラの効果は解除しない。倒れたキャラが他のキャラに付けた効果も解除しない
// - CreatePreviewの写しは対象外(HPを購読しない)
// 仕様から決めきれず、こう扱った点:
// - EffectsChangedの回数は仕様に書かれていない(クラスの方針として1回の操作で複数回流れうる)ので、回数は固定せず
//   「倒れたキャラのIDが流れる」「最後に流れた時点で一覧が空になっている」「他のキャラのIDは流れない」を検証する
public class StatusEffectManager_ClearOnDeath_Test
{
    const int Hp = ReductionBattleFixture.Hp;

    ReductionBattleFixture _f;
    CharacterStatus _victim; // 倒れるキャラ
    CharacterStatus _ally;   // 倒れるキャラの味方(倒れない)
    CharacterStatus _enemy;  // 倒れるキャラの相手(倒れない)
    List<Object> _created;
    List<string> _received;
    System.IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _f = ReductionBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _victim = _f.Players[0];
        _ally = _f.Players[1];
        _enemy = _f.Enemies[0];
        _created = new List<Object>();
        _received = new List<string>();
        _subscription = _f.Manager.EffectsChanged.Subscribe(id => _received.Add(id));
    }

    [TearDown]
    public void TearDown()
    {
        _subscription?.Dispose();
        foreach (var obj in _created)
        {
            if (obj != null)
            {
                Object.DestroyImmediate(obj);
            }
        }
        _created.Clear();
        _f.Dispose();
    }

    // ---- 倒れたキャラの効果が消える ----

    // HPを0にすると、倒れたキャラに付いていたバフ・デバフがすべて一覧から消える
    [Test]
    public void 戦闘不能_HPが0になると付いていた効果がすべて消える()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));

        _victim.SetCurrentHp(0);

        CollectionAssert.IsEmpty(_f.Manager.GetActiveEffects(_victim.Id));
    }

    // ダメージで倒れた(残りHPを超えるダメージでHPが0になった)場合も、効果がすべて消える
    [Test]
    public void 戦闘不能_残りHPを超えるダメージで倒れると効果がすべて消える()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));

        _victim.ApplyDamage(Hp + 500);

        Assert.IsFalse(_victim.IsAlive, "前提: 倒れているはず");
        CollectionAssert.IsEmpty(_f.Manager.GetActiveEffects(_victim.Id));
    }

    // 残りHPとちょうど同じダメージ(HPがちょうど0)で倒れた場合も、効果がすべて消える
    [Test]
    public void 戦闘不能_残りHPちょうどのダメージで倒れると効果がすべて消える()
    {
        Give(_victim, _f.CreateBuff("加速"));

        _victim.ApplyDamage(Hp);

        Assert.AreEqual(0, _victim.CurrentHp.CurrentValue, "前提: HPがちょうど0のはず");
        CollectionAssert.IsEmpty(_f.Manager.GetActiveEffects(_victim.Id));
    }

    // 倒れた後、GetBuffStateのバフの件数は0になる
    [Test]
    public void 戦闘不能_GetBuffStateのバフ件数が0になる()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateBuff("気合"));

        _victim.SetCurrentHp(0);

        Assert.AreEqual(0, _f.Manager.GetBuffState(_victim.Id).BuffCount);
    }

    // 倒れた後、GetBuffStateのデバフの件数は0になる
    [Test]
    public void 戦闘不能_GetBuffStateのデバフ件数が0になる()
    {
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));
        Give(_victim, _f.CreateDebuff("守備力ダウン"));

        _victim.SetCurrentHp(0);

        Assert.AreEqual(0, _f.Manager.GetBuffState(_victim.Id).DebuffCount);
    }

    // 枠が満杯(10個)のキャラが倒れても、10個すべてが消える
    [Test]
    public void 戦闘不能_枠が満杯でもすべての効果が消える()
    {
        for (var i = 0; i < StatusEffectManager.MaxSlotCount; i++)
        {
            Give(_victim, _f.CreateBuff($"埋め草{i}"));
        }
        Assert.AreEqual(StatusEffectManager.MaxSlotCount, _f.Manager.GetActiveEffects(_victim.Id).Count, "前提: 枠が満杯のはず");

        _victim.SetCurrentHp(0);

        CollectionAssert.IsEmpty(_f.Manager.GetActiveEffects(_victim.Id));
    }

    // 倒れたキャラに付いていたトラップ(状態効果として付くデバフ)も消える
    [Test]
    public void 戦闘不能_倒れたキャラに付いていたトラップも消える()
    {
        var trap = _f.CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f, powerMultiplier: 0.7f);
        Give(_victim, trap, _enemy);

        _victim.SetCurrentHp(0);

        Assert.IsFalse(_f.Has(_victim, trap));
    }

    // ---- OnRemovedの副作用 ----

    // 倒れたキャラの効果それぞれについて、OnRemovedがちょうど1回ずつ呼ばれる
    [Test]
    public void 戦闘不能_解除した効果それぞれのOnRemovedが1回ずつ呼ばれる()
    {
        var first = CreateTrackingBuff("記録バフ1");
        var second = CreateTrackingBuff("記録バフ2");
        Give(_victim, first);
        Give(_victim, second);

        _victim.SetCurrentHp(0);

        Assert.AreEqual(1, first.RemovedCount, "1つ目の効果");
        Assert.AreEqual(1, second.RemovedCount, "2つ目の効果");
    }

    // OnRemovedには、倒れたキャラ自身が対象として渡される
    [Test]
    public void 戦闘不能_OnRemovedの対象は倒れたキャラ()
    {
        var tracking = CreateTrackingBuff("記録バフ");
        Give(_victim, tracking);

        _victim.SetCurrentHp(0);

        Assert.AreSame(_victim, tracking.LastRemovedTarget);
    }

    // 守備力ダウンを持ったまま倒れると、OnRemovedで下げていた守備力が元に戻る(通常の解除と同じ副作用が起きる)
    [Test]
    public void 戦闘不能_守備力ダウンの解除で守備力が元に戻る()
    {
        var before = _victim.Defense;
        var defenseDown = ScriptableObject.CreateInstance<DefenseDownDebuffDataAsset>();
        defenseDown.Name = "守備力ダウン";
        defenseDown.DurationTurns = 3;
        defenseDown.Frame = EffectFrame.None;
        defenseDown.Amount = 30f;
        _created.Add(defenseDown);
        Give(_victim, defenseDown, _enemy);
        Assert.AreEqual(before - 30f, _victim.Defense, 1e-5f, "前提: 付与で守備力が下がっているはず");

        _victim.SetCurrentHp(0);

        Assert.AreEqual(before, _victim.Defense, 1e-5f);
    }

    // ---- EffectsChanged ----

    // 効果を持ったキャラが倒れると、EffectsChangedでそのキャラのIDが流れる
    [Test]
    public void 戦闘不能_効果を持っていればEffectsChangedで倒れたキャラのIDが流れる()
    {
        Give(_victim, _f.CreateBuff("加速"));
        _received.Clear();

        _victim.SetCurrentHp(0);

        CollectionAssert.Contains(_received, _victim.Id);
    }

    // 最後に流れた通知の時点で、倒れたキャラの効果一覧は空になっている(購読側が読み直せば解除後の一覧を得られる)
    [Test]
    public void 戦闘不能_最後の通知の時点で倒れたキャラの一覧は空()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));
        var countsAtNotification = new List<int>();
        using var subscription = _f.Manager.EffectsChanged
            .Where(id => id == _victim.Id)
            .Subscribe(id => countsAtNotification.Add(_f.Manager.GetActiveEffects(id).Count));

        _victim.SetCurrentHp(0);

        Assert.IsNotEmpty(countsAtNotification, "通知が流れていない");
        Assert.AreEqual(0, countsAtNotification.Last());
    }

    // 倒れたキャラの解除では、効果を持っている他のキャラのIDは流れない
    [Test]
    public void 戦闘不能_他のキャラのIDは流れない()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_ally, _f.CreateBuff("加速"));
        Give(_enemy, _f.CreateDebuff("攻撃力ダウン"));
        _received.Clear();

        _victim.SetCurrentHp(0);

        CollectionAssert.DoesNotContain(_received, _ally.Id, "味方");
        CollectionAssert.DoesNotContain(_received, _enemy.Id, "敵");
    }

    // 一度も効果を持ったことのないキャラが倒れても、EffectsChangedは流れない
    [Test]
    public void 戦闘不能_効果を一度も持っていなければEffectsChangedは流れない()
    {
        _victim.SetCurrentHp(0);

        CollectionAssert.IsEmpty(_received);
    }

    // 効果が期限切れですべて消えた後(一覧はあるが空)に倒れても、EffectsChangedは流れない
    [Test]
    public void 戦闘不能_効果がすべて消えた後に倒れてもEffectsChangedは流れない()
    {
        Give(_victim, _f.CreateBuff("気合", duration: 1));
        _f.TurnManager.EndTurn(_victim);
        Assert.AreEqual(0, _f.Manager.GetActiveEffects(_victim.Id).Count, "前提: 期限切れで効果が残っていないはず");
        _received.Clear();

        _victim.SetCurrentHp(0);

        CollectionAssert.IsEmpty(_received);
    }

    // ---- 倒れていないキャラ ----

    // ダメージを受けてもHPが1残れば、効果は解除されない
    [Test]
    public void 生存_HPが1残るダメージでは効果が残る()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));

        _victim.ApplyDamage(Hp - 1);

        Assert.AreEqual(1, _victim.CurrentHp.CurrentValue, "前提: HPが1残っているはず");
        Assert.AreEqual(2, _f.Manager.GetActiveEffects(_victim.Id).Count);
    }

    // 倒れないダメージでは、OnRemovedは呼ばれない
    [Test]
    public void 生存_倒れないダメージではOnRemovedが呼ばれない()
    {
        var tracking = CreateTrackingBuff("記録バフ");
        Give(_victim, tracking);

        _victim.ApplyDamage(Hp / 2);

        Assert.AreEqual(0, tracking.RemovedCount);
    }

    // 倒れないダメージでは、一覧が変わらないのでEffectsChangedは流れない
    [Test]
    public void 生存_倒れないダメージではEffectsChangedは流れない()
    {
        Give(_victim, _f.CreateBuff("加速"));
        _received.Clear();

        _victim.ApplyDamage(Hp / 2);

        CollectionAssert.IsEmpty(_received);
    }

    // あるキャラが倒れても、倒れていない味方・敵の効果は残る
    [Test]
    public void 戦闘不能_倒れていない他のキャラの効果は残る()
    {
        var allyBuff = _f.CreateBuff("加速");
        var enemyDebuff = _f.CreateDebuff("攻撃力ダウン");
        Give(_victim, _f.CreateBuff("気合"));
        Give(_ally, allyBuff);
        Give(_enemy, enemyDebuff);

        _victim.SetCurrentHp(0);

        Assert.IsTrue(_f.Has(_ally, allyBuff), "味方の効果");
        Assert.IsTrue(_f.Has(_enemy, enemyDebuff), "敵の効果");
    }

    // あるキャラが倒れても、倒れていないキャラの効果のOnRemovedは呼ばれない
    [Test]
    public void 戦闘不能_倒れていない他のキャラの効果のOnRemovedは呼ばれない()
    {
        var allyTracking = CreateTrackingBuff("味方の記録バフ");
        Give(_victim, _f.CreateBuff("加速"));
        Give(_ally, allyTracking);

        _victim.SetCurrentHp(0);

        Assert.AreEqual(0, allyTracking.RemovedCount);
    }

    // ---- 倒れたキャラが他のキャラに付けた効果 ----

    // 倒れたキャラが敵に置いたトラップ(付与したキャラ=倒れたキャラ)は、敵から消えない
    [Test]
    public void 戦闘不能_倒れたキャラが敵に置いたトラップは残る()
    {
        var trap = _f.CreateTrap("（トラップ）サンダークレイモア", TrapScope.Self, basePower: 100f, powerMultiplier: 0.7f);
        Give(_enemy, trap, _victim);

        _victim.SetCurrentHp(0);

        Assert.IsTrue(_f.Has(_enemy, trap));
    }

    // 倒れたキャラが味方に付けたかばう(付与したキャラ=倒れたキャラ)は、味方から消えない
    [Test]
    public void 戦闘不能_倒れたキャラが味方に付けたかばうは残る()
    {
        var cover = _f.CreateBuff("かばう", BuffCategory.Cover);
        Give(_ally, cover, _victim);

        _victim.SetCurrentHp(0);

        Assert.IsTrue(_f.Has(_ally, cover));
    }

    // 倒れたキャラが味方に付けた効果のOnRemovedは呼ばれない
    [Test]
    public void 戦闘不能_倒れたキャラが味方に付けた効果のOnRemovedは呼ばれない()
    {
        var tracking = CreateTrackingBuff("記録バフ");
        Give(_ally, tracking, _victim);

        _victim.SetCurrentHp(0);

        Assert.AreEqual(0, tracking.RemovedCount);
    }

    // ---- 予測用の写し(CreatePreview) ----

    // 予測用の写しの対象(CreatePreviewCopy)のHPが0になっても、写しの効果一覧は消えない(写しはHPを購読しない)
    [Test]
    public void CreatePreview_写しの対象のHPが0になっても写しの効果は残る()
    {
        Give(_victim, _f.CreateBuff("加速"));
        Give(_victim, _f.CreateDebuff("攻撃力ダウン"));
        var copy = _victim.CreatePreviewCopy();
        var preview = _f.Manager.CreatePreview(copy);

        copy.SetCurrentHp(0);

        Assert.AreEqual(2, preview.GetActiveEffects(copy.Id).Count);
    }

    // 予測用の写しの対象のHPが0になっても、本物のキャラの効果は消えない(本物は倒れていない)
    [Test]
    public void CreatePreview_写しの対象のHPが0になっても本物の効果は残る()
    {
        Give(_victim, _f.CreateBuff("加速"));
        var copy = _victim.CreatePreviewCopy();
        _f.Manager.CreatePreview(copy);

        copy.SetCurrentHp(0);

        Assert.IsTrue(_victim.IsAlive, "前提: 本物は倒れていないはず");
        Assert.AreEqual(1, _f.Manager.GetActiveEffects(_victim.Id).Count);
    }

    // ---- ヘルパー ----

    // holderに効果を付ける(付与者はsource、省略すればholder自身)
    void Give(CharacterStatus holder, StatusEffectDataAsset effect, CharacterStatus source = null)
    {
        Assert.IsTrue(_f.Manager.TryApply(holder.Id, effect, source ?? holder), $"前提: {holder.Name} に {effect.Name} が付かなかった");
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

    // OnRemovedの呼び出し回数と対象を記録するテスト用バフ
    class TrackingBuffDataAsset : BuffDataAsset
    {
        public int RemovedCount { get; private set; }
        public CharacterStatus LastRemovedTarget { get; private set; }

        public override void OnRemoved(CharacterStatus target, StatusEffectManager statusEffectManager)
        {
            RemovedCount++;
            LastRemovedTarget = target;
        }
    }
}
