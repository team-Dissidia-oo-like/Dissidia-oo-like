using NUnit.Framework;

// CharacterStatus.BaseAttack(素のAttack)の検証(チケット#366「ダメージ・回復量の計算式の変更」の仕様節「Powerの意味」)。
// 仕様: 「素のAttack」= キャラクターデータから引き継いだ戦闘開始時のAttack。バフ・デバフでは変わらない
public class CharacterStatus_BaseAttack_Test
{
    static CharacterStatus Create(float attack) =>
        new CharacterStatus("c0", "キャラ", null, CharacterTeam.Player, 10f, attack, 100f, 100);

    // 作った時点の素のAttackは、渡したAttack(キャラクターデータの値)と同じ
    [TestCase(80f)]
    [TestCase(0f)]
    [TestCase(-10f)]
    public void BaseAttack_作った時点のAttackと同じ値になる(float attack)
    {
        var character = Create(attack);

        Assert.AreEqual(attack, character.BaseAttack);
        Assert.AreEqual(attack, character.Attack);
    }

    // Attackを書き換えても(バフ・デバフ相当)、素のAttackは変わらない
    [Test]
    public void BaseAttack_Attackを書き換えても変わらない()
    {
        var character = Create(80f);

        character.Attack = 96f;

        Assert.AreEqual(80f, character.BaseAttack);
    }

    // 戦闘ではキャラクターデータ(データアセット)のAttackが素のAttackになり、攻撃力ダウンが付いても変わらない
    [Test]
    public void BaseAttack_攻撃力ダウンが付いてもキャラクターデータの値のまま()
    {
        using var f = FormulaBattleFixture.Create(new[] { 80f }, new[] { 0f });
        var character = f.Players[0];

        f.Give(character, f.CreateAttackDown(16f), f.Enemies[0]);

        Assert.AreEqual(64f, character.Attack, "前提: 攻撃力ダウンでAttackが下がっていない");
        Assert.AreEqual(80f, character.BaseAttack);
    }
}
