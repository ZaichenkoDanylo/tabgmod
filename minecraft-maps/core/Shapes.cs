using System;
using System.Collections.Generic;

namespace HungerGames.MinecraftMaps
{
    /// <summary>The boxes of blocks that look different beside others: {x0, y0, z0, x1, y1, z1} in 1/16 m.</summary>
    internal static class Shapes
    {
        private static int[] Half(int side, int low, int high) =>
            side == 0 ? new[] { 8, low, 0, 16, high, 16 } : side == 1 ? new[] { 0, low, 0, 8, high, 16 } : side == 2 ? new[] { 0, low, 8, 16, high, 16 } : new[] { 0, low, 0, 16, high, 8 };

        private static int[] Quarter(int a, int b, int low, int high)
        {
            int[] x = Half(a, low, high), z = Half(b, low, high);
            return new[] { Math.Max(x[0], z[0]), low, Math.Max(x[2], z[2]), Math.Min(x[3], z[3]), high, Math.Min(x[5], z[5]) };
        }

        /// <param name="beside">The neighbour in a direction.</param>
        /// <param name="byLadder">An open trapdoor on a ladder's way isn't there, so that nobody gets stuck.</param>
        public static IList<int[]> Of(Block b, Func<int, Block> beside, Func<bool> byLadder)
        {
            switch (b.Form)
            {
                case Form.Slab: return new[] { b.Upper ? new[] { 0, 8, 0, 16, 16, 16 } : new[] { 0, 0, 0, 16, 8, 16 } };
                case Form.Stairs: return Stairs(b, beside);
                case Form.Fence: return Arms(new[] { 6, 0, 6, 10, 16, 10 }, 2, 6, 15, beside, n => n.Full || n.Joins && n.Form != Form.Pane && n.Form != Form.Wall);
                case Form.Wall: return Arms(new[] { 4, 0, 4, 12, 16, 12 }, 3, 0, 14, beside, n => n.Full || n.Joins);
                case Form.Pane:
                    IList<int[]> arms = Arms(null, 1, 0, 16, beside, n => n.Full || n.Form == Form.Pane || n.Form == Form.Glass || n.Form == Form.Wall);
                    return arms.Count > 0 ? arms : Arms(null, 1, 0, 16, beside, n => true);
                case Form.Ladder: return new[] { Sheet(b.Direction ^ 1, 2) };
                case Form.Chest: return new[] { new[] { 1, 0, 1, 15, 14, 15 } };
                case Form.Trapdoor:
                    if (byLadder())
                        return new int[0][];
                    return new[] { b.Open ? Sheet(b.Direction ^ 1, 3) : b.Upper ? new[] { 0, 13, 0, 16, 16, 16 } : new[] { 0, 0, 0, 16, 3, 16 } };
                default: return b.Boxes;
            }
        }

        /// <summary>A thin board on one side of the block.</summary>
        private static int[] Sheet(int side, int thick) =>
            side == 0 ? new[] { 16 - thick, 0, 0, 16, 16, 16 } : side == 1 ? new[] { 0, 0, 0, thick, 16, 16 } : side == 2 ? new[] { 0, 0, 16 - thick, 16, 16, 16 } : new[] { 0, 0, 0, 16, 16, thick };

        public static bool Solid(Block b) => b.Form == Form.Trapdoor ? !b.Open : b.Form != Form.Ladder && b.Solid;

        private static IList<int[]> Stairs(Block b, Func<int, Block> beside)
        {
            int[] step = b.Upper ? new[] { 0, 8, 0, 16, 16, 16 } : new[] { 0, 0, 0, 16, 8, 16 };
            int low = b.Upper ? 0 : 8, high = low + 8, way = b.Direction;
            int Turn(int side)
            {
                Block n = beside(side);
                return n.Form == Form.Stairs && n.Upper == b.Upper && n.Direction >> 1 != way >> 1 ? n.Direction : -1;
            }
            int back = Turn(way);
            if (back >= 0)
                return new[] { step, Quarter(way, back, low, high) };
            int front = Turn(way ^ 1);
            if (front >= 0)
                return new[] { step, Half(way, low, high), Quarter(way ^ 1, front, low, high) };
            return new[] { step, Half(way, low, high) };
        }

        private static IList<int[]> Arms(int[] post, int wide, int low, int high, Func<int, Block> beside, Func<Block, bool> joins)
        {
            var boxes = new List<int[]>();
            if (post != null)
                boxes.Add(post);
            int a = 8 - wide, b = 8 + wide;
            for (int k = 0; k < 4; k++)
                if (joins(beside(k)))
                    boxes.Add(k == 0 ? new[] { 8, low, a, 16, high, b } : k == 1 ? new[] { 0, low, a, 8, high, b } : k == 2 ? new[] { a, low, 8, b, high, 16 } : new[] { a, low, 0, b, high, 8 });
            return boxes;
        }
    }
}
