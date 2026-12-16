public enum AbilityTarget
{
    Single,
    All,
    SingleAlly,
    AllAlly,
    RandomOpponent, // 1発ごとに、生きている相手から等確率で1人を選び直す(例: あばれる)
}
