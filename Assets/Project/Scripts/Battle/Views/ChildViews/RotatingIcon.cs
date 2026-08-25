using UnityEngine;

// TargetIcon_1/TargetIcon_2それぞれにアタッチし、符号違いのdegreesPerSecondで逆回転させる
public class RotatingIcon : MonoBehaviour
{
    [SerializeField] float _degreesPerSecond = 60f;

    void Update()
    {
        transform.Rotate(0f, 0f, _degreesPerSecond * Time.deltaTime);
    }
}
