using UnityEngine;

public class CharacterStatus
{
    public CharacterStatus(string id, string name, Sprite icon, CharacterTeam team, float speed)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Team = team;
        Speed = speed;
    }

    public string Id { get; }
    public string Name { get; }
    public Sprite Icon { get; }
    public CharacterTeam Team { get; }
    public float NextTurnCount { get; set; }
    public float Speed { get; set; }
}
