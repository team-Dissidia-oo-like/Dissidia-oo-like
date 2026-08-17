using UnityEngine;
using VContainer;
using VContainer.Unity;


public class RootLifeTimeScope : LifetimeScope
{
    protected override void Awake()
    {
        if (FindObjectsByType<RootLifeTimeScope>(FindObjectsSortMode.None).Length > 1)
        {
            Destroy(gameObject);
            return;
        }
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
