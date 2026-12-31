namespace Underveil.CoopBoard
{
    /// <summary>
    /// Reglas del puzzle de números romanos: 3 filas y 4 columnas con las piezas I a XI y un hueco. Solo se mueve una
    /// pieza contigua al hueco, y pasa a ocuparlo. Se ordena por columnas, de arriba abajo:
    ///
    ///     I    IV   VII   X
    ///     II   V    VIII  XI
    ///     III  VI   IX    (hueco)
    ///
    /// Las casillas van de 0 a 11 por filas, desde arriba a la izquierda. 0 = hueco.
    /// </summary>
    public class RomanSlideBoard
    {
        public const int Rows = 3, Columns = 4, Cells = Rows * Columns;

        /// <summary>Lo desordenado que empieza: casillas que les faltan, como mínimo, a todas las piezas juntas.</summary>
        private const int MinDistance = 16;

        private readonly int[] _cells = new int[Cells];

        /// <summary>Pieza que hay en una casilla (1 a 11, 0 = hueco).</summary>
        public int this[int cell] => _cells[cell];
        public int Hole { get; private set; }

        /// <summary>Con la misma semilla sale siempre el mismo desorden, y siempre tiene solución.</summary>
        public RomanSlideBoard(uint seed)
        {
            var rng = new DungeonPlanner.Rng(seed);
            do
            {
                for (int i = 0; i < Cells; i++) _cells[i] = i;
                for (int i = Cells - 1; i > 0; i--) Swap(i, rng.Range(i + 1));
                // La mitad de los desórdenes no se pueden resolver: cambiar dos piezas entre sí los pasa a la otra mitad
                if (!Solvable())
                {
                    int a = _cells[0] == 0 ? 1 : 0, b = _cells[a + 1] == 0 ? a + 2 : a + 1;
                    Swap(a, b);
                }
            } while (Distance() < MinDistance);
            Hole = System.Array.IndexOf(_cells, 0);
        }

        /// <summary>Pieza que va en una casilla cuando está ordenado.</summary>
        public static int Goal(int cell)
        {
            int piece = cell % Columns * Rows + cell / Columns + 1;
            return piece == Cells ? 0 : piece;
        }

        /// <summary>Casilla en la que va una pieza (o el hueco, 0) cuando está ordenado.</summary>
        private static int Home(int piece) =>
            piece == 0 ? Cells - 1 : (piece - 1) % Rows * Columns + (piece - 1) / Rows;

        public bool Solved
        {
            get
            {
                for (int i = 0; i < Cells; i++) if (_cells[i] != Goal(i)) return false;
                return true;
            }
        }

        public bool CanMove(int cell) => Steps(cell, Hole) == 1;

        /// <summary>Pasa al hueco la pieza de una casilla contigua a él.</summary>
        public bool Move(int cell)
        {
            if (!CanMove(cell)) return false;
            Swap(cell, Hole);
            Hole = cell;
            return true;
        }

        private static int Steps(int a, int b) =>
            System.Math.Abs(a % Columns - b % Columns) + System.Math.Abs(a / Columns - b / Columns);

        private int Distance()
        {
            int n = 0;
            for (int i = 0; i < Cells; i++) if (_cells[i] != 0) n += Steps(i, Home(_cells[i]));
            return n;
        }

        /// <summary>
        /// Cada movimiento cambia el hueco por una pieza, así que las parejas en orden contrario al final (contando el
        /// hueco) pasan de pares a impares o al revés, igual que los pasos del hueco a su sitio. Tiene solución si coinciden.
        /// </summary>
        private bool Solvable()
        {
            int hole = System.Array.IndexOf(_cells, 0), inverted = 0;
            for (int i = 0; i < Cells; i++)
                for (int j = i + 1; j < Cells; j++)
                    if (Home(_cells[i]) > Home(_cells[j])) inverted++;
            return inverted % 2 == Steps(hole, Cells - 1) % 2;
        }

        private void Swap(int a, int b) => (_cells[a], _cells[b]) = (_cells[b], _cells[a]);
    }
}
