using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.SceneManagement;
using VContainer.Unity;

public class EditInitializer : IAsyncStartable, IDisposable
{
    private readonly EditMemberManager _editMemberManager;
    private readonly EditMenuManager _editMenuManager;
    private readonly BattleSetupData _battleSetupData;
    private IDisposable _subscription;

    public EditInitializer(
        EditMemberManager editMemberManager,
        EditMenuManager editMenuManager,
        BattleSetupData battleSetupData)
    {
        _editMemberManager = editMemberManager;
        _editMenuManager = editMenuManager;
        _battleSetupData = battleSetupData;
    }

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        _subscription = _editMenuManager.Submited.Subscribe(OnSubmitted);
    }

    void OnSubmitted(List<PlayerDataPositionPair> players)
    {
        _battleSetupData.Set(players, _editMemberManager.EnemyMembers.CurrentValue);
        SceneManager.LoadSceneAsync(_editMenuManager.CurrentMission.BattleSceneName, LoadSceneMode.Single);
    }

    public void Dispose() => _subscription?.Dispose();
}
