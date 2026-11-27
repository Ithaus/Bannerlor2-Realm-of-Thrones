param([string]$Flag,[string]$Out,[string]$Extra='',[string]$DllDir='C:\Users\GAME\bannerlord-autotest\test\m299r1')
Set-Content -Encoding ascii "$env:USERPROFILE\Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-raport618.flag" $Flag
$a = @{ DllDir = $DllDir; CsAt = 'C:\Users\GAME\bannerlord-autotest\cs\CrashScribe-at-n617e.dll'; Tree = 'C:\Users\GAME\AppData\Local\Temp\claude\5d18f27799668334\f35eb1e5-5522-43ca-a1d6-fa530b58d8b8\scratchpad\b299-razem'; Out = $Out; LoadSave = 'autotest-przekierowany-IronmanvjLD7j1TD6g1'; SwitchWaitSec = 1500 }
if ($Extra -eq 'misja') { $a.Days = 1; $a.Battles = 3; $a.BattleSec = 150; $a.LordBattles = 1 } else { $a.Days = 40 }
& C:\Users\GAME\bannerlord-autotest\test\bieg-bitwa-335.ps1 @a
