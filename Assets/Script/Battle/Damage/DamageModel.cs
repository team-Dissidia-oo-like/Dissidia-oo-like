using System.Collections.Generic;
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

    protected float GetElementMagnification(List<Element> elements, Charactor targetCharactor)
    {
        float ans = 1f;
        if(elements.Count > 1)//複合属性の場合
        {
            bool isFinish = false;
            float maxAns = 0;
            foreach (Element element in elements)
            {
                switch (targetCharactor.GetParameter().elementResists[Translation_Element_to_Int(element)].resist)
                {
                    case DamageResist.Normal:
                    ans = 1;
                    break;

                    case DamageResist.Weak:
                    ans = 2;
                    break;

                    case DamageResist.Resist:
                    ans = 0.5f;
                    break;

                    case DamageResist.Immune:
                    ans = -1;
                    isFinish = true;
                    break;
                }
                if(isFinish)break;//吸収される属性があった場合、例え他の属性が弱点であっても回復する
                if(maxAns < ans)maxAns = ans;
            }
            ans = maxAns;
        }
        else
        {
            switch (targetCharactor.GetParameter().elementResists[Translation_Element_to_Int(elements[0])].resist)
                {
                    case DamageResist.Normal:
                    ans = 1;
                    break;

                    case DamageResist.Weak:
                    ans = 2;
                    break;

                    case DamageResist.Resist:
                    ans = 0.5f;
                    break;

                    case DamageResist.Immune:
                    ans = -1;
                    break;
                }
        }
        return ans;
    }
    protected DamageResist Translation_Mag_to_DamageResist(float mag)
    {
        DamageResist ans = DamageResist.Normal;
        switch (mag)
        {
            case 1:
            ans = DamageResist.Normal;
            break;

            case 2:
            ans = DamageResist.Weak;
            break;

            case 0.5f:
            ans = DamageResist.Resist;
            break;

            case -1:
            ans = DamageResist.Immune;
            break;
        }
        return ans;
    }
    protected DamageResist GetAttackTypeResist(AttackType attackType, Charactor charactor)
    {
        return DamageResist.Immune;//後で描く
    }
}
