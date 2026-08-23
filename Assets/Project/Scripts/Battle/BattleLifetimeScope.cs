using VContainer;
using VContainer.Unity;

public class BattleLifetimeScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
        // --- 1. Models ---
        builder.Register<BattleMemberManager>(Lifetime.Singleton);
        builder.Register<TurnOrderCalculator>(Lifetime.Singleton);
        builder.Register<TurnManager>(Lifetime.Singleton);
        builder.Register<StatusEffectManager>(Lifetime.Singleton);
        builder.Register<SpecialParameterManager>(Lifetime.Singleton);
        builder.Register<BattleInput>(Lifetime.Singleton);
        builder.Register<BattleMenuManager>(Lifetime.Singleton);
        builder.Register<BattleCursorSystem>(Lifetime.Singleton);
        builder.Register<BattleLoop>(Lifetime.Singleton);

        // --- 2. ViewModels ---
        builder.Register<Turn_ViewModel>(Lifetime.Singleton);
        builder.Register<BattleMenu_ViewModel>(Lifetime.Singleton);

        // --- 3. Views ---
        // インスペクターで配置済みの Turn_View をコンテナに登録
        builder.RegisterComponentInHierarchy<Turn_View>();
        // インスペクターで配置済みの BattleMenu_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<BattleMenu_ParentView>();

        // エントリーポイント（初期化処理などを実行するトリガー）の登録
        builder.RegisterEntryPoint<BattleInitializer>();
    }
}
