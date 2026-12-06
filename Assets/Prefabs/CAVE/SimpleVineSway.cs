using UnityEngine;

public class SimpleVineSway : MonoBehaviour
{
    [Header("Настройки качания")]
    [Tooltip("Насколько сильно отклоняется лиана (в градусах)")]
    public float swayAngle = 5f;

    [Tooltip("Скорость качания")]
    public float swaySpeed = 1.5f;

    private Vector3 startEulerAngles;
    private float randomOffset;

    void Start()
    {
        // Запоминаем изначальные углы (включая ваш -90)
        startEulerAngles = transform.localEulerAngles;

        // Случайное смещение, чтобы лианы качались вразнобой, а не синхронно
        randomOffset = Random.Range(0f, 100f);
    }

    void Update()
    {
        // Вычисляем плавное отклонение по осям X и Z
        float angleX = Mathf.Sin((Time.time + randomOffset) * swaySpeed) * swayAngle;
        float angleZ = Mathf.Cos((Time.time + randomOffset) * swaySpeed * 0.8f) * swayAngle;

        // Прибавляем отклонение к изначальным углам
        transform.localEulerAngles = new Vector3(
            startEulerAngles.x + angleX,
            startEulerAngles.y, // Ось Y (ваши -90) остается нетронутой
            startEulerAngles.z + angleZ
        );
    }
}