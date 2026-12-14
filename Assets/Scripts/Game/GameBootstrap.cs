using UnityEngine;

namespace CSManager.Game
{
    /// <summary>
    /// Starts the game from any scene (even an empty one), so the project runs without hand-built scenes.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (Object.FindFirstObjectByType<CSManagerApp>() != null) return;
            var go = new GameObject("CS Manager");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<MenuBackdrop>();
            go.AddComponent<CSManagerApp>();
        }
    }
}
