# Draft voice-over with the voices built into Windows. No install, no account, works offline.
# Writes ..\audio\beat-01.wav, beat-02.wav ... one per line of beats.json.
#
#   powershell -ExecutionPolicy Bypass -File make-audio-windows.ps1            # default voice
#   powershell -ExecutionPolicy Bypass -File make-audio-windows.ps1 -List      # show installed voices
#   powershell -ExecutionPolicy Bypass -File make-audio-windows.ps1 -Voice "Microsoft Zira Desktop"
#
# These voices are clear but flat. Use them to check timing and wording; for the final cut, record
# your own voice or use a neural text-to-speech service and save the same file names.
param([string]$Voice = "", [int]$Rate = -1, [switch]$List)
Add-Type -AssemblyName System.Speech
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
if ($List) { $s.GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }; return }
if ($Voice) { $s.SelectVoice($Voice) }
$s.Rate = $Rate            # -10 .. 10; -1 is a touch slower than default, close to 130 words a minute
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out  = Join-Path (Split-Path -Parent $here) 'audio'
New-Item -ItemType Directory -Force $out | Out-Null
$beats = (Get-Content (Join-Path $here 'beats.json') -Raw -Encoding UTF8 | ConvertFrom-Json).beats
$i = 0
foreach ($b in $beats) {
  $i++
  $file = Join-Path $out ('beat-{0:D2}.wav' -f $i)
  $s.SetOutputToWaveFile($file)
  $s.Speak($b.narration)
  $s.SetOutputToNull()
  Write-Host ('beat-{0:D2}  {1}' -f $i, $b.id)
}
Write-Host "Done. Now run:  python build\build.py --captions   (or ask Claude to rebuild)"
