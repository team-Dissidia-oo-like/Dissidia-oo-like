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
    public float NextTurnCount { get; set; }
    public float Speed { get; set; }
    public float Attack { get; set; }
    public float Defense { get; set; }
    public int MaxHp { get; }
    public int CurrentHp { get; set; }
    public bool IsAlive => CurrentHp > 0;
}
