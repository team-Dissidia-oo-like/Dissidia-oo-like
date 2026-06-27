using UnityEngine;

public class RotateTargetIcon : MonoBehaviour
{
    RectTransform child_1, child_2;
    void Start()
    {
        child_2 = transform.GetChild(0).GetComponent<RectTransform>();
        child_1 = transform.GetChild(1).GetComponent<RectTransform>();
    }
    float angle1 = 0, angle2 = 0;
    void Update()
    {
        angle1--;
        child_1.rotation = Quaternion.Euler(0, 0, angle1);

        angle2 += 0.5f;
        child_2.rotation = Quaternion.Euler(0, 0, angle2);
    }
}
