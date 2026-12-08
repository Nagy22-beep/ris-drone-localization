using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RIS.Tests
{
    /// <summary>
    /// Ray casts of a test must not depend on the scene open in the editor: its root objects are inactive until Dispose
    /// (nothing is saved).
    /// </summary>
    internal sealed class EmptyPhysicsScene : IDisposable
    {
        private readonly List<GameObject> _hidden = new List<GameObject>();

        public EmptyPhysicsScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                foreach (var go in s.GetRootGameObjects())
                {
                    if (!go.activeSelf) continue;
                    _hidden.Add(go);
                    go.SetActive(false);
                }
            }
            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            foreach (var go in _hidden) if (go != null) go.SetActive(true);
            _hidden.Clear();
        }
    }
}
