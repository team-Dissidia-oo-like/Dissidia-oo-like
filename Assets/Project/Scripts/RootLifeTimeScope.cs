using UnityEngine;
using VContainer;
using VContainer.Unity;


public class RootLifeTimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Database ---
        builder.Register<CharacterDatabase>(Lifetime.Singleton);
        builder.Register<MissionDatabase>(Lifetime.Singleton);
    }
    
}
