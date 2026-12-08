param([switch]$Verify)
$GameMode = -not $Verify
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {
    throw 'Run this script in Windows PowerShell with -STA.'
}
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework,System.Drawing
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not [IO.File]::Exists($compiler)) { throw 'The Windows .NET Framework compiler was not found.' }

$references = @(
    '/reference:System.dll'
    '/reference:System.Drawing.dll'
    '/reference:System.Windows.Forms.dll'
    '/reference:System.Xaml.dll'
    '/reference:System.Xml.dll'
    '/reference:System.Web.Extensions.dll'
    "/reference:$framework\WPF\WindowsBase.dll"
    "/reference:$framework\WPF\PresentationCore.dll"
    "/reference:$framework\WPF\PresentationFramework.dll"
)
$executable = 'AnaDesktopPet.exe'
$manifest = if ($GameMode) { 'game.manifest' } else { 'app.manifest' }

$variant = @()
if ($GameMode) { $variant = @("/define:GAME_MODE") }
& $compiler @variant /nologo /target:winexe /optimize+ /codepage:65001 /warn:4 "/out:$executable" /win32icon:Ana.ico "/win32manifest:$manifest" /resource:Translations.txt,Translations.txt /resource:UpdateRepository.txt,UpdateRepository.txt /resource:DefaultSettings.xml,DefaultSettings.xml /resource:AnaNeutral.png,AnaNeutral.png /resource:AnaActions.png,AnaActions.png /resource:AnaThrow.png,AnaThrow.png /resource:AnaNano.png,AnaNano.png /resource:AnaTypingBase.png,AnaTypingBase.png /resource:AnaTypingHands.png,AnaTypingHands.png /resource:Genji.png,Genji.png /resource:Doomfist.png,Doomfist.png @references AnaDesktopPet.cs AnaActor.cs HexagonFrame.cs AnimeSprites.cs AnaTypingFrames.cs FullscreenCompatibility.cs BackgroundKeyboard.cs GameKeyboardDevice.cs InterfaceServices.cs SettingsWindow.cs SpriteChecks.cs
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }


if ($Verify) {
    $check = Join-Path $PSScriptRoot ('test-' + [guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($check) | Out-Null
    $process = Start-Process -FilePath (Join-Path $PSScriptRoot 'AnaDesktopPet.exe') -ArgumentList ('--smoke-test "' + $check + '"') -WindowStyle Hidden -PassThru
    try {
        if (-not $process.WaitForExit(20000)) {
            $process.Kill()
            throw 'The Windows smoke test did not finish within 20 seconds.'
        }
        $errorFile = Join-Path $check 'error.txt'
        if (Test-Path -LiteralPath $errorFile) { throw [IO.File]::ReadAllText($errorFile) }
        $resultFile = Join-Path $check 'passed.txt'
        if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $resultFile)) {
            throw "The Windows smoke test did not report success ($($process.ExitCode))."
        }
        Get-Content -LiteralPath $resultFile
        Write-Output $check
    } finally { $process.Dispose() }
}

