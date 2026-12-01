using System;

namespace LegaiaReborn
{
    enum Direction { None, Up, Down, Left, Right }

    // Original test map: walls (#), start (S), cells (*), and gate (G).
    sealed class RuntimeTrial
    {
        static readonly string[] Map = {
            "###############",
            "#S....#......G#",
            "#.###.#.#####.#",
            "#...#...#*....#",
            "###.#####.###.#",
            "#*......#...#.#",
            "#.#####.###.#.#",
            "#.....#.....#*#",
            "###############"
        };
        readonly char[,] tiles = new char[15, 9];
        public int Width { get { return tiles.GetLength(0); } }
        public int Height { get { return tiles.GetLength(1); } }
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Remaining { get; private set; }
        public bool Complete { get; private set; }

        public RuntimeTrial() { Reset(); }

        public void Reset()
        {
            Complete = false;
            Remaining = 0;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    char tile = Map[y][x];
                    if (tile == 'S') { X = x; Y = y; tile = '.'; }
                    if (tile == '*') Remaining++;
                    tiles[x, y] = tile;
                }
        }

        public char TileAt(int x, int y) { return tiles[x, y]; }

        public bool Move(Direction direction)
        {
            if (Complete) return false;
            int x = X, y = Y;
            switch (direction)
            {
                case Direction.Up: y--; break;
                case Direction.Down: y++; break;
                case Direction.Left: x--; break;
                case Direction.Right: x++; break;
                default: return false;
            }
            if (x < 0 || y < 0 || x >= Width || y >= Height) return false;
            char tile = tiles[x, y];
            if (tile == '#' || (tile == 'G' && Remaining != 0)) return false;
            X = x;
            Y = y;
            if (tile == '*') { tiles[x, y] = '.'; Remaining--; }
            Complete = tile == 'G';
            return true;
        }
    }
}
