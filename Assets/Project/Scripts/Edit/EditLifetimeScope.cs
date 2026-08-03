using VContainer;
using VContainer.Unity;

public class EditLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Model ---
            builder.Register<EditMemberManager>(Lifetime.Singleton);
            builder.Register<MissionManager>(Lifetime.Singleton);
            builder.Register<EditCursorSystem>(Lifetime.Singleton);
            builder.Register<EditMenuManager>(Lifetime.Singleton);

        // --- ViewModel ---

        // --- View ---

        // --- Initializer ---
        builder.RegisterEntryPoint<EditInitializer>();
    }
}
