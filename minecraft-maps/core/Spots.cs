using System;
using System.Collections.Generic;
using System.Linq;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Starts, chests and loot, only where a player can get to and back from. Grid coordinates, in metres.</summary>
    public sealed class Spots
    {
        public struct Point
        {
            public double X, Y, Z;
            /// <summary>0 the middle, 2 outside, 3 scattered, 4 on the floor of a building.</summary>
            public int Kind;
        }

        public sealed class Chest
        {
            public int X, Y, Z, Front;
            public bool Middle;
            /// <summary>Where its things fall out.</summary>
            public Point Out;
        }

        private const int MostStarts = 48, WantedStarts = 24;

        public readonly List<Point> Starts = new List<Point>(), Loot = new List<Point>();
        public readonly List<Chest> Chests = new List<Chest>();
        /// <summary>Columns that players can walk to.</summary>
        public int Reachable { get; }

        /// <summary>Floors that one can fall to, but not get away from.</summary>
        internal readonly List<int> Traps = new List<int>();
        /// <summary>The map is a thin shell over older ground: whoever fell through a hole would never get out.</summary>
        internal bool HasHollows { get; }

        private readonly Grid _grid;
        private readonly Plan _plan;
        private readonly float[] _distance;
        private readonly Walker _walker;
        private readonly Dice _dice = new Dice(4);
        private readonly bool[] _ok;
        /// <summary>Floors that players can get to and back from.</summary>
        private readonly List<int> _floors = new List<int>();
        private readonly List<Point> _taken = new List<Point>();

        internal Spots(Grid grid, Plan plan, float[] distance, Walker walker)
        {
            _grid = grid;
            _plan = plan;
            _distance = distance;
            _walker = walker;
            bool[] inside = distance.Select(d => d <= plan.Radius - 1.5f).ToArray();

            List<int> starts = plan.Scattered ? new List<int>() : GivenStarts(inside);
            bool given = starts.Count > 0;
            int floor = (plan.Floor - grid.Y0) * 16;
            bool[] go = given ? walker.Reach(starts, false, inside) : null;
            // Pedestals over water can't be climbed again, so the way back is counted to the middle of the map:
            // not to the top of some table there, but to the spot with the most of the map behind it.
            int middle = Middle(floor, inside, go);
            if (middle < 0)
                throw new UserException(given ? "З п'єдесталів нема як вийти на карту. Перевір центр або вибери «Вільний бій»." : "Біля вибраного центру нема де стояти. Перетягни центр на відкрите місце.");
            _ok = walker.Reach(new[] { middle }, true, inside);
            bool[] there = go ?? walker.Reach(new[] { middle }, false, inside);
            for (int i = 0; i < _ok.Length; i++)
            {
                if (there[i] && !_ok[i])
                    Traps.Add(i);
                if (_ok[i] &= there[i])
                    _floors.Add(i);
            }
            HasHollows = Traps.Count > _floors.Count / 10;
            Reachable = _floors.Select(f => f / Walker.Levels).Distinct().Count();
            if (Reachable < 300)
                throw new UserException("Від вибраного центру можна дійти лише до " + Reachable + " блоків карти. Перетягни центр туди, де справді грають.");

            if (plan.Scattered)
                Scatter();
            else
            {
                if (!given)
                    starts = OwnStarts(floor);
                foreach (int s in starts)
                    Starts.Add(new Point { X = X(s) + .5, Y = walker.Height(s) / 16.0, Z = Z(s) + .5 });
                Fill(floor, starts);
            }
        }

        private int Column(int x, int z) => x * _grid.SizeZ + z;
        private int X(int level) => level / Walker.Levels / _grid.SizeZ;
        private int Z(int level) => level / Walker.Levels % _grid.SizeZ;
        private float Distance(int level) => _distance[level / Walker.Levels];

        private int Middle(int floor, bool[] inside, bool[] go)
        {
            var near = new List<int>();
            for (int c = 0; c < _distance.Length; c++)
                if (_distance[c] < 45)
                    for (int l = c * Walker.Levels; l < (c + 1) * Walker.Levels && _walker.Height(l) >= 0; l++)
                        if (go != null ? go[l] && Math.Abs(_walker.Height(l) - floor) <= 32 : Math.Abs(_walker.Height(l) - floor) <= 6 * 16)
                            near.Add(l);
            near = near.OrderBy(Distance).ThenBy(l => Math.Abs(_walker.Height(l) - floor)).ToList();
            int best = -1, most = 0;
            for (int i = 0; i < near.Count && i < 60; i += 6)
            {
                bool[] back = _walker.Reach(new[] { near[i] }, true, inside), there = go ?? _walker.Reach(new[] { near[i] }, false, inside);
                int n = 0;
                for (int l = 0; l < back.Length; l++)
                    if (back[l] && there[l])
                        n++;
                if (n > most)
                {
                    most = n;
                    best = near[i];
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ starts

        private List<int> GivenStarts(bool[] inside)
        {
            var starts = new List<int>();
            foreach (Place p in _plan.Pedestals)
            {
                int level = _walker.Nearest(p.X - _grid.X0, p.Z - _grid.Z0, (p.Y - _grid.Y0) * 16, 16);
                if (level >= 0 && inside[level / Walker.Levels] && !starts.Contains(level))
                    starts.Add(level);
            }
            if (starts.Count > MostStarts)
                starts = Enumerable.Range(0, MostStarts).Select(i => starts[i * starts.Count / MostStarts]).ToList();
            return starts;
        }

        /// <summary>A ring of places round the middle, for a map without pedestals.</summary>
        private List<int> OwnStarts(int floor)
        {
            var starts = new List<int>();
            List<int> flat = _floors.Where(f => _walker.Kind(f) < 2 && _walker.Height(f) % 16 == 0 && Distance(f) > 9 && Distance(f) < Math.Min(60, _plan.Radius - 8)).ToList();
            double cx = _plan.CentreX - _grid.X0, cz = _plan.CentreZ - _grid.Z0;
            for (int i = 0; i < WantedStarts; i++)
            {
                double angle = i * 2 * Math.PI / WantedStarts, x = cx + Math.Sin(angle) * _plan.Ring, z = cz + Math.Cos(angle) * _plan.Ring;
                double Cost(int f) => (X(f) + .5 - x) * (X(f) + .5 - x) + (Z(f) + .5 - z) * (Z(f) + .5 - z) + Math.Pow((_walker.Height(f) - floor) / 8.0, 2);
                foreach (int f in flat.OrderBy(Cost).Take(400))
                    if (Neighbours(f) == 8 && starts.All(s => Math.Abs(X(s) - X(f)) > 2 || Math.Abs(Z(s) - Z(f)) > 2))
                    {
                        starts.Add(f);
                        break;
                    }
            }
            if (starts.Count < 8)
                throw new UserException("Навколо вибраного центру замало рівного місця для старту. Перетягни центр або вибери «Вільний бій».");
            return starts;
        }

        // ------------------------------------------------------------------ loot

        /// <summary>One can stand there, at about that height.</summary>
        private bool Level(int x, int z, int height, int within = 2)
        {
            if (x < 0 || z < 0 || x >= _grid.SizeX || z >= _grid.SizeZ)
                return false;
            for (int l = Column(x, z) * Walker.Levels, end = l + Walker.Levels; l < end && _walker.Height(l) >= 0; l++)
                if (_ok[l] && Math.Abs(_walker.Height(l) - height) <= within)
                    return true;
            return false;
        }

        private int Neighbours(int level)
        {
            int n = 0, x = X(level), z = Z(level), h = _walker.Height(level);
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                    if ((a != 0 || b != 0) && Level(x + a, z + b, h))
                        n++;
            return n;
        }

        private bool Far(double x, double y, double z, double gap)
        {
            foreach (Point q in _taken)
                if ((x - q.X) * (x - q.X) + (z - q.Z) * (z - q.Z) + 4 * (y - q.Y) * (y - q.Y) < gap * gap)
                    return false;
            return true;
        }

        private List<int> Pick(List<int> from, double gap, int count, Func<int, bool> fits)
        {
            var got = new List<int>();
            foreach (int i in _dice.Order(from.Count))
            {
                if (got.Count >= count)
                    break;
                int f = from[i];
                double y = _walker.Height(f) / 16.0;
                if (!Far(X(f), y, Z(f), gap) || !fits(f))
                    continue;
                _taken.Add(new Point { X = X(f), Y = y, Z = Z(f) });
                got.Add(f);
            }
            return got;
        }

        private void Put(IEnumerable<int> floors, int kind, double up) =>
            Loot.AddRange(floors.Select(f => new Point { X = X(f) + .5, Y = _walker.Height(f) / 16.0 + up, Z = Z(f) + .5, Kind = kind }));

        private Block BlockAt(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= _grid.SizeX || y >= _grid.Height || z >= _grid.SizeZ ? _grid.Kinds[0] : _grid.Block(x, y, z);

        private void Scatter()
        {
            List<int> flat = _floors.Where(f => _walker.Kind(f) < 2 && _walker.Height(f) % 16 == 0 && Distance(f) < _plan.Radius - 4).ToList();
            for (double gap = 10; Starts.Count < 40 && gap > 2; gap -= 2)
                Starts.AddRange(Pick(flat, gap, 40 - Starts.Count, f => Neighbours(f) == 8).Select(f => new Point { X = X(f) + .5, Y = _walker.Height(f) / 16.0, Z = Z(f) + .5 }));
            _taken.Clear();
            for (double gap = Math.Max(6, _plan.Radius / 14.0); Loot.Count < 150 && gap > 1.5; gap *= .8)
                Put(Pick(flat, gap, 150 - Loot.Count, f => Neighbours(f) >= 6), 3, .3);
            if (Starts.Count < 2 || Loot.Count == 0)
                throw new UserException("На цій частині карти замало рівного місця. Збільш радіус або перетягни центр.");
        }

        private void Fill(int floor, List<int> starts)
        {
            double ring = _plan.Ring, middle = Math.Max(8, Math.Min(13, ring * .6));
            int around = 24;
            bool InMiddle(double distance, int height) => distance < middle && Math.Abs(height - floor) <= around;
            bool OnPedestal(int f) => starts.Any(s => Math.Abs(X(s) - X(f)) < 2 && Math.Abs(Z(s) - Z(f)) < 2);

            // The chests of the middle, which fill up again and again. Room all around, so that they block no way.
            List<int> centre = _floors.Where(f => _walker.Kind(f) < 2 && Distance(f) > 1.5f && InMiddle(Distance(f), _walker.Height(f)) && !OnPedestal(f)).ToList();
            for (int gap = 4; gap >= 2 && Chests.Count < 6; gap--)
                foreach (int f in Pick(centre, gap, 6 - Chests.Count, f => _walker.Height(f) % 16 == 0 && Neighbours(f) == 8 && BlockAt(X(f), _walker.Height(f) / 16, Z(f)).Form == Form.None))
                    Chests.Add(new Chest { X = X(f), Y = _walker.Height(f) / 16, Z = Z(f), Front = Front(f, k => (X(f) + .5 + _grid.X0 - _plan.CentreX) * Block.StepX[k] + (Z(f) + .5 + _grid.Z0 - _plan.CentreZ) * Block.StepZ[k]) });
            Put(Pick(centre, 1.7, 28, f => true), 0, .35);
            _taken.RemoveAll(t => !Chests.Any(c => c.X == t.X && c.Z == t.Z));

            // The world's own chests.
            var own = new List<Chest>();
            for (int c = 0; c < _grid.Columns; c++)
                for (int y = 0; _distance[c] <= _plan.Radius && y < _grid.Height; y++)
                    if (_grid.Kinds[_grid.Cells[c * _grid.Height + y]] is Block b && b.Form == Form.Chest)
                        own.Add(new Chest { X = c / _grid.SizeZ, Y = y, Z = c % _grid.SizeZ, Front = b.Direction });
            foreach (Chest c in own)
                if (Far(c.X, c.Y, c.Z, 5))
                    _taken.Add(new Point { X = c.X, Y = c.Y, Z = c.Z });

            bool Roofed(int f) => _walker.Roof(f) - _walker.Height(f) < 11 * 16;
            float size = Math.Min(1.3f, Math.Max(.35f, _plan.Radius * _plan.Radius / (180f * 180)));
            int Count(int n) => (int)(n * size);
            List<int> inside = _floors.Where(f => _walker.Kind(f) < 2 && _walker.Height(f) % 16 == 0 && Roofed(f) && Distance(f) > ring + 7 && Distance(f) < _plan.Radius - 6).ToList();
            bool ByWall(int f)
            {
                int x = X(f), y = _walker.Height(f) / 16, z = Z(f);
                for (int k = 0; k < 4; k++)
                    if (BlockAt(x + Block.StepX[k], y, z + Block.StepZ[k]).Closed && BlockAt(x + Block.StepX[k], y + 1, z + Block.StepZ[k]).Closed)
                        return Neighbours(f) >= 5 && BlockAt(x, y, z).Form == Form.None;
                return false;
            }
            foreach (int f in Pick(inside, 8, Math.Max(0, Count(134) - own.Count), ByWall))
                Chests.Add(new Chest { X = X(f), Y = _walker.Height(f) / 16, Z = Z(f), Front = Front(f, k => 0) });

            Chests.AddRange(own);
            Chests.RemoveAll(c => !Opens(c));
            foreach (Chest c in Chests)
                c.Middle = InMiddle(_distance[Column(c.X, c.Z)], c.Y * 16);

            List<int> outside = _floors.Where(f => _walker.Kind(f) == 0 && !Roofed(f) && Distance(f) > ring + 9 && Distance(f) < _plan.Radius - 6).ToList();
            Put(Pick(outside, 19, 90, f => Neighbours(f) >= 7), 2, .3);
            Put(Pick(inside, 4.5, Count(110), f => Neighbours(f) >= 5), 4, .3);
            // Fields and small islands have few rooms, so more lies outside there.
            int missing = Count(134 + 110 + 90) * 2 / 3 - Chests.Count - Loot.Count(l => l.Kind != 0);
            if (missing > 0)
                Put(Pick(outside, 9, missing, f => Neighbours(f) >= 7), 2, .3);
        }

        /// <summary>A side with room in front of it, the best of those.</summary>
        private int Front(int level, Func<int, double> better)
        {
            int best = 0;
            double most = double.MinValue;
            for (int k = 0; k < 4; k++)
                if (Level(X(level) + Block.StepX[k], Z(level) + Block.StepZ[k], _walker.Height(level)) && better(k) > most)
                {
                    most = better(k);
                    best = k;
                }
            return best;
        }

        /// <summary>Finds where the things fall out. A chest that nobody gets to, or with no room to open, stays a mere decoration.</summary>
        private bool Opens(Chest c)
        {
            foreach (int k in new[] { c.Front, 0, 1, 2, 3 })
                if (Level(c.X + Block.StepX[k], c.Z + Block.StepZ[k], c.Y * 16))
                {
                    c.Out = new Point { X = c.X + .5 + Block.StepX[k] * .95, Y = c.Y + .35, Z = c.Z + .5 + Block.StepZ[k] * .95 };
                    return true;
                }
            c.Out = new Point { X = c.X + .5, Y = c.Y + 1.15, Z = c.Z + .5 };
            if (!BlockAt(c.X, c.Y + 1, c.Z).Passable)
                return false;
            for (int a = -2; a <= 2; a++)
                for (int b = -2; b <= 2; b++)
                    if (Level(c.X + a, c.Z + b, c.Y * 16, 31))
                        return true;
            return false;
        }
    }
}
