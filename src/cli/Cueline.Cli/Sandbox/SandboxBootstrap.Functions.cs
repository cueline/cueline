namespace Cueline.Cli.Sandbox;

internal static partial class SandboxBootstrap
{
    /// <summary>
    /// The functions every script carries.
    /// <para>
    /// Written to fail soft where a failure would cost the recording: a line that cannot be added to
    /// the log (the host is reading it this very moment) is retried and then dropped, and the screen
    /// that cannot be measured is left out of the result — never the result itself, or the host would
    /// wait out its whole timeout for a file that never comes.
    /// </para>
    /// </summary>
    private static readonly string Functions = $$"""
        function Say([string]$line) {
            for ($attempt = 0; $attempt -lt 5; $attempt++) {
                try {
                    [IO.File]::AppendAllText($log, "$line`r`n", (New-Object Text.UTF8Encoding $false))
                    return
                }
                catch { Start-Sleep -Milliseconds 100 }
            }
        }

        function Screen-Size {
            try {
                if (-not ('Cueline.Dpi' -as [type])) {
                    Add-Type -AssemblyName System.Windows.Forms
                    Add-Type -Namespace Cueline -Name Dpi -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();'
                    [Cueline.Dpi]::SetProcessDPIAware() | Out-Null
                }
                $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
                return [ordered]@{ width = $area.Width; height = $area.Height }
            }
            catch { return $null }
        }

        function Finish([int]$code, [string]$message) {
            try {
                $json = [ordered]@{ exitCode = $code; message = $message; screen = (Screen-Size); plays = $plays } | ConvertTo-Json -Depth 5
                [IO.File]::WriteAllText("$result.tmp", $json, (New-Object Text.UTF8Encoding $false))
                Move-Item -LiteralPath "$result.tmp" -Destination $result -Force
            }
            catch {
                # The last resort: a result the host can read, without anything that could fail again.
                [IO.File]::WriteAllText($result, "{ ""exitCode"": $code }")
            }
        }

        function Install([string]$path, [string]$arguments) {
            Say "installing $(Split-Path -Leaf $path)"
            $extension = [IO.Path]::GetExtension($path).ToLowerInvariant()
            if ($extension -eq '.msi') {
                $process = Start-Process msiexec.exe -ArgumentList "/i `"$path`" $arguments" -PassThru
            } elseif ($extension -eq '.reg') {
                $process = Start-Process reg.exe -ArgumentList "import `"$path`"" -PassThru -WindowStyle Hidden
            } elseif ($extension -eq '.ps1') {
                $process = Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$path`" $arguments" -PassThru
            } elseif ($arguments) {
                $process = Start-Process $path -ArgumentList $arguments -PassThru
            } else {
                $process = Start-Process $path -PassThru
            }
            # The installer itself, not -Wait: that waits for every process it leaves behind, and an
            # installer that starts its application at the end would never be done.
            $process.WaitForExit()
            # 3010 and 1641: installed, and asking for a restart nobody needs before the story plays.
            if ($process.ExitCode -ne 0 -and $process.ExitCode -ne 3010 -and $process.ExitCode -ne 1641) {
                throw "The installer $(Split-Path -Leaf $path) finished with exit code $($process.ExitCode)."
            }
        }

        function Test-Administrator {
            $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
            return (New-Object Security.Principal.WindowsPrincipal $identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        }

        function Say-Account {
            $name = [Security.Principal.WindowsIdentity]::GetCurrent().Name
            if (Test-Administrator) { Say "running as $name, as administrator" }
            else { Say "running as $name, not as administrator" }
        }

        function Require-Administrator([string]$what) {
            if (-not (Test-Administrator)) {
                throw "The bootstrap does not run as administrator in this Sandbox, and $what needs one."
            }
        }

        function Set-MachineVariable([string]$name, [string]$value, [switch]$Soft) {
            [Environment]::SetEnvironmentVariable($name, $value, 'Process')
            try { [Environment]::SetEnvironmentVariable($name, $value, 'Machine') }
            catch {
                if (-not $Soft) { throw }
                Say "warning: $name is set for this run only, not for the whole machine: $_"
            }
        }

        function Add-MachinePath([string]$folder) {
            try {
                $path = [Environment]::GetEnvironmentVariable('Path', 'Machine')
                if (($path -split ';') -notcontains $folder) {
                    [Environment]::SetEnvironmentVariable('Path', "$folder;$path", 'Machine')
                }
            }
            catch { Say "warning: $folder is on the PATH of this run only, not of the whole machine: $_" }
        }

        function Use-Gdi {
            if (-not ('Cueline.Gdi' -as [type])) {
                Add-Type -Namespace Cueline -Name Gdi -MemberDefinition '[DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern int AddFontResource(string file); [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);'
            }
        }

        function Install-Font([string]$path, [string]$name) {
            # Names such as Inter[opsz,wght].ttf: .NET's own calls, never a PowerShell path that reads [ ] as a pattern.
            $file = [IO.Path]::GetFileName($path)
            try {
                if (Test-Administrator) {
                    # For every user. The Sandbox's Windows is this machine's build, so its own fonts are there already.
                    $folder = Join-Path $env:windir 'Fonts'
                    $key = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts'
                    $value = $file
                } else {
                    if (-not $script:saidPerUser) {
                        Say 'warning: not an administrator, so the fonts are installed for the Sandbox user only'
                        $script:saidPerUser = $true
                    }
                    $folder = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts'
                    $key = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Fonts'
                    [IO.Directory]::CreateDirectory($folder) | Out-Null
                    if (-not (Test-Path -LiteralPath $key)) { New-Item -Path $key -Force | Out-Null }
                    $value = $null
                }
                $target = [IO.Path]::Combine($folder, $file)
                if ([IO.File]::Exists($target)) {
                    Say "the font $file is already there"
                    return
                }
                Say "installing the font $file"
                [IO.File]::Copy($path, $target, $false)
                if ($null -eq $value) { $value = $target }
                New-ItemProperty -LiteralPath $key -Name $name -Value $value -PropertyType String -Force | Out-Null
                Use-Gdi
                # Registered, the font is there for the next sign-in; added, it is there for this one.
                if ([Cueline.Gdi]::AddFontResource($target) -eq 0) { Say "warning: Windows did not load the font $file into this session" }
            }
            catch { Say "warning: the font $file could not be installed: $_" }
        }

        function Announce-Fonts {
            # WM_FONTCHANGE to every window: programs already running read the fonts again.
            try {
                Use-Gdi
                $answer = [IntPtr]::Zero
                [Cueline.Gdi]::SendMessageTimeout([IntPtr]0xffff, 0x001D, [IntPtr]::Zero, [IntPtr]::Zero, 2, 1000, [ref]$answer) | Out-Null
            }
            catch { Say "warning: running programs were not told about the new fonts: $_" }
        }

        function Wait-Screen([int]$width, [int]$height) {
            $until = (Get-Date).AddMinutes(2)
            $said = $false
            while ($true) {
                $size = Screen-Size
                if ($null -eq $size) { throw 'The size of the Sandbox desktop could not be measured.' }
                if ($size.width -ge $width -and $size.height -ge $height) { return }
                if (-not $said) {
                    Say "the Sandbox desktop leaves $($size.width)x$($size.height) free, and the recording needs $($width)x$($height): maximise the Windows Sandbox window"
                    $said = $true
                }
                if ((Get-Date) -gt $until) {
                    throw "The Sandbox desktop leaves $($size.width)x$($size.height) free, and the recording needs $($width)x$($height). Maximise the Windows Sandbox window on a display big enough, or set a smaller capture in cueline.json."
                }
                Start-Sleep -Seconds 2
            }
        }

        function Play([string]$variable, [string]$language, [object[]]$commands) {
            foreach ($name in '{{Cueline.Recording.VariableName}}', '{{Cueline.Recording.MeasureVariableName}}', '{{Cueline.Recording.FramesVariableName}}', '{{Cueline.Recording.LanguageVariableName}}') {
                Remove-Item "Env:$name" -ErrorAction SilentlyContinue
            }
            Set-Item "Env:$variable" '1'
            if ($language) { Set-Item 'Env:{{Cueline.Recording.LanguageVariableName}}' $language }
            $code = -1
            for ($i = 0; $i -lt $commands.Count; $i++) {
                $command = $commands[$i]
                $held = New-Object System.Collections.Generic.List[string]
                Push-Location -LiteralPath $command.Directory
                $ErrorActionPreference = 'Continue'
                try {
                    $global:LASTEXITCODE = $null
                    & dotnet @($command.Arguments) 2>&1 | ForEach-Object { if ($command.Buffered) { $held.Add("$_") } else { Say "$_" } }
                    # No exit code at all: dotnet never ran.
                    $code = if ($null -eq $LASTEXITCODE) { -1 } else { $LASTEXITCODE }
                }
                finally {
                    $ErrorActionPreference = 'Stop'
                    Pop-Location
                }
                # A refusal ran nothing and printed only the help of a command line nobody asked for.
                if ($code -ne {{Refused}}) { foreach ($line in $held) { Say $line } }
                # A refused command line ran no test, so the next way of asking is safe to try.
                if ($code -ne {{Refused}} -or $i -eq $commands.Count - 1) { break }
            }
            return $code
        }
        """;

    /// <summary>
    /// The functions a queue's script carries besides <see cref="Functions"/>: playing the stories in
    /// turn, each one's result written whole, and the script run between two of them.
    /// <para>
    /// Nothing a story does can end the queue: a play that fails, or throws, is that story's result,
    /// and the next one plays — unless <c>--stop-on-error</c> asked otherwise, or this machine wrote
    /// the <c>stop</c> file, in which case every story left is written as skipped, with why.
    /// </para>
    /// </summary>
    private const string QueueFunctions = """
        function Story-Result([string]$slug, [int]$code, [string]$message, [bool]$skipped) {
            $path = Join-Path $stories "$slug.json"
            $json = [ordered]@{ slug = $slug; exitCode = $code; message = $message; skipped = $skipped } | ConvertTo-Json
            [IO.File]::WriteAllText("$path.tmp", $json, (New-Object Text.UTF8Encoding $false))
            Move-Item -LiteralPath "$path.tmp" -Destination $path -Force
        }

        function Between-Stories {
            if (-not $between) { return }
            Say 'between films: between-stories.ps1'
            try {
                $process = Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$between`"" -PassThru -WindowStyle Hidden
                $process.WaitForExit()
                if ($process.ExitCode -ne 0) { Say "warning: between-stories.ps1 finished with exit code $($process.ExitCode)" }
            }
            catch { Say "warning: between-stories.ps1 could not be run: $_" }
        }

        function Play-Queue([object[]]$queue) {
            [IO.Directory]::CreateDirectory($stories) | Out-Null
            $recorded = 0
            $halt = $null
            for ($n = 0; $n -lt $queue.Count; $n++) {
                $story = $queue[$n]
                if ($null -eq $halt -and [IO.File]::Exists($stop)) { $halt = 'not played: the STOP file asked the queue to stop' }
                if ($null -ne $halt) {
                    Story-Result $story.Slug -1 $halt $true
                    continue
                }
                if ($n -gt 0) { Between-Stories }
                [IO.File]::WriteAllText((Join-Path $stories "$($story.Slug).started"), '')
                Say "film $($n + 1) of $($queue.Count): $($story.Slug)"
                $code = 0
                $message = 'recorded'
                try {
                    foreach ($play in $story.Plays) {
                        if ($play.Language) { Say "$($play.Verb)  [$($play.Language)]" } else { Say $play.Verb }
                        $code = Play $play.Variable $play.Language $play.Commands
                        if ($code -ne 0) {
                            $message = "the $($play.Verb) run finished with exit code $code."
                            break
                        }
                    }
                }
                catch {
                    Say "failed: $_"
                    $code = 1
                    $message = "$_"
                }
                Story-Result $story.Slug $code $message $false
                if ($code -eq 0) { $recorded++ }
                elseif ($stopOnError) { $halt = 'not played: an earlier film failed (--stop-on-error)' }
            }
            return $recorded
        }
        """;
}
