using UnityEngine;
using VContainer;
using VContainer.Unity;


public class RootLifeTimeScope : LifetimeScope
{
    // シーンをまたいで永続化する唯一のインスタンスへの参照。BattleLifetimeScope/EditLifetimeScopeが
    // FindParent()で直接この参照を返すことで、シーン読込み直後の1フレームだけ本体とシーン側の予備が
    // 共存する間にFindAnyObjectByTypeでどちらが返るか不定になる問題を回避する(ticket-171)。
    public static RootLifeTimeScope Instance { get; private set; }

    protected override void Awake()
    {
        if (FindObjectsByType<RootLifeTimeScope>(FindObjectsSortMode.None).Length > 1)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        base.Awake();
    }

    protected override void Configure(IContainerBuilder builder)
    {
        // --- Database ---
        builder.RegisterEntryPoint<CharacterDatabase>()
        .AsSelf();

        builder.RegisterEntryPoint<MissionDatabase>()
        .AsSelf();

        builder.RegisterEntryPoint<EditUiDatabase>()
        .AsSelf();

        // --- Cross-scene state ---
        builder.Register<BattleSetupData>(Lifetime.Singleton);
    }

}
