# ボットの回を再生して見せ場を録画する (itch.io のページの動く画像用)。
# ゲームの窓を左上へ動かしていちばん手前に固定し、ffmpeg の ddagrab でその範囲だけを録る。録画の間は画面に窓が出る。
#
#   $r = (dotnet run -c Release --project bot -- --replay strong 1000 | Select-String TTH_REPLAY).ToString().Split("=")[1]
#   pwsh scripts/record-highlight.ps1 -Replay $r -Skip 1900 -Out out/combo.mp4 -Seconds 10
#   ffmpeg -ss 0.3 -t 7.2 -i out/combo.mp4 -vf "fps=15,scale=300:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=128:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle" docs/itch/combo.gif
param([string]$Replay, [int]$Skip, [string]$Out, [double]$Seconds)
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    public delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    public static IntPtr Find(uint pid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, p) => {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (wp != pid || !IsWindowVisible(h)) return true;
            var sb = new StringBuilder(256); GetClassName(h, sb, 256);
            if (sb.ToString().StartsWith("SDL")) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
'@
[Win]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "$root\.kit\lub\bin\lub.exe"
$psi.Arguments = "Game.csproj"
$psi.WorkingDirectory = "$root\game"
$psi.UseShellExecute = $false
$psi.CreateNoWindow = $true
$psi.Environment["TTH_REPLAY"] = $Replay
$psi.Environment["TTH_SKIP"] = "$Skip"
$psi.Environment["TTH_SIZE"] = "540x960"
$p = [System.Diagnostics.Process]::Start($psi)
$h = [IntPtr]::Zero
$deadline = (Get-Date).AddSeconds(30)
while ($h -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 30; $h = [Win]::Find([uint32]$p.Id) }
if ($h -eq [IntPtr]::Zero) { Stop-Process -Id $p.Id -Force; throw "no game window" }
# 左上へ動かし、録画の間はいちばん手前に固定する
[Win]::SetWindowPos($h, [IntPtr](-1), 60, 60, 0, 0, 0x0001) | Out-Null
[Win]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 200
$r = New-Object Win+RECT
[Win]::GetClientRect($h, [ref]$r) | Out-Null
$pt = New-Object Win+POINT
[Win]::ClientToScreen($h, [ref]$pt) | Out-Null
$w = $r.R - $r.L; $w = $w - ($w % 2)
$hh = $r.B - $r.T; $hh = $hh - ($hh % 2)
Write-Host "client $($pt.X),$($pt.Y) ${w}x${hh}"
& ffmpeg -loglevel error -y -f lavfi -i "ddagrab=output_idx=0:framerate=30:offset_x=$($pt.X):offset_y=$($pt.Y):video_size=${w}x${hh}" -vf "hwdownload,format=bgra" -t $Seconds -c:v libx264 -crf 10 -pix_fmt yuv420p $Out
Stop-Process -Id $p.Id -Force
Write-Host "wrote $Out"
