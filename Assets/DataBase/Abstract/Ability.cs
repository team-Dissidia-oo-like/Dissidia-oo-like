using System;
using System.Collections.Generic;
using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public abstract class Ability : MonoBehaviour
{
    [SerializeField]public bool isAbility = true;
    [SerializeField] Sprite onImage , offImage;
    [SerializeField]protected AbilityStatus ability;
    protected string abilityName;
    protected int ammo;
    protected AbilityStatus.Range range;
    protected List<AttackType> attackType = new List<AttackType>();
    protected List<Element> element = new List<Element>();
    protected List<Charactor> enemies;//?
    protected int target;
    public UnityEngine.UI.Image image;
    

    void Awake()
    {
        if (isAbility)
        {
            abilityName = ability.GetName();
            ammo = ability.GetAmmo();
            range = ability.GetRange();
            attackType = ability.GetAttackType();
            element = ability.GetElement();

            enemies = TurnMnager.Instance.GetEnemies();
        }
        image = GetComponent<UnityEngine.UI.Image>();
    }
    public void OnImage() {image.sprite = onImage;}
    public void OffImage() {image.sprite = offImage;}
    protected void StushMenu(GameObject myObject)
    {
        
    }
    protected void SetUp()
    {
        target = (int)Controller.Instance.GetTarget();
        enemies = TurnMnager.Instance.GetEnemies();
        Charactor targetEnemy = enemies[target];

        Charactor me = GameMaster.Instance.GetMember()[GameMaster.Instance.GetMemInd()];
    }
    public abstract void select();


}
