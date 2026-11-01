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
        if (!TryClaimInstance())
        {
            Destroy(gameObject);
            return;
        }
        DontDestroyOnLoad(gameObject);
        base.Awake();
    }

    // 重複防止ガードとInstanceのセット。シーン内に自身以外のRootLifeTimeScopeがあればfalseを返し、
    // Instanceは変更しない。唯一ならInstanceに自身をセットしてtrueを返す。
    // EditModeではAwake内のDontDestroyOnLoad/Destroyが使えないため、テストから直接呼べるよう切り出している。
    public bool TryClaimInstance()
    {
        if (FindObjectsByType<RootLifeTimeScope>(FindObjectsSortMode.None).Length > 1)
        {
            return false;
        }
        Instance = this;
        return true;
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
