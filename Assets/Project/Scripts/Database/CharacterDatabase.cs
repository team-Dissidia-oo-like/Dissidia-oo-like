using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.AddressableAssets;
using VContainer.Unity;
using System.Threading;
using System;

public class CharacterDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedPlayers = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedPlayers => _isLoadedPlayers;
    public List<PlayerDataAsset> PlayerDataAssets {get; private set;}

    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var players = await Addressables.LoadAssetsAsync<PlayerDataAsset>("Player", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        PlayerDataAssets = players.ToList();
        _isLoadedPlayers.Value = true;
    }

    public void Dispose()
    {
        _isLoadedPlayers.Dispose();
    }
}
