# Draws the pixel-art taskbar icons in Claude Buddy's style and writes them as multi-size .ico files.
# Each icon is drawn on a 16 x 16 grid, then scaled up with nearest-neighbour so the pixels stay crisp.
# Run: powershell -ExecutionPolicy Bypass -File make-icons.ps1   (writes icons\*.ico and preview.png)
$ErrorActionPreference = 'Stop'
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class PixelIcons
{
    static readonly Color Tile = Color.FromArgb(43, 26, 20), Edge = Color.FromArgb(122, 58, 34),
        Body = Color.FromArgb(217, 119, 86), Orange = Color.FromArgb(255, 122, 45), Cream = Color.FromArgb(255, 225, 200);
    static Bitmap b;

    static void P(int x, int y, Color c) { if (x >= 0 && x < 16 && y >= 0 && y < 16) b.SetPixel(x, y, c); }
    static void Rc(int x, int y, int w, int h, Color c) { for (int i = x; i < x + w; i++) for (int j = y; j < y + h; j++) P(i, j, c); }
    static void H(int x1, int x2, int y, Color c) { Rc(x1, y, x2 - x1 + 1, 1, c); }
    static void V(int x, int y1, int y2, Color c) { Rc(x, y1, 1, y2 - y1 + 1, c); }

    static void TileBase()
    {
        b = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
        Rc(0, 0, 16, 16, Edge); Rc(1, 1, 14, 14, Tile);
        foreach (var p in new[] { new Point(0, 0), new Point(15, 0), new Point(0, 15), new Point(15, 15) }) b.SetPixel(p.X, p.Y, Color.Transparent);
    }

    static void Draw(string name)
    {
        TileBase();
        switch (name)
        {
            case "vscode": // </>
                int[] lx = { 5, 4, 3, 2, 2, 3, 4, 5 };
                for (int i = 0; i < 8; i++) { P(lx[i], 4 + i, Orange); P(lx[i] + 1, 4 + i, Orange); P(15 - lx[i], 4 + i, Orange); P(14 - lx[i], 4 + i, Orange); }
                V(8, 3, 7, Cream); V(7, 8, 12, Cream);
                break;
            case "vs": // infinity
                H(3, 6, 5, Orange); H(3, 6, 10, Orange); V(2, 6, 9, Orange); V(7, 6, 9, Orange);
                H(9, 12, 5, Cream); H(9, 12, 10, Cream); V(8, 6, 9, Cream); V(13, 6, 9, Cream);
                break;
            case "intellij": // IJ
                H(3, 6, 4, Orange); Rc(4, 4, 2, 8, Orange); H(3, 6, 11, Orange);
                H(8, 12, 4, Cream); Rc(11, 4, 2, 7, Cream); H(8, 11, 11, Cream); V(8, 9, 11, Cream);
                break;
            case "github": // branch
                Rc(4, 4, 2, 8, Orange);
                int[][] br = { new[] { 10, 6 }, new[] { 10, 7 }, new[] { 9, 8 }, new[] { 8, 9 }, new[] { 7, 10 } };
                foreach (var q in br) { P(q[0], q[1], Orange); P(q[0] + 1, q[1], Orange); }
                Rc(3, 2, 3, 3, Cream); Rc(3, 11, 3, 3, Cream); Rc(9, 3, 3, 3, Cream);
                break;
            case "edge": // globe with a wave
                for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++)
                {
                    double d = Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5));
                    if (d > 4.6 && d < 5.9) P(x, y, Orange);
                }
                foreach (var q in new[] { new[] { 4, 8 }, new[] { 5, 7 }, new[] { 6, 7 }, new[] { 7, 8 }, new[] { 8, 9 }, new[] { 9, 9 }, new[] { 10, 8 }, new[] { 11, 7 } }) P(q[0], q[1], Cream);
                V(7, 3, 5, Cream);
                break;
            case "explorer": // folder
                Rc(2, 3, 5, 2, Orange); Rc(2, 4, 12, 9, Orange); Rc(2, 6, 12, 7, Cream); H(2, 13, 6, Body);
                break;
            case "thispc": // monitor
                Rc(2, 3, 12, 8, Orange); Rc(3, 4, 10, 6, Tile); H(4, 8, 5, Cream); H(4, 10, 7, Body);
                Rc(7, 11, 2, 2, Orange); H(5, 10, 13, Cream);
                break;
            case "bin": // trash can
                H(6, 9, 2, Orange); H(3, 12, 3, Orange); Rc(4, 5, 8, 9, Orange);
                V(6, 7, 11, Tile); V(9, 7, 11, Tile); H(4, 11, 4, Cream);
                break;
            case "powerbi": // rising bars
                Rc(3, 9, 2, 4, Cream); Rc(7, 6, 2, 7, Body); Rc(11, 3, 2, 10, Orange);
                break;
            case "ssms": // database
                Rc(4, 4, 8, 9, Orange); H(5, 10, 3, Orange); H(5, 10, 13, Orange); H(5, 10, 4, Cream);
                H(4, 11, 7, Tile); H(4, 11, 10, Tile);
                break;
            case "mouse": // mouse
                Rc(5, 3, 7, 10, Orange);
                foreach (var p in new[] { new Point(5, 3), new Point(11, 3), new Point(5, 12), new Point(11, 12) }) P(p.X, p.Y, Tile);
                V(8, 3, 6, Tile); H(5, 11, 7, Tile); Rc(8, 4, 1, 2, Cream);
                break;
        }
    }

    static byte[] Png(int size)
    {
        using (var big = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(big))
        using (var ms = new MemoryStream())
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b, new Rectangle(0, 0, size, size), 0, 0, 16, 16, GraphicsUnit.Pixel);
            big.Save(ms, ImageFormat.Png); return ms.ToArray();
        }
    }

    public static void Write(string name, string path)
    {
        Draw(name);
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        var data = new List<byte[]>(); foreach (int s in sizes) data.Add(Png(s));
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                w.Write(data[i].Length); w.Write(offset); offset += data[i].Length;
            }
            foreach (var d in data) w.Write(d);
        }
    }

    public static void Preview(string[] names, string path)
    {
        int[] sizes = { 24, 32, 64 };
        using (var sheet = new Bitmap(names.Length * 76 + 8, 190, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(32, 32, 32)); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int i = 0; i < names.Length; i++)
            {
                Draw(names[i]); int y = 8;
                foreach (int s in sizes) { g.DrawImage(b, new Rectangle(8 + i * 76, y, s, s), 0, 0, 16, 16, GraphicsUnit.Pixel); y += s + 8; }
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }
}
'@

$root  = $PSScriptRoot
$icons = Join-Path $root 'icons'
New-Item -ItemType Directory -Force $icons | Out-Null
$names = 'vscode','vs','intellij','github','edge','explorer','thispc','bin','powerbi','ssms','mouse'
foreach ($n in $names) { [PixelIcons]::Write($n, (Join-Path $icons "$n.ico")) }
[PixelIcons]::Preview($names, (Join-Path $root 'preview.png'))
Write-Host "Wrote $($names.Count) icons to $icons and preview.png"
