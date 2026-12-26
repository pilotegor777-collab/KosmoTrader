using System.Drawing;
using System.Drawing.Drawing2D;

namespace KosmoTrader;

/// <summary>
/// Программная генерация пиксельных спрайтов (без внешних файлов картинок).
/// Спрайт задаётся строками «пикселей» и палитрой, масштабируется на Scale px.
/// </summary>
public static class SpriteGenerator
{
    public const int Scale = 4;

    public static Dictionary<string, Bitmap> CreateAll()
    {
        var d = new Dictionary<string, Bitmap>();

        d["ship"] = FromPattern(new[]
        {
            "..........##..........",
            ".........####.........",
            ".........#OO#.........",
            "....###..#OO#..###....",
            "...#####.#OO#.#####...",
            "..#######W##W#######..",
            ".##W###WWWWWWWW###W##.",
            "##WW##WWW#OO#WWW##WW##",
            "###WW#WW##OO##WW#WW###",
            "####WWW###OO###WWW####",
            ".####WW##OOOO##WW####.",
            "..###WW###OO###WW###..",
            "...##W##..##..##W##...",
            "....#W.........#W.....",
            "...##W.........#W#....",
            "..####.........####...",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(200, 210, 230),
            ['W'] = Color.FromArgb(240, 245, 255),
            ['O'] = Color.FromArgb(90, 160, 255),
        });

        d["pirate"] = FromPattern(new[]
        {
            "..........##..........",
            ".........###..........",
            "........#RR#..........",
            "...###..#RR#..###.....",
            "..#####.#RR#.#####....",
            ".#######W##W#######...",
            "##WW##WWWWWWWW##WW##..",
            "###WW#WWW#RR#WWW#WW##.",
            "####WWW###RR###WWW####",
            ".####WW##RRRR##WW####.",
            "..###WW###RR###WW###..",
            "...##W##..##..##W##...",
            "....#W.........#W.....",
            "...##W.........#W#....",
            "..####.........####...",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(150, 60, 60),
            ['W'] = Color.FromArgb(200, 100, 100),
            ['R'] = Color.FromArgb(255, 80, 60),
        });

        AddPlanets(d);
        AddSmallSprites(d);
        AddIcons(d);
        return d;
    }

    private static void AddPlanets(Dictionary<string, Bitmap> d)
    {
        d["planet_0"] = FromPattern(PlanetPattern(0), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(60, 160, 90), ['W'] = Color.FromArgb(110, 220, 130), ['S'] = Color.FromArgb(40, 120, 70) });
        d["planet_1"] = FromPattern(PlanetPattern(1), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(160, 220, 245), ['W'] = Color.FromArgb(230, 250, 255), ['S'] = Color.FromArgb(90, 160, 200) });
        d["planet_2"] = FromPattern(PlanetPattern(2), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(150, 150, 160), ['W'] = Color.FromArgb(200, 200, 210), ['S'] = Color.FromArgb(90, 90, 100) });
        d["planet_3"] = FromPattern(PlanetPattern(3), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(200, 90, 40), ['W'] = Color.FromArgb(255, 160, 60), ['S'] = Color.FromArgb(120, 30, 20) });
        d["planet_4"] = FromPattern(PlanetPattern(4), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(40, 90, 180), ['W'] = Color.FromArgb(90, 160, 240), ['S'] = Color.FromArgb(20, 50, 120) });
    }

    private static void AddSmallSprites(Dictionary<string, Bitmap> d)
    {
        d["star"] = FromPattern(new[] { ".W.", "WWW", ".W." },
            new Dictionary<char, Color> { ['W'] = Color.FromArgb(255, 255, 220) });
        d["star_small"] = FromPattern(new[] { "W" },
            new Dictionary<char, Color> { ['W'] = Color.FromArgb(180, 190, 230) });
        d["station"] = FromPattern(new[] {
            "..####..", ".#WWWW#.", "#W#..#W#", "#W#WW#W#", "#W#..#W#", ".#WWWW#.", "..####.." },
            new Dictionary<char, Color> {
                ['#'] = Color.FromArgb(160, 160, 170), ['W'] = Color.FromArgb(230, 230, 240) });

        // Патрульный корабль космополиции: сине-белый корпус с красно-синими мигалками.
        // Два кадра (police_0 / police_1) чередуются — мигалки «переключаются».
        string[] policePattern = {
            "....R........B....",
            "...RRR......BBB...",
            "....R........B....",
            ".......####.......",
            ".....########.....",
            "...##########.....",
            ".###WWWWWWWW###...",
            "##WW##WWWW##WW##..",
            "###WWW#BB#WWW###..",
            "##WWWW#BB#WWWW##..",
            ".###WW####WW###...",
            "...###WWWW###.....",
            "....##....##......",
            "...##......##.....",
        };
        var policePalette = new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(60, 90, 170),
            ['W'] = Color.FromArgb(190, 215, 255),
            ['B'] = Color.FromArgb(80, 150, 255),
            ['R'] = Color.FromArgb(255, 60, 60),
        };
        var policePaletteAlt = new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(60, 90, 170),
            ['W'] = Color.FromArgb(190, 215, 255),
            ['B'] = Color.FromArgb(255, 60, 60),
            ['R'] = Color.FromArgb(80, 150, 255),
        };
        d["police_0"] = FromPattern(policePattern, policePalette);
        d["police_1"] = FromPattern(policePattern, policePaletteAlt);
    }

    private static void AddIcons(Dictionary<string, Bitmap> d)
    {
        d["icon_ore"] = FromPattern(IconPattern("ore"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(140, 100, 70), ['W'] = Color.FromArgb(190, 150, 110) });
        d["icon_ice"] = FromPattern(IconPattern("ice"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(120, 200, 240), ['W'] = Color.FromArgb(210, 240, 255) });
        d["icon_fuel"] = FromPattern(IconPattern("fuel"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(200, 160, 40), ['W'] = Color.FromArgb(255, 220, 90) });
        d["icon_parts"] = FromPattern(IconPattern("parts"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(150, 150, 160), ['W'] = Color.FromArgb(210, 210, 220) });
        d["icon_crystal"] = FromPattern(IconPattern("crystal"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(160, 80, 220), ['W'] = Color.FromArgb(220, 160, 255) });
        d["icon_meds"] = FromPattern(IconPattern("meds"), new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(220, 60, 60), ['W'] = Color.FromArgb(255, 255, 255) });

        // ---------- Иконки спецпредметов ----------
        // Старая бочка с топливом: ржавый бак с обручами и горючей жидкостью.
        d["icon_barrel"] = FromPattern(new[] {
            "..########..",
            "..#WWWWWW#..",
            "..#OOOOOO#..",
            ".##########.",
            ".#O#OOOO#O#.",
            ".#O#WWWW#O#.",
            ".##########.",
            ".#O#OOOO#O#.",
            ".#O#WWWW#O#.",
            ".##########.",
            "..#OOOOOO#..",
            "..########..",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(120, 90, 60),
            ['O'] = Color.FromArgb(200, 150, 40),
            ['W'] = Color.FromArgb(255, 220, 90),
        });

        // Энергетический щит: голубой шестиугольник с ядром.
        d["icon_shield"] = FromPattern(new[] {
            "..########..",
            ".#BBBBBBBB#.",
            "#BBCCCCCCBB#",
            "#BBCCWWCCBB#",
            "#BBCWWWWCBB#",
            "#BBCWWWWCBB#",
            "#BBCCWWCCBB#",
            "#BBCCCCCCBB#",
            ".#BBCCCCBB#.",
            "..#BBBBBB#..",
            "...#BBBB#...",
            "....####....",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(60, 110, 180),
            ['B'] = Color.FromArgb(90, 170, 240),
            ['C'] = Color.FromArgb(150, 220, 255),
            ['W'] = Color.FromArgb(240, 250, 255),
        });

        // Сканер: тарелка с экраном и лучом.
        d["icon_scanner"] = FromPattern(new[] {
            "....####....",
            "...#SSSS#...",
            "..#SGGGGS#..",
            "..#SGWWGS#..",
            "..#SGGGGS#..",
            "...#SSSS#...",
            "....#SS#....",
            "....#SS#....",
            "....#SS#....",
            "...######...",
            "..#GGGGGG#..",
            "..########..",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(70, 80, 110),
            ['S'] = Color.FromArgb(140, 160, 190),
            ['G'] = Color.FromArgb(60, 220, 140),
            ['W'] = Color.FromArgb(220, 255, 240),
        });

        // Улучшение хранилища: ящик с плюсом (расширение трюма).
        d["icon_storage"] = FromPattern(new[] {
            ".##########.",
            ".#BBBBBBBB#.",
            ".#BBBBWWBB#.",
            ".#BBBBWWBB#.",
            ".#BWWWWWWWB#",
            ".#BWWWWWWWB#",
            ".#BBBBWWBB#.",
            ".#BBBBWWBB#.",
            ".#BBBBBBBB#.",
            ".#BBBBBBBB#.",
            ".##########.",
            "..########..",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(110, 100, 80),
            ['B'] = Color.FromArgb(180, 150, 90),
            ['W'] = Color.FromArgb(255, 240, 160),
        });

        // Пистолет: тёмный корпус, рукоять и ствол, с бликом на затворе.
        d["icon_pistol"] = FromPattern(new[] {
            "................",
            "................",
            "..###########...",
            ".#SSSSSSSSSS#...",
            ".#SSSSSSSSSSS##.",
            ".#SSSSSSSSSSS###",
            ".#SSSSSSSSSS###.",
            "..######SSS##...",
            ".......#GGG#....",
            ".......#GGG#....",
            ".......#GGG#....",
            ".......#GGG#....",
            "......#GGGG#....",
            "......######....",
            "................",
            "................",
        }, new Dictionary<char, Color> {
            ['#'] = Color.FromArgb(40, 42, 52),
            ['S'] = Color.FromArgb(130, 135, 150),
            ['G'] = Color.FromArgb(110, 70, 40),
        });
    }

    // ---------- Шаблоны (12x12) ----------

    private static string[] PlanetPattern(int idx)
    {
        var rows = new string[12];
        for (int y = 0; y < 12; y++)
        {
            var sb = new System.Text.StringBuilder();
            for (int x = 0; x < 12; x++)
            {
                double dx = x - 5.5, dy = y - 5.5;
                if (dx * dx + dy * dy <= 30)
                {
                    int spot = (x * (idx + 3) + y * (idx + 5)) % 7;
                    sb.Append(spot == 0 ? 'W' : (spot == 3 ? 'S' : '#'));
                }
                else sb.Append('.');
            }
            rows[y] = sb.ToString();
        }
        return rows;
    }

    private static string[] IconPattern(string kind)
    {
        var rows = new List<string>();
        for (int y = 0; y < 12; y++)
        {
            var sb = new System.Text.StringBuilder();
            for (int x = 0; x < 12; x++)
            {
                bool fill = kind switch
                {
                    "ore" => (x - 6) * (x - 6) + (y - 6) * (y - 6) <= 20,
                    "ice" => Math.Abs(x - 6) + Math.Abs(y - 6) <= 5,
                    "fuel" => x >= 3 && x <= 8 && y >= 2 && y <= 10,
                    "parts" => (y % 3 != 0) && x >= 2 && x <= 9,
                    "crystal" => Math.Abs(x - 6) <= (y <= 6 ? y - 1 : 11 - y),
                    "meds" => (x >= 2 && x <= 9 && y >= 4 && y <= 7) || (y >= 2 && y <= 9 && x >= 4 && x <= 7),
                    _ => false
                };
                sb.Append(fill ? ((x + y) % 3 == 0 ? 'W' : '#') : '.');
            }
            rows.Add(sb.ToString());
        }
        return rows.ToArray();
    }

    // ---------- Построение Bitmap ----------

    public static Bitmap FromPattern(string[] rows, Dictionary<char, Color> palette)
    {
        int h = rows.Length;
        int w = 0;
        foreach (var r in rows) w = Math.Max(w, r.Length);

        var bmp = new Bitmap(w * Scale, h * Scale);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    char c = x < rows[y].Length ? rows[y][x] : '.';
                    if (c == '.' || c == ' ') continue;
                    if (!palette.TryGetValue(c, out var col)) col = Color.Magenta;
                    using var brush = new SolidBrush(col);
                    g.FillRectangle(brush, x * Scale, y * Scale, Scale, Scale);
                }
            }
        }
        return bmp;
    }
}
