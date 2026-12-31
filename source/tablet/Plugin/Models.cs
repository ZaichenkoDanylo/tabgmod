namespace HungerGames.Tablet
{
    public static class Models
    {
        /// <summary>In the order of Item.All.</summary>
        public enum Kind { Nasty, Cursed, Weapons }

        private static Slab[] Of(Kind kind) => kind == Kind.Cursed ? Cursed : kind == Kind.Weapons ? Weapons : Slabs;

        /// <summary>Held upright in front of the holder, who sees the screen.</summary>
        public static Shape Held(Kind kind = Kind.Nasty)
        {
            var s = new Shape { Muzzle = new P3(0f, 0.03f, 0.10f) };
            foreach (Slab b in Of(kind))
                s.Box(b.Left - 0.09f, b.Bottom, 0.06f - b.Front, b.Right - 0.09f, b.Top, 0.06f - b.Back, b.Paint);
            return s;
        }

        /// <summary>The same with its screen to the side from which inventory pictures are taken.</summary>
        public static Shape Picture(Kind kind = Kind.Nasty)
        {
            var s = new Shape();
            foreach (Slab b in Of(kind))
                s.Box(b.Back, b.Bottom, b.Left, b.Front, b.Top, b.Right, b.Paint);
            return s;
        }

        private struct Slab
        {
            public float Left, Bottom, Right, Top, Back, Front;
            public Paint Paint;
        }

        private static Slab On(float left, float bottom, float right, float top, float back, float front, Paint paint) =>
            new Slab { Left = left, Bottom = bottom, Right = right, Top = top, Back = back, Front = front, Paint = paint };

        // Front is towards the holder. On the screen: a map with a target on it, and a row of buttons.
        private static readonly Slab[] Slabs =
        {
            On(-0.125f, -0.040f, 0.125f, 0.130f, -0.008f, 0.004f, Paint.Rubber),
            On(-0.129f, -0.020f, 0.129f, 0.110f, -0.006f, 0.002f, Paint.Orange),
            On(-0.108f, -0.026f, 0.108f, 0.116f, 0f, 0.0050f, Paint.Navy),
            On(-0.100f, 0.004f, 0.036f, 0.108f, 0f, 0.0056f, Paint.Teal),
            On(-0.082f, 0.020f, -0.020f, 0.060f, 0f, 0.0060f, Paint.Lime),
            On(-0.040f, 0.052f, 0.022f, 0.092f, 0f, 0.0062f, Paint.Lime),
            On(-0.020f, 0.066f, 0.000f, 0.072f, 0f, 0.0070f, Paint.Red),
            On(-0.013f, 0.059f, -0.007f, 0.079f, 0f, 0.0072f, Paint.Red),
            On(0.046f, 0.082f, 0.100f, 0.108f, 0f, 0.0056f, Paint.Red),
            On(0.046f, 0.052f, 0.100f, 0.076f, 0f, 0.0056f, Paint.Orange),
            On(0.046f, 0.022f, 0.100f, 0.046f, 0f, 0.0056f, Paint.Purple),
            On(0.046f, -0.018f, 0.100f, 0.016f, 0f, 0.0056f, Paint.Cyan),
            On(-0.100f, -0.018f, 0.036f, -0.004f, 0f, 0.0056f, Paint.White)
        };

        // A rifle on a dark green screen, and a row of others to choose from.
        private static readonly Slab[] Weapons =
        {
            On(-0.125f, -0.040f, 0.125f, 0.130f, -0.008f, 0.004f, Paint.DarkIron),
            On(-0.129f, -0.020f, 0.129f, 0.110f, -0.006f, 0.002f, Paint.Brass),
            On(-0.108f, -0.026f, 0.108f, 0.116f, 0f, 0.0050f, Paint.Olive),
            On(-0.050f, 0.066f, 0.092f, 0.078f, 0f, 0.0058f, Paint.Gold),
            On(-0.056f, 0.058f, 0.040f, 0.086f, 0f, 0.0058f, Paint.Gold),
            On(-0.092f, 0.046f, -0.056f, 0.080f, 0f, 0.0058f, Paint.Gold),
            On(-0.034f, 0.036f, -0.018f, 0.058f, 0f, 0.0058f, Paint.Gold),
            On(0.004f, 0.026f, 0.022f, 0.058f, 0f, 0.0058f, Paint.Gold),
            On(-0.014f, 0.090f, 0.018f, 0.098f, 0f, 0.0058f, Paint.Gold),
            On(-0.098f, -0.018f, -0.052f, 0.012f, 0f, 0.0058f, Paint.White),
            On(-0.046f, -0.018f, 0.000f, 0.012f, 0f, 0.0058f, Paint.White),
            On(0.006f, -0.018f, 0.052f, 0.012f, 0f, 0.0058f, Paint.Red),
            On(0.058f, -0.018f, 0.098f, 0.012f, 0f, 0.0058f, Paint.White)
        };

        // A skull on a black screen.
        private static readonly Slab[] Cursed =
        {
            On(-0.125f, -0.040f, 0.125f, 0.130f, -0.008f, 0.004f, Paint.DarkIron),
            On(-0.129f, -0.020f, 0.129f, 0.110f, -0.006f, 0.002f, Paint.Purple),
            On(-0.108f, -0.026f, 0.108f, 0.116f, 0f, 0.0050f, Paint.Black),
            On(-0.050f, 0.030f, 0.050f, 0.100f, 0f, 0.0058f, Paint.Green),
            On(-0.040f, 0.022f, 0.040f, 0.108f, 0f, 0.0058f, Paint.Green),
            On(-0.028f, -0.006f, 0.028f, 0.030f, 0f, 0.0058f, Paint.Green),
            On(-0.036f, 0.048f, -0.010f, 0.076f, 0f, 0.0066f, Paint.Black),
            On(0.010f, 0.048f, 0.036f, 0.076f, 0f, 0.0066f, Paint.Black),
            On(-0.005f, 0.032f, 0.005f, 0.044f, 0f, 0.0066f, Paint.Black),
            On(-0.012f, -0.006f, -0.008f, 0.012f, 0f, 0.0066f, Paint.Black),
            On(0.008f, -0.006f, 0.012f, 0.012f, 0f, 0.0066f, Paint.Black),
            On(-0.098f, -0.016f, -0.066f, -0.004f, 0f, 0.0058f, Paint.Lilac),
            On(0.066f, -0.016f, 0.098f, -0.004f, 0f, 0.0058f, Paint.Lilac)
        };
    }
}
