using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SpecialParameterManager_Test
{
    [Test]
    public void GetValue_WithoutRegister_ReturnsInitialValue()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 1, 10, created);

        Assert.AreEqual(1, manager.GetValue("a", voltage));

        DestroyAll(created);
    }

    [Test]
    public void Register_ThenGetValue_ReturnsInitialValue()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 1, 10, created);

        manager.Register("a", voltage);

        Assert.AreEqual(1, manager.GetValue("a", voltage));

        DestroyAll(created);
    }

    [Test]
    public void Increment_IncreasesValue_ForRegisteredCharacterOnly()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 1, 10, created);
        manager.Register("a", voltage);

        manager.Increment("a", voltage);

        Assert.AreEqual(2, manager.GetValue("a", voltage));
        Assert.AreEqual(1, manager.GetValue("b", voltage));

        DestroyAll(created);
    }

    [Test]
    public void Increment_DoesNotExceedMaxValue()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 9, 10, created);
        manager.Register("a", voltage);

        manager.Increment("a", voltage);
        manager.Increment("a", voltage);

        Assert.AreEqual(10, manager.GetValue("a", voltage));

        DestroyAll(created);
    }

    [Test]
    public void Increment_OnUnregisteredCharacter_DoesNothing()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 1, 10, created);

        manager.Increment("a", voltage);

        Assert.AreEqual(1, manager.GetValue("a", voltage));

        DestroyAll(created);
    }

    [Test]
    public void ResetAll_RestoresInitialValue()
    {
        var manager = new SpecialParameterManager();
        var created = new List<Object>();
        var voltage = CreateParameter("ボルテージ", 1, 10, created);
        manager.Register("a", voltage);
        manager.Increment("a", voltage);
        manager.Increment("a", voltage);

        manager.ResetAll("a");

        Assert.AreEqual(1, manager.GetValue("a", voltage));

        DestroyAll(created);
    }

    static SpecialParameterDataAsset CreateParameter(string name, int initialValue, int maxValue, List<Object> created)
    {
        var asset = ScriptableObject.CreateInstance<SpecialParameterDataAsset>();
        asset.Name = name;
        asset.InitialValue = initialValue;
        asset.MaxValue = maxValue;
        created.Add(asset);
        return asset;
    }

    static void DestroyAll(List<Object> objects)
    {
        foreach (var obj in objects)
        {
            Object.DestroyImmediate(obj);
        }
    }
}
