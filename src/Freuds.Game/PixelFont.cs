using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Freuds.Game;

/// <summary>
/// A tiny 5 by 7 bitmap font drawn with the shared white pixel, so screens can show text without a content
/// pipeline. It knows capital letters, digits and a few marks. Anything else draws as a space.
/// </summary>
public static class PixelFont
{
    private static readonly Dictionary<char, string[]> Glyphs = Build();

    private static Dictionary<char, string[]> Build()
    {
        var d = new Dictionary<char, string[]>();
        void Add(char c, string rows) => d[c] = rows.Split(' ');

        Add('A', ".###. #...# #...# ##### #...# #...# #...#");
        Add('B', "####. #...# #...# ####. #...# #...# ####.");
        Add('C', ".#### #.... #.... #.... #.... #.... .####");
        Add('D', "####. #...# #...# #...# #...# #...# ####.");
        Add('E', "##### #.... #.... ####. #.... #.... #####");
        Add('F', "##### #.... #.... ####. #.... #.... #....");
        Add('G', ".#### #.... #.... #..## #...# #...# .####");
        Add('H', "#...# #...# #...# ##### #...# #...# #...#");
        Add('I', "##### ..#.. ..#.. ..#.. ..#.. ..#.. #####");
        Add('J', "..### ...#. ...#. ...#. ...#. #..#. .##..");
        Add('K', "#...# #..#. #.#.. ##... #.#.. #..#. #...#");
        Add('L', "#.... #.... #.... #.... #.... #.... #####");
        Add('M', "#...# ##.## #.#.# #.#.# #...# #...# #...#");
        Add('N', "#...# ##..# #.#.# #..## #...# #...# #...#");
        Add('O', ".###. #...# #...# #...# #...# #...# .###.");
        Add('P', "####. #...# #...# ####. #.... #.... #....");
        Add('Q', ".###. #...# #...# #...# #.#.# #..#. .##.#");
        Add('R', "####. #...# #...# ####. #.#.. #..#. #...#");
        Add('S', ".#### #.... #.... .###. ....# ....# ####.");
        Add('T', "##### ..#.. ..#.. ..#.. ..#.. ..#.. ..#..");
        Add('U', "#...# #...# #...# #...# #...# #...# .###.");
        Add('V', "#...# #...# #...# #...# #...# .#.#. ..#..");
        Add('W', "#...# #...# #...# #.#.# #.#.# ##.## #...#");
        Add('X', "#...# #...# .#.#. ..#.. .#.#. #...# #...#");
        Add('Y', "#...# #...# .#.#. ..#.. ..#.. ..#.. ..#..");
        Add('Z', "##### ....# ...#. ..#.. .#... #.... #####");
        Add('0', ".###. #...# #..## #.#.# ##..# #...# .###.");
        Add('1', "..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###.");
        Add('2', ".###. #...# ....# ...#. ..#.. .#... #####");
        Add('3', "####. ....# ....# .###. ....# ....# ####.");
        Add('4', "...#. ..##. .#.#. #..#. ##### ...#. ...#.");
        Add('5', "##### #.... ####. ....# ....# #...# .###.");
        Add('6', "..##. .#... #.... ####. #...# #...# .###.");
        Add('7', "##### ....# ...#. ..#.. .#... .#... .#...");
        Add('8', ".###. #...# #...# .###. #...# #...# .###.");
        Add('9', ".###. #...# #...# .#### ....# ...#. .##..");
        Add(':', "..... ..#.. ..#.. ..... ..#.. ..#.. .....");
        Add('.', "..... ..... ..... ..... ..... .##.. .##..");
        Add('/', "....# ...#. ...#. ..#.. .#... .#... #....");
        Add('-', "..... ..... ..... ##### ..... ..... .....");
        Add(',', "..... ..... ..... ..... .##.. ..#.. .#...");
        Add('\'', "..#.. ..#.. .#... ..... ..... ..... .....");
        Add('!', "..#.. ..#.. ..#.. ..#.. ..#.. ..... ..#..");
        Add('?', ".###. #...# ....# ...#. ..#.. ..... ..#..");
        Add('(', "...#. ..#.. .#... .#... .#... ..#.. ...#.");
        Add(')', ".#... ..#.. ...#. ...#. ...#. ..#.. .#...");
        Add('+', "..... ..#.. ..#.. ##### ..#.. ..#.. .....");
        Add('%', "##..# ##..# ...#. ..#.. .#... #..## #..##");
        Add('"', ".#.#. .#.#. ..... ..... ..... ..... .....");
        Add('_', "..... ..... ..... ..... ..... ..... #####");
        return d;
    }

    /// <summary>Width in pixels of the text at the given scale.</summary>
    public static int Measure(string text, int scale) => text.Length == 0 ? 0 : (text.Length * 6 - 1) * scale;

    /// <summary>Breaks text into lines no wider than maxWidth pixels at the given scale. Blank lines (a newline) are kept.</summary>
    public static List<string> Wrap(string text, int maxWidth, int scale)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            string line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(candidate, scale) > maxWidth)
                {
                    lines.Add(line);
                    line = word;
                }
                else
                {
                    line = candidate;
                }
            }
            lines.Add(line);
        }
        return lines;
    }

    public static void Draw(SpriteBatch batch, Texture2D pixel, string text, int x, int y, int scale, Color colour)
    {
        foreach (char raw in text)
        {
            if (Glyphs.TryGetValue(char.ToUpperInvariant(raw), out var rows))
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    for (int c = 0; c < rows[r].Length; c++)
                    {
                        if (rows[r][c] == '#')
                        {
                            batch.Draw(pixel, new Rectangle(x + c * scale, y + r * scale, scale, scale), colour);
                        }
                    }
                }
            }
            x += 6 * scale;
        }
    }

    public static void DrawCentered(SpriteBatch batch, Texture2D pixel, string text, int centreX, int y, int scale, Color colour) =>
        Draw(batch, pixel, text, centreX - Measure(text, scale) / 2, y, scale, colour);
}
