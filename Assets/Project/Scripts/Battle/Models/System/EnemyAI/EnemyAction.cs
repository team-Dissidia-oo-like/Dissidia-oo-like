// EnemyAbilitySelectorが選んだ結果。Targetは単体対象(Single/SingleAlly)のときだけ入り、全体対象ならnull
public class EnemyAction
{
    public EnemyAction(AbilityDataAsset ability, CharacterStatus target)
    {
        Ability = ability;
        Target = target;
    }

    public AbilityDataAsset Ability { get; }
    public CharacterStatus Target { get; }
}
