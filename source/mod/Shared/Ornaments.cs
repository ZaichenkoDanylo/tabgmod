using System;
using System.Collections.Generic;

namespace HungerGames
{
    /// <summary>What can stand on the game's own map in winter. The numbers are in Client/winter.txt.</summary>
    public enum Ornament { BigTree, LitFir, Fir, TallFir, YoungFir, TopHat, RedCap, Gifts, Cane, Sleigh, Igloo, Year, Wreath, RoadGate, Garland }

    /// <summary>
    /// The island's New Year things one by one, each standing on flat ground at zero and
    /// facing north, for placing them on the game's own map.
    /// </summary>
    public sealed partial class Arena
    {
        private readonly bool _bare;

        private Arena(bool bare)
        {
            _bare = bare;
            _rng = new Rng(2027);
        }

        /// <summary>How far a thing reaches from its middle, for finding it a place.</summary>
        public static float Reach(Ornament what)
        {
            switch (what)
            {
                case Ornament.BigTree: return 9.2f;
                case Ornament.LitFir: return 2.9f;
                case Ornament.Fir: return 2.3f;
                case Ornament.TallFir: return 2.9f;
                case Ornament.YoungFir: return 1.5f;
                case Ornament.Gifts: return 1.5f;
                case Ornament.Cane: return 0.8f;
                case Ornament.Sleigh: return 5.5f;
                case Ornament.Igloo: return 4.2f;
                case Ornament.Year: return 5.4f;
                default: return 1.3f;
            }
        }

        public static List<Part> Model(Ornament what)
        {
            var a = new Arena(true);
            a.Make(what);
            return a.World.Parts;
        }

        /// <summary>Strings of lights, each between two points: six numbers a string.</summary>
        public static List<Part> Strings(IList<V3> ends)
        {
            var a = new Arena(true);
            for (int i = 0; i + 1 < ends.Count; i += 2)
                a.Garland(ends[i], ends[i + 1], 0.25f + (ends[i + 1] - ends[i]).Length * 0.045f, 0.6f, 0.11f, i / 2);
            return a.World.Parts;
        }

        private void Make(Ornament what)
        {
            var zero = new V3(0, 0, 0);
            switch (what)
            {
                case Ornament.BigTree:
                    BigTree(zero);
                    break;
                case Ornament.LitFir:
                    Decorated(zero, 6.2f, 2.1f, 0.85f, 6, Kind.Solid, 26, 0.085f, 0.36f, 7);
                    for (int k = 0; k < 4; k++)
                    {
                        V3 g = Builder.Round(zero, 2.3f, 0, k, 4);
                        float s = 0.5f + 0.35f * Hash(k, 40);
                        Gift(On(g.X, g.Z, -0.05f), s, s * 0.8f, s, 90 * Hash(k, 41));
                    }
                    break;
                case Ornament.Fir: Pine(7.5f, 2.3f, 1.1f, 6, 11); break;
                case Ornament.TallFir: Pine(11f, 2.9f, 1.7f, 8, 12); break;
                case Ornament.YoungFir: Pine(3.6f, 1.4f, 0.45f, 4, 10); break;
                case Ornament.TopHat: Snowman(0, 0, 0, 0); break;
                case Ornament.RedCap: Snowman(0, 0, 0, 1); break;
                case Ornament.Gifts:
                    Gift(new V3(0, -0.05f, 0), 1.1f, 0.9f, 1.0f, 12);
                    Gift(new V3(0.95f, -0.05f, 0.35f), 0.7f, 0.95f, 0.7f, 40);
                    Gift(new V3(-0.85f, -0.05f, 0.45f), 0.8f, 0.55f, 0.65f, -20);
                    Gift(new V3(0.1f, 0.85f, 0.05f), 0.6f, 0.45f, 0.6f, 35);
                    Gift(new V3(0.15f, -0.05f, 1.0f), 0.5f, 0.5f, 0.5f, 5);
                    Drift(0, 0.2f, 1.9f, 0.16f);
                    break;
                case Ornament.Cane: Cane(0, 0, 0); break;
                case Ornament.Sleigh: Sleigh(0, -1.5f, 0); break;
                case Ornament.Igloo: Igloo(0, 0, 0); break;
                case Ornament.Year: Year("2027", new V3(0, 4.6f, 0), 0); break;
                case Ornament.Wreath: Wreath(new V3(0, 0, 0.1f), 0, 0.5f); break;
                case Ornament.RoadGate: RoadGate(); break;
            }
        }

        private void Pine(float height, float radius, float low, int tiers, int sides)
        {
            World.Prism(Mat.Log, Kind.Solid, new V3(0, -0.5f, 0), radius * 0.13f + 0.06f, radius * 0.08f + 0.04f, height * 0.85f, 8);
            Fir(new V3(0, 0, 0), height, radius, low, tiers, sides, 0.4f, Kind.Soft, 0.5f);
            Drift(0, 0, radius * 0.75f, 0.28f);
        }

        private void BigTree(V3 c)
        {
            Decorated(c, 17, 4.6f, 1.1f, 9, Kind.Solid, 90, 0.13f, 0.62f, 9);
            for (int i = 0; i < 13; i++)
            {
                float s = 0.55f + 0.6f * Hash(i, 21);
                V3 p = Builder.Round(c, 4.9f + 0.9f * Hash(i, 22), 0, i, 13);
                Gift(On(p.X, p.Z, -0.1f), s, s * (0.6f + 0.6f * Hash(i, 23)), s * (0.8f + 0.4f * Hash(i, 24)), 360 * Hash(i, 25));
            }
            var tops = new V3[6];
            for (int i = 0; i < 6; i++)
            {
                V3 p = Builder.Round(c, 8.3f, 0, i * 2 + 1, 12);
                tops[i] = Cane(p.X, p.Z, i * 60 + 210);
            }
            for (int i = 0; i < 6; i++)
            {
                Garland(tops[i], tops[(i + 1) % 6], 0.7f, 0.5f, 0.1f, i);
                Garland(tops[i], c + new V3((tops[i].X - c.X) * 0.13f, 12, (tops[i].Z - c.Z) * 0.13f), 0.9f, 0.7f, 0.1f, i + 2);
            }
        }

        /// <summary>Two tall candy canes with lights over a road that runs north, 12 metres apart.</summary>
        private void RoadGate()
        {
            const float half = 6.6f, h = 6f;
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 13; i++)
                    World.Prism(i % 2 == 0 ? Mat.White : Mat.Red, Kind.Solid, new V3(s * half, i == 0 ? -1.5f : i * 0.48f, 0), 0.2f, 0.2f, i == 0 ? 1.98f : 0.48f, 10, i == 12);
                Wreath(new V3(s * half, 4.3f, -0.28f), 180, 0.42f);
                Wreath(new V3(s * half, 4.3f, 0.28f), 0, 0.42f);
                Drift(s * half, 0, 1.2f, 0.25f);
            }
            var a = new V3(-half, h + 0.1f, 0);
            var b = new V3(half, h + 0.1f, 0);
            Garland(a, b, 0.75f, 0.42f, 0.12f);
            Garland(a + new V3(0, -0.55f, 0), b + new V3(0, -0.55f, 0), 0.9f, 0.42f, 0.12f, 2);
            foreach (float yaw in new[] { 0f, 90f })
                Star(Mat.GlowGold, new V3(0, h - 0.1f, 0), 0.6f, yaw);
        }
    }
}
