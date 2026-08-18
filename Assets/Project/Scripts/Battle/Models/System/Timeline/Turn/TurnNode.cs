public class TurnNode
{
    public TurnNode(CharacterStatus actor, int turnOrder)
    {
        Actor = actor;
        TurnOrder = turnOrder;
    }

    public CharacterStatus Actor { get; }
    public int TurnOrder { get; }
}
