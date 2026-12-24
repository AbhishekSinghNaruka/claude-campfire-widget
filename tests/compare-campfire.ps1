# Puts our pictures of the campfire next to the design's. Run by hand, after test.ps1:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\compare-campfire.ps1
# Edge draws docs/campfire.html without a window, without internet and with a profile of its own.
# Everything is written into build\f06. Letters never match exactly, so small differences are normal.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$folder = Join-Path $root 'build\f06'
$edge = Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'
$dot = [Globalization.CultureInfo]::InvariantCulture

# Name, 5-hour left, week left, hours, days, night: the same as SavePictures in F06CampfireViewTests.cs.
$pictures = @(
    @('low', 84, 90, 4, 6, 0), @('medium', 45, 67, 3, 5, 0), @('high', 15, 40, 2, 3, 0), @('out', 0, 25, 1, 2, 0),
    @('week', 70, 0, 3, 4, 0), @('full', 100, 100, 5, 7, 0),
    @('low-night', 84, 90, 4, 6, 1), @('medium-night', 45, 67, 3, 5, 1), @('high-night', 15, 40, 2, 3, 1),
    @('out-night', 0, 25, 1, 2, 1), @('week-night', 70, 0, 3, 4, 1), @('full-night', 100, 100, 5, 7, 1),
    @('logs0', 84, 0, 4, 6, 0), @('logs1', 84, 14, 4, 6, 0), @('logs2', 84, 28, 4, 6, 0), @('logs3', 84, 42, 4, 6, 0),
    @('logs4', 84, 57, 4, 6, 0), @('logs5', 84, 71, 4, 6, 0), @('logs6', 84, 85, 4, 6, 0), @('logs7', 84, 100, 4, 6, 0))
# Scale, highest average difference, highest share of pixels that differ clearly (in percent).
$scales = @(@('1', 2.0, 1.2), @('2.45', 4.5, 3.0))

if (-not (Test-Path $edge)) { Write-Host "Microsoft Edge is missing: $edge"; exit 1 }
$missing = @($pictures | ForEach-Object { $name = $_[0]; $scales | ForEach-Object { "ours-$name-$($_[0]).png" } } |
    Where-Object { -not (Test-Path (Join-Path $folder $_)) })
if ($missing.Count -gt 0) {
    Write-Host "Missing in ${folder}: $($missing -join ', ')"
    Write-Host 'Run test.ps1 first. It draws our pictures.'
    exit 1
}
$folder = (Resolve-Path $folder).ProviderPath

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

public static class CampfirePictures
{
    // Premultiplied pixels of the top left corner. Fails if the picture is smaller than that.
    static byte[] Read(string file, int width, int height)
    {
        using (Bitmap picture = new Bitmap(file))
        {
            if (picture.Width < width || picture.Height < height)
                throw new Exception(file + " is only " + picture.Width + " x " + picture.Height);
            BitmapData data = picture.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly,
                PixelFormat.Format32bppPArgb);
            byte[] bytes = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), bytes, y * width * 4, width * 4);
            picture.UnlockBits(data);
            return bytes;
        }
    }

    // Average difference, and percent of pixels that differ by more than 40. Each pixel counts its largest channel.
    public static double[] Compare(string one, string two, int width, int height)
    {
        byte[] a = Read(one, width, height), b = Read(two, width, height);
        long sum = 0, clear = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            int most = 0;
            for (int c = 0; c < 4; c++) most = Math.Max(most, Math.Abs(a[i + c] - b[i + c]));
            sum += most;
            if (most > 40) clear++;
        }
        double pixels = width * height;
        return new double[] { sum / pixels, 100 * clear / pixels };
    }

    public static void Crop(string from, string to, int width, int height)
    {
        using (Bitmap picture = new Bitmap(from))
        {
            if (picture.Width < width || picture.Height < height)
                throw new Exception(from + " is only " + picture.Width + " x " + picture.Height);
            using (Bitmap part = picture.Clone(new Rectangle(0, 0, width, height), PixelFormat.Format32bppArgb))
                part.Save(to, ImageFormat.Png);
        }
    }

    // One row for each name and one block for each wallpaper colour. A block holds one picture for each kind.
    public static void Sheet(string file, string[] names, string[][] kinds, string[] walls, int width, int height, int columns)
    {
        const int label = 18;
        int block = kinds.Length * width, rows = (names.Length + columns - 1) / columns;
        using (Bitmap sheet = new Bitmap(columns * walls.Length * block, rows * (height + label)))
        using (Graphics g = Graphics.FromImage(sheet))
        using (Font font = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < names.Length; i++)
            {
                int left = i % columns * walls.Length * block, top = i / columns * (height + label);
                g.DrawString(names[i], font, Brushes.Black, left + 4, top + 1);
                for (int w = 0; w < walls.Length; w++)
                {
                    int x = left + w * block;
                    using (Brush wall = new SolidBrush(ColorTranslator.FromHtml(walls[w])))
                        g.FillRectangle(wall, x, top + label, block, height);
                    for (int k = 0; k < kinds.Length; k++)
                        using (Bitmap picture = new Bitmap(kinds[k][i]))
                            g.DrawImage(picture, new Rectangle(x + k * width, top + label, width, height),
                                new Rectangle(0, 0, width, height), GraphicsUnit.Pixel);
                }
            }
            sheet.Save(file, ImageFormat.Png);
        }
    }
}
'@

# Shows one picture of the design's own scene, with every moving thing in its still pose.
$script = @'
<script>
const q=new URLSearchParams(location.hash.slice(1)),n=k=>+q.get(k);
const flt=getComputedStyle(document.querySelector('.stage svg')).filter;
document.documentElement.style.background='transparent';
document.body.style.cssText='margin:0;background:transparent';
document.body.innerHTML=scene(n('a'),n('b'),n('h'),n('d'),n('night')>0);
const s=document.querySelector('svg');
s.style.cssText='display:block;position:absolute;left:'+8*n('s')+'px;top:'+8*n('s')+'px;transform-origin:0 0;overflow:visible;transform:scale('+n('s')+');filter:'+flt;
const pose={spark:[[3,-16,.4],[1,-5,1],[2,-10,.75]],smoke:[[1.5,-8,.65],[3,-17,.45],[4.5,-26,.25]],zz:[[1,-2,1],[4,-10,.8],[8,-19,.5]],drip:[[0,0,1],[0,2,1]]},c={};
s.querySelectorAll('*').forEach(e=>{const k=getComputedStyle(e).animationName;if(k==='none')return;e.style.animation='none';const p=pose[k];if(p){const i=c[k]=(c[k]||0);c[k]++;e.style.opacity=p[i][2];e.style.transform='translate('+p[i][0]+'px,'+p[i][1]+'px)'}});
</script>
'@
$html = [IO.File]::ReadAllText((Join-Path $root 'docs\campfire.html'))
$end = $html.LastIndexOf('</body>')
if ($end -lt 0) { Write-Host 'docs\campfire.html has no </body>'; exit 1 }
$design = Join-Path $folder 'design.html'
[IO.File]::WriteAllText($design, $html.Insert($end, $script), (New-Object Text.UTF8Encoding $false))
$address = ([Uri]$design).AbsoluteUri

$userData = Join-Path $folder ('edge-' + [Guid]::NewGuid().ToString('N'))
$raw = Join-Path $folder 'edge-raw.png'

function Save-Design([string]$url, [string]$file, [int]$width, [int]$height) {
    if (Test-Path $raw) { Remove-Item $raw }
    # The dead proxy keeps Edge off the internet.
    $options = @('--headless=new', '--disable-gpu', '--no-first-run', '--disable-background-networking',
        '--disable-component-update', '--disable-sync', '--disable-extensions', '--proxy-server=127.0.0.1:9',
        "--user-data-dir=`"$userData`"", '--force-device-scale-factor=1', '--hide-scrollbars',
        '--default-background-color=00000000', '--window-size=600,500', "--screenshot=`"$raw`"", "`"$url`"")
    $start = New-Object Diagnostics.ProcessStartInfo $edge, ($options -join ' ')
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardError = $true          # it logs harmless update errors
    $process = $null
    try {
        $process = [Diagnostics.Process]::Start($start)
        $log = $process.StandardError.ReadToEndAsync()
        # Short waits, so that Ctrl+C works.
        for ($i = 0; -not $process.WaitForExit(100); $i++) { if ($i -ge 300) { throw "Edge took too long for $file" } }
    }
    finally { if ($process -and -not $process.HasExited) { $process.Kill() } }
    $wait = [Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path $raw) -and $wait.ElapsedMilliseconds -lt 5000) { Start-Sleep -Milliseconds 100 }
    if (-not (Test-Path $raw)) { throw "Edge drew no picture for $file" }
    [CampfirePictures]::Crop($raw, $file, $width, $height)
}

$walls = '#f3f1dc', '#5f8790', '#0d1216'
$tooDifferent = @()
try {
    foreach ($scale in $scales) {
        $size = [double]::Parse($scale[0], $dot)
        $width = [int][Math]::Ceiling(176 * $size)
        $height = [int][Math]::Ceiling(136 * $size)
        $names = @(); $theirs = @(); $ours = @()
        foreach ($p in $pictures) {
            $label = "$($p[0])-$($scale[0])"
            $their = Join-Path $folder "design-$label.png"
            $our = Join-Path $folder "ours-$label.png"
            Save-Design "$address#a=$($p[1])&b=$($p[2])&h=$($p[3])&d=$($p[4])&night=$($p[5])&s=$($scale[0])" $their $width $height
            $result = [CampfirePictures]::Compare($their, $our, $width, $height)
            $line = [string]::Format($dot, '{0,-17} average {1:0.00} (at most {2:0.0}), clearly different {3:0.00}% (at most {4:0.0}%)',
                $label, $result[0], $scale[1], $result[1], $scale[2])
            if ($result[0] -gt $scale[1] -or $result[1] -gt $scale[2]) { $tooDifferent += $label; $line += '  TOO DIFFERENT' }
            Write-Host $line
            $names += "$($p[0]): design left, ours right"; $theirs += $their; $ours += $our
        }
        $sheet = Join-Path $folder "pair-$($scale[0]).png"
        [CampfirePictures]::Sheet($sheet, $names, [string[][]]@($theirs, $ours), $walls, $width, $height, 1)
        Write-Host "Sheet: $sheet"
    }

    $extras = @(Get-ChildItem $folder -Filter 'extra-*.png' | Sort-Object Name)
    if ($extras.Count -gt 0) {
        $sheet = Join-Path $folder 'extras.png'
        $files = [string[]]@($extras | ForEach-Object { $_.FullName })
        $names = [string[]]@($extras | ForEach-Object { $_.BaseName })
        [CampfirePictures]::Sheet($sheet, $names, [string[][]]@(, $files), $walls, 352, 272, 1)
        Write-Host "Sheet: $sheet"
    }
}
finally {
    # Only the Edge started here has this profile's name in its command line.
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Contains($userData) } |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    if (Test-Path $raw) { Remove-Item $raw }
    # Edge may hold its files for a moment after it closes.
    for ($try = 0; (Test-Path $userData) -and $try -lt 20; $try++) {
        try { Remove-Item $userData -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 250 }
    }
    if (Test-Path $userData) { Write-Host "Could not delete $userData. Delete it by hand." }
}

if ($tooDifferent.Count -gt 0) { Write-Host "TOO DIFFERENT: $($tooDifferent -join ', ')"; exit 1 }
Write-Host 'All pictures are close to the design.'
exit 0
