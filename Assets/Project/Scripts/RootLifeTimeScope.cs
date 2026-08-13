using VContainer;
using VContainer.Unity;


public class RootLifeTimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Database ---
        builder.RegisterEntryPoint<CharacterDatabase>()
        .AsSelf();

        builder.RegisterEntryPoint<MissionDatabase>()
        .AsSelf();

        builder.RegisterEntryPoint<EditUiDatabase>()
        .AsSelf();
    }
    
}
