using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.PlayerLoop;

public class DamageModel : MonoBehaviour
{
    int Translation_Element_to_Int(Element element)
    {
        int ans = 0;
        switch (element.elementName)
        {
            case "fire":
            ans = 0;
            break;

            case "ice":
            ans = 1;
            break;

            case "thunder":
            ans = 2;
            break;

            case "wind":
            ans = 3;
            break;

            case "soil":
            ans = 4;
            break;

            case "light":
            ans = 5;
            break;

            case "dark":
            ans = 6;
            break;

            case "null":
            ans = 7;
            break;
        }
        return ans;
    }
    int Translation_AttackeType_to_Int(AttackType attackType)
    {
        int ans = 0;
        switch (attackType.typeName)
        {
            case "melee":
            ans = 0;
            break;

            case "ranged":
            ans = 1;
            break;

            case "magic":
            ans = 2;
            break;
        }
        return ans;
    }
    protected DamageResist Get_Element_Resist(List<Element> elements, Charactor targetCharactor)
    {
        DamageResist ans = DamageResist.Normal;
        if(elements.Count > 1)//複合属性の場合
        {
            float n = 0;
            foreach (Element element in elements)
            {
                switch (targetCharactor.GetParameter().elementResists[Translation_Element_to_Int(element)].resist)
                {
                    case DamageResist.Normal:
                    n += 0;
                    break;

                    case DamageResist.Weak:
                    n += 1;
                    break;

                    case DamageResist.Resist:
                    n -= 1;
                    break;
                }
            }
            switch (n)
            {
                case <0:
                    ans = DamageResist.Resist;
                break;

                case 0:
                    ans = DamageResist.Normal;
                break;

                case >0:
                    ans = DamageResist.Weak;
                break;
            }
        }
        else ans = targetCharactor.GetParameter().elementResists[Translation_Element_to_Int(elements[0])].resist;

        return ans;
    }
    protected DamageResist Get_AttackType_Resist(List<AttackType> attackType, Charactor targetCharactor)
    {
        DamageResist ans = DamageResist.Normal;

        if(attackType.Count > 1)
        {
            float n = 0;
            foreach (AttackType at in attackType)
            {
                switch (targetCharactor.GetParameter().typeResist[Translation_AttackeType_to_Int(at)].resist)
                {
                    case DamageResist.Normal:
                    n += 0;
                    break;

                    case DamageResist.Weak:
                    n += 1;
                    break;

                    case DamageResist.Resist:
                    n -= 1;
                    break;
                }
            }
            switch (n)
            {
                case <0:
                    ans = DamageResist.Resist;
                break;

                case 0:
                    ans = DamageResist.Normal;
                break;

                case >0:
                    ans = DamageResist.Weak;
                break;
            }
        }
        else foreach(TypeResist typeResist in targetCharactor.GetParameter().typeResist) if(typeResist.attackType == attackType[0]) ans = typeResist.resist; 
        return ans;
    }
    protected DamageResist Translation_M11n_to_Resist(float m11n)
    {
        DamageResist ans = DamageResist.Normal;
        switch (m11n)
        {
            case 1:
            ans = DamageResist.Normal;
            break;

            case 1.5f or 2:
            ans = DamageResist.Weak;
            break;

            case 0.5f or 0.25f:
            ans = DamageResist.Resist;
            break;

            case 0:
            ans = DamageResist.Invincible;
            break;

            case -1:
            ans = DamageResist.Immune;
            break;
        }
        return ans;
    }
    protected float Merge_Element_and_AttackType_to_M11n(DamageResist element, DamageResist attackType)
    {
        if(element == DamageResist.Immune || attackType == DamageResist.Immune) return -1;
        if(element == DamageResist.Invincible || attackType == DamageResist.Invincible)return 0;

        int n = 0;
        if(element == DamageResist.Weak) n = 1;
        else if(element == DamageResist.Resist) n = -1;

        if(attackType == DamageResist.Weak) n += 1;
        else if(attackType == DamageResist.Resist) n -= 1;

        float ans = 1;
        switch (n)
        {
            case -2:
                ans = 0.25f;
            break;

            case -1:
                ans = 0.5f;
            break;

            case 0:
                ans = 1;
            break;

            case 1:
                ans = 1.5f;
            break;

            case 2:
                ans = 2;
            break;
        }
        return ans;
    }
}
