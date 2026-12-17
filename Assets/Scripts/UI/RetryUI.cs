using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Shown when the move limit runs out: retry or go back to the map.</summary>
    public sealed class RetryUI : UIScreen
    {
        private TextMeshProUGUI _info;

        protected override void Build()
        {
            Image dim = UIFactory.Image(Root, "Dim", null, UITheme.Dim);
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;

            RectTransform panel = UIFactory.Panel(Root, new Vector2(840f, 820f), UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 820f));
            PopTarget = panel;

            Image icon = UIFactory.Image(panel, "Icon", TextureFactory.Icon("restart"), Color.white);
            UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(150f, 150f));
            TextMeshProUGUI head = UIFactory.Heading(panel, "OUT OF MOVES", UITheme.FontTitle, UITheme.Heading);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(760f, 110f));
            _info = UIFactory.Text(panel, "", UITheme.FontBody, Color.white, TextAlignmentOptions.Center, false);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(720f, 100f));

            UIButton retry = UIFactory.Button(panel, "TRY AGAIN", UITheme.Green, new Vector2(620f, 150f), () => Game.RetryLevel(), "restart");
            UIFactory.Place(retry.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(620f, 150f));
            UIButton map = UIFactory.Button(panel, "MAP", UITheme.Blue, new Vector2(620f, 120f), () => Game.QuitToMap(), "map", UITheme.FontBody);
            UIFactory.Place(map.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(620f, 120f));
        }

        protected override void OnShow()
        {
            var s = Game.Puzzle.Session;
            int left = s != null ? s.Board.RemainingCount : 0;
            _info.text = left == 1 ? "Only 1 arrow left. So close!" : $"{left} arrows left. Plan your order and try again!";
        }

        public override bool OnBack()
        {
            Game.QuitToMap();
            return true;
        }
    }
}
