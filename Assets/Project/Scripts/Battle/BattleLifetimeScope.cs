using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class BattleLifetimeScope : LifetimeScope
{
    [SerializeField] StatusEffectIconTableDataAsset _statusEffectIconTable;
    [SerializeField] GameObject _hpStopperFullHealEffectPrefab; // HPストッパー解除時の全回復で各味方の位置に出す演出(TrapEffect_View付きプレハブ)。未設定なら演出なしで回復だけ行う
    [SerializeField] ExChargeSettingsDataAsset _exChargeSettings;// EXチャージの溜まり方の数値(全キャラ共通)。未設定なら既定値のアセットを作って使う // 状態効果の分類 → アイコン画像の対応表。未設定なら効果アセットのIconだけで表示する(無ければ仮表示)

    [Header("デバッグ用: BattleSetupDataが空の場合のみ使う仮データ(Edit画面を経由せずbattle系シーン単体Playで動作確認するため)")]
    [SerializeField] List<PlayerDataAsset> _debugPlayers = new();
    [SerializeField] List<EnemyDataAsset> _debugEnemies = new();
    [SerializeField] MissionDataAsset _debugMission; // クエスト名表示の確認用。未設定ならクエスト名は空文字になる

    // RootLifeTimeScope.Instanceを直接返すことで、Inspector上のparentReference(TypeName)による
    // シーン内型検索(FindAnyObjectByType)を経由せず親を解決する(ticket-171)。
    // RootLifeTimeScope生成直後などInstanceがまだ無い場合はnullを返し、既存のparentReferenceによる
    // 型検索へフォールバックする。
    protected override LifetimeScope FindParent() => RootLifeTimeScope.Instance;

    protected override void Configure(IContainerBuilder builder)
    {
        // RegisterBuildCallbackは登録順に実行される単一のコールバックチェーンになっており、
        // RegisterEntryPoint(→TurnManager構築)より後だとキャラクターが空のままTurnManagerが構築されて例外になる。
        // 必ず一番先頭で登録し、他の何よりも先にBattleSetupDataへ仮データを投入する。
        builder.RegisterBuildCallback(SeedDebugBattleSetupDataIfEmpty);

        // --- 1. Models ---
        builder.Register<BattleMemberManager>(Lifetime.Singleton);
        builder.Register<TurnOrderCalculator>(Lifetime.Singleton);
        builder.Register<TurnManager>(Lifetime.Singleton);
        builder.Register<StatusEffectManager>(Lifetime.Singleton);
        builder.Register<SpecialParameterManager>(Lifetime.Singleton);
        builder.Register<AbilityUseManager>(Lifetime.Singleton);
        // 設定はInspectorで設定するアセットで未設定(null)もありうるため、型登録ではなく生成関数で渡す。
        // BattleLoopに注入されるので、構築の強制(RegisterBuildCallback)は要らない
        builder.Register(resolver => new ExChargeManager(ResolveExChargeSettings(), resolver.Resolve<AbilityMotionState>()), Lifetime.Singleton);
        builder.Register<SpecialParameterTriggerSystem>(Lifetime.Singleton);
        // SpecialParameterTriggerSystemは、コンストラクタで特殊パラメータの登録とTurnEnded・HPの購読を行うだけで
        // 他クラスから依存注入されないため、明示的にResolveして構築を強制する。
        // 頭上のボルテージ表示(StatusEffectOverhead_ParentView)が値を購読するより先に登録を済ませる必要がある。
        // RegisterComponentInHierarchyは呼んだ時点で自身を構築するコールバックを積むので、その登録(下の3.)より前のここで積む
        // (未登録のまま購読すると初期値が1回流れるだけで、その後の増加が表示に届かない)
        builder.RegisterBuildCallback(resolver => resolver.Resolve<SpecialParameterTriggerSystem>());
        builder.Register<BattleInput>(Lifetime.Singleton);
        builder.Register<BattleMenuManager>(Lifetime.Singleton);
        builder.Register<BattleCursorSystem>(Lifetime.Singleton);
        builder.Register<StatusInspectCursorSystem>(Lifetime.Singleton);
        builder.Register<BattleLoop>(Lifetime.Singleton);
        builder.Register<EnemyAbilitySelector>(Lifetime.Singleton);
        builder.Register<SystemRandomSource>(Lifetime.Singleton).As<IRandomSource>();
        builder.Register<BattleIntroState>(Lifetime.Singleton);
        builder.Register<AbilityMotionState>(Lifetime.Singleton);
        builder.Register<TotalDamagePopupState>(Lifetime.Singleton);
        // 全回復の演出プレハブはInspectorで設定するアセットで未設定(null)もありうるため、型登録ではなく生成関数で渡す
        builder.Register(resolver => new HpStopperManager(resolver.Resolve<BattleMemberManager>(), resolver.Resolve<AbilityMotionState>(), resolver.Resolve<StatusEffectManager>(), _hpStopperFullHealEffectPrefab), Lifetime.Singleton);
        builder.Register<HpStopperReleaseNoticeState>(Lifetime.Singleton);
        builder.Register<BattlePauseState>(Lifetime.Singleton);
        builder.Register<BattleRetireService>(Lifetime.Singleton);
        builder.Register<BattlePauseMenuManager>(Lifetime.Singleton);
        builder.Register<BattlePauseCursorSystem>(Lifetime.Singleton);
        builder.Register<BattleResultState>(Lifetime.Singleton);
        builder.Register<BattleResultService>(Lifetime.Singleton);
        builder.Register<BattleResultManager>(Lifetime.Singleton);
        builder.Register<BattleSoundTrigger>(Lifetime.Singleton);

        // --- 2. ViewModels ---
        builder.Register<Turn_ViewModel>(Lifetime.Singleton);
        builder.Register<BattleMenu_ViewModel>(Lifetime.Singleton);
        builder.Register<AllyStatus_ViewModel>(Lifetime.Singleton);
        builder.Register<EnemyStatus_ViewModel>(Lifetime.Singleton);
        // 対応表はInspectorで設定するアセットで未設定(null)もありうるため、型登録ではなく生成関数で渡す
        builder.Register(resolver => new StatusEffectDisplay_ViewModel(resolver.Resolve<StatusEffectManager>(), _statusEffectIconTable), Lifetime.Singleton);
        builder.Register<SpecialParameterDisplay_ViewModel>(Lifetime.Singleton);
        builder.Register<StatusInspect_ViewModel>(Lifetime.Singleton);
        builder.Register<BattleIntro_ViewModel>(Lifetime.Singleton);
        builder.Register<BattlePause_ViewModel>(Lifetime.Singleton);
        builder.Register<BattleResult_ViewModel>(Lifetime.Singleton);

        // --- 3. Views ---
        // インスペクターで配置済みの Turn_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<Turn_ParentView>();
        // インスペクターで配置済みの BattleMenu_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<BattleMenu_ParentView>();
        // インスペクターで配置済みの BattlePause_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<BattlePause_ParentView>();
        // インスペクターで配置済みの BattleResult_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<BattleResult_ParentView>();
        // インスペクターで配置済みの AllyStatus_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<AllyStatus_ParentView>();
        // インスペクターで配置済みの EnemyStatus_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<EnemyStatus_ParentView>();
        // インスペクターで配置済みの StatusInspect_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<StatusInspect_ParentView>();
        // インスペクターで配置済みの StatusEffectOverhead_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<StatusEffectOverhead_ParentView>();
        // インスペクターで配置済みの FieldCharacter_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<FieldCharacter_ParentView>();
        // インスペクターで配置済みの DamagePopup_ParentView をコンテナに登録
        builder.RegisterComponentInHierarchy<DamagePopup_ParentView>();
        // インスペクターで配置済みの QuestName_View をコンテナに登録
        builder.RegisterComponentInHierarchy<QuestName_View>();

        // エントリーポイント（初期化処理などを実行するトリガー）の登録
        builder.RegisterEntryPoint<BattleInitializer>();

        // BattlePauseCursorSystemはコンストラクタで入力購読を行うだけで、他クラスから
        // 依存注入されない(公開プロパティを持たない)ため、明示的にResolveして構築を強制する
        builder.RegisterBuildCallback(resolver => resolver.Resolve<BattlePauseCursorSystem>());
        // BattleResultManagerも同様に、コンストラクタで入力購読を行うだけで他クラスから
        // 依存注入されないため、明示的にResolveして構築を強制する
        builder.RegisterBuildCallback(resolver => resolver.Resolve<BattleResultManager>());
        // QuestName_Viewも他のクラスから依存注入されない(Constructでテキストを流し込むだけの)ため、
        // 明示的にResolveして構築を強制する
        builder.RegisterBuildCallback(resolver => resolver.Resolve<QuestName_View>());
        // StatusEffectOverhead_ParentViewも他のクラスから依存注入されない(Constructで頭上のアイコン列を生成するだけの)ため、
        // 明示的にResolveして構築を強制する
        builder.RegisterBuildCallback(resolver => resolver.Resolve<StatusEffectOverhead_ParentView>());
        // StatusInspect_ParentView(バフ・デバフ確認画面)も他のクラスから依存注入されないため、明示的にResolveして構築を強制する。
        // StatusInspectCursorSystemはこのViewが注入するStatusInspect_ViewModel経由で構築される
        builder.RegisterBuildCallback(resolver => resolver.Resolve<StatusInspect_ParentView>());
        // BattleSoundTriggerもコンストラクタで購読するだけで他のクラスから依存注入されないため、明示的にResolveして構築を強制する
        builder.RegisterBuildCallback(resolver => resolver.Resolve<BattleSoundTrigger>());
    }

    // Inspectorの設定が無ければ、既定値(ExChargeSettingsDataAssetのフィールドの初期値)のアセットを作って使う
    ExChargeSettingsDataAsset ResolveExChargeSettings()
    {
        if (_exChargeSettings != null) return _exChargeSettings;
        Debug.LogWarning($"{nameof(BattleLifetimeScope)}: {nameof(_exChargeSettings)}が未設定のため、EXチャージは既定値で動かします。");
        return ScriptableObject.CreateInstance<ExChargeSettingsDataAsset>();
    }

    // Edit画面のSubmitを経由していない(BattleSetupDataが空の)場合のみ、Inspectorで指定した仮データで埋める。
    // 通常のEdit→Submitフローでは既にBattleSetupDataが埋まっているため何もしない。
    void SeedDebugBattleSetupDataIfEmpty(IObjectResolver resolver)
    {
        var battleSetupData = resolver.Resolve<BattleSetupData>();
        if (battleSetupData.Players.Count > 0 || battleSetupData.Enemies.Count > 0) return;
        if (_debugPlayers.Count == 0 && _debugEnemies.Count == 0) return;

        var playerPairs = _debugPlayers.Select((data, index) => new PlayerDataPositionPair(data, index)).ToList();
        var enemyPairs = _debugEnemies.Select((data, index) => new EnemyDataPositionPair(data, index)).ToList();
        battleSetupData.Set(playerPairs, enemyPairs);
        battleSetupData.SetMission(_debugMission);
    }
}
