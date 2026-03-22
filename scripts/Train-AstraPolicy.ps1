param(
    [string]$TracePath = "",
    [string]$BasePolicyPath = "C:\Users\kano\Documents\auto-battler\AstraPolicy.json",
    [string]$OutputDirectory = ("C:\Users\kano\Documents\auto-battler\training-runs\" + (Get-Date -Format "yyyyMMdd-HHmmss")),
    [int]$Iterations = 40,
    [int]$CandidatesPerIteration = 24,
    [int]$RandomSeed = 1337,
    [switch]$PromoteBest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$configRoot = "C:\Users\kano\AppData\Roaming\SlayTheSpire2\mod_configs\AutoBattler"
$legacyTracePath = Join-Path $configRoot "AstraDecisionTrace.jsonl"
$latestTracePointerPath = Join-Path $configRoot "AstraLatestTracePath.txt"
$traceDirectory = Join-Path $configRoot "traces"

function Clamp-Int {
    param(
        [int]$Value,
        [int]$Min,
        [int]$Max
    )

    if ($Value -lt $Min) { return $Min }
    if ($Value -gt $Max) { return $Max }
    return $Value
}

function Resolve-TracePath {
    param([string]$RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        return $RequestedPath
    }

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

function Copy-PolicyObject {
    param([pscustomobject]$Policy)
    return ($Policy | ConvertTo-Json -Depth 8 | ConvertFrom-Json)
}

function Get-OptionalPropertyValue {
    param(
        $Object,
        [string]$Name,
        $Default = $null
    )

    if ($null -eq $Object) {
        return $Default
    }

    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) {
        return $Default
    }

    return $property.Value
}

function Get-CandidateName {
    param($Candidate)

    $cardName = Get-OptionalPropertyValue -Object $Candidate -Name "CardName"
    if ($null -ne $cardName -and -not [string]::IsNullOrWhiteSpace([string]$cardName)) {
        return [string]$cardName
    }

    $potionName = Get-OptionalPropertyValue -Object $Candidate -Name "PotionName"
    if ($null -ne $potionName -and -not [string]::IsNullOrWhiteSpace([string]$potionName)) {
        return [string]$potionName
    }

    return "Unknown"
}

function Get-CategoryBaseScore {
    param(
        [pscustomobject]$Policy,
        [string]$ActionType,
        [string]$Category
    )

    if ($ActionType -eq "potion") {
        return [int]$Policy.PotionBaseUtilityScore
    }

    switch ($Category) {
        "power"   { return [int]$Policy.BasePowerScore }
        "debuff"  { return [int]$Policy.BaseDebuffScore }
        "block"   { return [int]$Policy.BaseBlockScore }
        "attack"  { return [int]$Policy.BaseAttackScore }
        "skill"   { return [int]$Policy.BaseSkillScore }
        default   { return [int]$Policy.BaseUtilityScore }
    }
}

function Get-CandidatePredictedScore {
    param(
        [pscustomobject]$Policy,
        [string]$ActionType,
        $Candidate
    )

    $category = [string](Get-OptionalPropertyValue -Object $Candidate -Name "Category" -Default "utility")
    $score = [double](Get-CategoryBaseScore -Policy $Policy -ActionType $ActionType -Category $category)

    $estimatedDamage = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedDamage" -Default 0)
    $estimatedBlock = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedBlock" -Default 0)
    $estimatedWeak = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedWeak" -Default 0)
    $estimatedVulnerable = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedVulnerable" -Default 0)
    $estimatedPoison = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedPoison" -Default 0)
    $estimatedDraw = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EstimatedDraw" -Default 0)
    $immediateMitigation = [int](Get-OptionalPropertyValue -Object $Candidate -Name "ImmediateMitigation" -Default 0)
    $energyCost = [int](Get-OptionalPropertyValue -Object $Candidate -Name "EnergyCost" -Default 0)

    $score += [Math]::Min($estimatedDamage * [int]$Policy.DamageScorePerPoint, [int]$Policy.DamageScoreCap)

    if ($ActionType -eq "potion") {
        $score += [Math]::Min($immediateMitigation * [int]$Policy.PotionMitigationPerPoint, [int]$Policy.PotionMitigationCap)
        $score += [Math]::Min($estimatedBlock * [int]$Policy.PotionBlockPerPoint, [int]$Policy.PotionBlockCap)
        $score += [Math]::Min($estimatedDraw * [int]$Policy.PotionDrawPerCard, [int]$Policy.PotionDrawCap)
    }
    else {
        $score += [Math]::Min($immediateMitigation * [int]$Policy.MitigationScorePerPoint, [int]$Policy.MitigationScoreCap)
        $score += [Math]::Min($estimatedBlock * [int]$Policy.BlockScorePerPoint, [int]$Policy.BlockScoreCap)
        $score += [Math]::Min($estimatedDraw * [int]$Policy.DrawBonusPerCard, [int]$Policy.DrawBonusCap)

        if ($estimatedWeak -gt 0) {
            $score += [int]$Policy.WeakBaseBonus + [Math]::Min([int]$Policy.WeakBonusCap, $estimatedWeak * [int]$Policy.WeakThreatMultiplier)
        }

        if ($estimatedVulnerable -gt 0) {
            $score += [int]$Policy.VulnerableBaseBonus + [Math]::Min([int]$Policy.VulnerableBonusCap, $estimatedDamage * [int]$Policy.VulnerableSynergyMultiplier)
        }

        if ($estimatedPoison -gt 0) {
            $score += [int]$Policy.PoisonBaseBonus + [Math]::Min([int]$Policy.PoisonBonusCap, $estimatedPoison * [int]$Policy.PoisonPerStackBonus)
        }

        if ($energyCost -ge 2 -and $immediateMitigation -le 0 -and $category -ne "power") {
            $score -= $energyCost * [int]$Policy.ExpensiveNoTempoPenaltyPerEnergy
        }

        if ($category -eq "power") {
            $score += [int]$Policy.PowerSetupBase
        }
    }

    return [double]$score
}

function Get-ActionReward {
    param($Entry)

    $before = Get-OptionalPropertyValue -Object $Entry -Name "Before"
    $after = Get-OptionalPropertyValue -Object $Entry -Name "After"

    if ($null -eq $before -or $null -eq $after) {
        return 0.0
    }

    $threatDelta = [int](Get-OptionalPropertyValue -Object $before -Name "IncomingThreat" -Default 0) - [int](Get-OptionalPropertyValue -Object $after -Name "IncomingThreat" -Default 0)
    $hpDelta = [int](Get-OptionalPropertyValue -Object $after -Name "PlayerHp" -Default 0) - [int](Get-OptionalPropertyValue -Object $before -Name "PlayerHp" -Default 0)
    $blockDelta = [int](Get-OptionalPropertyValue -Object $after -Name "PlayerBlock" -Default 0) - [int](Get-OptionalPropertyValue -Object $before -Name "PlayerBlock" -Default 0)
    $enemyDelta = [int](Get-OptionalPropertyValue -Object $before -Name "LivingEnemies" -Default 0) - [int](Get-OptionalPropertyValue -Object $after -Name "LivingEnemies" -Default 0)
    $handDelta = [int](Get-OptionalPropertyValue -Object $before -Name "HandSize" -Default 0) - [int](Get-OptionalPropertyValue -Object $after -Name "HandSize" -Default 0)
    $potionDelta = [int](Get-OptionalPropertyValue -Object $before -Name "FilledPotionSlots" -Default 0) - [int](Get-OptionalPropertyValue -Object $after -Name "FilledPotionSlots" -Default 0)

    $reward = 0.0
    $reward += $threatDelta * 18.0
    $reward += $hpDelta * 25.0
    $reward += $blockDelta * 4.0
    $reward += $enemyDelta * 180.0
    $reward += $handDelta * 8.0

    if (-not [bool](Get-OptionalPropertyValue -Object $Entry -Name "Succeeded" -Default $false)) {
        $reward -= 220.0
    }

    $actionType =
        if (-not [string]::IsNullOrWhiteSpace([string](Get-OptionalPropertyValue -Object $Entry -Name "ActionType" -Default $null))) {
            [string](Get-OptionalPropertyValue -Object $Entry -Name "ActionType" -Default "card")
        }
        else {
            "card"
        }

    if ($actionType -eq "potion") {
        $reward -= $potionDelta * 90.0
    }

    return [double]$reward
}

function Get-PolicyObjective {
    param(
        [pscustomobject]$Policy,
        [System.Collections.IEnumerable]$Entries
    )

    $total = 0.0
    $count = 0

    foreach ($entry in $Entries) {
        $actionType =
            if (-not [string]::IsNullOrWhiteSpace([string](Get-OptionalPropertyValue -Object $entry -Name "ActionType" -Default $null))) {
                [string](Get-OptionalPropertyValue -Object $entry -Name "ActionType" -Default "card")
            }
            else {
                "card"
            }

        $chosenName =
            if (-not [string]::IsNullOrWhiteSpace([string](Get-OptionalPropertyValue -Object $entry -Name "ChosenName" -Default $null))) {
                [string](Get-OptionalPropertyValue -Object $entry -Name "ChosenName" -Default "")
            }
            elseif (-not [string]::IsNullOrWhiteSpace([string](Get-OptionalPropertyValue -Object $entry -Name "ChosenCard" -Default $null))) {
                [string](Get-OptionalPropertyValue -Object $entry -Name "ChosenCard" -Default "")
            }
            else {
                ""
            }
        $candidates = @(Get-OptionalPropertyValue -Object $entry -Name "Candidates" -Default @())
        if ($candidates.Count -eq 0) {
            continue
        }

        $predicted = New-Object System.Collections.Generic.List[double]
        $chosenIndex = -1
        for ($i = 0; $i -lt $candidates.Count; $i++) {
            $candidate = $candidates[$i]
            $predicted.Add((Get-CandidatePredictedScore -Policy $Policy -ActionType $actionType -Candidate $candidate))
            if ($chosenIndex -lt 0 -and (Get-CandidateName -Candidate $candidate) -eq $chosenName) {
                $chosenIndex = $i
            }
        }

        if ($chosenIndex -lt 0) {
            $count++
            continue
        }

        $reward = Get-ActionReward -Entry $entry
        $chosenPredicted = $predicted[$chosenIndex]
        $baselineCandidates = @()
        for ($i = 0; $i -lt $predicted.Count; $i++) {
            if ($i -ne $chosenIndex) {
                $baselineCandidates += $predicted[$i]
            }
        }

        $baseline = if ($baselineCandidates.Count -gt 0) {
            ($baselineCandidates | Measure-Object -Average).Average
        } else {
            0.0
        }

        $topScore = ($predicted | Measure-Object -Maximum).Maximum
        $margin = $chosenPredicted - $baseline
        $total += $reward * $margin

        if ($reward -ge 0) {
            $total -= [Math]::Max(0.0, $topScore - $chosenPredicted) * 4.0
        }
        else {
            $total += [Math]::Max(0.0, $topScore - $chosenPredicted) * 2.0
        }

        $count++
    }

    return [pscustomobject]@{
        Score = [double]$total
        EvaluatedEntries = [int]$count
    }
}

function Get-TunableDefinitions {
    return @(
        @{ Name = "BasePowerScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "BaseDebuffScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "BaseBlockScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "BaseAttackScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "BaseSkillScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "BaseUtilityScore"; Step = 20; Min = 0; Max = 800 },
        @{ Name = "DamageScorePerPoint"; Step = 1; Min = 0; Max = 40 },
        @{ Name = "MitigationScorePerPoint"; Step = 1; Min = 0; Max = 40 },
        @{ Name = "BlockScorePerPoint"; Step = 1; Min = 0; Max = 30 },
        @{ Name = "WeakBaseBonus"; Step = 10; Min = 0; Max = 400 },
        @{ Name = "VulnerableBaseBonus"; Step = 10; Min = 0; Max = 300 },
        @{ Name = "PoisonBaseBonus"; Step = 10; Min = 0; Max = 300 },
        @{ Name = "DrawBonusPerCard"; Step = 5; Min = 0; Max = 120 },
        @{ Name = "ExpensiveNoTempoPenaltyPerEnergy"; Step = 5; Min = 0; Max = 120 },
        @{ Name = "LethalBonus"; Step = 20; Min = 0; Max = 600 },
        @{ Name = "PowerSetupBase"; Step = 10; Min = 0; Max = 240 },
        @{ Name = "PotionBaseUtilityScore"; Step = 10; Min = 0; Max = 300 },
        @{ Name = "PotionMitigationPerPoint"; Step = 1; Min = 0; Max = 40 },
        @{ Name = "PotionBlockPerPoint"; Step = 1; Min = 0; Max = 30 },
        @{ Name = "PotionDrawPerCard"; Step = 5; Min = 0; Max = 120 },
        @{ Name = "PotionEnergyPerPoint"; Step = 10; Min = 0; Max = 240 },
        @{ Name = "PotionUseThreshold"; Step = 10; Min = 0; Max = 500 },
        @{ Name = "PotionEmergencyThreshold"; Step = 10; Min = 0; Max = 500 },
        @{ Name = "PotionCommonPenalty"; Step = 10; Min = 0; Max = 250 },
        @{ Name = "PotionUncommonPenalty"; Step = 10; Min = 0; Max = 350 },
        @{ Name = "PotionRarePenalty"; Step = 10; Min = 0; Max = 500 }
    )
}

function New-MutatedPolicy {
    param(
        [pscustomobject]$BasePolicy,
        [System.Random]$Rng,
        [System.Collections.IEnumerable]$Tunables
    )

    $policy = Copy-PolicyObject -Policy $BasePolicy
    $changes = New-Object System.Collections.Generic.List[string]
    $tunableList = @($Tunables)
    $mutationCount = 1 + $Rng.Next(0, 4)

    for ($i = 0; $i -lt $mutationCount; $i++) {
        $definition = $tunableList[$Rng.Next(0, $tunableList.Count)]
        $direction = if ($Rng.NextDouble() -lt 0.5) { -1 } else { 1 }
        $multiplier = 1 + $Rng.Next(0, 3)
        $delta = [int]$definition.Step * $multiplier * $direction
        $currentValue = [int]$policy.($definition.Name)
        $newValue = Clamp-Int -Value ($currentValue + $delta) -Min ([int]$definition.Min) -Max ([int]$definition.Max)

        if ($newValue -eq $currentValue) {
            continue
        }

        $policy.($definition.Name) = $newValue
        $changes.Add(("{0}: {1} -> {2}" -f $definition.Name, $currentValue, $newValue))
    }

    return [pscustomobject]@{
        Policy = $policy
        Changes = @($changes)
    }
}

if ([string]::IsNullOrWhiteSpace($TracePath)) {
    $TracePath = Resolve-TracePath -RequestedPath $TracePath
}

if (-not (Test-Path $TracePath)) {
    throw "Trace file not found: $TracePath"
}

if (-not (Test-Path $BasePolicyPath)) {
    throw "Base policy file not found: $BasePolicyPath"
}

$entries = Get-Content $TracePath |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    ForEach-Object { $_ | ConvertFrom-Json }

if (-not $entries) {
    throw "No trace entries found in $TracePath"
}

$basePolicy = Get-Content $BasePolicyPath -Raw | ConvertFrom-Json
$rng = [System.Random]::new($RandomSeed)
$tunables = Get-TunableDefinitions

$bestPolicy = Copy-PolicyObject -Policy $basePolicy
$bestResult = Get-PolicyObjective -Policy $bestPolicy -Entries $entries
$history = New-Object System.Collections.Generic.List[object]
$history.Add([pscustomobject]@{
    Iteration = 0
    Score = [double]$bestResult.Score
    Changes = @("baseline")
})

for ($iteration = 1; $iteration -le $Iterations; $iteration++) {
    $iterationBestPolicy = $bestPolicy
    $iterationBestResult = $bestResult
    $iterationBestChanges = @("carry-forward")

    for ($candidateIndex = 0; $candidateIndex -lt $CandidatesPerIteration; $candidateIndex++) {
        $mutation = New-MutatedPolicy -BasePolicy $bestPolicy -Rng $rng -Tunables $tunables
        if ($mutation.Changes.Count -eq 0) {
            continue
        }

        $candidatePolicy = $mutation.Policy
        $candidateResult = Get-PolicyObjective -Policy $candidatePolicy -Entries $entries

        if ($candidateResult.Score -gt $iterationBestResult.Score) {
            $iterationBestPolicy = $candidatePolicy
            $iterationBestResult = $candidateResult
            $iterationBestChanges = $mutation.Changes
        }
    }

    $bestPolicy = $iterationBestPolicy
    $bestResult = $iterationBestResult
    $history.Add([pscustomobject]@{
        Iteration = $iteration
        Score = [double]$bestResult.Score
        Changes = @($iterationBestChanges)
    })
}

New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
$bestPolicyPath = Join-Path $OutputDirectory "AstraPolicy.best.json"
$summaryPath = Join-Path $OutputDirectory "TRAINING_SUMMARY.md"
$historyPath = Join-Path $OutputDirectory "training-history.json"

$bestPolicy | ConvertTo-Json -Depth 8 | Set-Content -Path $bestPolicyPath -Encoding UTF8
$history | ConvertTo-Json -Depth 8 | Set-Content -Path $historyPath -Encoding UTF8

$changedFields = New-Object System.Collections.Generic.List[string]
foreach ($definition in $tunables) {
    $name = [string]$definition.Name
    $before = [int]$basePolicy.$name
    $after = [int]$bestPolicy.$name
    if ($before -ne $after) {
        $changedFields.Add(("{0}: {1} -> {2}" -f $name, $before, $after))
    }
}

$summaryLines = @(
    "# Astra Offline Training Summary",
    "",
    ("- Trace file: {0}" -f $TracePath),
    ("- Base policy: {0}" -f $BasePolicyPath),
    ("- Output directory: {0}" -f $OutputDirectory),
    "- Iterations: $Iterations",
    "- Candidates per iteration: $CandidatesPerIteration",
    "- Random seed: $RandomSeed",
    "- Evaluated entries: $($bestResult.EvaluatedEntries)",
    "- Best objective score: $([math]::Round($bestResult.Score, 2))",
    "",
    "## Changed Weights",
    ""
)

if ($changedFields.Count -eq 0) {
    $summaryLines += "- No weight changed."
}
else {
    foreach ($line in $changedFields) {
        $summaryLines += "- $line"
    }
}

$summaryLines += ""
$summaryLines += "## Iteration History"
$summaryLines += ""
foreach ($item in $history) {
    $changeSummary = (@($item.Changes) -join "; ")
    $summaryLines += "- Iteration $($item.Iteration): score $([math]::Round([double]$item.Score, 2)) | $changeSummary"
}

$summaryLines | Set-Content -Path $summaryPath -Encoding UTF8

if ($PromoteBest) {
    Copy-Item -Force $bestPolicyPath $BasePolicyPath
}

Write-Output "Astra training complete."
Write-Output "Best policy: $bestPolicyPath"
Write-Output "Summary: $summaryPath"
Write-Output "History: $historyPath"
Write-Output ("Best score: {0}" -f [math]::Round($bestResult.Score, 2))
