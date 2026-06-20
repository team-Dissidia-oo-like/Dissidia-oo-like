using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HPInstance : MonoBehaviour
{
    Image image;
    Slider slider;
    TextMeshProUGUI tmp;

    public void SetContext(CharactorInstance charactorInstance)
    {
        image = transform.GetChild(0).GetComponent<Image>();
        slider = transform.GetChild(2).GetComponent<Slider>();
        tmp = transform.GetChild(3).GetComponent<TextMeshProUGUI>();
        
        var charactor = charactorInstance.GetMyCharactor();
        Debug.Log($"name:{charactorInstance.GetMyParameter().name}");
        image.sprite = charactor?.GetSprite();
        slider.maxValue = charactor.GetParameter().hp;
        slider.value = slider.maxValue;
        tmp.text = slider.maxValue.ToString();
    }
    public void UpdateHP(int myHP)
    {
        slider.value = myHP;
        tmp.text = myHP.ToString();
    }
}
