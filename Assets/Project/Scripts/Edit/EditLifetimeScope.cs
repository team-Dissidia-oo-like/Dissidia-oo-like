using VContainer;
using VContainer.Unity;

public class EditLifetimeScope : LifetimeScope
{
    // RootLifeTimeScope.Instanceを直接返すことで、Inspector上のparentReference(TypeName)による
    // シーン内型検索(FindAnyObjectByType)を経由せず親を解決する(ticket-171)。
    // RootLifeTimeScope生成直後などInstanceがまだ無い場合はnullを返し、既存のparentReferenceによる
    // 型検索へフォールバックする。
    protected override LifetimeScope FindParent() => RootLifeTimeScope.Instance;

    protected override void Configure(IContainerBuilder builder)
    {
        // --- Model ---
            builder.Register<EditMemberManager>(Lifetime.Singleton);
            builder.Register<EditCursorSystem>(Lifetime.Singleton);
            builder.Register<EditMenuManager>(Lifetime.Singleton);
            builder.Register<EditUiManager>(Lifetime.Singleton);
            builder.Register<EditInput>(Lifetime.Singleton);

        // --- ViewModel ---
            builder.Register<EditMenu_ViewModel>(Lifetime.Singleton);
        // --- View ---
            builder.RegisterComponentInHierarchy<EditMenu_ParentView>();

        // --- Sound ---
            builder.Register<EditSoundTrigger>(Lifetime.Singleton);
            // コンストラクタで購読するだけで誰からも依存注入されないため、明示的にResolveして構築を強制する
            builder.RegisterBuildCallback(resolver => resolver.Resolve<EditSoundTrigger>());
    }
}
