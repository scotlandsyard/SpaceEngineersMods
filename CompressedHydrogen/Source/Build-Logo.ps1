# Builds the SIC decal texture from the artwork in ..\Art:
#   ..\Textures\Models\CH\SIC_cm.dds, SIC_ng.dds, SIC_add.dds, SIC_alphamask.dds   (1024 x 512, full mip chain)
# Left half (u 0..0.5) = round badge (SIC logo.webp), right half = wordmark (default: SIC wordmark armored.webp; the script one: -Wordmark 'SIC wordmark script.webp' -Glow bright -MinCount 1).
# Cyan parts glow (add map G). Material CH_SIC (ALPHA_MASKED) is defined in Build-Models.ps1. Needs only the ModSDK's texconv.
# Prints the wordmark's UV rectangle: build_compressor.py's SIC_WORDMARK_UV must match it.
#   powershell -ExecutionPolicy Bypass -File Build-Logo.ps1
param(
    [string]$Sdk = 'C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineersModSDK',
    # Wordmark artwork in ..\Art and how it glows: 'bright' = bright neon core and halo (script), 'cyan' = only the
    # cyan parts, metal unlit (armored). MinCount > 1 ignores stray specks when trimming (opaque pixels per row/column).
    [string]$Wordmark = 'SIC wordmark armored.webp',
    [ValidateSet('bright', 'cyan')][string]$Glow = 'cyan',
    [int]$MinCount = 12,
    [string]$OutDir
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$mod = Split-Path $here
$texconv = Join-Path $Sdk 'Tools\TexturePacking\Tools\texconv.exe'
$work = Join-Path $here '.build\logo'
$outDir = if ($OutDir) { $OutDir } else { Join-Path $mod 'Textures\Models\CH' }
New-Item -ItemType Directory -Force $work, $outDir | Out-Null

function Invoke-Texconv([string[]]$Arguments) {
    $ErrorActionPreference = 'Continue'
    $out = & $texconv -nologo @Arguments 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE) { $out; throw "texconv failed: $Arguments" }
}

# 1. webp -> png (System.Drawing can't read webp; texconv can through WIC). Both files already have alpha.
Copy-Item (Join-Path $mod 'Art\SIC logo.webp') "$work\logo.webp" -Force
Copy-Item (Join-Path $mod "Art\$Wordmark") "$work\wordmark.webp" -Force
Invoke-Texconv @('-ft', 'png', '-y', '-o', $work, "$work\logo.webp", "$work\wordmark.webp")

Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class SicMaps
{
    public static void Write(Bitmap src, string dir, bool cyanGlow)
    {
        int w = src.Width, h = src.Height;
        byte[] s = Read(src);
        byte[] cm = new byte[s.Length], ng = new byte[s.Length], add = new byte[s.Length], am = new byte[s.Length];
        for (int i = 0; i < s.Length; i += 4)
        {
            int b = s[i], g = s[i + 1], r = s[i + 2], a = s[i + 3];
            int x = (i / 4) % w;
            // Glow. Badge: cyan parts (blue and green well above red). Wordmark: the bright neon core and halo
            // (its dark outlines stay unlit).
            int e = x < w / 2 || cyanGlow ? Clamp((Math.Min(g, b) - r - 40) * 2) : Clamp((Math.Max(g, b) - 140) * 2);
            cm[i] = (byte)b; cm[i + 1] = (byte)g; cm[i + 2] = (byte)r; cm[i + 3] = 40;   // metalness in alpha
            ng[i] = 255; ng[i + 1] = 128; ng[i + 2] = 128; ng[i + 3] = 110;              // flat normal, gloss
            add[i] = 255; add[i + 1] = (byte)e; add[i + 2] = 255; add[i + 3] = 0;       // B=1, G=glow, R=AO 1, A=no paint
            am[i] = am[i + 1] = am[i + 2] = (byte)a; am[i + 3] = 255;                    // alpha mask
        }
        Save(cm, w, h, dir + "\\SIC_cm.png");
        Save(ng, w, h, dir + "\\SIC_ng.png");
        Save(add, w, h, dir + "\\SIC_add.png");
        Save(am, w, h, dir + "\\SIC_alphamask.png");
    }
    // Bounding box of the rows/columns with at least minCount pixels of alpha >= minAlpha.
    public static Rectangle AlphaBounds(Bitmap bmp, int minAlpha, int minCount)
    {
        byte[] s = Read(bmp);
        int w = bmp.Width, h = bmp.Height;
        int[] rows = new int[h], cols = new int[w];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (s[(y * w + x) * 4 + 3] >= minAlpha) { rows[y]++; cols[x]++; }
        int x0 = 0, x1 = w - 1, y0 = 0, y1 = h - 1;
        while (x0 < w - 1 && cols[x0] < minCount) x0++;
        while (x1 > x0 && cols[x1] < minCount) x1--;
        while (y0 < h - 1 && rows[y0] < minCount) y0++;
        while (y1 > y0 && rows[y1] < minCount) y1--;
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }
    static int Clamp(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
    static byte[] Read(Bitmap bmp)
    {
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var buf = new byte[d.Stride * bmp.Height];
        Marshal.Copy(d.Scan0, buf, 0, buf.Length);
        bmp.UnlockBits(d);
        return buf;
    }
    static void Save(byte[] buf, int w, int h, string path)
    {
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(buf, 0, d.Scan0, buf.Length);
            bmp.UnlockBits(d);
            bmp.Save(path, ImageFormat.Png);
        }
    }
}
'@

# 2. Canvas: badge left, wordmark right (trimmed to its opaque part, fitted into 500 x 500, centred).
$W, $H = 1024, 512
$canvas = New-Object Drawing.Bitmap $W, $H, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [Drawing.Graphics]::FromImage($canvas)
$g.InterpolationMode = 'HighQualityBicubic'; $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
$logo = [Drawing.Image]::FromFile("$work\logo.png")
$g.DrawImage($logo, 0, 0, 512, 512)
$logo.Dispose()

$wm = [Drawing.Bitmap]::FromFile("$work\wordmark.png")
$src = [SicMaps]::AlphaBounds($wm, 128, $MinCount)
$scale = [Math]::Min(500 / $src.Width, 500 / $src.Height)
$dw, $dh = [int]($src.Width * $scale), [int]($src.Height * $scale)
$dx, $dy = [int](768 - $dw / 2), [int](256 - $dh / 2)
$g.DrawImage($wm, (New-Object Drawing.Rectangle $dx, $dy, $dw, $dh), $src, [Drawing.GraphicsUnit]::Pixel)
$wm.Dispose()
$g.Dispose()
# UV in Blender convention (v = 1 is the top of the image).
"SIC_WORDMARK_UV = ({0:0.000}, {1:0.000}, {2:0.000}, {3:0.000})   # aspect {4:0.00} : 1" -f ($dx / $W), (1 - ($dy + $dh) / $H), (($dx + $dw) / $W), (1 - $dy / $H), ($dw / $dh)

[SicMaps]::Write($canvas, $work, $Glow -eq 'cyan')
$canvas.Save("$work\SIC_preview.png", [Drawing.Imaging.ImageFormat]::Png)

# 3. DDS like the vanilla decals: cm/add BC7 sRGB (values stored as is), ng BC7, alpha mask BC4; full mips.
Invoke-Texconv @('-f', 'BC7_UNORM_SRGB', '-srgb', '-m', '0', '-y', '-o', $outDir, "$work\SIC_cm.png", "$work\SIC_add.png")
Invoke-Texconv @('-f', 'BC7_UNORM', '-m', '0', '-y', '-o', $outDir, "$work\SIC_ng.png")
Invoke-Texconv @('-f', 'BC4_UNORM', '-m', '0', '-y', '-o', $outDir, "$work\SIC_alphamask.png")
# texconv writes .DDS; keep the lower-case names the material uses.
Get-ChildItem "$outDir\SIC_*.DDS" | Where-Object { $_.Extension -ceq ".DDS" } | ForEach-Object { Rename-Item $_.FullName ($_.BaseName + ".tmp"); Rename-Item (Join-Path $outDir ($_.BaseName + ".tmp")) ($_.BaseName + ".dds") }
Get-ChildItem "$outDir\SIC_*.dds" | Select-Object Name, Length
