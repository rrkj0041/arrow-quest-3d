using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArrowQuest.Core
{
    /// <summary>
    /// The game runs in a single scene (screens are UI states), which keeps transitions
    /// instant on mobile. This helper is used for full reloads (e.g. after a progress reset)
    /// and for any future additional scenes.
    /// </summary>
    public sealed class SceneLoader : MonoBehaviour
    {
        public const string MainSceneName = "Main";

        public void ReloadMain(Action<float> onProgress = null)
        {
            StartCoroutine(LoadRoutine(SceneManager.GetActiveScene().name, onProgress));
        }

        public void Load(string sceneName, Action<float> onProgress = null)
        {
            StartCoroutine(LoadRoutine(sceneName, onProgress));
        }

        private static IEnumerator LoadRoutine(string sceneName, Action<float> onProgress)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null) yield break;
            while (!op.isDone)
            {
                onProgress?.Invoke(Mathf.Clamp01(op.progress / 0.9f));
                yield return null;
            }
            onProgress?.Invoke(1f);
        }
    }
}
