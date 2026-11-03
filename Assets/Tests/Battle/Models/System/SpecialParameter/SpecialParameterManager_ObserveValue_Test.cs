using System;
using System.Collections.Generic;
using NUnit.Framework;
using R3;
using UnityEngine;
using Object = UnityEngine.Object;

// SpecialParameterManager.ObserveValue(ボルテージの値の変化の通知)の検証。
// 根拠: チケット#364 実装方針「3. ボルテージの値の変化を知らせる」
// - ObserveValue(string characterId, SpecialParameterDataAsset parameter): R3の Observable<int>
// - 購読した瞬間に今の値を流し、その後は値が変わるたびに流す(Increment・ResetAll。値が変わらないときは流さない)
// - 未登録なら初期値を1回だけ流す
// - 既存の GetValue・Increment・ResetAll の挙動は変えない(既存の SpecialParameterManager_Test が確かめる)
public class SpecialParameterManager_ObserveValue_Test
{
    SpecialParameterManager _manager;
    List<Object> _created;
    SpecialParameterDataAsset _voltage;
    List<int> _received;
    IDisposable _subscription;

    [SetUp]
    public void SetUp()
    {
        _manager = new SpecialParameterManager();
        _created = new List<Object>();
        _voltage = CreateParameter("ボルテージ", 1, 10);
        _received = new List<int>();
    }

    [TearDown]
    public void TearDown()
    {
        _subscription?.Dispose();
        foreach (var obj in _created)
        {
            Object.DestroyImmediate(obj);
        }
    }

    SpecialParameterDataAsset CreateParameter(string name, int initialValue, int maxValue)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        _created.Add(asset);
        return asset;
    }

    void Observe(string characterId, SpecialParameterDataAsset parameter) =>
        _subscription = _manager.ObserveValue(characterId, parameter).Subscribe(_received.Add);

    // 登録済みのキャラを購読すると、その瞬間に今の値(初期値1)が1回流れる
    [Test]
    public void ObserveValue_購読した瞬間に今の値が流れる()
    {
        _manager.Register("a", _voltage);

        Observe("a", _voltage);

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 値を変えた後に購読すると、初期値ではなく今の値(3)が流れる
    [Test]
    public void ObserveValue_値を変えた後に購読すると今の値が流れる()
    {
        _manager.Register("a", _voltage);
        _manager.Increment("a", _voltage, 2);

        Observe("a", _voltage);

        CollectionAssert.AreEqual(new[] { 3 }, _received);
    }

    // Incrementで値が変わるたびに、新しい値が流れる(1 → 2 → 3)
    [Test]
    public void ObserveValue_Incrementで値が変わるたびに流れる()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);

        _manager.Increment("a", _voltage);
        _manager.Increment("a", _voltage);

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, _received);
    }

    // 増減量を指定したIncrement(+3、-2)でも、変わった後の値が流れる(1 → 4 → 2)
    [Test]
    public void ObserveValue_増減量を指定したIncrementでも流れる()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);

        _manager.Increment("a", _voltage, 3);
        _manager.Increment("a", _voltage, -2);

        CollectionAssert.AreEqual(new[] { 1, 4, 2 }, _received);
    }

    // 最大値に達していてIncrementしても値が変わらないときは流れない
    [Test]
    public void ObserveValue_最大値でIncrementしても値が変わらなければ流れない()
    {
        _manager.Register("a", _voltage);
        _manager.Increment("a", _voltage, 9);
        Observe("a", _voltage);

        _manager.Increment("a", _voltage);

        CollectionAssert.AreEqual(new[] { 10 }, _received);
    }

    // 増減量0のIncrementでは値が変わらないので流れない
    [Test]
    public void ObserveValue_増減量0のIncrementでは流れない()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);

        _manager.Increment("a", _voltage, 0);

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // ResetAllで初期値に戻ると、初期値が流れる(1 → 3 → 1)
    [Test]
    public void ObserveValue_ResetAllで値が戻ると流れる()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);
        _manager.Increment("a", _voltage, 2);

        _manager.ResetAll("a");

        CollectionAssert.AreEqual(new[] { 1, 3, 1 }, _received);
    }

    // 既に初期値のときのResetAllは値が変わらないので流れない
    [Test]
    public void ObserveValue_初期値のままResetAllしても流れない()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);

        _manager.ResetAll("a");

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 別のキャラの値が変わっても、購読しているキャラには流れない
    [Test]
    public void ObserveValue_別のキャラの値が変わっても流れない()
    {
        _manager.Register("a", _voltage);
        _manager.Register("b", _voltage);
        Observe("a", _voltage);

        _manager.Increment("b", _voltage);
        _manager.ResetAll("b");

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 同じキャラの別の特殊パラメータの値が変わっても、購読しているパラメータには流れない
    [Test]
    public void ObserveValue_別の特殊パラメータの値が変わっても流れない()
    {
        var other = CreateParameter("別のパラメータ", 0, 10);
        _manager.Register("a", _voltage);
        _manager.Register("a", other);
        Observe("a", _voltage);

        _manager.Increment("a", other);

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 未登録のキャラを購読すると、初期値が1回だけ流れる
    [Test]
    public void ObserveValue_未登録なら初期値が1回流れる()
    {
        Observe("a", _voltage);

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 未登録のキャラは、IncrementやResetAllを呼んでも(値が変わらないので)初期値の1回以外は流れない
    [Test]
    public void ObserveValue_未登録ならIncrementやResetAllでも流れない()
    {
        Observe("a", _voltage);

        _manager.Increment("a", _voltage);
        _manager.ResetAll("a");

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 購読を解除した後の変化は流れない
    [Test]
    public void ObserveValue_購読を解除した後は流れない()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);
        _subscription.Dispose();

        _manager.Increment("a", _voltage);

        CollectionAssert.AreEqual(new[] { 1 }, _received);
    }

    // 同じキャラ・パラメータを2つ購読すれば、どちらにも同じ値が流れる
    [Test]
    public void ObserveValue_2つの購読のどちらにも流れる()
    {
        _manager.Register("a", _voltage);
        var second = new List<int>();
        Observe("a", _voltage);
        using var secondSubscription = _manager.ObserveValue("a", _voltage).Subscribe(second.Add);

        _manager.Increment("a", _voltage);

        CollectionAssert.AreEqual(new[] { 1, 2 }, _received);
        CollectionAssert.AreEqual(new[] { 1, 2 }, second);
    }

    // 購読していても、GetValueの返す値は変わらない(通知と値が食い違わない)
    [Test]
    public void ObserveValue_流れた最後の値はGetValueと一致する()
    {
        _manager.Register("a", _voltage);
        Observe("a", _voltage);

        _manager.Increment("a", _voltage, 4);

        Assert.AreEqual(_manager.GetValue("a", _voltage), _received[_received.Count - 1]);
    }
}
