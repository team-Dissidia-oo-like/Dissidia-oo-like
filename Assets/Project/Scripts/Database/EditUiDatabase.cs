using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using VContainer.Unity;

public class EditUiDatabase : IAsyncStartable, IDisposable
{
    readonly ReactiveProperty<bool> _isLoadedEditUis = new(false);
    public ReadOnlyReactiveProperty<bool> IsLoadedEditUis => _isLoadedEditUis;
    public Dictionary<EditMenuType, List<GameObject>> EditUis {get; private set;}
    public async UniTask StartAsync(CancellationToken cancellation)
    {
        var mission = Addressables.LoadAssetsAsync<GameObject>("MissionSelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var difficulty = Addressables.LoadAssetsAsync<GameObject>("DifficultySelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var home = Addressables.LoadAssetsAsync<GameObject>("HomeMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var character = Addressables.LoadAssetsAsync<GameObject>("CharacterSelectMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var enemyInformation = Addressables.LoadAssetsAsync<GameObject>("EnemyInformationMenuObjects", callback: null)
        .Task.AsUniTask().AttachExternalCancellation(cancellation);

        var (missionUis, difficultyUis, homeUis, characterUis, enemyInformationUis)  = await UniTask.WhenAll(mission, difficulty, home, character, enemyInformation);

        EditUis = new Dictionary<EditMenuType, List<GameObject>>();
        foreach (EditMenuType menuType in (EditMenuType[])Enum.GetValues(typeof(EditMenuType)))
        {
            EditUis.Add(menuType, new List<GameObject>());
        }

        EditUis[EditMenuType.MissionSelect] = missionUis.ToList();
        EditUis[EditMenuType.DifficultySelect] = difficultyUis.ToList();
        EditUis[EditMenuType.Home] = homeUis.ToList();
        EditUis[EditMenuType.CharacterSelect] = characterUis.ToList();
        EditUis[EditMenuType.EnemyInformation] = enemyInformationUis.ToList();
        
        _isLoadedEditUis.Value = true;
    }
    public void Dispose()
    {
        _isLoadedEditUis.Dispose();
    }
}
