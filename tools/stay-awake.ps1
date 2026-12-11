# Keeps Windows awake (no sleep, no Modern Standby) while a long Unity test or bot run is going.
# Changes no power setting: it holds SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED) on its own
# thread, which Windows drops by itself when this script exits. The display flag keeps the screen on: on a Modern Standby laptop the
# idle display-off puts the machine in standby whatever ES_SYSTEM_REQUIRED says (Prompt 17: "Reason: Idle Timeout" with only the
# system flag held, the bot run stopped for 8 hours). Closing the lid still sleeps it.
#   powershell -File tools/stay-awake.ps1 -ProcessId <pid>   # until that process exits
#   powershell -File tools/stay-awake.ps1 -Minutes 60        # for N minutes
param([int]$ProcessId = 0, [int]$Minutes = 0)

if ($ProcessId -le 0 -and $Minutes -le 0) { Write-Error 'Give -ProcessId <pid> or -Minutes <n>.'; exit 1 }

Add-Type -Namespace PowerCutCrew -Name Power -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll")]
public static extern uint SetThreadExecutionState(uint esFlags);
'@
$ES_CONTINUOUS = [uint32]'0x80000000'
$ES_SYSTEM_REQUIRED = [uint32]'0x00000001'
$ES_DISPLAY_REQUIRED = [uint32]'0x00000002'
[void][PowerCutCrew.Power]::SetThreadExecutionState($ES_CONTINUOUS -bor $ES_SYSTEM_REQUIRED -bor $ES_DISPLAY_REQUIRED)

$until = if ($Minutes -gt 0) { (Get-Date).AddMinutes($Minutes) } else { [DateTime]::MaxValue }
while ((Get-Date) -lt $until) {
    if ($ProcessId -gt 0 -and -not (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Seconds 5
}
[void][PowerCutCrew.Power]::SetThreadExecutionState($ES_CONTINUOUS)
