using System.Collections;
using ArrowQuest.Core;
using ArrowQuest.Visuals;
using UnityEngine;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Base class for every screen/popup. Screens are built once in code, then shown and
    /// hidden with a fade + pop animation. <see cref="OnBack"/> handles the Android back button.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIScreen : MonoBehaviour
    {
        protected GameManager Game;
        protected UIManager UI;
        protected CanvasGroup Group;
        protected RectTransform Root;
        /// <summary>Optional element that pops in when the screen opens.</summary>
        protected RectTransform PopTarget;
        private Coroutine _anim;

        public bool IsVisible { get; private set; }
        public virtual bool IsPopup => false;

        public void Setup(GameManager game, UIManager ui)
        {
            Game = game;
            UI = ui;
            Group = GetComponent<CanvasGroup>();
            Root = (RectTransform)transform;
            UIFactory.Stretch(Root);
            Build();
            gameObject.SetActive(false);
            Group.alpha = 0f;
        }

        protected abstract void Build();

        /// <summary>Called every time the screen is shown (refresh dynamic content here).</summary>
        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        /// <summary>Return true if the back button was handled.</summary>
        public virtual bool OnBack() => false;

        /// <summary>Called when the language changes.</summary>
        public virtual void Relocalize() { }

        public void Show()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsVisible = true;
            Group.interactable = true;
            Group.blocksRaycasts = true;
            OnShow();
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(AnimateIn());
        }

        public void Hide(bool instant = false)
        {
            if (!IsVisible && !gameObject.activeSelf) return;
            IsVisible = false;
            Group.interactable = false;
            Group.blocksRaycasts = false;
            OnHide();
            if (_anim != null) StopCoroutine(_anim);
            if (instant || !gameObject.activeInHierarchy)
            {
                Group.alpha = 0f;
                gameObject.SetActive(false);
                return;
            }
            _anim = StartCoroutine(AnimateOut());
        }

        private IEnumerator AnimateIn()
        {
            float from = Group.alpha;
            RectTransform pop = PopTarget;
            if (pop != null) pop.localScale = Vector3.one * 0.78f;
            yield return Tween.Run(0.34f, Ease.OutBack, k =>
            {
                Group.alpha = Mathf.Lerp(from, 1f, Mathf.Clamp01(k * 1.6f));
                if (pop != null) pop.localScale = Vector3.one * Mathf.LerpUnclamped(0.78f, 1f, k);
            });
            if (pop != null) pop.localScale = Vector3.one;
            _anim = null;
        }

        private IEnumerator AnimateOut()
        {
            float from = Group.alpha;
            yield return Tween.Run(0.18f, Ease.OutQuad, k => Group.alpha = Mathf.Lerp(from, 0f, k));
            gameObject.SetActive(false);
            _anim = null;
        }

        protected virtual void Update()
        {
            // pop-in is driven by AnimateIn (with a small overshoot)
        }
    }
}
