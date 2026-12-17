using System;
using UnityEngine;

namespace ArrowQuest.Core
{
    public enum GameState
    {
        Boot,
        Splash,
        MainMenu,
        WorldSelect,
        LevelSelect,
        Loading,
        Playing,
        Paused,
        Victory,
        Failed
    }

    /// <summary>Tracks the high-level game state and validates transitions.</summary>
    public sealed class GameStateManager
    {
        public GameState Current { get; private set; } = GameState.Boot;
        public event Action<GameState, GameState> Changed;

        public static bool IsAllowed(GameState from, GameState to)
        {
            if (from == to) return true;
            switch (to)
            {
                case GameState.Splash: return from == GameState.Boot;
                case GameState.Victory: return from == GameState.Playing;
                case GameState.Failed: return from == GameState.Playing;
                case GameState.Paused: return from == GameState.Playing;
                case GameState.Playing: return from == GameState.Loading || from == GameState.Paused || from == GameState.Failed || from == GameState.Victory;
                case GameState.Boot: return false;
                default: return from != GameState.Boot;
            }
        }

        public void Set(GameState next)
        {
            if (next == Current) return;
            if (!IsAllowed(Current, next))
                Debug.LogWarning($"[ArrowQuest] Unusual state transition {Current} -> {next}");
            GameState old = Current;
            Current = next;
            Changed?.Invoke(old, next);
        }
    }
}
