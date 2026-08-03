using UnityEngine;
using VContainer;
using VContainer.Unity;


public class RootLifeTimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Database ---
        builder.Register<CharacterDatabase>(Lifetime.Singleton)
        .AsImplementedInterfaces()
        .AsSelf();

        builder.Register<MissionDatabase>(Lifetime.Singleton)
        .AsImplementedInterfaces()
        .AsSelf();
    }
    
}
