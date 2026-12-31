using System.Collections.Generic;

namespace Underveil.CoopBoard
{
    /// <summary>
    /// Reglas de la secuencia de luces: hay que repetir el orden en que se encienden los paneles. Empieza con
    /// 3 luces y cada ronda añade una al final, hasta la de 7. Al fallar sale otra secuencia y se vuelve a la ronda 1.
    /// </summary>
    public class LightSequence
    {
        public const int Panels = 6, FirstLength = 3, Rounds = 5;

        public enum Result { Right, RoundDone, Solved, Wrong }

        private DungeonPlanner.Rng _rng;
        private readonly List<int> _steps = new List<int>();
        private int _next;

        /// <summary>Paneles (0 a 5) que hay que repetir en esta ronda, en orden.</summary>
        public IReadOnlyList<int> Steps => _steps;
        /// <summary>Rondas superadas (0 a 5).</summary>
        public int Round { get; private set; }

        public LightSequence(uint seed)
        {
            _rng = new DungeonPlanner.Rng(seed);
            Restart();
        }

        /// <summary>Secuencia nueva desde la ronda 1.</summary>
        public void Restart()
        {
            Round = 0;
            _next = 0;
            _steps.Clear();
            while (_steps.Count < FirstLength) AddStep();
        }

        public Result Press(int panel)
        {
            if (Round >= Rounds) return Result.Solved;
            if (panel != _steps[_next]) { Restart(); return Result.Wrong; }
            if (++_next < _steps.Count) return Result.Right;
            _next = 0;
            if (++Round == Rounds) return Result.Solved;
            AddStep();
            return Result.RoundDone;
        }

        /// <summary>Nunca el mismo panel dos veces seguidas: dos destellos iguales se confunden con uno.</summary>
        private void AddStep()
        {
            if (_steps.Count == 0) { _steps.Add(_rng.Range(Panels)); return; }
            int last = _steps[_steps.Count - 1];
            _steps.Add((last + 1 + _rng.Range(Panels - 1)) % Panels);
        }
    }
}
