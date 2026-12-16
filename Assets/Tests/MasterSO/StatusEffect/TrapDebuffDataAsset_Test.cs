using NUnit.Framework;
using UnityEngine;

// トラップのデータ(TrapDebuffDataAsset)の既定値と型を、設計書(Spec-Documents システム/状態効果/トラップ.md 登場クラス)に沿って検証する。
// 設計書に無い前提: 倍率のフィールド名は PowerMultiplier、攻撃回数は AttackCount
public class TrapDebuffDataAsset_Test
{
    TrapDebuffDataAsset _trap;

    [SetUp]
    public void SetUp()
    {
        _trap = ScriptableObject.CreateInstance<TrapDebuffDataAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_trap);
    }

    // 新規作成したトラップの威力の倍率は既定で0.7
    [Test]
    public void 既定の倍率は0_7()
    {
        Assert.AreEqual(0.7f, _trap.PowerMultiplier, 1e-6f);
    }

    // 新規作成したトラップの攻撃回数は既定で1
    [Test]
    public void 既定の攻撃回数は1()
    {
        Assert.AreEqual(1, _trap.AttackCount);
    }

    // トラップはデバフとして扱われる(DebuffDataAssetの派生で、バフではない)
    [Test]
    public void トラップはデバフの派生()
    {
        Assert.IsInstanceOf<DebuffDataAsset>(_trap);
        Assert.IsNotInstanceOf<BuffDataAsset>(_trap);
    }
}
