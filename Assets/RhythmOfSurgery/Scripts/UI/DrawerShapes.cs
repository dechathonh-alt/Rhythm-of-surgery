using UnityEngine;

namespace Potter
{
    /// <summary>
    /// The folder outlines on the drawer pictures, in source pixels (1672 x 941, from the top
    /// left), back to front: green, blue, purple, pink. Used to cut the art and to point at it.
    /// </summary>
    public static class DrawerShapes
    {
        /// <summary>Below this row the drawer front covers the folders.</summary>
        public const float FrontTop = 702f;

        /// <summary>Each folder while all of them are down.</summary>
        public static readonly Vector2[][] Rest =
        {
            Shape(441,372, 462,350, 582,349, 596,323, 686,323, 700,349, 1215,349, 1233,372, 1233,480, 441,480),
            Shape(441,450, 462,428, 516,418, 525,414, 775,413, 788,384, 882,383, 896,413, 1227,428, 1236,560, 441,560),
            Shape(430,530, 445,508, 880,505, 893,470, 992,469, 1006,505, 1236,515, 1244,650, 430,650),
            Shape(424,620, 440,596, 598,596, 603,570, 638,575, 640,595, 972,594, 987,557, 1095,556, 1108,593, 1248,604, 1250,702, 424,702)
        };

        /// <summary>Each folder lifted, as drawn on its own picture.</summary>
        public static readonly Vector2[][] Raised =
        {
            Shape(431,372, 440,355, 455,348, 583,345, 583,320, 592,312, 688,312, 697,322, 699,346, 798,346, 806,305,
                820,294, 935,293, 948,300, 957,343, 1215,346, 1232,354, 1240,368, 1218,560, 1216,600, 452,600, 452,555),
            Shape(430,445, 440,425, 450,411, 512,408, 517,397, 590,394, 600,386, 628,386, 636,396, 800,394, 809,374,
                822,361, 940,361, 951,370, 959,396, 1206,398, 1226,408, 1241,428, 1242,452, 1223,610, 1220,650,
                450,650, 448,610),
            Shape(421,498, 430,480, 445,471, 600,468, 602,449, 610,439, 630,439, 638,449, 640,468, 920,467, 932,432,
                945,420, 1058,419, 1071,427, 1081,465, 1228,467, 1244,477, 1249,495, 1233,650, 1232,690, 450,690,
                440,650),
            Shape(419,600, 428,584, 445,575, 572,572, 575,540, 583,532, 603,532, 611,545, 613,569, 940,561, 958,524,
                972,514, 1090,513, 1104,522, 1113,561, 1235,562, 1251,572, 1256,592, 1243,730, 430,730)
        };

        /// <summary>The folders in front of a lifted one, pushed down. The pink folder has none.</summary>
        public static readonly Vector2[][] Front =
        {
            Shape(424,590, 430,572, 445,561, 512,558, 514,517, 654,513, 661,531, 710,531, 712,556, 800,554, 813,515,
                825,504, 937,504, 948,515, 956,554, 1021,553, 1024,520, 1179,536, 1176,557, 1225,559, 1241,574,
                1246,600, 1252,635, 1258,730, 412,730, 416,700, 426,610),
            Shape(422,640, 430,625, 445,615, 510,612, 512,574, 659,571, 663,588, 710,587, 712,611, 933,609, 945,583,
                958,574, 1063,574, 1074,585, 1081,611, 1235,616, 1251,628, 1255,650, 1259,730, 412,730, 418,660),
            Shape(420,690, 428,667, 445,655, 940,648, 955,614, 968,604, 1081,604, 1093,614, 1101,649, 1235,650,
                1251,663, 1254,690, 1258,730, 412,730, 416,700)
        };

        /// <summary>
        /// For each lifted folder, the row where each folder in front of it starts, nearest
        /// the back first.
        /// </summary>
        public static readonly float[][] FrontTops =
        {
            new[] { 504f, 630f, 695f },
            new[] { 574f, 695f },
            new[] { 604f },
            new float[0]
        };

        private static Vector2[] Shape(params int[] values)
        {
            var points = new Vector2[values.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector2(values[i * 2], values[i * 2 + 1]);
            return points;
        }
    }
}
