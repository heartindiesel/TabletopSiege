using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SceneLoadManager : MonoBehaviour
{
    [SerializeField] private string mainMenuScene = "Assets/_Game/Scenes/Main Menu.unity";
    [SerializeField] private string gameScene = "Assets/_Game/Scenes/Main Game.unity";

    public bool IsLoading { get; private set; }

    public void LoadMainMenu() => LoadScene(mainMenuScene);
    public void LoadGame() => LoadScene(gameScene);

    private void LoadScene(string scenePath)
    {
        if (IsLoading) return;

        IsLoading = SceneManager.LoadSceneAsync(scenePath) != null;
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
