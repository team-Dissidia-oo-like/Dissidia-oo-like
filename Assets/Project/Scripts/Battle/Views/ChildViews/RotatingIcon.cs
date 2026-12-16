using UnityEngine;

// TargetIcon_1/TargetIcon_2それぞれにアタッチし、方向違いのRotationDirectionで逆回転させる
public class RotatingIcon : MonoBehaviour
{
    enum RotationDirection
    {
        Clockwise,
        CounterClockwise,
    }

    [SerializeField] float _degreesPerSecond = 60f; // 回転速度(絶対値)
    [SerializeField] RotationDirection _direction = RotationDirection.Clockwise; // 回転方向

    void Update()
    {
        float sign = _direction == RotationDirection.Clockwise ? -1f : 1f;
        transform.Rotate(0f, 0f, sign * _degreesPerSecond * Time.deltaTime);
    }
}
