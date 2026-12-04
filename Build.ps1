param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
$outFolder = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $outFolder | Out-Null
$executable = Join-Path $outFolder 'NaiwaDesktop.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows x64 with .NET Framework 4.8 is required.' }
    $refs = '/r:System.Drawing.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll'
    $wpf = Join-Path (Split-Path $compiler) 'WPF'
    $ui = 'WindowsBase.dll','UIAutomationClient.dll','UIAutomationTypes.dll' | ForEach-Object { '/r:'+(Join-Path $wpf $_) }
    & $compiler /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu '/win32manifest:Pet.manifest' "/out:$executable" @refs @ui /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:Accessibility.dll Naiwa.cs DesktopIcons.cs FeedPointing.cs FeedAudio.cs FeedHistory.cs FeedInbox.cs FeedIdentity.cs ShellFeedVerb.cs ReviewFeedWindow.cs DemoTarget.cs FileSnack.cs PreviewArt.cs BallPlay.cs FileSearch.cs FilePreview.cs WorkFolder.cs ParcelPose.cs IdleRoutine.cs PetReaction.cs ActionFeedback.cs DanceScore.cs BasketballDance.cs RigPose.cs DeskNotes.cs RecycleGuard.cs AssemblyInfo.cs
    if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)." }
}
finally { Pop-Location }

