using UnityEngine;
using UnityEngine.Formats.Alembic.Importer; // Необходимое пространство имен

[RequireComponent(typeof(AlembicStreamPlayer))]
public class AlembicAutoPlayer : MonoBehaviour
{
    [Header("Настройки воспроизведения")]
    [Tooltip("Зациклить анимацию после её завершения")]
    public bool loop = true;

    private AlembicStreamPlayer _alembicPlayer;

    void Start()
    {
        // Получаем ссылку на компонент AlembicStreamPlayer
        _alembicPlayer = GetComponent<AlembicStreamPlayer>();

        if (_alembicPlayer != null)
        {
            // Сбрасываем время в начало и запускаем воспроизведение
            _alembicPlayer.CurrentTime = 0f;
        }
        else
        {
            Debug.LogError("На объекте отсутствует компонент AlembicStreamPlayer!", this);
            enabled = false; // Отключаем скрипт, если компонент не найден
        }
    }

    void Update()
    {
        if (_alembicPlayer == null) return;

        // Увеличиваем текущее время анимации в соответствии с игровым временем
        _alembicPlayer.CurrentTime += Time.deltaTime;

        // Проверяем, не закончилась ли анимация
        if (_alembicPlayer.CurrentTime >= _alembicPlayer.Duration)
        {
            if (loop)
            {
                // Если зацикливание включено, сбрасываем время в начало
                _alembicPlayer.CurrentTime = 0f;
            }
            else
            {
                // Иначе останавливаем анимацию на последнем кадре
                _alembicPlayer.CurrentTime = _alembicPlayer.Duration;
            }
        }
    }
}