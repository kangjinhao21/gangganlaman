using UnityEngine.SceneManagement;

/// <summary>场景之间传递"我是从暂停菜单回来的"这类意图。</summary>
public static class MenuReturn
{
    public static bool FromPause;

    public const string GameSceneName = "CardTest_Stage2Integration";
    public const string MainMenuSceneName = "MainMenu";

    public static void LoadGame()
    {
        FromPause = false;
        SceneManager.LoadScene(GameSceneName);
    }

    public static void LoadMainMenu(bool fromPause)
    {
        FromPause = fromPause;
        SceneManager.LoadScene(MainMenuSceneName);
    }
}
