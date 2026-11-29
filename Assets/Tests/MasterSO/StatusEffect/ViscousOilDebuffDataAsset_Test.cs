using NUnit.Framework;
using UnityEngine;

// 粘性オイルのデバフ(ViscousOilDebuffDataAsset)の検証。火耐性・守備力は固定値で、素早さだけ素の値に対する割合で下げ、解除で戻す。
// 根拠: Spec-Documents ゲームデータ/敵/Tamasai2026/Hard/モリコー/バフ・デバフ/粘性オイル.md(火耐性−0.5、守備力−20、素早さ−素の値の10%)、
//       設計判断/状態効果/個別効果.md D-285
// 設計書に無い前提: 下げ幅は public float FireResistanceAmount(火耐性を下げる量、正の値) / DefenseAmount(守備力を下げる固定値) /
//                   SpeedRate(素早さを下げる割合。0.1 = 素の値の10%)。DebuffDataAssetの派生
public class ViscousOilDebuffDataAsset_Test
{
    const float Tolerance = 1e-4f;

    ViscousOilDebuffDataAsset _oil;

    [SetUp]
    public void SetUp()
    {
        _oil = ScriptableObject.CreateInstance<ViscousOilDebuffDataAsset>();
        _oil.Name = "粘性オイル";
        _oil.FireResistanceAmount = 0.5f;
        _oil.DefenseAmount = 20f;
        _oil.SpeedRate = 0.1f;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_oil);
    }

    // 守備力100・素早さ100の味方
    static CharacterStatus CreatePlayer(float speed = 100f, float defense = 100f) =>
        new CharacterStatus("p0", "味方", null, CharacterTeam.Player, speed, 50f, defense, 500);

    // デバフとして扱われる(DebuffDataAssetの派生。聖なる護り・ミラージュスワップ・解除条件の対象になる)
    [Test]
    public void デバフとして扱われる()
    {
        Assert.IsInstanceOf<DebuffDataAsset>(_oil);
    }

    // 付くと火耐性が0.5下がる(耐性0の味方なら−0.5)
    [Test]
    public void OnApplied_火耐性が下がる()
    {
        var player = CreatePlayer();

        _oil.OnApplied(player, null);

        Assert.AreEqual(-0.5f, player.GetAttributeResistance(AttributeType.Fire), Tolerance);
    }

    // 火耐性−0.5で、耐性0の味方は火属性が弱点になる(ほのお・ブレスの発動条件を満たす)
    [Test]
    public void OnApplied_耐性0の味方は火弱点になる()
    {
        var player = CreatePlayer();

        _oil.OnApplied(player, null);

        Assert.IsTrue(player.IsWeakTo(AttributeType.Fire));
    }

    // 火以外の属性の耐性は変わらない
    [Test]
    public void OnApplied_火以外の耐性は変わらない()
    {
        var player = CreatePlayer();

        _oil.OnApplied(player, null);

        Assert.AreEqual(0f, player.GetAttributeResistance(AttributeType.Water), Tolerance);
        Assert.IsFalse(player.IsWeakTo(AttributeType.Water));
    }

    // 守備力は固定値で20下がる: 守備力100なら80
    [Test]
    public void OnApplied_守備力が固定値で下がる()
    {
        var player = CreatePlayer(defense: 100f);

        _oil.OnApplied(player, null);

        Assert.AreEqual(80f, player.Defense, Tolerance);
    }

    // 守備力の下げ幅は素の値によらず固定: 守備力20の後衛でも20下がる(割合だと後衛にほとんど効かないため固定値にした)
    [Test]
    public void OnApplied_守備力の下げ幅は素の値によらない()
    {
        var player = CreatePlayer(defense: 20f);

        _oil.OnApplied(player, null);

        Assert.AreEqual(0f, player.Defense, Tolerance);
    }

    // 素早さは素の値の10%下がる: 素早さ100なら90
    [Test]
    public void OnApplied_素早さが素の値の割合ぶん下がる()
    {
        var player = CreatePlayer(speed: 100f);

        _oil.OnApplied(player, null);

        Assert.AreEqual(90f, player.Speed, Tolerance);
    }

    // 素早さの下げ幅はキャラの素の値で変わる: 素早さ70なら−7で63
    [Test]
    public void OnApplied_素早さの下げ幅は付いたキャラの素の値で決まる()
    {
        var player = CreatePlayer(speed: 70f);

        _oil.OnApplied(player, null);

        Assert.AreEqual(63f, player.Speed, Tolerance);
    }

    // 素早さの下げ幅は今の値ではなく素の値に対する割合: 素早さダウン(−5)で95になっていても、−10%は素の100の10で85
    [Test]
    public void OnApplied_素早さは今の値ではなく素の値に対する割合で下がる()
    {
        var player = CreatePlayer(speed: 100f);
        player.Speed = 95f;

        _oil.OnApplied(player, null);

        Assert.AreEqual(85f, player.Speed, Tolerance);
    }

    // 外れると、火耐性・守備力・素早さがすべて元に戻る
    [Test]
    public void OnRemoved_下げた分がすべて戻る()
    {
        var player = CreatePlayer();
        _oil.OnApplied(player, null);

        _oil.OnRemoved(player, null);

        Assert.AreEqual(0f, player.GetAttributeResistance(AttributeType.Fire), Tolerance);
        Assert.IsFalse(player.IsWeakTo(AttributeType.Fire), "外れた後に火弱点が残っている");
        Assert.AreEqual(100f, player.Defense, Tolerance);
        Assert.AreEqual(100f, player.Speed, Tolerance);
    }

    // 付与と解除の間に他の効果で素早さが上がっても、解除で戻す量は付与で引いた量と同じ(90→追い風相当+10で100→解除で110)
    [Test]
    public void OnRemoved_間に他の効果が付いても引いた量だけ戻す()
    {
        var player = CreatePlayer(speed: 100f);
        _oil.OnApplied(player, null);
        player.Speed += 10f;

        _oil.OnRemoved(player, null);

        Assert.AreEqual(110f, player.Speed, Tolerance);
    }

    // もともと火耐性を持つ敵に移されても(ミラージュスワップ)、その値から0.5下がり、外れると元の値に戻る
    [Test]
    public void 火耐性を持つキャラでも元の耐性から下げて戻す()
    {
        var enemy = new CharacterStatus("e0", "モリコー", null, CharacterTeam.Enemy, 100f, 65f, 50f, 2500);
        enemy.AddAttributeResistance(AttributeType.Fire, 0.25f);

        _oil.OnApplied(enemy, null);
        Assert.AreEqual(-0.25f, enemy.GetAttributeResistance(AttributeType.Fire), Tolerance, "前提: 元の耐性0.25から0.5下がっていない");
        _oil.OnRemoved(enemy, null);

        Assert.AreEqual(0.25f, enemy.GetAttributeResistance(AttributeType.Fire), Tolerance);
    }

    // 対象がnull(StatusEffectManagerがIdから解決できなかった)でも例外を投げない
    [Test]
    public void 対象がnullでも例外を投げない()
    {
        Assert.DoesNotThrow(() => _oil.OnApplied(null, null));
        Assert.DoesNotThrow(() => _oil.OnRemoved(null, null));
    }
}
