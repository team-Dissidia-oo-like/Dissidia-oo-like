using System.Collections.Generic;

// 属性弱点(ticket-315)のテストが共有する小さな部品。
// 耐性の書き込みは、実際のゲームで耐性を書き換える側(聖なる護りなど)と違い、テストの前提づくりのために直接代入する
public static class WeaknessTestHelper
{
    // characterの属性の耐性を value にする(同じ属性のエントリは1つにまとめる)。負の値なら、その属性が弱点になる
    public static void SetResistance(CharacterStatus character, AttributeType attribute, float value)
    {
        character.AttributeResistance.RemoveAll(e => e.Type == attribute);
        character.AttributeResistance.Add(new AttributeTypeResistanceEntry { Type = attribute, Value = value });
    }

    // 全属性(無属性を含む)の耐性を value にする
    public static void SetAllResistances(CharacterStatus character, float value)
    {
        character.AttributeResistance = new List<AttributeTypeResistanceEntry>();
        foreach (var attribute in (AttributeType[])System.Enum.GetValues(typeof(AttributeType)))
        {
            SetResistance(character, attribute, value);
        }
    }
}
