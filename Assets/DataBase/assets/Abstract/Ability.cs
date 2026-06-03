using System;
using System.Collections.Generic;
using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System.Threading.Tasks;

public abstract class Ability : MonoBehaviour
{
    /*
    [SerializeField]public bool isAbility = true;
    [SerializeField] Sprite onImage , offImage;
    [SerializeField]protected AbilityStatus ability;
    protected string abilityName;
    protected int ammo;
    protected AbilityStatus.Range range;
    protected List<AttackType> attackType = new List<AttackType>();
    protected List<Element> element = new List<Element>();
    protected List<GameObject> enemies;//?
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

            enemies = BattleMaster.Instance.GetEnemies();
        }
        image = GetComponent<UnityEngine.UI.Image>();
    }
    public void OnImage() {image.sprite = onImage;}
    public void OffImage() {image.sprite = offImage;}
    protected async Awaitable StushMenu(GameObject myObj)
    {
        const float moveS = 0.12f , xPso = 300f;

        Transform parent = myObj.transform.parent;
        Transform grandParent = parent.parent;
        myObj.transform.SetParent(grandParent, true);//一瞬だけCanvasの直下に置く

        RectTransform rect = CreateAbilityList.Instance.getFrame("top").GetComponent<RectTransform>();
        rect.DOAnchorPos(new Vector2(xPso,rect.anchoredPosition.y),moveS);

        rect = CreateAbilityList.Instance.getFrame("body").GetComponent<RectTransform>();
        rect.DOAnchorPos(new Vector2(xPso,rect.anchoredPosition.y),moveS);

        rect = CreateAbilityList.Instance.getFrame("bottom").GetComponent<RectTransform>();
        rect.DOAnchorPos(new Vector2(xPso,rect.anchoredPosition.y),moveS);

        await Awaitable.WaitForSecondsAsync(1.5f);

        myObj.transform.SetParent(parent, true);//元の親子関係に戻す

        rect = myObj.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(xPso,rect.anchoredPosition.y);
    }
    protected GameObject targetEnemyObj; protected InstanceCharactor targetInstanceC; protected Charactor targetEnemyCha;
    protected Charactor me;
    protected void SetUp()
    {
        target = (int)Controller.Instance.GetTarget();
        enemies = BattleMaster.Instance.GetEnemies();//ここは消しても大丈夫かも(?)

        targetEnemyObj = enemies[target];
        targetInstanceC = targetEnemyObj.GetComponent<InstanceCharactor>();
        targetEnemyCha = targetInstanceC.GetInstanceC();




        try//テストプレイ用にtryをかませている
        {
            me = GameMaster.Instance.GetMember()[GameMaster.Instance.GetMemInd()];
        }
        catch
        {
            me = TurnMnager.Instance.GetCharactors()[0];
        }

    }
    public abstract Task select();

    protected int Attack(float myAttack , float thisMag , float enemyDefe)
    {
        const float min = 27f , max = 37f;
        float random_A_Num = UnityEngine.Random.Range(min,max) , random_D_Num = UnityEngine.Random.Range(min*8,max*8);

        float baseN = (myAttack*myAttack*myAttack) / random_A_Num + random_A_Num;
        float damage = (baseN * thisMag) * ((random_D_Num-enemyDefe)/random_D_Num);

        return (int)damage;
    }
    */
}
