using NUnit.Framework;

// StatusEffectManager.FindCounterAbility: キャラIDから、そのキャラが攻撃を受けたときに撃つ反撃のアビリティを引くことの検証。
// 根拠: Spec-Documents(ticket/333、PR #79) システム/状態効果/README.md(StatusEffectManager・FindCounterAbility。無ければ null)、
//       システム/状態効果/個別効果.md(反撃の効果が複数付いていれば付与順が一番新しいもの。無ければ null)、
//       設計判断/状態効果/個別効果.md D-233(基底のフック「反撃のアビリティ」は既定 null、CounterStanceBuffDataAsset が上書きして返す)
// 設計書から決めきれず、こう仮定した点:
// - FindCounterAbility の引数はキャラID(string)、戻り値は AbilityDataAsset(FindCoverer と同じ形)
// - 反撃の構えの「反撃のアビリティ」欄の名前は CounterBattleFixture の冒頭コメントを参照
public class StatusEffectManager_CounterAbility_Test
{
    CounterBattleFixture _f;
    CharacterStatus _owner;
    CharacterStatus _other;

    [SetUp]
    public void SetUp()
    {
        _f = CounterBattleFixture.Create(playerCount: 2, enemyCount: 1);
        _owner = _f.Players[0];
        _other = _f.Players[1];
        _f.Inner.AssertParticipants(_owner, _other, _f.Enemies[0]);
    }

    [TearDown]
    public void TearDown() => _f.Dispose();

    // 何も付いていなければ null
    [Test]
    public void FindCounterAbility_効果が無ければnull()
    {
        Assert.IsNull(_f.Manager.FindCounterAbility(_owner.Id));
    }

    // 反撃の構えが付いていれば、その構えが指す反撃のアビリティを返す
    [Test]
    public void FindCounterAbility_構えが付いていれば反撃のアビリティを返す()
    {
        var counterAbility = _f.Assets.CreateCounterAbility();
        _f.GiveCounterStance(_owner, counterAbility);

        Assert.AreSame(counterAbility, _f.Manager.FindCounterAbility(_owner.Id));
    }

    // 構えを持つのは持ち主本人だけ: 別のキャラには反撃のアビリティを返さない(null)
    [Test]
    public void FindCounterAbility_構えを持たない別のキャラはnull()
    {
        _f.GiveCounterStance(_owner);

        Assert.IsNull(_f.Manager.FindCounterAbility(_other.Id));
    }

    // 反撃を持たないバフ(気合・通常のバフ)だけなら null
    [Test]
    public void FindCounterAbility_反撃を持たない効果だけならnull()
    {
        _f.Manager.TryApply(_owner.Id, _f.Inner.CreateFocus(), _owner);
        _f.Manager.TryApply(_owner.Id, _f.Inner.CreateBuff("通常のバフ"), _owner);

        Assert.IsNull(_f.Manager.FindCounterAbility(_owner.Id));
    }

    // 反撃の効果が複数付いていれば、付与順が一番新しいものの反撃のアビリティを返す
    [Test]
    public void FindCounterAbility_複数付いていれば付与順が一番新しいものを返す()
    {
        var older = _f.Assets.CreateCounterAbility();
        var newer = _f.Assets.CreateCounterAbility();
        var olderStance = _f.Assets.CreateCounterStance(older, "古い構え");
        var newerStance = _f.Assets.CreateCounterStance(newer, "新しい構え");
        _f.Manager.TryApply(_owner.Id, olderStance, _owner);
        _f.Manager.TryApply(_owner.Id, newerStance, _owner);

        Assert.AreSame(newer, _f.Manager.FindCounterAbility(_owner.Id));
    }

    // 一番新しい構えが外れたら、古い構えの反撃のアビリティに戻る
    [Test]
    public void FindCounterAbility_新しい構えが外れると古い構えのアビリティになる()
    {
        var older = _f.Assets.CreateCounterAbility();
        var newer = _f.Assets.CreateCounterAbility();
        var olderStance = _f.Assets.CreateCounterStance(older, "古い構え");
        var newerStance = _f.Assets.CreateCounterStance(newer, "新しい構え");
        _f.Manager.TryApply(_owner.Id, olderStance, _owner);
        _f.Manager.TryApply(_owner.Id, newerStance, _owner);

        _f.Manager.TryRemoveEffect(_owner.Id, newerStance);

        Assert.AreSame(older, _f.Manager.FindCounterAbility(_owner.Id));
    }

    // 構えが解除されたら null に戻る
    [Test]
    public void FindCounterAbility_構えが解除されるとnull()
    {
        var stance = _f.GiveCounterStance(_owner);

        _f.Manager.TryRemoveEffect(_owner.Id, stance);

        Assert.IsNull(_f.Manager.FindCounterAbility(_owner.Id));
    }

    // 持続ターン(5)が残っている間(4ターン経過)は返し、切れて消えたら null
    [Test]
    public void FindCounterAbility_持続ターンが残っている間は返し切れるとnull()
    {
        var counterAbility = _f.Assets.CreateCounterAbility();
        _f.GiveCounterStance(_owner, counterAbility);

        for (var i = 0; i < 4; i++)
        {
            _f.Inner.TurnManager.EndTurn(_owner);
        }
        Assert.AreSame(counterAbility, _f.Manager.FindCounterAbility(_owner.Id), "4ターン経過ではまだ残っているはず");

        _f.Inner.TurnManager.EndTurn(_owner);

        Assert.IsNull(_f.Manager.FindCounterAbility(_owner.Id));
    }

    // 反撃のアビリティが未設定(null)の構えは、反撃しない扱い(null)
    [Test]
    public void FindCounterAbility_反撃のアビリティが未設定の構えはnull()
    {
        var stance = _f.Assets.CreateCounterStance(null);
        _f.Manager.TryApply(_owner.Id, stance, _owner);

        Assert.IsNull(_f.Manager.FindCounterAbility(_owner.Id));
    }
}
