using UnityEngine;

/// <summary>
/// Кнопка выхода из игры на экране благодарностей. При старте показывает курсор: игрок приходит туда из ночи с захваченным курсором.
/// </summary>
public class ExitGame : MonoBehaviour
{
    private void Start()
    {
        // В Night1_outro нет игрока и PlayerStateController, поэтому курсор никто не освободит.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Закрывает игру; в редакторе останавливает плеймод.</summary>
    public void Quit()
    {
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
