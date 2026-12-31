namespace HungerGames.Tablet
{
    /// <summary>Metres, y up; the front of the machine is +z.</summary>
    public static class LuckyModels
    {
        /// <summary>A golden block with a question mark on every side, its middle at the origin.</summary>
        public static Shape Block()
        {
            var s = new Shape();
            const float H = 0.45f, E = 0.47f;
            s.Box(-H, -H, -H, H, H, H, Paint.Gold);
            // Darker edges.
            foreach (float a in new[] { -E, E - 0.09f })
                foreach (float b in new[] { -E, E - 0.09f })
                {
                    s.Box(a, b, -E, a + 0.09f, b + 0.09f, E, Paint.Honey);
                    s.Box(a, -E, b, a + 0.09f, E, b + 0.09f, Paint.Honey);
                    s.Box(-E, a, b, E, a + 0.09f, b + 0.09f, Paint.Honey);
                }
            // "?" in a grid of 5 by 7. Seen from the front, +x is to the left.
            string[] mark = { ".###.", "#...#", "....#", "..##.", "..#..", ".....", "..#.." };
            const float C = 0.095f;
            for (int row = 0; row < mark.Length; row++)
                for (int column = 0; column < 5; column++)
                {
                    if (mark[row][column] != '#')
                        continue;
                    float x = (1.5f - column) * C, y = (2.5f - row) * C;
                    s.Box(x, y, H, x + C, y + C, H + 0.02f, Paint.White);
                    s.Box(-x - C, y, -H - 0.02f, -x, y + C, -H, Paint.White);
                    s.Box(H, y, -x - C, H + 0.02f, y + C, -x, Paint.White);
                    s.Box(-H - 0.02f, y, x, -H, y + C, x + C, Paint.White);
                }
            return s;
        }

        /// <summary>Stands on the origin, 2.1 m high.</summary>
        public static Shape Machine()
        {
            var s = new Shape();
            s.Box(-0.52f, 0f, -0.35f, 0.52f, 0.12f, 0.40f, Paint.DarkIron);
            s.Box(-0.48f, 0.12f, -0.33f, 0.48f, 1.75f, 0.30f, Paint.Red);
            s.Box(-0.52f, 1.75f, -0.35f, 0.52f, 2.08f, 0.36f, Paint.Gold);
            // Stars on the sign, lamps around it.
            for (int i = -2; i <= 2; i++)
                s.Box(i * 0.18f - 0.05f, 1.86f, 0.36f, i * 0.18f + 0.05f, 1.96f, 0.38f, i % 2 == 0 ? Paint.Red : Paint.White);
            // The window with the reels behind a frame.
            s.Box(-0.46f, 1.18f, 0.30f, 0.46f, 1.66f, 0.36f, Paint.Gold);
            for (int i = -1; i <= 1; i++)
                s.Box(i * 0.28f - 0.125f, 1.24f, 0.34f, i * 0.28f + 0.125f, 1.60f, 0.375f, Paint.White);
            // Buttons, slot for coins, tray.
            s.Box(-0.46f, 0.98f, 0.28f, 0.46f, 1.10f, 0.46f, Paint.Grey);
            for (int i = -1; i <= 1; i++)
                s.Box(i * 0.24f - 0.07f, 1.10f, 0.33f, i * 0.24f + 0.07f, 1.13f, 0.43f, i < 0 ? Paint.Lime : i == 0 ? Paint.Cyan : Paint.Orange);
            s.Box(-0.36f, 0.45f, 0.30f, 0.36f, 0.80f, 0.31f, Paint.Black);
            s.Box(-0.40f, 0.36f, 0.28f, 0.40f, 0.45f, 0.50f, Paint.Grey);
            s.Box(-0.40f, 0.45f, 0.46f, 0.40f, 0.53f, 0.50f, Paint.Grey);
            s.Box(-0.57f, 1.05f, -0.06f, -0.48f, 1.25f, 0.06f, Paint.Steel);
            return s;
        }

        /// <summary>Turns around the origin.</summary>
        public static Shape Lever()
        {
            var s = new Shape();
            s.Box(-0.025f, 0f, -0.025f, 0.025f, 0.42f, 0.025f, Paint.Steel);
            s.Box(-0.065f, 0.42f, -0.065f, 0.065f, 0.55f, 0.065f, Paint.Red);
            return s;
        }

        /// <summary>A flat picture, about 0.2 m, its back at the origin.</summary>
        public static Shape Symbol(Luck luck)
        {
            string[] rows;
            Paint paint;
            switch (luck)
            {
                case Luck.Guns: rows = new[] { ".......", "#######", "#######", ".##.#..", ".##....", ".##....", "......." }; paint = Paint.DarkIron; break;
                case Luck.Curse: rows = new[] { ".#####.", "#######", "#..#..#", "#######", ".##.##.", ".#####.", ".#.#.#." }; paint = Paint.Purple; break;
                case Luck.Buffs: rows = new[] { "...#...", "...#...", "#######", ".#####.", "..###..", ".##.##.", ".#...#." }; paint = Paint.Orange; break;
                case Luck.Grenades: rows = new[] { "..###..", "..#..#.", ".####..", "######.", "######.", "######.", ".####.." }; paint = Paint.Olive; break;
                case Luck.Treasure: rows = new[] { "#######", "#######", ".....##", "....##.", "...##..", "..##...", "..##..." }; paint = Paint.Red; break;
                case Luck.Medicine: rows = new[] { "..###..", "..###..", "#######", "#######", "#######", "..###..", "..###.." }; paint = Paint.Green; break;
                default: rows = new[] { ".##.##.", "#######", "#######", "#######", ".#####.", "..###..", "...#..." }; paint = Paint.Pink; break;
            }
            var s = new Shape();
            const float C = 0.029f;
            for (int row = 0; row < 7; row++)
                for (int column = 0; column < 7; column++)
                    if (rows[row][column] == '#')
                        // Seen from the front, +x is to the left.
                        s.Box((2.5f - column) * C, (2.5f - row) * C, -0.05f, (3.5f - column) * C, (3.5f - row) * C, -0.025f, paint);
            return s;
        }
    }
}
