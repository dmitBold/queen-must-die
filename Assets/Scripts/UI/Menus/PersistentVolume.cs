using UnityEngine;

public class PersistentVolume : MonoBehaviour
{
    private static PersistentVolume instance;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            // Вложенный объект переживает загрузку сцен вместе с корнем префаба (ProjectContext): DontDestroyOnLoad допустим только для корня.
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject); // Уничтожаем дубликат, если вернулись в меню
        }
    }
}