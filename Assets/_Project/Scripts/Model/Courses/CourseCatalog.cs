using System;

namespace SheepDerby.Model.Courses;

/// <summary>3つのコース。置く物の S は、スタートからの道のり (m)。</summary>
public static class CourseCatalog
{
    public static Course Get(CourseId id) => All[(int)id];

    /// <summary>道を横切って並ぶアイテム箱。</summary>
    static Spot[] Rows(float reach, params float[] at)
    {
        var spots = new Spot[at.Length * 4];
        for (var i = 0; i < spots.Length; i++) spots[i] = new(at[i / 4], (i % 4 - 1.5f) / 1.5f * reach);
        return spots;
    }

    public static readonly Course[] All =
    [
        // 見通しのよい入門コース。羊の群れが道を渡る
        new(CourseId.SiloFarm, "サイロ牧場", "広くてゆるやか。羊の群れの横断に注意", "IMG_5246.jpg",
        [
            new(0, 0, 0, 7), new(0, 60, 0, 7), new(4, 118, 0.8f, 7), new(34, 164, 1.8f, 7), new(88, 172, 2.2f, 7), new(126, 134, 1.4f, 7),
            new(128, 82, 0.5f, 7), new(158, 42, 0, 7), new(206, 26, 0, 7.5f), new(226, -20, 0, 7), new(200, -66, 0.6f, 7),
            new(146, -84, 1.4f, 7), new(88, -82, 1.2f, 7), new(36, -96, 0.4f, 7), new(2, -56, 0, 7),
        ])
        {
            Boxes = Rows(4.5f, 130, 330, 560),
            Bales = [new(215, -3.5f), new(218, 3.8f), new(470, 0), new(610, -4.2f), new(613, 1.5f)],
            Ramps = [(new(395, 0, 7, 3.2f), 1.5f)],
            Clovers = [new(70, 3.5f, 8, 1.7f), new(280, -3.6f, 8, 1.7f), new(505, 3.4f, 8, 1.7f)],
            Muds = [new(440, -4.2f, 14, 2.6f)],
            Movers = [new(MoverKind.Herd, 262, -3.2f, 11, 900, 0, 1.1f), new(MoverKind.Herd, 266, -1, 11, 900, 40, 1.1f), new(MoverKind.Herd, 270, 1.5f, 11, 900, 90, 1.1f), new(MoverKind.Herd, 274, 0, 11, 900, 150, 1.1f)],
        },
        // 麦ととうもろこしの間を縫う、曲がりの多いコース。トラクターが走っている
        new(CourseId.GrainRoad, "穀物うねり街道", "曲がり角だらけ。ドリフトがものを言う", "IMG_5248.jpg",
        [
            new(0, 0, 0, 6), new(0, 60, 0, 6), new(-14, 112, 0.6f, 6), new(-58, 140, 1.2f, 6), new(-106, 118, 1.2f, 6), new(-114, 70, 0.6f, 6),
            new(-76, 38, 0, 6), new(-68, -8, 0, 6), new(-108, -42, 0.4f, 6), new(-112, -94, 1, 6), new(-70, -124, 1.4f, 6), new(-20, -108, 1, 6),
            new(24, -128, 0.6f, 6), new(70, -112, 0.4f, 6), new(80, -66, 0.2f, 6), new(48, -44, 0, 6), new(12, -44, 0, 6),
        ])
        {
            Boxes = Rows(4, 100, 300, 500, 660),
            Bales = [new(170, 3), new(255, -3.2f), new(410, 0), new(540, 3.4f), new(543, 0.8f)],
            Ramps = [(new(38, 0, 6, 2.6f), 1.2f), (new(345, 1.5f, 6, 2.6f), 1.3f)],
            Clovers = [new(140, -3, 8, 1.6f), new(320, -3.2f, 8, 1.6f), new(590, 3, 8, 1.6f)],
            Muds = [new(210, 2.6f, 12, 2.4f), new(470, -2.8f, 14, 2.4f), new(625, 2.8f, 10, 2.2f)],
            Movers = [new(MoverKind.Tractor, 60, 3.4f, 260, 4200, 600, 1.7f), new(MoverKind.Tractor, 420, -3.2f, 200, 3600, 0, 1.7f)],
        },
        // 丘を登って飛び降りるコース。下り坂を大きな干し草が転がる
        new(CourseId.BarnHill, "赤納屋の丘", "登って、跳んで、転がり落ちる", "IMG_5249.jpg",
        [
            new(0, 0, 0, 6.5f), new(2, 60, 1, 6.5f), new(34, 108, 5, 6.5f), new(88, 126, 11, 6.5f), new(140, 106, 16, 6.5f), new(166, 58, 18, 6.5f),
            new(150, 8, 14, 6.5f), new(166, -42, 9, 6.5f), new(150, -92, 6, 6.5f), new(98, -114, 4, 6.5f), new(48, -96, 4.5f, 6.5f),
            new(4, -116, 2.5f, 6.5f), new(-34, -88, 0.8f, 6.5f), new(-20, -42, 0, 6.5f),
        ])
        {
            Boxes = Rows(4.2f, 90, 290, 480),
            Bales = [new(150, 3.2f), new(200, -3.4f), new(415, 0), new(530, 3)],
            Ramps = [(new(262, 0, 8, 6.4f), 2.2f), (new(385, -2, 6, 2.8f), 1.4f), (new(585, 0, 7, 3), 1.6f)],
            Clovers = [new(125, -3.4f, 8, 1.7f), new(248, 0, 8, 1.8f), new(450, 3.2f, 8, 1.7f)],
            Muds = [new(345, 3, 12, 2.4f), new(560, -3.2f, 12, 2.4f)],
            // 下り坂を、道と逆ではなく同じ向きに転がり落ちる
            Movers = [new(MoverKind.BigRoll, 235, -2.8f, 190, 1100, 0, 1.6f), new(MoverKind.BigRoll, 235, 3, 190, 1100, 550, 1.6f)],
        },
    ];
}
