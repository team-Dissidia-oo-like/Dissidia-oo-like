using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using VContainer;

public class MissionManager
{
    [Inject]
    public async UniTask MissionManagerInitialize(MissionDatabase missionDatabase)
    {
        _missions.Value = await missionDatabase.MissionDataAsset.FirstAsync();
    }
    readonly ReactiveProperty<List<MissionDataAsset>> _missions = new();
    public ReadOnlyReactiveProperty<List<MissionDataAsset>> Missions => _missions;
}
