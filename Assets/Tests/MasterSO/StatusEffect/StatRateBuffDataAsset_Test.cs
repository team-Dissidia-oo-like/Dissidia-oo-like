using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// 割合ステータスアップ(StatRateBuffDataAsset)の検証。攻撃力・守備力・素早さを、素の値に対する割合で上げ、解除で同じ量を引く。
// 根拠: Spec-Documents システム/Battle/状態効果/割合ステータスアップ.md、設計判断/状態効果/個別効果.md D-285、
//       ゲームデータ 誇示(攻撃力+10%・守備力+20%。トライオンなら+13・+20、モリコーなら+6.5・+10)・追い風(素早さ+10%。モリコー+10、トライオン+9)
// 設計書に無い前提: 割合は public float AttackRate / DefenseRate / SpeedRate (0.1 = 10%。上げないステータスは0)。
//                   BuffDataAssetの派生(バフなのでスティール・ミラージュスワップの対象)
public class StatRateBuffDataAsset_Test
{
    const float Tolerance = 1e-4f;

    readonly List<Object> _created = new();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in _created)
        {
            if (obj != null) Object.DestroyImmediate(obj);
        }
        _created.Clear();
    }

    // トライオン(Hard)相当: 攻撃力130・守備力100・素早さ90
    static CharacterStatus CreateTrion() =>
        new CharacterStatus("trion", "トライオン", null, CharacterTeam.Enemy, 90f, 130f, 100f, 5000);

    // モリコー(Hard)相当: 攻撃力65・守備力50・素早さ100
    static CharacterStatus CreateMorikou() =>
        new CharacterStatus("morikou", "モリコー", null, CharacterTeam.Enemy, 100f, 65f, 50f, 2500);

    StatRateBuffDataAsset CreateBuff(string name, float attackRate, float defenseRate, float speedRate)
    {
        var asset = ScriptableObject.CreateInstance<StatRateBuffDataAsset>();
        asset.Name = name;
        asset.DurationTurns = 3;
        asset.AttackRate = attackRate;
        asset.DefenseRate = defenseRate;
        asset.SpeedRate = speedRate;
        var onValidate = typeof(StatusEffectDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
        _created.Add(asset);
        return asset;
    }

    StatRateBuffDataAsset CreateBoast() => CreateBuff("誇示", 0.1f, 0.2f, 0f);

    // バフとして扱われる(BuffDataAssetの派生)
    [Test]
    public void バフとして扱われる()
    {
        Assert.IsInstanceOf<BuffDataAsset>(CreateBoast());
    }

    // 誇示をトライオンに付けると、攻撃力が素の130の10%(+13)上がり143になる
    [Test]
    public void OnApplied_攻撃力が素の値の割合ぶん上がる()
    {
        var trion = CreateTrion();

        CreateBoast().OnApplied(trion, null);

        Assert.AreEqual(143f, trion.Attack, Tolerance);
    }

    // 誇示をトライオンに付けると、守備力が素の100の20%(+20)上がり120になる
    [Test]
    public void OnApplied_守備力が素の値の割合ぶん上がる()
    {
        var trion = CreateTrion();

        CreateBoast().OnApplied(trion, null);

        Assert.AreEqual(120f, trion.Defense, Tolerance);
    }

    // 追い風をモリコーに付けると、素早さが素の100の10%(+10)上がり110になる
    [Test]
    public void OnApplied_素早さが素の値の割合ぶん上がる()
    {
        var morikou = CreateMorikou();

        CreateBuff("追い風", 0f, 0f, 0.1f).OnApplied(morikou, null);

        Assert.AreEqual(110f, morikou.Speed, Tolerance);
    }

    // 割合0%のステータスは変わらない: 誇示(素早さ0%)を付けても素早さはそのまま
    [Test]
    public void OnApplied_割合0のステータスは変わらない()
    {
        var trion = CreateTrion();

        CreateBoast().OnApplied(trion, null);

        Assert.AreEqual(90f, trion.Speed, Tolerance);
    }

    // 同じアセットでもキャラの素の値で上げ幅が変わる: 誇示をモリコーに付けると攻撃力+6.5(71.5)・守備力+10(60)
    [Test]
    public void OnApplied_上げ幅は付いたキャラの素の値で決まる()
    {
        var morikou = CreateMorikou();

        CreateBoast().OnApplied(morikou, null);

        Assert.AreEqual(71.5f, morikou.Attack, Tolerance);
        Assert.AreEqual(60f, morikou.Defense, Tolerance);
    }

    // 上げ幅は今の値ではなく素の値に対する割合: 守備力ダウン(−20)で80になっていても、+20%は素の100の20(+20)で100
    [Test]
    public void OnApplied_今の値ではなく素の値に対する割合で上がる()
    {
        var trion = CreateTrion();
        trion.Defense = 80f;

        CreateBoast().OnApplied(trion, null);

        Assert.AreEqual(100f, trion.Defense, Tolerance);
    }

    // 解除すると、上げた分がそのまま戻る(攻撃力・守備力・素早さすべて)
    [Test]
    public void OnRemoved_上げた分が戻る()
    {
        var trion = CreateTrion();
        var buff = CreateBuff("全部", 0.1f, 0.2f, 0.3f);
        buff.OnApplied(trion, null);

        buff.OnRemoved(trion, null);

        Assert.AreEqual(130f, trion.Attack, Tolerance);
        Assert.AreEqual(100f, trion.Defense, Tolerance);
        Assert.AreEqual(90f, trion.Speed, Tolerance);
    }

    // 付与と解除の間に他の効果で守備力が下がっても、解除で戻す量は付与で足した量と同じ(120→守備力ダウンで100→解除で80)
    [Test]
    public void OnRemoved_間に他の効果が付いても足した量だけ引く()
    {
        var trion = CreateTrion();
        var boast = CreateBoast();
        boast.OnApplied(trion, null);
        trion.Defense -= 20f; // 守備力ダウン(−20)相当

        boast.OnRemoved(trion, null);

        Assert.AreEqual(80f, trion.Defense, Tolerance);
    }

    // 対象がnull(StatusEffectManagerがIdから解決できなかった)でも例外を投げない
    [Test]
    public void 対象がnullでも例外を投げない()
    {
        var boast = CreateBoast();

        Assert.DoesNotThrow(() => boast.OnApplied(null, null));
        Assert.DoesNotThrow(() => boast.OnRemoved(null, null));
    }

    // 同名の上書き(古い側の解除→新しい側の付与)では、割合が違っても値は新しい側の分だけ上がった状態になる(+10%→+20%で守備力120)
    [Test]
    public void 同名で割合の違うバフに上書きされても値は壊れない()
    {
        var (manager, enemy) = CreateManagerWithEnemy();
        manager.TryApply(enemy.Id, CreateBuff("誇示", 0f, 0.1f, 0f));

        manager.TryApply(enemy.Id, CreateBuff("誇示", 0f, 0.2f, 0f));

        Assert.AreEqual(120f, enemy.Defense, Tolerance);
    }

    // StatusEffectManager経由で付けて外すと、素の値に戻る
    [Test]
    public void StatusEffectManagerで付けて外すと素の値に戻る()
    {
        var (manager, enemy) = CreateManagerWithEnemy();
        var boast = CreateBoast();
        manager.TryApply(enemy.Id, boast);
        Assert.AreEqual(120f, enemy.Defense, Tolerance, "前提: 付与で守備力が上がっていない");

        manager.TryRemoveEffect(enemy.Id, boast);

        Assert.AreEqual(100f, enemy.Defense, Tolerance);
        Assert.AreEqual(130f, enemy.Attack, Tolerance);
    }

    // トライオン相当の敵1体とプレイヤー1体のStatusEffectManager
    (StatusEffectManager manager, CharacterStatus enemy) CreateManagerWithEnemy()
    {
        var enemyAsset = ScriptableObject.CreateInstance<EnemyDataAsset>();
        enemyAsset.Name = "トライオン";
        enemyAsset.HP = 5000;
        enemyAsset.Attack = 130f;
        enemyAsset.Defense = 100f;
        enemyAsset.Speed = 90f;
        EnsureCharacterId(enemyAsset);
        _created.Add(enemyAsset);

        var playerAsset = ScriptableObject.CreateInstance<PlayerDataAsset>();
        playerAsset.Name = "Player";
        playerAsset.HP = 100;
        playerAsset.Speed = 10f;
        EnsureCharacterId(playerAsset);
        _created.Add(playerAsset);

        var setup = new BattleSetupData();
        setup.Set(
            new List<PlayerDataPositionPair> { new PlayerDataPositionPair(playerAsset, 0) },
            new List<EnemyDataPositionPair> { new EnemyDataPositionPair(enemyAsset, 0) });
        var members = new BattleMemberManager(setup);
        var manager = new StatusEffectManager(new TurnManager(members, new TurnOrderCalculator()), members);
        return (manager, members.Characters.First(c => c.Team == CharacterTeam.Enemy));
    }

    static void EnsureCharacterId(CharacterDataAsset asset)
    {
        var onValidate = typeof(CharacterDataAsset).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
        onValidate.Invoke(asset, null);
    }
}
