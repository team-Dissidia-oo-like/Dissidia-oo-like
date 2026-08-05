using VContainer;
using VContainer.Unity;

public class EditLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- Model ---
            builder.Register<EditMemberManager>(Lifetime.Singleton);
            builder.Register<EditCursorSystem>(Lifetime.Singleton);
            builder.Register<EditMenuManager>(Lifetime.Singleton);

        // --- ViewModel ---
            builder.Register<EditMenu_ViewModel>(Lifetime.Singleton);
        // --- View ---

        // --- Initializer ---
        builder.RegisterEntryPoint<EditInitializer>();
    }
}
