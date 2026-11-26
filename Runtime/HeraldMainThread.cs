using System;
using System.Collections.Generic;
using UnityEngine;

namespace HeraldSDK
{
    /// <summary>Runs native callbacks (which arrive on the platform's UI thread) on Unity's main thread.</summary>
    internal sealed class HeraldMainThread : MonoBehaviour
    {
        static readonly Queue<Action> queue = new Queue<Action>();
        static HeraldMainThread instance;

        /// <summary>Call from Unity's main thread before any callback can arrive.</summary>
        internal static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("Herald") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HeraldMainThread>();
        }

        /// <summary>Safe from any thread.</summary>
        internal static void Post(Action action)
        {
            lock (queue) queue.Enqueue(action);
        }

        void Update()
        {
            while (true)
            {
                Action next;
                lock (queue)
                {
                    if (queue.Count == 0) return;
                    next = queue.Dequeue();
                }
                try
                {
                    next();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
    }
}
