# Astra Offline Training Summary

- Trace file: C:\Users\kano\AppData\Roaming\SlayTheSpire2\mod_configs\AutoBattler\AstraDecisionTrace.jsonl
- Base policy: C:\Users\kano\Documents\auto-battler\AstraPolicy.json
- Output directory: C:\Users\kano\Documents\auto-battler\training-runs\20260319-090914
- Iterations: 2
- Candidates per iteration: 4
- Random seed: 1337
- Evaluated entries: 19
- Best objective score: -176

## Changed Weights

- BaseBlockScore: 220 -> 280
- PotionDrawPerCard: 35 -> 25
- PotionEmergencyThreshold: 120 -> 110

## Iteration History

- Iteration 0: score -656 | baseline
- Iteration 1: score -176 | PotionEmergencyThreshold: 120 -> 100; PotionEmergencyThreshold: 100 -> 110; PotionDrawPerCard: 35 -> 25; BaseBlockScore: 220 -> 280
- Iteration 2: score -176 | carry-forward
