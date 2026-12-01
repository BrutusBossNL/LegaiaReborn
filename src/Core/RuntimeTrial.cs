using System;
using System.Globalization;
using System.IO;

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

        public string Save()
        {
            int collected = 0, index = 0;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (Map[y][x] == '*')
                    {
                        if (tiles[x, y] == '.') collected |= 1 << index;
                        index++;
                    }
            return string.Format(CultureInfo.InvariantCulture, "trial-1,{0},{1},{2}", X, Y, collected);
        }

        public void Load(string data)
        {
            string[] fields = data.Split(',');
            int x, y, collected;
            if (fields.Length != 4 || fields[0] != "trial-1" ||
                !int.TryParse(fields[1], out x) || !int.TryParse(fields[2], out y) ||
                !int.TryParse(fields[3], out collected) || collected < 0 || collected > 7 ||
                x < 0 || x >= Width || y < 0 || y >= Height || Map[y][x] == '#' ||
                (Map[y][x] == 'G' && collected != 7))
                throw new InvalidDataException("This save does not match the runtime trial.");

            int index = 0;
            for (int row = 0; row < Height; row++)
                for (int column = 0; column < Width; column++)
                    if (Map[row][column] == '*')
                    {
                        if (column == x && row == y && (collected & (1 << index)) == 0)
                            throw new InvalidDataException("This save has inconsistent collectible progress.");
                        index++;
                    }

            Reset();
            index = 0;
            for (int row = 0; row < Height; row++)
                for (int column = 0; column < Width; column++)
                    if (Map[row][column] == '*' && (collected & (1 << index++)) != 0)
                    {
                        tiles[column, row] = '.';
                        Remaining--;
                    }
            X = x;
            Y = y;
            Complete = Map[y][x] == 'G';
        }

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
