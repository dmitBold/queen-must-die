using UnityEngine;

public class RandomSkeletonFall : MonoBehaviour
{
    [Header("Сила случайного толчка")]
    public float minForce = 2f;
    public float maxForce = 5f;

    void Start()
    {
        Rigidbody rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            // Случайное направление толчка (в основном в стороны, чтобы он заваливался)
            Vector3 randomDirection = new Vector3(
                Random.Range(-1f, 1f),
                Random.Range(0f, 0.5f), // Чуть-чуть вверх, чтобы он подпрыгнул
                Random.Range(-1f, 1f)
            ).normalized;

            float force = Random.Range(minForce, maxForce);

            // Прикладываем силу
            rb.AddForce(randomDirection * force, ForceMode.Impulse);

            // Добавляем случайное вращение, чтобы он кувыркался в воздухе
            rb.AddTorque(Random.insideUnitSphere * force, ForceMode.Impulse);
        }
    }
}