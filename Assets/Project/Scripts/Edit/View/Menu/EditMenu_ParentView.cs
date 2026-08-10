using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using VContainer;

public class EditMenu_ParentView : MonoBehaviour
{
    [SerializeField] List<ScreenRoot> _screenRoots = new List<ScreenRoot>();

    EditMenu_ViewModel _viewModel;
    EditMenuType _currentMenuType;

    [Inject]
    public void Construct(EditMenu_ViewModel editMenu_ViewModel)
    {
        _viewModel = editMenu_ViewModel;

        _viewModel.MenuType.Subscribe(menuType => ChangeScreen(menuType)).AddTo(this);
    }

    //4番の決定通り、前画面はDestroyせずSetActiveで残す
    void ChangeScreen(EditMenuType menuType)
    {
        _currentMenuType = menuType;

        foreach (ScreenRoot screenRoot in _screenRoots)
        {
            if (screenRoot.Root == null) continue;
            screenRoot.Root.gameObject.SetActive(screenRoot.MenuType == menuType);
        }
    }

    Transform GetRoot(EditMenuType menuType)
    {
        foreach (ScreenRoot screenRoot in _screenRoots)
        {
            if (screenRoot.MenuType == menuType) return screenRoot.Root;
        }

        Debug.LogError($"MenuType: {menuType} に対応するScreenRootが設定されていません");
        return null;
    }
}

[Serializable]
public class ScreenRoot
{
    [SerializeField] EditMenuType _menuType;
    [SerializeField] Transform _root;

    public EditMenuType MenuType => _menuType;
    public Transform Root => _root;
}
