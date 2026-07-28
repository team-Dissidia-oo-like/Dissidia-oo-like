using VContainer;
using VContainer.Unity;

public class EditLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Model ---
        builder.Register<CharacterDatabase>(Lifetime.Singleton);
        builder.Register<MissionDatabase>(Lifetime.Singleton);
        builder.Register<EditMemberManager>(Lifetime.Singleton);
        builder.Register<MissionManager>(Lifetime.Singleton);

        // --- ViewModel ---

        // --- View ---

        // --- Initializer ---
        builder.RegisterEntryPoint<EditInitializer>();
    }
}
