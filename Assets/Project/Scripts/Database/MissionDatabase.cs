using UnityEngine;
using R3;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.UIElements;
using System.Linq;
using VContainer.Unity;
using System.Threading;
using System;

public class MissionDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedMissions = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedMissions => _isLoadedMissions;
    public List<MissionDataAsset> Missions {get; private set;}

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var missions = await Addressables.LoadAssetsAsync<MissionDataAsset>("Mission", callback: null).Task.AsUniTask().AttachExternalCancellation(cancellation);
        Missions = missions.ToList();
        _isLoadedMissions.Value = true;
    }
    public void Dispose()
    {
        _isLoadedMissions.Dispose();
    }
    }
