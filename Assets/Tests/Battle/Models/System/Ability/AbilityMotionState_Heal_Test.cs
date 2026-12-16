using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using R3;

// 回復ヒット(AbilityHitTargetDamage.IsHeal == true)を AbilityMotionState に流したときの検証。
// 根拠: チケット#317 実装方針「期待される挙動 > AbilityMotionState」
public class AbilityMotionState_Heal_Test
{
    AbilityMotionState _state;

    [SetUp]
    public void SetUp()
    {
        _state = new AbilityMotionState();
    }

    // ---- NotifyHit(回復) ----

    // 回復ヒットで、対象のHPが 現在HP + 回復量 になる
    [Test]
    public void NotifyHit_回復ヒットで対象のHPが回復量ぶん増える()
    {
        var target = CreateCharacter(maxHp: 100, hp: 40);
        RequestHeal(target, 30);

        _state.NotifyHit();

        Assert.AreEqual(70, target.CurrentHp.CurrentValue);
    }

    // 最大HPを超える回復は最大HPで止まる(MaxHp100・HP80・回復60 → 100)
    [Test]
    public void NotifyHit_回復で最大HPを超えるときは最大HPで止まる()
    {
        var target = CreateCharacter(maxHp: 100, hp: 80);
        RequestHeal(target, 60);

        _state.NotifyHit();

        Assert.AreEqual(100, target.CurrentHp.CurrentValue);
    }

    // 満タンの対象はHPが変わらない
    [Test]
    public void NotifyHit_満タンの対象はHPが変わらない()
    {
        var target = CreateCharacter(maxHp: 100, hp: 100);
        RequestHeal(target, 60);

        _state.NotifyHit();

        Assert.AreEqual(100, target.CurrentHp.CurrentValue);
    }

    // 満タンの対象でも OnHit は流れる
    [Test]
    public void NotifyHit_満タンの対象でもOnHitは流れる()
    {
        var target = CreateCharacter(maxHp: 100, hp: 100);
        RequestHeal(target, 60);
        var count = 0;
        using var subscription = _state.OnHit.Subscribe(_ => count++);

        _state.NotifyHit();

        Assert.AreEqual(1, count);
    }

    // OnHit の通知には、計算した回復量(上限で頭打ちにならない値)と IsHeal = true が含まれる
    [Test]
    public void NotifyHit_OnHitに回復量とIsHealが含まれ回復量は上限で頭打ちにならない()
    {
        var target = CreateCharacter(maxHp: 100, hp: 80);
        RequestHeal(target, 60);
        IReadOnlyList<AbilityHitTargetDamage> received = null;
        using var subscription = _state.OnHit.Subscribe(r => received = r);

        _state.NotifyHit();

        Assert.AreEqual(1, received.Count);
        Assert.AreSame(target, received[0].Target);
        Assert.AreEqual(60, received[0].Damage);
        Assert.IsTrue(received[0].IsHeal);
    }

    // 戦闘不能(HP0)の対象はヒットに含まれていても蘇生しない
    [Test]
    public void NotifyHit_戦闘不能の対象は回復しない()
    {
        var target = CreateCharacter(maxHp: 100, hp: 0);
        RequestHeal(target, 60);

        _state.NotifyHit();

        Assert.AreEqual(0, target.CurrentHp.CurrentValue);
    }

    // 1ヒットに回復とダメージが混在しても、それぞれ回復・ダメージとして反映される
    [Test]
    public void NotifyHit_回復とダメージが混在していてもそれぞれ反映される()
    {
        var healed = CreateCharacter(maxHp: 100, hp: 40);
        var damaged = CreateCharacter(maxHp: 100, hp: 100);
        _state.RequestMotion(CreateRequest(new AbilityHit(new[]
        {
            new AbilityHitTargetDamage(healed, 20, isHeal: true),
            new AbilityHitTargetDamage(damaged, 30),
        })));

        _state.NotifyHit();

        Assert.AreEqual(60, healed.CurrentHp.CurrentValue);
        Assert.AreEqual(70, damaged.CurrentHp.CurrentValue);
    }

    // 2引数コンストラクタの IsHeal は既定で false(既存のダメージ呼び出しが壊れない)
    [Test]
    public void AbilityHitTargetDamage_2引数コンストラクタはIsHealがfalse()
    {
        var damage = new AbilityHitTargetDamage(CreateCharacter(100, 100), 10);

        Assert.IsFalse(damage.IsHeal);
    }

    // ---- NotifyMotionFinished(終了時の合計) ----

    // 回復のみのモーションでは、OnMotionFinished に空のリストが流れる
    [Test]
    public void NotifyMotionFinished_回復のみのモーションでは空のリストが流れる()
    {
        var target = CreateCharacter(maxHp: 100, hp: 40);
        RequestHeal(target, 30);
        IReadOnlyList<AbilityHitTargetDamage> received = null;
        using var subscription = _state.OnMotionFinished.Subscribe(r => received = r);

        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.IsNotNull(received);
        Assert.AreEqual(0, received.Count);
    }

    // ダメージ技では従来どおり対象ごとの合計が流れる
    [Test]
    public void NotifyMotionFinished_ダメージ技では対象ごとの合計が流れる()
    {
        var target = CreateCharacter(maxHp: 100, hp: 100);
        _state.RequestMotion(CreateRequest(
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) }),
            new AbilityHit(new[] { new AbilityHitTargetDamage(target, 15) })));
        IReadOnlyList<AbilityHitTargetDamage> received = null;
        using var subscription = _state.OnMotionFinished.Subscribe(r => received = r);

        _state.NotifyHit();
        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, received.Count);
        Assert.AreEqual(25, received[0].Damage);
        Assert.IsFalse(received[0].IsHeal);
    }

    // 1ヒットに回復とダメージが混在するとき、合計にはダメージだけが載る
    [Test]
    public void NotifyMotionFinished_回復とダメージが混在するとき合計にはダメージだけが載る()
    {
        var healed = CreateCharacter(maxHp: 100, hp: 40);
        var damaged = CreateCharacter(maxHp: 100, hp: 100);
        _state.RequestMotion(CreateRequest(new AbilityHit(new[]
        {
            new AbilityHitTargetDamage(healed, 20, isHeal: true),
            new AbilityHitTargetDamage(damaged, 30),
        })));
        IReadOnlyList<AbilityHitTargetDamage> received = null;
        using var subscription = _state.OnMotionFinished.Subscribe(r => received = r);

        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, received.Count);
        Assert.AreSame(damaged, received[0].Target);
        Assert.AreEqual(30, received[0].Damage);
    }

    // 回復の合計は前のモーションに持ち越されない(回復モーションの後のダメージ技の合計が、ダメージぶんだけになる)
    [Test]
    public void NotifyMotionFinished_回復モーションの後のダメージ技の合計はダメージだけ()
    {
        var target = CreateCharacter(maxHp: 100, hp: 40);
        RequestHeal(target, 30);
        _state.NotifyHit();
        _state.NotifyMotionFinished();
        _state.RequestMotion(CreateRequest(new AbilityHit(new[] { new AbilityHitTargetDamage(target, 10) })));
        IReadOnlyList<AbilityHitTargetDamage> received = null;
        using var subscription = _state.OnMotionFinished.Subscribe(r => received = r);

        _state.NotifyHit();
        _state.NotifyMotionFinished();

        Assert.AreEqual(1, received.Count);
        Assert.AreEqual(10, received[0].Damage);
    }

    // ---- helpers ----

    void RequestHeal(CharacterStatus target, int amount) =>
        _state.RequestMotion(CreateRequest(new AbilityHit(new[] { new AbilityHitTargetDamage(target, amount, isHeal: true) })));

    static AbilityMotionRequest CreateRequest(params AbilityHit[] hits) =>
        new AbilityMotionRequest("actor", "ability", "motion", hits, AttributeType.None, AttackType.Melee);

    static CharacterStatus CreateCharacter(int maxHp, int hp)
    {
        var character = new CharacterStatus("id", "name", null, CharacterTeam.Player, speed: 10f, attack: 10f, defense: 0f, maxHp: maxHp);
        character.SetCurrentHp(hp);
        return character;
    }
}
