using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CharacterStatus
{
    public CharacterStatus(string id, string name, Sprite icon, CharacterTeam team, float speed, float attack, float defense, int maxHp)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Team = team;
        Speed = speed;
        Attack = attack;
        Defense = defense;
        MaxHp = maxHp;
        CurrentHp = maxHp;
    }

    public string Id { get; }
    public string Name { get; }
    public Sprite Icon { get; }
    public CharacterTeam Team { get; }

    // Edit画面での配置スロット(0始まり)。ターン順ノードのアイコン出し分けなど、陣営内での並び順を要する表示に使う
    public int PartyIndex { get; set; }
    public float NextTurnCount { get; set; }
    public float Speed { get; set; }
    public float Attack { get; set; }
    public float Defense { get; set; }
    public int MaxHp { get; }
    public int CurrentHp { get; set; }
    public bool IsAlive => CurrentHp > 0;

    // 未設定(空リスト)なら耐性0%として扱う
    public List<AttributeTypeResistanceEntry> AttributeResistance { get; set; } = new();
    public List<AttackTypeResistanceEntry> AttackTypeResistance { get; set; } = new();

    // 未設定(空リスト)なら使用可能アビリティ無しとして扱う(敵は現状ここに何も入らない)
    public List<AbilityDataAsset> Abilities { get; set; } = new();

    public float GetAttributeResistance(AttributeType type) =>
        AttributeResistance.FirstOrDefault(e => e.Type == type).Value;

    public float GetAttackTypeResistance(AttackType type) =>
        AttackTypeResistance.FirstOrDefault(e => e.Type == type).Value;
}
