$configRoot = "C:\Users\kano\AppData\Roaming\SlayTheSpire2\mod_configs\AutoBattler"
$legacyTracePath = Join-Path $configRoot "AstraDecisionTrace.jsonl"
$latestTracePointerPath = Join-Path $configRoot "AstraLatestTracePath.txt"
$traceDirectory = Join-Path $configRoot "traces"

function Resolve-TracePath {
    if (Test-Path $latestTracePointerPath) {
        $pointedPath = (Get-Content $latestTracePointerPath -ErrorAction SilentlyContinue | Select-Object -First 1).Trim()
        if (-not [string]::IsNullOrWhiteSpace($pointedPath) -and (Test-Path $pointedPath)) {
            return $pointedPath
        }
    }

    if (Test-Path $traceDirectory) {
        $latestTrace = Get-ChildItem $traceDirectory -Filter *.jsonl |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1

        if ($null -ne $latestTrace) {
            return $latestTrace.FullName
        }
    }

    return $legacyTracePath
}

function Get-AverageValue {
    param(
        [System.Collections.IEnumerable]$Items,
        [scriptblock]$Selector
    )

    $values = @()
    foreach ($item in $Items) {
        try {
            $values += [double](& $Selector $item)
        }
        catch {
        }
    }

    if ($values.Count -eq 0) {
        return 0.0
    }

    return (($values | Measure-Object -Average).Average)
}

$tracePath = Resolve-TracePath

if (-not (Test-Path $tracePath)) {
    Write-Error "Trace file not found: $tracePath"
    exit 1
}

$entries = Get-Content $tracePath |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    ForEach-Object { $_ | ConvertFrom-Json }

if (-not $entries) {
    Write-Output "No entries found in trace file."
    exit 0
}

$summary = $entries | Group-Object { if ($null -ne $_.ActionType -and -not [string]::IsNullOrWhiteSpace([string]$_.ActionType)) { [string]$_.ActionType } else { "card" } } | ForEach-Object {
    $group = $_.Group
    [PSCustomObject]@{
        ActionType = $_.Name
        Count = $group.Count
        SuccessRate = [math]::Round((($group | Where-Object Succeeded).Count / [double]$group.Count) * 100, 1)
        AvgThreatDelta = [math]::Round((Get-AverageValue -Items $group -Selector { param($entry) ([double]$entry.Before.IncomingThreat) - ([double]$entry.After.IncomingThreat) }), 2)
        AvgHpDelta = [math]::Round((Get-AverageValue -Items $group -Selector { param($entry) ([double]$entry.After.PlayerHp) - ([double]$entry.Before.PlayerHp) }), 2)
        AvgBlockDelta = [math]::Round((Get-AverageValue -Items $group -Selector { param($entry) ([double]$entry.After.PlayerBlock) - ([double]$entry.Before.PlayerBlock) }), 2)
    }
}

$topChoices = $entries |
    Group-Object { if ($null -ne $_.ChosenName -and -not [string]::IsNullOrWhiteSpace([string]$_.ChosenName)) { [string]$_.ChosenName } elseif ($null -ne $_.ChosenCard -and -not [string]::IsNullOrWhiteSpace([string]$_.ChosenCard)) { [string]$_.ChosenCard } else { "Unknown" } } |
    Sort-Object Count -Descending |
    Select-Object -First 15 Name, Count

Write-Output ("Trace file: {0}" -f $tracePath)
Write-Output "=== Astra Trace Summary ==="
$summary | Format-Table -AutoSize
Write-Output ""
Write-Output "=== Top Chosen Actions ==="
$topChoices | Format-Table -AutoSize
