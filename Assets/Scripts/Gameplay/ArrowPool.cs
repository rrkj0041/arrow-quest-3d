using System.Collections.Generic;
using ArrowQuest.Visuals;
using UnityEngine;

namespace ArrowQuest.Gameplay
{
    /// <summary>Object pool for arrow tiles: no Instantiate/Destroy while playing or switching levels.</summary>
    public sealed class ArrowPool : MonoBehaviour
    {
        private readonly Stack<ArrowController> _free = new Stack<ArrowController>();
        private readonly List<ArrowController> _all = new List<ArrowController>();
        private MaterialLibrary _materials;

        public void Initialize(MaterialLibrary materials, int prewarm)
        {
            _materials = materials;
            for (int i = 0; i < prewarm; i++) _free.Push(Create());
        }

        private ArrowController Create()
        {
            var go = new GameObject("Arrow");
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<ArrowController>();
            a.Build(_materials);
            go.SetActive(false);
            _all.Add(a);
            return a;
        }

        public ArrowController Get() => _free.Count > 0 ? _free.Pop() : Create();

        public void Release(ArrowController a)
        {
            if (a == null) return;
            a.Snap();
            a.SetHint(false);
            a.gameObject.SetActive(false);
            a.transform.SetParent(transform, false);
            if (!_free.Contains(a)) _free.Push(a);
        }

        public int CreatedCount => _all.Count;
    }
}
