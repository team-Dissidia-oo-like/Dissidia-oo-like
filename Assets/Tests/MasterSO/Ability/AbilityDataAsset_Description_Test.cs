using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// AbilityDataAssetに追加される手書きの説明文フィールドDescriptionを検証する(ticket-262)。
// ロジックを持たないフィールドのため、Inspectorでの入力方法(public string・[TextArea]で複数行入力)のみを確認する。
public class AbilityDataAsset_Description_Test
{
    // Descriptionはpublicなstringフィールドとして定義されている(Inspectorで編集でき、Viewから参照できる)
    [Test]
    public void Description_publicなstringフィールドである()
    {
        var field = typeof(AbilityDataAsset).GetField(nameof(AbilityDataAsset.Description), BindingFlags.Public | BindingFlags.Instance);

        Assert.IsNotNull(field);
        Assert.AreEqual(typeof(string), field.FieldType);
    }

    // Descriptionには[TextArea]属性が付いており、Inspectorで複数行入力できる
    [Test]
    public void Description_TextArea属性で複数行入力できる()
    {
        var field = typeof(AbilityDataAsset).GetField(nameof(AbilityDataAsset.Description), BindingFlags.Public | BindingFlags.Instance);

        Assert.IsNotNull(field.GetCustomAttribute<TextAreaAttribute>());
    }
}
