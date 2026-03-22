using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace AutoBattler;

[ModInitializer(nameof(Init))]
public static class ModEntry
{
    public static void Init()
    {
        Log.Info("AutoBattler: init");

        if (Engine.GetMainLoop() is not SceneTree tree || tree.Root is null)
        {
            Log.Info("AutoBattler: unable to access SceneTree root.");
            return;
        }

        if (HasRuntime(tree.Root))
        {
            Log.Info("AutoBattler: runtime already queued.");
            return;
        }

        tree.Root.CallDeferred("add_child", new AutoBattlerBootstrap());
        Log.Info("AutoBattler: runtime install queued.");
    }

    private static bool HasRuntime(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is AutoBattlerBootstrap or AutoBattlerRuntime)
            {
                return true;
            }
        }

        return false;
    }
}

public partial class AutoBattlerBootstrap : Node
{
    public override void _Ready()
    {
        var root = GetTree().Root;
        foreach (Node child in root.GetChildren())
        {
            if (child is AutoBattlerRuntime)
            {
                Log.Info("AutoBattler: runtime already present.");
                QueueFree();
                return;
            }
        }

        root.CallDeferred("add_child", new AutoBattlerRuntime());
        QueueFree();
    }
}

public partial class AutoBattlerRuntime : CanvasLayer
{
    private sealed class CardDecision
    {
        public required object Card { get; init; }
        public required string CardName { get; init; }
        public required object? Target { get; init; }
        public required int Score { get; init; }
        public required int ImmediateMitigation { get; init; }
        public required int EnergyCost { get; init; }
        public required int EstimatedDamage { get; init; }
        public required int EstimatedBlock { get; init; }
        public required int EstimatedWeak { get; init; }
        public required int EstimatedVulnerable { get; init; }
        public required int EstimatedPoison { get; init; }
        public required int EstimatedDraw { get; init; }
        public required bool IsPlayable { get; init; }
        public required string Category { get; init; }
        public required string Reasoning { get; init; }
    }

    private sealed class CardProfile
    {
        public required object Card { get; init; }
        public required string Name { get; init; }
        public required string TypeName { get; init; }
        public required string TargetTypeName { get; init; }
        public required string Text { get; init; }
        public required string RuleText { get; init; }
        public required bool IsPlayable { get; init; }
        public required bool NeedsTarget { get; init; }
        public required bool GainsBlock { get; init; }
        public required bool IsAttack { get; init; }
        public required bool IsSkill { get; init; }
        public required bool IsPower { get; init; }
        public required bool IsXCost { get; init; }
        public required bool TargetsEnemy { get; init; }
        public required bool TargetsAllEnemies { get; init; }
        public required int EnergyCost { get; init; }
        public required int EstimatedDamage { get; init; }
        public required int EstimatedBlock { get; init; }
        public required int EstimatedWeak { get; init; }
        public required int EstimatedVulnerable { get; init; }
        public required int EstimatedPoison { get; init; }
        public required int EstimatedDraw { get; init; }
    }

    private sealed class PowerProfile
    {
        public required string Name { get; init; }
        public required string Text { get; init; }
        public required string RuleText { get; init; }
        public required int Amount { get; init; }
    }

    private sealed class EnemyProfile
    {
        public required object Creature { get; init; }
        public required string Name { get; init; }
        public required int CurrentHp { get; init; }
        public required int CurrentBlock { get; init; }
        public required int EffectiveHp { get; init; }
        public required int Threat { get; init; }
        public required int WeakAmount { get; init; }
        public required int VulnerableAmount { get; init; }
        public required int PoisonAmount { get; init; }
        public required bool IsAlive { get; init; }
    }

    private sealed class PotionDecision
    {
        public required object Holder { get; init; }
        public required object Model { get; init; }
        public required string PotionName { get; init; }
        public required object? Target { get; init; }
        public required int Score { get; init; }
        public required int ImmediateMitigation { get; init; }
        public required int EstimatedDamage { get; init; }
        public required bool IsUsable { get; init; }
        public required string Category { get; init; }
        public required string Reasoning { get; init; }
    }

    private sealed class PotionProfile
    {
        public required object Holder { get; init; }
        public required object Model { get; init; }
        public required string Name { get; init; }
        public required string Text { get; init; }
        public required string RuleText { get; init; }
        public required string UsageName { get; init; }
        public required string TargetTypeName { get; init; }
        public required string RarityName { get; init; }
        public required bool IsUsable { get; init; }
        public required bool NeedsTarget { get; init; }
        public required bool TargetsEnemy { get; init; }
        public required bool TargetsAllEnemies { get; init; }
        public required bool TargetsSelf { get; init; }
        public required bool IsCombatOnly { get; init; }
        public required bool IsRare { get; init; }
        public required int EstimatedDamage { get; init; }
        public required int EstimatedBlock { get; init; }
        public required int EstimatedHeal { get; init; }
        public required int EstimatedDraw { get; init; }
        public required int EstimatedEnergy { get; init; }
        public required int EstimatedWeak { get; init; }
        public required int EstimatedVulnerable { get; init; }
        public required int EstimatedStrength { get; init; }
        public required int EstimatedDexterity { get; init; }
    }

    private sealed class AstraPolicy
    {
        public string DisplayName { get; set; } = "Astra v0.8";
        public int BasePowerScore { get; set; } = 320;
        public int BaseDebuffScore { get; set; } = 250;
        public int BaseBlockScore { get; set; } = 220;
        public int BaseAttackScore { get; set; } = 210;
        public int BaseSkillScore { get; set; } = 160;
        public int BaseUtilityScore { get; set; } = 120;
        public int DamageScorePerPoint { get; set; } = 4;
        public int DamageScoreCap { get; set; } = 260;
        public int MitigationScorePerPoint { get; set; } = 16;
        public int MitigationScoreCap { get; set; } = 420;
        public int BlockScorePerPoint { get; set; } = 8;
        public int BlockScoreCap { get; set; } = 220;
        public int CoveredThreatPenalty { get; set; } = 140;
        public int LethalBonus { get; set; } = 240;
        public int WeakBaseBonus { get; set; } = 80;
        public int WeakThreatMultiplier { get; set; } = 10;
        public int WeakBonusCap { get; set; } = 180;
        public int VulnerableBaseBonus { get; set; } = 45;
        public int VulnerableSynergyMultiplier { get; set; } = 2;
        public int VulnerableBonusCap { get; set; } = 140;
        public int PoisonBaseBonus { get; set; } = 30;
        public int PoisonPerStackBonus { get; set; } = 8;
        public int PoisonBonusCap { get; set; } = 140;
        public int DrawBonusPerCard { get; set; } = 30;
        public int DrawBonusCap { get; set; } = 100;
        public int XCostBonus { get; set; } = 30;
        public int ExpensiveNoTempoPenaltyPerEnergy { get; set; } = 20;
        public int NoMitigationUnderLethalPenalty { get; set; } = 120;
        public int GreedyPowerPenalty { get; set; } = 160;
        public int ScalingKeywordBonus { get; set; } = 70;
        public int DefenseOverkillPenalty { get; set; } = 120;
        public int DefenseNeedPerPoint { get; set; } = 12;
        public int DefenseNeedCap { get; set; } = 220;
        public int DefenseNeedLowHpHighThreshold { get; set; } = 18;
        public int DefenseNeedLowHpMediumThreshold { get; set; } = 30;
        public int DefenseNeedLowHpHighBonus { get; set; } = 140;
        public int DefenseNeedLowHpMediumBonus { get; set; } = 80;
        public int PowerSetupBase { get; set; } = 70;
        public int PowerStrengthDexBonus { get; set; } = 80;
        public int PowerDefenseKeywordBonus { get; set; } = 70;
        public int PowerResourceKeywordBonus { get; set; } = 60;
        public int PowerAttackSynergyMultiplier { get; set; } = 2;
        public int PowerAttackSynergyCap { get; set; } = 100;
        public int PowerThreatPenalty { get; set; } = 80;
        public int PotionBaseUtilityScore { get; set; } = 40;
        public int PotionLethalBonus { get; set; } = 300;
        public int PotionMitigationPerPoint { get; set; } = 18;
        public int PotionMitigationCap { get; set; } = 420;
        public int PotionBlockPerPoint { get; set; } = 12;
        public int PotionBlockCap { get; set; } = 260;
        public int PotionHealPerPoint { get; set; } = 10;
        public int PotionHealCap { get; set; } = 180;
        public int PotionDrawPerCard { get; set; } = 35;
        public int PotionDrawCap { get; set; } = 140;
        public int PotionEnergyPerPoint { get; set; } = 90;
        public int PotionNoPlayableResourceBonus { get; set; } = 180;
        public int PotionBuffBonus { get; set; } = 80;
        public int PotionCommonPenalty { get; set; } = 20;
        public int PotionUncommonPenalty { get; set; } = 80;
        public int PotionRarePenalty { get; set; } = 170;
        public int PotionUseThreshold { get; set; } = 170;
        public int PotionEmergencyThreshold { get; set; } = 120;
        public int PotionUnsupportedTargetPenalty { get; set; } = 250;
        public int PotionHoldIfCardsSolveThreatPenalty { get; set; } = 180;
        public int DebugTopDecisionCount { get; set; } = 6;
    }

    private sealed class CodexPowerApplied
    {
        public string? Power { get; set; }
        public int Amount { get; set; }
    }

    private sealed class CodexCardEntry
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int? Cost { get; set; }
        [JsonPropertyName("is_x_cost")]
        public bool? Is_X_Cost { get; set; }
        public string? Type { get; set; }
        public string? Target { get; set; }
        public int? Damage { get; set; }
        public int? Block { get; set; }
        [JsonPropertyName("hit_count")]
        public int? Hit_Count { get; set; }
        [JsonPropertyName("powers_applied")]
        public List<CodexPowerApplied>? Powers_Applied { get; set; }
        [JsonPropertyName("cards_draw")]
        public int? Cards_Draw { get; set; }
        [JsonPropertyName("energy_gain")]
        public int? Energy_Gain { get; set; }
        public List<string>? Keywords { get; set; }
        public List<string>? Tags { get; set; }
        public Dictionary<string, int>? Vars { get; set; }
    }

    private sealed class CodexPowerEntry
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Type { get; set; }
        [JsonPropertyName("stack_type")]
        public string? Stack_Type { get; set; }
    }

    private sealed class CodexMonsterDamage
    {
        public int Normal { get; set; }
        public int? Ascension { get; set; }
    }

    private sealed class CodexMonsterEntry
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Type { get; set; }
        [JsonPropertyName("min_hp")]
        public int? Min_Hp { get; set; }
        [JsonPropertyName("max_hp")]
        public int? Max_Hp { get; set; }
        [JsonPropertyName("damage_values")]
        public Dictionary<string, CodexMonsterDamage>? Damage_Values { get; set; }
        [JsonPropertyName("block_values")]
        public Dictionary<string, int>? Block_Values { get; set; }
    }

    private sealed class CodexPotionEntry
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Rarity { get; set; }
    }

    private sealed class CodexRelicEntry
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? Rarity { get; set; }
        public string? Pool { get; set; }
    }

    private sealed class DecisionTraceEnvelope
    {
        public required string TraceSchemaVersion { get; init; }
        public required string TraceSessionId { get; init; }
        public required string TimestampUtc { get; init; }
        public required string ActionType { get; init; }
        public required string AiDisplayName { get; init; }
        public required int RoundNumber { get; init; }
        public required string PlayerName { get; init; }
        public required int IncomingThreat { get; init; }
        public required string ChosenName { get; init; }
        public required string ChosenCategory { get; init; }
        public required int ChosenScore { get; init; }
        public required string TargetName { get; init; }
        public required string Reasoning { get; init; }
        public required bool Succeeded { get; init; }
        public required string ResultSummary { get; init; }
        public required CombatSnapshot Before { get; init; }
        public required CombatSnapshot After { get; init; }
        public required IReadOnlyList<DecisionTraceItem> Candidates { get; init; }
    }

    private sealed class CombatSnapshot
    {
        public required int PlayerHp { get; init; }
        public required int PlayerMaxHp { get; init; }
        public required int PlayerBlock { get; init; }
        public required int PlayerEnergy { get; init; }
        public required int HandSize { get; init; }
        public required int FilledPotionSlots { get; init; }
        public required int IncomingThreat { get; init; }
        public required int LivingEnemies { get; init; }
    }

    private sealed class DecisionTraceItem
    {
        public required string CardName { get; init; }
        public required string Category { get; init; }
        public required int Score { get; init; }
        public required bool IsPlayable { get; init; }
        public required int EnergyCost { get; init; }
        public required int EstimatedDamage { get; init; }
        public required int EstimatedBlock { get; init; }
        public required int EstimatedWeak { get; init; }
        public required int EstimatedVulnerable { get; init; }
        public required int EstimatedPoison { get; init; }
        public required int EstimatedDraw { get; init; }
        public required int ImmediateMitigation { get; init; }
        public required string Reasoning { get; init; }
    }

    private enum PotionDecisionPhase
    {
        Emergency,
        Fallback
    }

    private readonly record struct AutoTurnOutcome(int PlayedCards, int UsedPotions, bool ExhaustedPlan);

    private const string DefaultAiDisplayName = "Astra v0.8";
    private const string CurrentTraceSchemaVersion = "2";
    private const double RefreshIntervalSeconds = 0.20;
    private const int MaxDebugLines = 48;
    private static readonly Color PanelBackground = new(0.08f, 0.10f, 0.13f, 0.92f);
    private static readonly Color BorderColor = new(0.86f, 0.72f, 0.39f, 1.0f);
    private static readonly Color EnabledColor = new(0.62f, 0.91f, 0.44f, 1.0f);
    private static readonly Color DisabledColor = new(0.88f, 0.78f, 0.54f, 1.0f);
    private static readonly Color DebugTextColor = new(0.90f, 0.91f, 0.86f, 1.0f);

    private CombatManager? _combatManager;
    private AstraPolicy _policy = new();
    private string _policyPath = string.Empty;
    private string _tracePath = string.Empty;
    private string _traceDirectory = string.Empty;
    private string _traceSessionId = string.Empty;
    private string _latestTracePointerPath = string.Empty;
    private string _codexRootPath = string.Empty;
    private string _codexLanguage = string.Empty;
    private bool _autoEnabled;
    private bool _wasInCombat;
    private bool _wasPlayPhase;
    private bool _turnProbeQueued;
    private bool _autoTurnRunning;
    private bool _loggedApiShape;
    private bool _loggedChoiceContextSearch;
    private int _lastRoundNumber;
    private double _nextRefreshAt;

    private PanelContainer? _panel;
    private PanelContainer? _debugPanel;
    private Label? _statusLabel;
    private Label? _aiNameLabel;
    private Button? _toggleButton;
    private RichTextLabel? _debugLogLabel;
    private readonly Queue<string> _debugLines = new();
    private readonly Dictionary<int, CardDecision> _latestHandScores = new();
    private Dictionary<string, CodexCardEntry> _codexCards = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CodexPowerEntry> _codexPowers = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CodexMonsterEntry> _codexMonsters = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CodexPotionEntry> _codexPotions = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CodexRelicEntry> _codexRelics = new(StringComparer.OrdinalIgnoreCase);

    public override void _Ready()
    {
        Name = nameof(AutoBattlerRuntime);
        Layer = 125;
        ProcessMode = ProcessModeEnum.Always;
        InitializeRuntimeFiles();
        BuildUi();
        UpdateUi();
        Log.Info("AutoBattler: runtime ready.");
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextRefreshAt)
        {
            return;
        }

        _nextRefreshAt = now + RefreshIntervalSeconds;
        SyncCombat();
    }

    private void BuildUi()
    {
        _panel = new PanelContainer
        {
            Name = "AutoBattlerPanel",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _panel.Position = new Vector2(-920.0f, 14.0f);
        _panel.Size = new Vector2(460.0f, 54.0f);
        _panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());

        var row = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };

        _statusLabel = new Label
        {
            Text = "Auto battler off",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };

        _aiNameLabel = new Label
        {
            Text = GetDisplayedAiName(),
            CustomMinimumSize = new Vector2(120.0f, 0.0f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _aiNameLabel.Modulate = BorderColor;

        _toggleButton = new Button
        {
            Text = "Auto: Off",
            CustomMinimumSize = new Vector2(112.0f, 34.0f),
            FocusMode = Control.FocusModeEnum.None
        };
        _toggleButton.Pressed += OnTogglePressed;

        row.AddChild(_statusLabel);
        row.AddChild(_aiNameLabel);
        row.AddChild(_toggleButton);
        _panel.AddChild(row);
        AddChild(_panel);

        _debugPanel = new PanelContainer
        {
            Name = "AutoBattlerDebugPanel",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _debugPanel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _debugPanel.Position = new Vector2(-920.0f, 76.0f);
        _debugPanel.Size = new Vector2(460.0f, 260.0f);
        _debugPanel.AddThemeStyleboxOverride("panel", CreatePanelStyle());

        var debugLayout = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };

        var debugHeader = new Label
        {
            Text = "Astra debug",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        debugHeader.Modulate = BorderColor;

        _debugLogLabel = new RichTextLabel
        {
            BbcodeEnabled = false,
            FitContent = false,
            ScrollActive = true,
            SelectionEnabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Text = "Waiting for combat..."
        };
        _debugLogLabel.Modulate = DebugTextColor;

        debugLayout.AddChild(debugHeader);
        debugLayout.AddChild(_debugLogLabel);
        _debugPanel.AddChild(debugLayout);
        AddChild(_debugPanel);
    }

    private static StyleBoxFlat CreatePanelStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = PanelBackground,
            BorderColor = BorderColor,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12,
            ContentMarginLeft = 12,
            ContentMarginTop = 8,
            ContentMarginRight = 12,
            ContentMarginBottom = 8
        };
    }

    private void InitializeRuntimeFiles()
    {
        var assemblyDirectory = Path.GetDirectoryName(typeof(AutoBattlerRuntime).Assembly.Location) ?? AppContext.BaseDirectory;
        var userDirectory = ProjectSettings.GlobalizePath("user://");
        var configDirectory = Path.Combine(userDirectory, "mod_configs", "AutoBattler");
        Directory.CreateDirectory(configDirectory);

        _policyPath = Path.Combine(configDirectory, "AstraPolicy.json");
        _traceDirectory = Path.Combine(configDirectory, "traces");
        Directory.CreateDirectory(_traceDirectory);
        _latestTracePointerPath = Path.Combine(configDirectory, "AstraLatestTracePath.txt");
        _traceSessionId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var traceSlug = SlugifyFileSegment(DefaultAiDisplayName);
        _tracePath = Path.Combine(_traceDirectory, $"AstraDecisionTrace-{_traceSessionId}-{traceSlug}.jsonl");
        File.WriteAllText(_latestTracePointerPath, _tracePath + System.Environment.NewLine);

        var shippedPolicyPath = Path.Combine(assemblyDirectory, "AstraPolicy.json");
        if (!File.Exists(_policyPath) && File.Exists(shippedPolicyPath))
        {
            File.Copy(shippedPolicyPath, _policyPath, overwrite: false);
        }

        _policy = LoadOrCreatePolicy(_policyPath);
        if (string.IsNullOrWhiteSpace(_policy.DisplayName))
        {
            _policy.DisplayName = DefaultAiDisplayName;
        }

        LoadCodexData(configDirectory, assemblyDirectory);

        Log.Info($"AutoBattler: policy loaded from {_policyPath} [{_policy.DisplayName}]");
        Log.Info($"AutoBattler: trace session {_traceSessionId} -> {_tracePath}");
        EnqueueDebugLine($"Policy: {_policy.DisplayName}");
        EnqueueDebugLine($"Policy file: {_policyPath}");
        EnqueueDebugLine($"Trace session: {_traceSessionId}");
        EnqueueDebugLine($"Trace file: {_tracePath}");
        EnqueueDebugLine(string.IsNullOrWhiteSpace(_codexRootPath)
            ? "Codex: not found (runtime-only heuristics)"
            : $"Codex: {_codexLanguage} @ {_codexRootPath}");
    }

    private static AstraPolicy LoadOrCreatePolicy(string path)
    {
        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<AstraPolicy>(json);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
            catch
            {
                // Fall through to rewrite a clean default policy.
            }
        }

        var policy = new AstraPolicy
        {
            DisplayName = DefaultAiDisplayName
        };

        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        File.WriteAllText(path, JsonSerializer.Serialize(policy, options));
        return policy;
    }

    private static string SlugifyFileSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "astra";
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
            else if (character is ' ' or '-' or '_' or '.')
            {
                builder.Append('-');
            }
        }

        var sanitized = builder.ToString().Trim('-');
        return string.IsNullOrWhiteSpace(sanitized) ? "astra" : sanitized;
    }

    private void LoadCodexData(string configDirectory, string assemblyDirectory)
    {
        try
        {
            var codexCandidates = BuildCodexCandidateRoots(configDirectory, assemblyDirectory);
            foreach (var candidate in codexCandidates)
            {
                foreach (var language in new[] { "fra", "eng" })
                {
                    var languageDirectory = Path.Combine(candidate, language);
                    if (!Directory.Exists(languageDirectory))
                    {
                        continue;
                    }

                    var cards = LoadCodexIndex<CodexCardEntry>(Path.Combine(languageDirectory, "cards.json"), entry => entry.Id);
                    if (cards.Count == 0)
                    {
                        continue;
                    }

                    _codexRootPath = languageDirectory;
                    _codexLanguage = language;
                    _codexCards = cards;
                    _codexPowers = LoadCodexIndex<CodexPowerEntry>(Path.Combine(languageDirectory, "powers.json"), entry => entry.Id);
                    _codexMonsters = LoadCodexIndex<CodexMonsterEntry>(Path.Combine(languageDirectory, "monsters.json"), entry => entry.Id);
                    _codexPotions = LoadCodexIndex<CodexPotionEntry>(Path.Combine(languageDirectory, "potions.json"), entry => entry.Id);
                    _codexRelics = LoadCodexIndex<CodexRelicEntry>(Path.Combine(languageDirectory, "relics.json"), entry => entry.Id);

                    Log.Info($"AutoBattler: codex loaded from {languageDirectory} (cards={_codexCards.Count}, powers={_codexPowers.Count}, monsters={_codexMonsters.Count}).");
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: failed to load local codex: {DescribeException(exception)}");
        }
    }

    private static IEnumerable<string> BuildCodexCandidateRoots(string configDirectory, string assemblyDirectory)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in new[]
                 {
                     Path.Combine(configDirectory, "codex-data"),
                     Path.Combine(assemblyDirectory, "codex-data"),
                     Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "auto-battler", "codex-data"),
                     Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "spire-codex", "data"),
                     Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "spire-codex", "spire-codex-main", "data"),
                     Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "spire-codex-main", "data"),
                     Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments), "Projects", "spire-codex", "data")
                 })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            var normalized = Path.GetFullPath(candidate);
            if (seen.Add(normalized))
            {
                yield return normalized;
            }
        }
    }

    private static Dictionary<string, TEntry> LoadCodexIndex<TEntry>(string path, Func<TEntry, string?> idSelector) where TEntry : class
    {
        if (!File.Exists(path))
        {
            return new Dictionary<string, TEntry>(StringComparer.OrdinalIgnoreCase);
        }

        var json = File.ReadAllText(path);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        var entries = JsonSerializer.Deserialize<List<TEntry>>(json, options) ?? new List<TEntry>();
        var index = new Dictionary<string, TEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var id = idSelector(entry);
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            index[id] = entry;
        }

        return index;
    }

    private void OnTogglePressed()
    {
        _autoEnabled = !_autoEnabled;
        _turnProbeQueued = _autoEnabled;
        Log.Info($"AutoBattler: auto mode {(_autoEnabled ? "enabled" : "disabled")}.");
        EnqueueDebugLine(_autoEnabled ? "Auto mode enabled." : "Auto mode disabled.");
        if (_autoEnabled
            && _combatManager is not null
            && _combatManager.IsInProgress
            && _combatManager.IsPlayPhase
            && !_combatManager.PlayerActionsDisabled
            && !_autoTurnRunning)
        {
            _turnProbeQueued = false;
            _autoTurnRunning = true;
            var combatState = _combatManager.DebugOnlyGetState();
            var roundNumber = ReadIntProperty(combatState, "RoundNumber");
            RunAutoTurnAsync(roundNumber);
        }
        UpdateUi();
    }

    private void SyncCombat()
    {
        _combatManager ??= CombatManager.Instance;
        if (_combatManager is null)
        {
            UpdateStatus("Combat manager unavailable");
            return;
        }

        var inCombat = _combatManager.IsInProgress;
        if (inCombat != _wasInCombat)
        {
            _wasInCombat = inCombat;
            _wasPlayPhase = false;
            _turnProbeQueued = _autoEnabled;
            _lastRoundNumber = 0;
            Log.Info(inCombat ? "AutoBattler: combat started." : "AutoBattler: combat ended.");
            EnqueueDebugLine(inCombat ? "Combat started." : "Combat ended.");
        }

        if (!inCombat)
        {
            _latestHandScores.Clear();
            RefreshHandScoreOverlays();
            UpdateStatus(_autoEnabled ? "Auto ready" : "Auto battler off");
            return;
        }

        var playPhase = _combatManager.IsPlayPhase && !_combatManager.PlayerActionsDisabled;
        var combatState = _combatManager.DebugOnlyGetState();
        var roundNumber = ReadIntProperty(combatState, "RoundNumber");

        if (roundNumber > 0 && roundNumber != _lastRoundNumber)
        {
            _lastRoundNumber = roundNumber;
            _turnProbeQueued = _autoEnabled;
            Log.Info($"AutoBattler: round {roundNumber}.");
            EnqueueDebugLine($"Round {roundNumber}.");
        }

        if (playPhase && !_wasPlayPhase)
        {
            _turnProbeQueued = _autoEnabled;
            Log.Info("AutoBattler: player play phase started.");
            EnqueueDebugLine("Player play phase started.");
        }

        _wasPlayPhase = playPhase;

        if (playPhase)
        {
            RefreshLiveHandAnalysis(combatState);
        }
        else
        {
            _latestHandScores.Clear();
            RefreshHandScoreOverlays();
        }

        if (_autoEnabled && playPhase && _turnProbeQueued && !_autoTurnRunning)
        {
            _turnProbeQueued = false;
            _autoTurnRunning = true;
            RunAutoTurnAsync(roundNumber);
        }

        var phaseText = playPhase ? "Play phase" : "Waiting";
        var roundText = roundNumber > 0 ? $"Round {roundNumber}" : "Combat";
        UpdateStatus($"{phaseText} - {roundText}");
    }

    private async void RunAutoTurnAsync(int roundNumber)
    {
        try
        {
            var combatState = _combatManager?.DebugOnlyGetState();
            await ProbeAndExecuteAutoTurnAsync(combatState, roundNumber);
        }
        catch (Exception exception)
        {
            var description = DescribeException(exception);
            Log.Info($"AutoBattler: auto-turn crashed: {description}");
            EnqueueDebugLine($"CRASH: {description}");
            if (_autoEnabled && ShouldEndTurnNow())
            {
                TryEndTurn();
            }
        }
        finally
        {
            _autoTurnRunning = false;
        }
    }

    private static void LogNativeApiShape()
    {
        var sts2Assembly = typeof(CombatManager).Assembly;
        Log.Info("AutoBattler: probing native auto-play API.");
        LogMethodSet(typeof(CombatManager), "SetReadyToEndTurn", "UndoReadyToEndTurn", "OnEndedTurnLocally");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.Commands.CardCmd"), "AutoPlay");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.Commands.CardPileCmd"), "AutoPlayFromDrawPile");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.Models.Relics.VakuuCardSelector"), "GetSelectedCards", "GetSelectedCardReward");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.AutoSlay.Helpers.AutoSlayCardSelector"), "GetSelectedCards", "GetSelectedCardReward");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.Nodes.Potions.NPotionHolder"), "UsePotion", "TargetNode", "CancelPotionUse");
        LogMethodSet(sts2Assembly.GetType("MegaCrit.Sts2.Core.Models.PotionModel"), "EnqueueManualUse", "OnUseWrapper", "OnUse");
    }

    private static void LogMethodSet(Type? type, params string[] methodNames)
    {
        if (type is null)
        {
            Log.Info("AutoBattler: missing reflected type.");
            return;
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
        {
            if (!methodNames.Contains(method.Name, StringComparer.Ordinal))
            {
                continue;
            }

            var parameters = method.GetParameters()
                .Select(parameter => $"{parameter.ParameterType.FullName} {parameter.Name}")
                .ToArray();
            Log.Info($"AutoBattler: {type.FullName}.{method.Name}({string.Join(", ", parameters)}) -> {method.ReturnType.FullName}");
        }
    }

    private async Task ProbeAndExecuteAutoTurnAsync(object? combatState, int roundNumber)
    {
        if (!_loggedApiShape)
        {
            _loggedApiShape = true;
            LogNativeApiShape();
        }

        var summary = BuildCombatSummary(combatState);
        Log.Info($"AutoBattler: auto-turn probe on round {roundNumber}. {summary}");
        EnqueueDebugLine($"Round {roundNumber}: {summary}");

        var outcome = await TryAutoPlayTurnAsync(roundNumber);
        if (_autoEnabled && ShouldEndTurnNow())
        {
            Log.Info($"AutoBattler: auto mode is on, requesting end turn after turn plan. cards={outcome.PlayedCards}, potions={outcome.UsedPotions}, exhausted={outcome.ExhaustedPlan}");
            TryEndTurn();
        }
    }

    private bool ShouldEndTurnNow()
    {
        return _combatManager is not null
               && _combatManager.IsInProgress
               && _combatManager.IsPlayPhase
               && !_combatManager.PlayerActionsDisabled;
    }

    private async Task<AutoTurnOutcome> TryAutoPlayTurnAsync(int roundNumber)
    {
        var playedCards = 0;
        var usedPotions = 0;
        var failedCardIds = new HashSet<int>();

        for (var step = 0; step < 16; step++)
        {
            if (!_autoEnabled || _combatManager is null || !_combatManager.IsInProgress || !_combatManager.IsPlayPhase || _combatManager.PlayerActionsDisabled)
            {
                break;
            }

            var combatState = _combatManager.DebugOnlyGetState();
            var player = SelectControlledPlayer(combatState);
            if (player is null)
            {
                Log.Info("AutoBattler: no controlled player found.");
                return new AutoTurnOutcome(playedCards, usedPotions, ExhaustedPlan: false);
            }

            var handCards = ReadHandCards(player).ToList();
            var decisions = handCards.Count == 0
                ? new List<CardDecision>()
                : AnalyzeHandCards(handCards, failedCardIds, combatState, player);
            var turnSnapshotBefore = CaptureCombatSnapshot(player, combatState, handCards.Count);

            SyncLatestHandScores(decisions);
            RefreshHandScoreOverlays();

            if (ShouldSeekEmergencyPotion(player, combatState, decisions))
            {
                var emergencyPotionUsed = await TryUseBestPotionAsync(PotionDecisionPhase.Emergency, player, combatState, handCards, decisions);
                if (emergencyPotionUsed)
                {
                    usedPotions++;
                    failedCardIds.Clear();
                    await Task.Delay(180);
                    continue;
                }
            }

            if (handCards.Count == 0)
            {
                Log.Info("AutoBattler: hand is empty.");
                EnqueueDebugLine("Hand is empty.");
                var fallbackPotionUsed = await TryUseBestPotionAsync(PotionDecisionPhase.Fallback, player, combatState, handCards, decisions);
                if (fallbackPotionUsed)
                {
                    usedPotions++;
                    failedCardIds.Clear();
                    await Task.Delay(180);
                    continue;
                }

                return new AutoTurnOutcome(playedCards, usedPotions, ExhaustedPlan: true);
            }

            var decision = ChooseCard(decisions);
            if (decision is null)
            {
                Log.Info("AutoBattler: no remaining playable candidate in hand.");
                EnqueueDebugLine("No playable candidate remains in hand.");
                var fallbackPotionUsed = await TryUseBestPotionAsync(PotionDecisionPhase.Fallback, player, combatState, handCards, decisions);
                if (fallbackPotionUsed)
                {
                    usedPotions++;
                    failedCardIds.Clear();
                    await Task.Delay(180);
                    continue;
                }

                return new AutoTurnOutcome(playedCards, usedPotions, ExhaustedPlan: true);
            }

            var card = decision.Card;
            var cardId = GetObjectId(card);
            var cardName = decision.CardName;
            var target = decision.Target;
            var targetName = target is null ? "no target" : ReadCreatureName(target);
            LogDecisionSlate(decisions, decision, targetName);

            Log.Info($"AutoBattler: trying auto-play on round {roundNumber}: {cardName} [{decision.Category}, score={decision.Score}] -> {targetName}");
            var played = await TryAutoPlayCardAsync(card, target, player, combatState, handCards.Count);
            var cardSnapshotAfter = CaptureCombatSnapshot(player, _combatManager?.DebugOnlyGetState(), ReadHandCards(player).Count());
            AppendCardDecisionTrace(decisions, decision, targetName, played, turnSnapshotBefore, cardSnapshotAfter);
            if (played)
            {
                playedCards++;
                failedCardIds.Clear();
                EnqueueDebugLine($"Played {cardName} -> {targetName}.");
                await Task.Delay(180);
                continue;
            }

            failedCardIds.Add(cardId);
            EnqueueDebugLine($"Play failed for {cardName}; card blacklisted for this turn.");
            await Task.Delay(80);
        }

        Log.Info($"AutoBattler: auto-turn finished after playing {playedCards} card(s) and using {usedPotions} potion(s).");
        EnqueueDebugLine($"Auto-turn finished after {playedCards} card(s) and {usedPotions} potion(s).");
        return new AutoTurnOutcome(playedCards, usedPotions, ExhaustedPlan: false);
    }

    private async Task<bool> TryAutoPlayCardAsync(object card, object? target, object player, object? combatState, int handCountBefore)
    {
        var sts2Assembly = typeof(CombatManager).Assembly;
        var cardCmdType = sts2Assembly.GetType("MegaCrit.Sts2.Core.Commands.CardCmd");
        var autoPlayMethod = cardCmdType?.GetMethod(
            "AutoPlay",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        if (autoPlayMethod is null)
        {
            Log.Info("AutoBattler: CardCmd.AutoPlay not found.");
            return false;
        }

        if (!CanPlayCardNow(card))
        {
            var cardName = ReadCardName(card);
            Log.Info($"AutoBattler: refusing to auto-play {cardName} because CanPlay() is false.");
            EnqueueDebugLine($"{cardName} is not playable right now.");
            return false;
        }

        var choiceContext = FindChoiceContext(sts2Assembly, combatState, player);
        if (choiceContext is null)
        {
            Log.Info("AutoBattler: using null PlayerChoiceContext fallback.");
        }

        var autoPlayType = CreateAutoPlayType(sts2Assembly);
        var energyBefore = ReadPlayerCurrentEnergy(player);
        var spentResources = await TrySpendCardResourcesAsync(card);
        if (!spentResources.Success)
        {
            Log.Info($"AutoBattler: refusing to auto-play {ReadCardName(card)} because SpendResources() failed.");
            EnqueueDebugLine($"{ReadCardName(card)} could not spend its resources.");
            return false;
        }

        try
        {
            var result = autoPlayMethod.Invoke(null, new object?[]
            {
                choiceContext,
                card,
                target,
                autoPlayType,
                false,
                false
            });

            if (result is Task task)
            {
                await task;
            }

            await Task.Delay(140);
            var handCountAfter = ReadHandCards(player).Count();
            var played = handCountAfter < handCountBefore;
            var energyAfter = ReadPlayerCurrentEnergy(player);
            Log.Info(
                played
                    ? $"AutoBattler: card resolved successfully. hand {handCountBefore} -> {handCountAfter}, energy {energyBefore} -> {energyAfter}, spent {spentResources.EnergySpent} energy / {spentResources.StarsSpent} stars"
                    : $"AutoBattler: card did not leave hand. hand stayed at {handCountAfter}, energy {energyBefore} -> {energyAfter}, spent {spentResources.EnergySpent} energy / {spentResources.StarsSpent} stars");
            if (!played)
            {
                EnqueueDebugLine("AutoPlay returned without changing the hand.");
            }
            return played;
        }
        catch (TargetInvocationException exception)
        {
            var inner = exception.InnerException ?? exception;
            Log.Info($"AutoBattler: AutoPlay threw {inner.GetType().Name}: {inner.Message}");
            EnqueueDebugLine($"AutoPlay threw {DescribeException(inner)}");
            return false;
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: AutoPlay failed with {exception.GetType().Name}: {exception.Message}");
            EnqueueDebugLine($"AutoPlay failed: {DescribeException(exception)}");
            return false;
        }
    }

    private void TryEndTurn()
    {
        if (_combatManager is null)
        {
            return;
        }

        try
        {
            var onEndedTurnLocally = typeof(CombatManager).GetMethod(
                "OnEndedTurnLocally",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            if (onEndedTurnLocally is null)
            {
                Log.Info("AutoBattler: OnEndedTurnLocally not found.");
                return;
            }

            onEndedTurnLocally.Invoke(_combatManager, Array.Empty<object>());
            Log.Info("AutoBattler: end turn requested.");
            EnqueueDebugLine("Requested end turn.");
        }
        catch (TargetInvocationException exception)
        {
            var inner = exception.InnerException ?? exception;
            Log.Info($"AutoBattler: end turn threw {inner.GetType().Name}: {inner.Message}");
            EnqueueDebugLine($"End turn failed: {DescribeException(inner)}");
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: unable to end turn: {exception.GetType().Name} {exception.Message}");
            EnqueueDebugLine($"End turn failed: {DescribeException(exception)}");
        }
    }

    private static string BuildCombatSummary(object? combatState)
    {
        if (combatState is null)
        {
            return "No combat state.";
        }

        var players = GetEnumerableProperty(combatState, "Players").ToList();
        if (players.Count == 0)
        {
            return "No players detected.";
        }

        var parts = new List<string>(players.Count);
        foreach (var player in players)
        {
            var playerName = ReadPlayerName(player);
            var handCards = ReadHandCardNames(player).ToList();
            parts.Add($"{playerName} hand[{handCards.Count}]: {string.Join(", ", handCards)}");
        }

        return string.Join(" | ", parts);
    }

    private static object? SelectControlledPlayer(object? combatState)
    {
        if (combatState is null)
        {
            return null;
        }

        var managerPlayer = GetPropertyValue(CombatManager.Instance, "LocalPlayer")
                           ?? GetPropertyValue(CombatManager.Instance, "Player")
                           ?? GetPropertyValue(CombatManager.Instance, "CurrentPlayer");
        if (managerPlayer is not null)
        {
            return managerPlayer;
        }

        foreach (var player in GetEnumerableProperty(combatState, "Players"))
        {
            var isLocal = GetPropertyValue(player, "IsLocalPlayer");
            if (isLocal is bool local && local)
            {
                return player;
            }
        }

        return GetEnumerableProperty(combatState, "Players").FirstOrDefault();
    }

    private static IEnumerable<object> ReadHandCards(object player)
    {
        var playerCombatState = GetPropertyValue(player, "PlayerCombatState")
                               ?? GetPropertyValue(player, "CombatState");
        if (playerCombatState is null)
        {
            yield break;
        }

        var handPile = GetPropertyValue(playerCombatState, "Hand");
        if (handPile is null)
        {
            yield break;
        }

        foreach (var card in GetEnumerableProperty(handPile, "Cards"))
        {
            yield return card;
        }
    }

    private List<CardDecision> AnalyzeHandCards(IReadOnlyList<object> handCards, ISet<int> failedCardIds, object? combatState, object player)
    {
        var decisions = new List<CardDecision>(handCards.Count);

        foreach (var card in handCards)
        {
            var id = GetObjectId(card);
            if (failedCardIds.Contains(id))
            {
                continue;
            }

            var decision = AnalyzeCardSafely(card, handCards, combatState, player);
            if (decision is null)
            {
                continue;
            }
            
            decisions.Add(decision);
        }

        return decisions;
    }

    private CardDecision? ChooseCard(IReadOnlyList<CardDecision> decisions)
    {
        CardDecision? best = null;

        foreach (var decision in decisions)
        {
            if (!decision.IsPlayable)
            {
                continue;
            }

            if (best is null
                || decision.Score > best.Score
                || (decision.Score == best.Score && decision.EstimatedDamage > best.EstimatedDamage))
            {
                best = decision;
            }
        }

        return best;
    }

    private CardDecision? AnalyzeCardSafely(object card, IReadOnlyList<object> handCards, object? combatState, object player)
    {
        try
        {
            return AnalyzeCard(card, handCards, combatState, player);
        }
        catch (Exception exception)
        {
            var cardName = ReadCardName(card);
            var description = DescribeException(exception);
            Log.Info($"AutoBattler: failed to analyze {cardName}: {description}");
            EnqueueDebugLine($"Analyze failed for {cardName}: {description}");
            return null;
        }
    }

    private CardDecision AnalyzeCard(object card, IReadOnlyList<object> handCards, object? combatState, object player)
    {
        var profile = DescribeCard(card);
        var reasons = new List<string>();
        var enemies = BuildEnemyProfiles(combatState);
        var playerHp = ReadPlayerCurrentHp(player);
        var playerBlock = ReadPlayerCurrentBlock(player);
        var playerPowers = ReadPlayerPowerProfiles(player).ToList();
        var incomingThreat = enemies.Sum(enemy => enemy.Threat);
        var targetProfile = ResolveTarget(enemies, profile);
        var target = targetProfile?.Creature;

        var score = 0;
        var category = "utility";

        if (!profile.IsPlayable)
        {
            return new CardDecision
            {
                Card = card,
                CardName = profile.Name,
                Target = null,
                Score = int.MinValue,
                ImmediateMitigation = 0,
                EnergyCost = profile.EnergyCost,
                EstimatedDamage = profile.EstimatedDamage,
                EstimatedBlock = profile.EstimatedBlock,
                EstimatedWeak = profile.EstimatedWeak,
                EstimatedVulnerable = profile.EstimatedVulnerable,
                EstimatedPoison = profile.EstimatedPoison,
                EstimatedDraw = profile.EstimatedDraw,
                IsPlayable = false,
                Category = "unplayable",
                Reasoning = "Card is not currently playable."
            };
        }

        if (profile.NeedsTarget && target is null)
        {
            return new CardDecision
            {
                Card = card,
                CardName = profile.Name,
                Target = null,
                Score = int.MinValue + 1,
                ImmediateMitigation = 0,
                EnergyCost = profile.EnergyCost,
                EstimatedDamage = profile.EstimatedDamage,
                EstimatedBlock = profile.EstimatedBlock,
                EstimatedWeak = profile.EstimatedWeak,
                EstimatedVulnerable = profile.EstimatedVulnerable,
                EstimatedPoison = profile.EstimatedPoison,
                EstimatedDraw = profile.EstimatedDraw,
                IsPlayable = false,
                Category = "no-target",
                Reasoning = "Card needs a target but no valid target was found."
            };
        }

        if (profile.IsPower)
        {
            score += _policy.BasePowerScore;
            category = "power";
            reasons.Add($"base power +{_policy.BasePowerScore}");
        }
        else if (profile.EstimatedWeak > 0 || profile.EstimatedVulnerable > 0 || profile.EstimatedPoison > 0)
        {
            score += _policy.BaseDebuffScore;
            category = "debuff";
            reasons.Add($"base debuff +{_policy.BaseDebuffScore}");
        }
        else if (profile.EstimatedBlock > 0 || profile.GainsBlock)
        {
            score += _policy.BaseBlockScore;
            category = "block";
            reasons.Add($"base defense +{_policy.BaseBlockScore}");
        }
        else if (profile.EstimatedDamage > 0 || profile.IsAttack)
        {
            score += _policy.BaseAttackScore;
            category = "attack";
            reasons.Add($"base attack +{_policy.BaseAttackScore}");
        }
        else if (profile.IsSkill)
        {
            score += _policy.BaseSkillScore;
            category = "skill";
            reasons.Add($"base skill +{_policy.BaseSkillScore}");
        }
        else
        {
            score += _policy.BaseUtilityScore;
            reasons.Add($"base utility +{_policy.BaseUtilityScore}");
        }

        var triggeredBlock = EstimateTriggeredBlockFromPowers(profile, playerPowers);
        var totalBlockGain = profile.EstimatedBlock + triggeredBlock;
        var lethalThreatPrevention = EstimateLethalThreatPrevention(profile, targetProfile, enemies);
        var debuffThreatReduction = EstimateThreatReductionFromCard(profile, targetProfile);
        var incomingAfterOffense = Math.Max(0, incomingThreat - lethalThreatPrevention - debuffThreatReduction);
        var blockMitigation = Math.Min(Math.Max(0, incomingAfterOffense - playerBlock), totalBlockGain);
        var totalImmediateMitigation = lethalThreatPrevention + debuffThreatReduction + blockMitigation;
        var remainingThreatAfterCard = Math.Max(0, incomingThreat - playerBlock - totalImmediateMitigation);
        var otherAttackDamage = handCards
            .Where(candidate => !ReferenceEquals(candidate, card))
            .Select(EstimateCardDamage)
            .Where(damage => damage > 0)
            .Sum();

        if (profile.EstimatedDamage > 0)
        {
            var bonus = Math.Min(profile.EstimatedDamage * _policy.DamageScorePerPoint, _policy.DamageScoreCap);
            score += bonus;
            reasons.Add($"damage {profile.EstimatedDamage} => +{bonus}");
        }

        if (totalImmediateMitigation > 0)
        {
            var bonus = Math.Min(totalImmediateMitigation * _policy.MitigationScorePerPoint, _policy.MitigationScoreCap);
            score += bonus;
            reasons.Add($"mitigation {totalImmediateMitigation} => +{bonus}");
        }

        if (profile.EstimatedBlock > 0 || triggeredBlock > 0)
        {
            var blockBonus = Math.Min(totalBlockGain * _policy.BlockScorePerPoint, _policy.BlockScoreCap);
            var defenseNeed = EvaluateDefenseNeed(incomingAfterOffense, playerHp, playerBlock);
            score += blockBonus;
            score += defenseNeed;
            reasons.Add($"block {totalBlockGain} => +{blockBonus}");
            if (defenseNeed > 0)
            {
                reasons.Add($"survival pressure => +{defenseNeed}");
            }
            if (incomingThreat <= playerBlock && lethalThreatPrevention == 0 && debuffThreatReduction == 0)
            {
                score -= _policy.CoveredThreatPenalty;
                reasons.Add($"existing block already covers damage => -{_policy.CoveredThreatPenalty}");
            }
        }

        if (profile.EstimatedDamage > 0 && targetProfile is not null && IsKillable(targetProfile.Creature, profile.EstimatedDamage))
        {
            score += _policy.LethalBonus;
            reasons.Add($"lethal on {targetProfile.Name} => +{_policy.LethalBonus}");
        }

        if (profile.EstimatedWeak > 0)
        {
            var weakBonus = _policy.WeakBaseBonus + Math.Min(_policy.WeakBonusCap, debuffThreatReduction * _policy.WeakThreatMultiplier);
            score += weakBonus;
            reasons.Add($"weak cuts threat => +{weakBonus}");
        }

        if (profile.EstimatedVulnerable > 0)
        {
            var vulnerableBonus = _policy.VulnerableBaseBonus + Math.Min(_policy.VulnerableBonusCap, otherAttackDamage * _policy.VulnerableSynergyMultiplier);
            score += vulnerableBonus;
            reasons.Add($"vulnerable sets up damage => +{vulnerableBonus}");
        }

        if (profile.EstimatedPoison > 0)
        {
            var poisonBonus = _policy.PoisonBaseBonus + Math.Min(_policy.PoisonBonusCap, profile.EstimatedPoison * _policy.PoisonPerStackBonus);
            score += poisonBonus;
            reasons.Add($"poison setup => +{poisonBonus}");
        }

        if (profile.EstimatedDraw > 0)
        {
            var drawBonus = Math.Min(_policy.DrawBonusCap, profile.EstimatedDraw * _policy.DrawBonusPerCard);
            score += drawBonus;
            reasons.Add($"draw {profile.EstimatedDraw} => +{drawBonus}");
        }

        if (profile.IsPower)
        {
            var powerBonus = EstimatePowerSetupValue(profile, incomingThreat, remainingThreatAfterCard, otherAttackDamage);
            score += powerBonus;
            reasons.Add($"power setup => {(powerBonus >= 0 ? "+" : string.Empty)}{powerBonus}");
        }

        if (profile.IsXCost)
        {
            score += _policy.XCostBonus;
            reasons.Add($"x-cost flexibility => +{_policy.XCostBonus}");
        }

        if (profile.EnergyCost >= 2 && totalImmediateMitigation == 0 && !profile.IsPower)
        {
            var penalty = profile.EnergyCost * _policy.ExpensiveNoTempoPenaltyPerEnergy;
            score -= penalty;
            reasons.Add($"expensive card without tempo => -{penalty}");
        }

        if (incomingThreat > playerHp + playerBlock && totalImmediateMitigation == 0 && !profile.IsPower)
        {
            score -= _policy.NoMitigationUnderLethalPenalty;
            reasons.Add($"lethal pressure with no mitigation => -{_policy.NoMitigationUnderLethalPenalty}");
        }

        if (profile.IsPower && remainingThreatAfterCard > Math.Max(0, playerHp - 8))
        {
            score -= _policy.GreedyPowerPenalty;
            reasons.Add($"setup too greedy under threat => -{_policy.GreedyPowerPenalty}");
        }

        if (profile.RuleText.Contains("FORM")
            || profile.RuleText.Contains("STANCE")
            || profile.RuleText.Contains("SHROUD")
            || profile.RuleText.Contains("WRAITH"))
        {
            score += _policy.ScalingKeywordBonus;
            reasons.Add($"high-value scaling keyword => +{_policy.ScalingKeywordBonus}");
        }

        if ((profile.EstimatedBlock > 0 || profile.GainsBlock) && incomingThreat <= playerBlock && totalImmediateMitigation <= totalBlockGain)
        {
            score -= _policy.DefenseOverkillPenalty;
            reasons.Add($"defense is overkill this turn => -{_policy.DefenseOverkillPenalty}");
        }

        return new CardDecision
        {
            Card = card,
            CardName = profile.Name,
            Target = target,
            Score = score,
            ImmediateMitigation = totalImmediateMitigation,
            EnergyCost = profile.EnergyCost,
            EstimatedDamage = profile.EstimatedDamage,
            EstimatedBlock = profile.EstimatedBlock,
            EstimatedWeak = profile.EstimatedWeak,
            EstimatedVulnerable = profile.EstimatedVulnerable,
            EstimatedPoison = profile.EstimatedPoison,
            EstimatedDraw = profile.EstimatedDraw,
            IsPlayable = true,
            Category = category,
            Reasoning = reasons.Count > 0 ? string.Join("; ", reasons) : "No specific heuristic fired."
        };
    }

    private void SyncLatestHandScores(IEnumerable<CardDecision> decisions)
    {
        _latestHandScores.Clear();
        foreach (var decision in decisions)
        {
            _latestHandScores[GetObjectId(decision.Card)] = decision;
        }
    }

    private void RefreshLiveHandAnalysis(object? combatState)
    {
        var player = SelectControlledPlayer(combatState);
        if (player is null)
        {
            _latestHandScores.Clear();
            RefreshHandScoreOverlays();
            return;
        }

        var handCards = ReadHandCards(player).ToList();
        if (handCards.Count == 0)
        {
            _latestHandScores.Clear();
            RefreshHandScoreOverlays();
            return;
        }

        var decisions = AnalyzeHandCards(handCards, new HashSet<int>(), combatState, player);
        SyncLatestHandScores(decisions);
        RefreshHandScoreOverlays();
    }

    private void LogDecisionSlate(IReadOnlyList<CardDecision> decisions, CardDecision chosenDecision, string targetName)
    {
        var topDecisions = decisions
            .Where(decision => decision.IsPlayable)
            .OrderByDescending(decision => decision.Score)
            .ThenByDescending(decision => decision.EstimatedDamage)
            .Take(Math.Max(1, _policy.DebugTopDecisionCount))
            .ToList();

        if (topDecisions.Count == 0)
        {
            EnqueueDebugLine("No playable cards scored this step.");
            return;
        }

        EnqueueDebugLine($"Chosen: {chosenDecision.CardName} [{chosenDecision.Category}] {chosenDecision.Score} -> {targetName}");
        foreach (var decision in topDecisions)
        {
            EnqueueDebugLine($"  {decision.CardName}: {decision.Score} [{decision.Category}] {decision.Reasoning}");
        }
    }

    private void AppendCardDecisionTrace(
        IReadOnlyList<CardDecision> candidates,
        CardDecision chosenDecision,
        string targetName,
        bool succeeded,
        CombatSnapshot before,
        CombatSnapshot after)
    {
        if (string.IsNullOrWhiteSpace(_tracePath))
        {
            return;
        }

        try
        {
            var combatState = _combatManager?.DebugOnlyGetState();
            var player = SelectControlledPlayer(combatState);
            var envelope = new DecisionTraceEnvelope
            {
                TraceSchemaVersion = CurrentTraceSchemaVersion,
                TraceSessionId = _traceSessionId,
                TimestampUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ActionType = "card",
                AiDisplayName = _policy.DisplayName,
                RoundNumber = _lastRoundNumber,
                PlayerName = player is null ? "Unknown" : ReadPlayerName(player),
                IncomingThreat = EstimateIncomingThreat(combatState),
                ChosenName = chosenDecision.CardName,
                ChosenCategory = chosenDecision.Category,
                ChosenScore = chosenDecision.Score,
                TargetName = targetName,
                Reasoning = chosenDecision.Reasoning,
                Succeeded = succeeded,
                ResultSummary = BuildCardResultSummary(chosenDecision, succeeded, before, after),
                Before = before,
                After = after,
                Candidates = candidates.Select(candidate => new DecisionTraceItem
                {
                    CardName = candidate.CardName,
                    Category = candidate.Category,
                    Score = candidate.Score,
                    IsPlayable = candidate.IsPlayable,
                    EnergyCost = candidate.EnergyCost,
                    EstimatedDamage = candidate.EstimatedDamage,
                    EstimatedBlock = candidate.EstimatedBlock,
                    EstimatedWeak = candidate.EstimatedWeak,
                    EstimatedVulnerable = candidate.EstimatedVulnerable,
                    EstimatedPoison = candidate.EstimatedPoison,
                    EstimatedDraw = candidate.EstimatedDraw,
                    ImmediateMitigation = candidate.ImmediateMitigation,
                    Reasoning = candidate.Reasoning
                }).ToList()
            };

            var json = JsonSerializer.Serialize(envelope);
            File.AppendAllText(_tracePath, json + System.Environment.NewLine);
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: failed to append decision trace: {DescribeException(exception)}");
        }
    }

    private static string BuildCardResultSummary(CardDecision chosenDecision, bool succeeded, CombatSnapshot before, CombatSnapshot after)
    {
        if (!succeeded)
        {
            return "Card failed to resolve.";
        }

        var hpDelta = after.PlayerHp - before.PlayerHp;
        var blockDelta = after.PlayerBlock - before.PlayerBlock;
        var energyDelta = after.PlayerEnergy - before.PlayerEnergy;
        var threatDelta = before.IncomingThreat - after.IncomingThreat;
        return $"{chosenDecision.CardName}: hp {hpDelta:+#;-#;0}, block {blockDelta:+#;-#;0}, energy {energyDelta:+#;-#;0}, threat {threatDelta:+#;-#;0}, hand {before.HandSize}->{after.HandSize}";
    }

    private CombatSnapshot CaptureCombatSnapshot(object? player, object? combatState, int handSize)
    {
        return new CombatSnapshot
        {
            PlayerHp = player is null ? 0 : ReadPlayerCurrentHp(player),
            PlayerMaxHp = player is null ? 0 : ReadPlayerMaxHp(player),
            PlayerBlock = player is null ? 0 : ReadPlayerCurrentBlock(player),
            PlayerEnergy = player is null ? 0 : ReadPlayerCurrentEnergy(player),
            HandSize = handSize,
            FilledPotionSlots = player is null ? 0 : GetLivePotionHoldersForPlayer(player).Count(ReadPotionHolderHasPotion),
            IncomingThreat = EstimateIncomingThreat(combatState),
            LivingEnemies = BuildEnemyProfiles(combatState).Count(enemy => enemy.IsAlive)
        };
    }

    private bool ShouldSeekEmergencyPotion(object player, object? combatState, IReadOnlyList<CardDecision> decisions)
    {
        var incomingThreat = EstimateIncomingThreat(combatState);
        if (incomingThreat <= 0)
        {
            return false;
        }

        var playerHp = ReadPlayerCurrentHp(player);
        var playerBlock = ReadPlayerCurrentBlock(player);
        var handMitigationPotential = decisions
            .Where(decision => decision.IsPlayable)
            .Sum(decision => Math.Max(0, decision.ImmediateMitigation));
        var survivalGap = incomingThreat - playerBlock - playerHp;

        if (survivalGap > 0 && handMitigationPotential < survivalGap)
        {
            return true;
        }

        return playerHp <= _policy.DefenseNeedLowHpHighThreshold
               && incomingThreat > playerBlock + handMitigationPotential;
    }

    private async Task<bool> TryUseBestPotionAsync(
        PotionDecisionPhase phase,
        object player,
        object? combatState,
        IReadOnlyList<object> handCards,
        IReadOnlyList<CardDecision> cardDecisions)
    {
        var potionDecisions = AnalyzePotionHolders(player, combatState, handCards, cardDecisions, phase);
        if (potionDecisions.Count == 0)
        {
            return false;
        }

        var chosenDecision = potionDecisions
            .Where(decision => decision.IsUsable)
            .OrderByDescending(decision => decision.Score)
            .ThenByDescending(decision => decision.ImmediateMitigation)
            .ThenByDescending(decision => decision.EstimatedDamage)
            .FirstOrDefault();

        if (chosenDecision is null)
        {
            return false;
        }

        var threshold = phase == PotionDecisionPhase.Emergency
            ? _policy.PotionEmergencyThreshold
            : _policy.PotionUseThreshold;
        if (chosenDecision.Score < threshold)
        {
            EnqueueDebugLine($"Hold potion: {chosenDecision.PotionName} best score {chosenDecision.Score} ({phase}).");
            return false;
        }

        var targetName = chosenDecision.Target is null ? "no target" : ReadCreatureName(chosenDecision.Target);
        var snapshotBefore = CaptureCombatSnapshot(player, combatState, handCards.Count);
        LogPotionSlate(potionDecisions, chosenDecision, targetName, phase);

        var used = await TryUsePotionAsync(chosenDecision, player);
        var snapshotAfter = CaptureCombatSnapshot(player, _combatManager?.DebugOnlyGetState(), ReadHandCards(player).Count());
        AppendPotionDecisionTrace(potionDecisions, chosenDecision, targetName, phase, used, snapshotBefore, snapshotAfter);
        if (used)
        {
            EnqueueDebugLine($"Used potion {chosenDecision.PotionName} [{chosenDecision.Category}] -> {targetName}.");
        }
        else
        {
            EnqueueDebugLine($"Potion failed: {chosenDecision.PotionName}.");
        }

        return used;
    }

    private List<PotionDecision> AnalyzePotionHolders(
        object player,
        object? combatState,
        IReadOnlyList<object> handCards,
        IReadOnlyList<CardDecision> cardDecisions,
        PotionDecisionPhase phase)
    {
        var decisions = new List<PotionDecision>();
        foreach (var holder in GetLivePotionHoldersForPlayer(player))
        {
            if (!ReadPotionHolderHasPotion(holder) || ResolvePotionModel(holder) is null)
            {
                continue;
            }

            var decision = AnalyzePotionSafely(holder, player, combatState, handCards, cardDecisions, phase);
            if (decision is not null)
            {
                decisions.Add(decision);
            }
        }

        return decisions;
    }

    private PotionDecision? AnalyzePotionSafely(
        object holder,
        object player,
        object? combatState,
        IReadOnlyList<object> handCards,
        IReadOnlyList<CardDecision> cardDecisions,
        PotionDecisionPhase phase)
    {
        try
        {
            return AnalyzePotion(holder, player, combatState, handCards, cardDecisions, phase);
        }
        catch (Exception exception)
        {
            var potionName = ReadPotionName(ResolvePotionModel(holder));
            var description = DescribeException(exception);
            Log.Info($"AutoBattler: failed to analyze potion {potionName}: {description}");
            EnqueueDebugLine($"Potion analyze failed for {potionName}: {description}");
            return null;
        }
    }

    private PotionDecision AnalyzePotion(
        object holder,
        object player,
        object? combatState,
        IReadOnlyList<object> handCards,
        IReadOnlyList<CardDecision> cardDecisions,
        PotionDecisionPhase phase)
    {
        var profile = DescribePotion(holder);
        var reasons = new List<string>();
        var enemies = BuildEnemyProfiles(combatState);
        var playerHp = ReadPlayerCurrentHp(player);
        var playerMaxHp = ReadPlayerMaxHp(player);
        var playerBlock = ReadPlayerCurrentBlock(player);
        var missingHp = Math.Max(0, playerMaxHp - playerHp);
        var incomingThreat = enemies.Sum(enemy => enemy.Threat);
        var playableCardCount = cardDecisions.Count(decision => decision.IsPlayable);
        var handMitigationPotential = cardDecisions
            .Where(decision => decision.IsPlayable)
            .Sum(decision => Math.Max(0, decision.ImmediateMitigation));
        var currentEnergy = ReadPlayerCurrentEnergy(player);
        var drawPileCount = ReadPlayerDrawPileCount(player);
        var targetProfile = ResolvePotionTarget(enemies, profile);
        var target = targetProfile?.Creature;

        if (!profile.IsUsable)
        {
            return new PotionDecision
            {
                Holder = holder,
                Model = profile.Model,
                PotionName = profile.Name,
                Target = null,
                Score = int.MinValue,
                ImmediateMitigation = 0,
                EstimatedDamage = profile.EstimatedDamage,
                IsUsable = false,
                Category = "empty",
                Reasoning = "Potion slot is empty or unusable."
            };
        }

        if (profile.NeedsTarget && target is null)
        {
            return new PotionDecision
            {
                Holder = holder,
                Model = profile.Model,
                PotionName = profile.Name,
                Target = null,
                Score = int.MinValue + 1,
                ImmediateMitigation = 0,
                EstimatedDamage = profile.EstimatedDamage,
                IsUsable = false,
                Category = "no-target",
                Reasoning = "Potion needs a target but no useful target was found."
            };
        }

        var score = _policy.PotionBaseUtilityScore;
        reasons.Add($"base potion +{_policy.PotionBaseUtilityScore}");

        var offenseContribution = 0;
        var defenseContribution = 0;
        var resourceContribution = 0;
        var buffContribution = 0;

        var lethalThreatPrevention = EstimatePotionLethalThreatPrevention(profile, targetProfile, enemies);
        var debuffThreatReduction = EstimateThreatReductionFromPotion(profile, targetProfile);
        var blockMitigation = Math.Min(Math.Max(0, incomingThreat - playerBlock - lethalThreatPrevention - debuffThreatReduction), profile.EstimatedBlock);
        var healValue = Math.Min(missingHp, profile.EstimatedHeal);
        var totalImmediateMitigation = lethalThreatPrevention + debuffThreatReduction + blockMitigation + healValue;

        if (profile.EstimatedDamage > 0)
        {
            var bonus = Math.Min(profile.EstimatedDamage * _policy.DamageScorePerPoint, _policy.DamageScoreCap);
            offenseContribution += bonus;
            reasons.Add($"potion damage {profile.EstimatedDamage} => +{bonus}");
        }

        if (lethalThreatPrevention > 0)
        {
            offenseContribution += _policy.PotionLethalBonus;
            reasons.Add($"potion lethal threat prevention => +{_policy.PotionLethalBonus}");
        }

        if (totalImmediateMitigation > 0)
        {
            var bonus = Math.Min(totalImmediateMitigation * _policy.PotionMitigationPerPoint, _policy.PotionMitigationCap);
            defenseContribution += bonus;
            reasons.Add($"potion mitigation {totalImmediateMitigation} => +{bonus}");
        }

        if (profile.EstimatedBlock > 0)
        {
            var bonus = Math.Min(profile.EstimatedBlock * _policy.PotionBlockPerPoint, _policy.PotionBlockCap);
            defenseContribution += bonus;
            reasons.Add($"potion block {profile.EstimatedBlock} => +{bonus}");
        }

        if (healValue > 0)
        {
            var bonus = Math.Min(healValue * _policy.PotionHealPerPoint, _policy.PotionHealCap);
            defenseContribution += bonus;
            reasons.Add($"potion heal {healValue} => +{bonus}");
        }

        if (profile.EstimatedDraw > 0 && drawPileCount > 0)
        {
            var bonus = Math.Min(profile.EstimatedDraw * _policy.PotionDrawPerCard, _policy.PotionDrawCap);
            if (playableCardCount == 0)
            {
                bonus += _policy.PotionNoPlayableResourceBonus;
            }

            resourceContribution += bonus;
            reasons.Add($"potion draw {profile.EstimatedDraw} => +{bonus}");
        }

        if (profile.EstimatedEnergy > 0)
        {
            var bonus = profile.EstimatedEnergy * _policy.PotionEnergyPerPoint;
            if (playableCardCount == 0 || currentEnergy <= 0)
            {
                bonus += _policy.PotionNoPlayableResourceBonus;
            }

            resourceContribution += bonus;
            reasons.Add($"potion energy {profile.EstimatedEnergy} => +{bonus}");
        }

        if (profile.EstimatedStrength > 0 || profile.EstimatedDexterity > 0)
        {
            var buffAmount = Math.Max(profile.EstimatedStrength, profile.EstimatedDexterity);
            var bonus = _policy.PotionBuffBonus + buffAmount * 24;
            if (phase == PotionDecisionPhase.Fallback && incomingThreat == 0)
            {
                bonus += 40;
            }

            buffContribution += bonus;
            reasons.Add($"potion buff {buffAmount} => +{bonus}");
        }

        if (phase == PotionDecisionPhase.Emergency && handMitigationPotential >= Math.Max(1, incomingThreat - playerHp - playerBlock))
        {
            score -= _policy.PotionHoldIfCardsSolveThreatPenalty;
            reasons.Add($"cards already cover the emergency => -{_policy.PotionHoldIfCardsSolveThreatPenalty}");
        }

        if (phase == PotionDecisionPhase.Emergency && defenseContribution == 0 && offenseContribution == 0 && resourceContribution == 0)
        {
            score -= _policy.PotionUseThreshold;
            reasons.Add($"emergency phase rejects low-impact potion => -{_policy.PotionUseThreshold}");
        }

        if (phase == PotionDecisionPhase.Fallback && playableCardCount > 0 && resourceContribution == 0 && defenseContribution == 0)
        {
            score -= _policy.PotionHoldIfCardsSolveThreatPenalty;
            reasons.Add($"hand still has actions; keep potion => -{_policy.PotionHoldIfCardsSolveThreatPenalty}");
        }

        var rarityPenalty = GetPotionRarityPenalty(profile);
        if (rarityPenalty > 0)
        {
            score -= rarityPenalty;
            reasons.Add($"rarity conservation => -{rarityPenalty}");
        }

        score += offenseContribution + defenseContribution + resourceContribution + buffContribution;
        var category = "utility";
        var highestContribution = Math.Max(Math.Max(offenseContribution, defenseContribution), Math.Max(resourceContribution, buffContribution));
        if (highestContribution == offenseContribution && offenseContribution > 0)
        {
            category = "offense";
        }
        else if (highestContribution == defenseContribution && defenseContribution > 0)
        {
            category = "defense";
        }
        else if (highestContribution == resourceContribution && resourceContribution > 0)
        {
            category = "resource";
        }
        else if (highestContribution == buffContribution && buffContribution > 0)
        {
            category = "buff";
        }

        return new PotionDecision
        {
            Holder = holder,
            Model = profile.Model,
            PotionName = profile.Name,
            Target = target,
            Score = score,
            ImmediateMitigation = totalImmediateMitigation,
            EstimatedDamage = profile.EstimatedDamage,
            IsUsable = true,
            Category = category,
            Reasoning = reasons.Count > 0 ? string.Join("; ", reasons) : "No specific potion heuristic fired."
        };
    }

    private async Task<bool> TryUsePotionAsync(PotionDecision decision, object player)
    {
        var holdersBefore = GetLivePotionHoldersForPlayer(player).ToList();
        var filledCountBefore = holdersBefore.Count(ReadPotionHolderHasPotion);

        try
        {
            var used = decision.Target is null
                ? await InvokeUntargetedPotionAsync(decision.Holder, decision.Model)
                : await InvokeTargetedPotionAsync(decision.Holder, decision.Model, decision.Target);
            if (!used)
            {
                return false;
            }

            await Task.Delay(200);
            var filledCountAfter = GetLivePotionHoldersForPlayer(player).Count(ReadPotionHolderHasPotion);
            var consumed = filledCountAfter < filledCountBefore || !ReadPotionHolderHasPotion(decision.Holder);
            Log.Info(
                consumed
                    ? $"AutoBattler: potion resolved successfully. filled slots {filledCountBefore} -> {filledCountAfter}"
                    : $"AutoBattler: potion did not consume a slot. filled slots still {filledCountAfter}");
            return consumed;
        }
        catch (TargetInvocationException exception)
        {
            var inner = exception.InnerException ?? exception;
            Log.Info($"AutoBattler: potion use threw {inner.GetType().Name}: {inner.Message}");
            EnqueueDebugLine($"Potion threw {DescribeException(inner)}");
            return false;
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: potion use failed with {exception.GetType().Name}: {exception.Message}");
            EnqueueDebugLine($"Potion failed: {DescribeException(exception)}");
            return false;
        }
    }

    private static async Task<bool> InvokeUntargetedPotionAsync(object holder, object model)
    {
        var holderType = holder.GetType();
        var usePotionMethod = holderType.GetMethod("UsePotion", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (usePotionMethod is not null && usePotionMethod.GetParameters().Length == 0)
        {
            var result = usePotionMethod.Invoke(holder, null);
            if (result is Task task)
            {
                await task;
            }

            return true;
        }

        var enqueueMethod = model.GetType().GetMethod("EnqueueManualUse", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (enqueueMethod is not null && enqueueMethod.GetParameters().Length == 0)
        {
            var result = enqueueMethod.Invoke(model, null);
            if (result is Task task)
            {
                await task;
            }

            return true;
        }

        return false;
    }

    private static bool CanPlayCardNow(object card)
    {
        if (TryInvokeBool(card, "CanPlay", Array.Empty<object>(), out var canPlay))
        {
            return canPlay;
        }

        if (TryInvokeBool(card, "CanPlay", new object[] { false, false }, out canPlay))
        {
            return canPlay;
        }

        return ReadCardPlayable(card);
    }

    private async Task<(bool Success, int EnergySpent, int StarsSpent)> TrySpendCardResourcesAsync(object card)
    {
        var method = card.GetType().GetMethod(
            "SpendResources",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);

        if (method is null)
        {
            Log.Info("AutoBattler: CardModel.SpendResources not found.");
            return (false, 0, 0);
        }

        try
        {
            var result = method.Invoke(card, Array.Empty<object>());
            if (result is Task task)
            {
                await task;
                var taskResult = GetPropertyValue(task, "Result");
                if (taskResult is not null)
                {
                    return (true, ReadIntProperty(taskResult, "Item1"), ReadIntProperty(taskResult, "Item2"));
                }

                return (true, 0, 0);
            }

            return result is null
                ? (true, 0, 0)
                : (true, ReadIntProperty(result, "Item1"), ReadIntProperty(result, "Item2"));
        }
        catch (TargetInvocationException exception)
        {
            var inner = exception.InnerException ?? exception;
            Log.Info($"AutoBattler: SpendResources threw {inner.GetType().Name}: {inner.Message}");
            EnqueueDebugLine($"SpendResources threw {DescribeException(inner)}");
            return (false, 0, 0);
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: SpendResources failed with {exception.GetType().Name}: {exception.Message}");
            EnqueueDebugLine($"SpendResources failed: {DescribeException(exception)}");
            return (false, 0, 0);
        }
    }

    private async Task<bool> InvokeTargetedPotionAsync(object holder, object model, object targetCreature)
    {
        var targetNode = FindSceneNodeForCombatTarget(targetCreature);
        if (targetNode is null)
        {
            Log.Info($"AutoBattler: unable to resolve scene node for potion target {ReadCreatureName(targetCreature)}.");
            return false;
        }

        var primed = await InvokeUntargetedPotionAsync(holder, model);
        if (!primed)
        {
            return false;
        }

        await Task.Delay(80);
        var targetMethod = holder.GetType()
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .FirstOrDefault(method => string.Equals(method.Name, "TargetNode", StringComparison.Ordinal));
        if (targetMethod is null)
        {
            return false;
        }

        var arguments = BuildTargetNodeArguments(targetMethod, targetNode);
        if (arguments is null)
        {
            return false;
        }

        var result = targetMethod.Invoke(holder, arguments);
        if (result is Task task)
        {
            await task;
        }

        return true;
    }

    private static object?[]? BuildTargetNodeArguments(MethodInfo method, Node targetNode)
    {
        var parameters = method.GetParameters();
        if (parameters.Length == 0 || !parameters[0].ParameterType.IsAssignableFrom(targetNode.GetType()))
        {
            return null;
        }

        if (parameters.Length == 1)
        {
            return new object?[] { targetNode };
        }

        if (parameters.Length == 2 && parameters[1].ParameterType == typeof(bool))
        {
            return new object?[] { targetNode, false };
        }

        return null;
    }

    private void LogPotionSlate(IReadOnlyList<PotionDecision> decisions, PotionDecision chosenDecision, string targetName, PotionDecisionPhase phase)
    {
        var topDecisions = decisions
            .Where(decision => decision.IsUsable)
            .OrderByDescending(decision => decision.Score)
            .ThenByDescending(decision => decision.ImmediateMitigation)
            .ThenByDescending(decision => decision.EstimatedDamage)
            .Take(Math.Max(1, _policy.DebugTopDecisionCount))
            .ToList();

        EnqueueDebugLine($"Potion {phase}: {chosenDecision.PotionName} [{chosenDecision.Category}] {chosenDecision.Score} -> {targetName}");
        foreach (var decision in topDecisions)
        {
            EnqueueDebugLine($"  {decision.PotionName}: {decision.Score} [{decision.Category}] {decision.Reasoning}");
        }
    }

    private void AppendPotionDecisionTrace(
        IReadOnlyList<PotionDecision> candidates,
        PotionDecision chosenDecision,
        string targetName,
        PotionDecisionPhase phase,
        bool succeeded,
        CombatSnapshot before,
        CombatSnapshot after)
    {
        if (string.IsNullOrWhiteSpace(_tracePath))
        {
            return;
        }

        try
        {
            var combatState = _combatManager?.DebugOnlyGetState();
            var player = SelectControlledPlayer(combatState);
            var envelope = new
            {
                TraceSchemaVersion = CurrentTraceSchemaVersion,
                TraceSessionId = _traceSessionId,
                TimestampUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ActionType = "potion",
                Phase = phase.ToString(),
                AiDisplayName = _policy.DisplayName,
                RoundNumber = _lastRoundNumber,
                PlayerName = player is null ? "Unknown" : ReadPlayerName(player),
                IncomingThreat = EstimateIncomingThreat(combatState),
                ChosenName = chosenDecision.PotionName,
                ChosenCategory = chosenDecision.Category,
                ChosenScore = chosenDecision.Score,
                TargetName = targetName,
                Reasoning = chosenDecision.Reasoning,
                Succeeded = succeeded,
                ResultSummary = BuildPotionResultSummary(chosenDecision, succeeded, before, after),
                Before = before,
                After = after,
                Candidates = candidates.Select(candidate => new
                {
                    PotionName = candidate.PotionName,
                    Category = candidate.Category,
                    Score = candidate.Score,
                    IsUsable = candidate.IsUsable,
                    ImmediateMitigation = candidate.ImmediateMitigation,
                    EstimatedDamage = candidate.EstimatedDamage,
                    Reasoning = candidate.Reasoning
                }).ToList()
            };

            var json = JsonSerializer.Serialize(envelope);
            File.AppendAllText(_tracePath, json + System.Environment.NewLine);
        }
        catch (Exception exception)
        {
            Log.Info($"AutoBattler: failed to append potion trace: {DescribeException(exception)}");
        }
    }

    private static string BuildPotionResultSummary(PotionDecision chosenDecision, bool succeeded, CombatSnapshot before, CombatSnapshot after)
    {
        if (!succeeded)
        {
            return "Potion failed to resolve.";
        }

        var hpDelta = after.PlayerHp - before.PlayerHp;
        var blockDelta = after.PlayerBlock - before.PlayerBlock;
        var energyDelta = after.PlayerEnergy - before.PlayerEnergy;
        var threatDelta = before.IncomingThreat - after.IncomingThreat;
        return $"{chosenDecision.PotionName}: hp {hpDelta:+#;-#;0}, block {blockDelta:+#;-#;0}, energy {energyDelta:+#;-#;0}, threat {threatDelta:+#;-#;0}, potions {before.FilledPotionSlots}->{after.FilledPotionSlots}";
    }

    private static EnemyProfile? ResolveTarget(IReadOnlyList<EnemyProfile> enemies, CardProfile profile)
    {
        if (!profile.NeedsTarget)
        {
            return null;
        }

        var validTargets = enemies.Where(enemy => enemy.IsAlive).ToList();
        if (validTargets.Count == 0)
        {
            return null;
        }

        var killable = validTargets
            .Where(enemy => profile.EstimatedDamage > 0 && enemy.EffectiveHp > 0 && enemy.EffectiveHp <= profile.EstimatedDamage)
            .OrderByDescending(enemy => enemy.Threat)
            .ThenBy(enemy => enemy.EffectiveHp)
            .FirstOrDefault();

        if (killable is not null)
        {
            return killable;
        }

        if (profile.EstimatedWeak > 0)
        {
            return validTargets
                .OrderByDescending(enemy => enemy.Threat)
                .ThenBy(enemy => enemy.EffectiveHp)
                .FirstOrDefault();
        }

        if (profile.EstimatedPoison > 0 || profile.EstimatedVulnerable > 0)
        {
            return validTargets
                .OrderByDescending(enemy => enemy.EffectiveHp + enemy.Threat)
                .FirstOrDefault();
        }

        return validTargets
            .OrderByDescending(enemy => enemy.Threat)
            .ThenBy(enemy => enemy.EffectiveHp)
            .FirstOrDefault();
    }

    private static EnemyProfile? ResolvePotionTarget(IReadOnlyList<EnemyProfile> enemies, PotionProfile profile)
    {
        if (!profile.NeedsTarget || !profile.TargetsEnemy)
        {
            return null;
        }

        var validTargets = enemies.Where(enemy => enemy.IsAlive).ToList();
        if (validTargets.Count == 0)
        {
            return null;
        }

        var killable = validTargets
            .Where(enemy => profile.EstimatedDamage > 0 && enemy.EffectiveHp > 0 && enemy.EffectiveHp <= profile.EstimatedDamage)
            .OrderByDescending(enemy => enemy.Threat)
            .ThenBy(enemy => enemy.EffectiveHp)
            .FirstOrDefault();
        if (killable is not null)
        {
            return killable;
        }

        if (profile.EstimatedWeak > 0 || profile.EstimatedVulnerable > 0)
        {
            return validTargets
                .OrderByDescending(enemy => enemy.Threat)
                .ThenBy(enemy => enemy.EffectiveHp)
                .FirstOrDefault();
        }

        return validTargets
            .OrderByDescending(enemy => enemy.Threat)
            .ThenBy(enemy => enemy.EffectiveHp)
            .FirstOrDefault();
    }

    private int GetPotionRarityPenalty(PotionProfile profile)
    {
        if (profile.RarityName.Contains("Rare", StringComparison.OrdinalIgnoreCase) || profile.IsRare)
        {
            return _policy.PotionRarePenalty;
        }

        if (profile.RarityName.Contains("Uncommon", StringComparison.OrdinalIgnoreCase))
        {
            return _policy.PotionUncommonPenalty;
        }

        return _policy.PotionCommonPenalty;
    }

    private IEnumerable<object> GetLivePotionHoldersForPlayer(object player)
    {
        var seen = new HashSet<int>();
        var container = GetLivePotionContainer();
        if (container is not null)
        {
            foreach (var holder in EnumeratePotionHolders(container))
            {
                if (seen.Add(GetObjectId(holder)) && PotionHolderBelongsToPlayer(holder, player))
                {
                    yield return holder;
                }
            }
        }

        if (GetTree()?.Root is not Node root)
        {
            yield break;
        }

        foreach (var holder in FindPotionHoldersInScene(root, 10))
        {
            if (seen.Add(GetObjectId(holder)) && PotionHolderBelongsToPlayer(holder, player))
            {
                yield return holder;
            }
        }
    }

    private object? GetLivePotionContainer()
    {
        var containerType = typeof(CombatManager).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.Potions.NPotionContainer");
        var instance = containerType?.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        if (instance is not null)
        {
            return instance;
        }

        if (GetTree()?.Root is not Node root)
        {
            return null;
        }

        return FindNodeByTypeName(root, "NPotionContainer", 10)
               ?? FindNodeByTypeName(root, "PotionContainer", 10);
    }

    private static IEnumerable<object> EnumeratePotionHolders(object container)
    {
        foreach (var memberName in new[] { "PotionHolders", "_potionHolders", "Holders", "_holders" })
        {
            foreach (var holder in GetEnumerableProperty(container, memberName))
            {
                yield return holder;
            }
        }
    }

    private static IEnumerable<object> FindPotionHoldersInScene(Node node, int depthRemaining)
    {
        if (depthRemaining < 0)
        {
            yield break;
        }

        var typeName = node.GetType().FullName ?? node.GetType().Name;
        if (typeName.Contains("PotionHolder", StringComparison.OrdinalIgnoreCase))
        {
            yield return node;
        }

        if (depthRemaining == 0)
        {
            yield break;
        }

        foreach (Node child in node.GetChildren())
        {
            foreach (var nested in FindPotionHoldersInScene(child, depthRemaining - 1))
            {
                yield return nested;
            }
        }
    }

    private static Node? FindNodeByTypeName(Node node, string typeNameFragment, int depthRemaining)
    {
        var typeName = node.GetType().FullName ?? node.GetType().Name;
        if (typeName.Contains(typeNameFragment, StringComparison.OrdinalIgnoreCase))
        {
            return node;
        }

        if (depthRemaining == 0)
        {
            return null;
        }

        foreach (Node child in node.GetChildren())
        {
            var nested = FindNodeByTypeName(child, typeNameFragment, depthRemaining - 1);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool PotionHolderBelongsToPlayer(object holder, object player)
    {
        var owner = GetPropertyValue(holder, "Player")
                    ?? GetPropertyValue(holder, "_player")
                    ?? GetPropertyValue(ResolvePotionModel(holder), "Owner");
        if (owner is null)
        {
            return true;
        }

        return ObjectsMatch(owner, player) || ObjectsMatch(owner, GetPropertyValue(player, "Creature"));
    }

    private Node? FindSceneNodeForCombatTarget(object targetCreature)
    {
        return GetTree()?.Root is Node root
            ? FindSceneNodeForCombatTarget(root, targetCreature, 12)
            : null;
    }

    private static Node? FindSceneNodeForCombatTarget(Node node, object targetCreature, int depthRemaining)
    {
        if (NodeMatchesCombatTarget(node, targetCreature))
        {
            return node;
        }

        if (depthRemaining == 0)
        {
            return null;
        }

        foreach (Node child in node.GetChildren())
        {
            var nested = FindSceneNodeForCombatTarget(child, targetCreature, depthRemaining - 1);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool NodeMatchesCombatTarget(Node node, object targetCreature)
    {
        foreach (var memberName in new[] { "Creature", "Model", "CreatureModel", "DisplayedCreature", "CombatModel", "EntityModel" })
        {
            var value = GetPropertyValue(node, memberName);
            if (ObjectsMatch(value, targetCreature))
            {
                return true;
            }

            if (ObjectsMatch(GetPropertyValue(value, "Creature"), targetCreature))
            {
                return true;
            }

            if (ObjectsMatch(GetPropertyValue(value, "Model"), targetCreature))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ObjectsMatch(object? left, object? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        return ReferenceEquals(left, right) || GetObjectId(left) == GetObjectId(right);
    }

    private static bool CardNeedsTarget(object card)
    {
        var targetType = ReadTargetType(card);
        if (!string.IsNullOrWhiteSpace(targetType))
        {
            return !targetType.Contains("None", StringComparison.OrdinalIgnoreCase)
                   && !targetType.Contains("Self", StringComparison.OrdinalIgnoreCase)
                   && !targetType.Contains("AllEnemies", StringComparison.OrdinalIgnoreCase)
                   && !targetType.Contains("AllAllies", StringComparison.OrdinalIgnoreCase);
        }

        foreach (var propertyName in new[]
                 {
                     "NeedsTarget",
                     "RequiresTarget",
                     "HasTarget",
                     "MustTarget"
                 })
        {
            var value = GetPropertyValue(card, propertyName);
            if (value is bool result)
            {
                return result;
            }
        }

        var cardName = ReadCardName(card);
        return cardName.Contains("STRIKE", StringComparison.OrdinalIgnoreCase)
               || cardName.Contains("BASH", StringComparison.OrdinalIgnoreCase)
               || cardName.Contains("ATTACK", StringComparison.OrdinalIgnoreCase)
               || cardName.Contains("FRAPPE", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadCardType(object card)
    {
        return (GetPropertyValue(card, "Type")
                ?? GetPropertyValue(card, "CardType")
                ?? GetPropertyValue(card, "TargetType"))?.ToString()
               ?? string.Empty;
    }

    private static string ReadTargetType(object card)
    {
        return (GetPropertyValue(card, "TargetType")
                ?? GetPropertyValue(card, "TargetMode")
                ?? GetPropertyValue(card, "Target"))?.ToString()
               ?? string.Empty;
    }

    private static bool ReadCardPlayable(object card)
    {
        var isPlayable = GetPropertyValue(card, "IsPlayable");
        if (isPlayable is bool result)
        {
            return result;
        }

        if (TryInvokeBool(card, "CanPlay", Array.Empty<object>(), out var canPlay))
        {
            return canPlay;
        }

        return true;
    }

    private static bool ReadBoolMember(object target, string memberName)
    {
        var value = GetPropertyValue(target, memberName);
        return value is bool result && result;
    }

    private static int EstimateCardDamage(object card)
    {
        var calculatedDamage = ReadDynamicVarInt(card, "CalculatedDamage");
        if (calculatedDamage > 0)
        {
            var repeats = Math.Max(1, ReadIntProperty(card, "CurrentRepeats"));
            return calculatedDamage * repeats;
        }

        var dynamicDamage = ReadDynamicVarInt(card, "Damage");
        if (dynamicDamage > 0)
        {
            var repeats = Math.Max(1, ReadIntProperty(card, "CurrentRepeats"));
            return dynamicDamage * repeats;
        }

        foreach (var memberName in new[]
                 {
                     "CurrentDamage",
                     "Damage",
                     "BaseDamage",
                     "AttackDamage",
                     "DisplayedDamage"
                 })
        {
            var value = ReadIntProperty(card, memberName);
            if (value > 0)
            {
                var repeats = Math.Max(1, ReadIntProperty(card, "CurrentRepeats"));
                return value * repeats;
            }
        }

        var cardName = ReadCardName(card);
        if (cardName.Contains("STRIKE", StringComparison.OrdinalIgnoreCase)
            || cardName.Contains("FRAPPE", StringComparison.OrdinalIgnoreCase))
        {
            return 6;
        }

        return 0;
    }

    private static int EstimateCardBlock(object card)
    {
        var calculatedBlock = ReadDynamicVarInt(card, "CalculatedBlock");
        if (calculatedBlock > 0)
        {
            return calculatedBlock;
        }

        var dynamicBlock = ReadDynamicVarInt(card, "Block");
        if (dynamicBlock > 0)
        {
            return dynamicBlock;
        }

        foreach (var memberName in new[]
                 {
                     "CurrentBlock",
                     "Block",
                     "DisplayedBlock",
                     "BaseBlock"
                 })
        {
            var value = ReadIntProperty(card, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        return 0;
    }

    private static int EstimateCardEffectAmount(object card, string effectName, params string[] fallbackTokens)
    {
        var dynamicValue = ReadDynamicVarInt(card, effectName);
        if (dynamicValue > 0)
        {
            return dynamicValue;
        }

        var text = ReadCardText(card);
        var ruleText = NormalizeRuleText(text);
        if (fallbackTokens.Any(token => ruleText.Contains(token, StringComparison.OrdinalIgnoreCase)))
        {
            return ExtractFirstPositiveInteger(text);
        }

        return 0;
    }

    private static int GetCodexAppliedPowerAmount(CodexCardEntry? codexCard, params string[] tokens)
    {
        if (codexCard?.Powers_Applied is null || codexCard.Powers_Applied.Count == 0)
        {
            return 0;
        }

        return codexCard.Powers_Applied
            .Where(power => !string.IsNullOrWhiteSpace(power.Power)
                            && tokens.Any(token => NormalizeRuleText(power.Power!).Contains(token, StringComparison.OrdinalIgnoreCase)))
            .Sum(power => Math.Max(0, power.Amount));
    }

    private static object? ResolvePotionModel(object holder)
    {
        var directModel = GetPropertyValue(holder, "Model");
        if (directModel is not null && IsPotionModel(directModel))
        {
            return directModel;
        }

        var potionNode = GetPropertyValue(holder, "Potion")
                         ?? GetPropertyValue(holder, "PotionNode")
                         ?? GetPropertyValue(holder, "NPotion");
        var nestedModel = GetPropertyValue(potionNode, "Model")
                          ?? GetPropertyValue(potionNode, "PotionModel");
        if (nestedModel is not null)
        {
            return nestedModel;
        }

        return IsPotionModel(potionNode) ? potionNode : null;
    }

    private static bool IsPotionModel(object? candidate)
    {
        if (candidate is null)
        {
            return false;
        }

        var typeName = candidate.GetType().FullName ?? candidate.GetType().Name;
        return typeName.Contains("PotionModel", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ReadPotionHolderHasPotion(object holder)
    {
        var hasPotion = GetPropertyValue(holder, "HasPotion");
        if (hasPotion is bool result)
        {
            return result;
        }

        return ResolvePotionModel(holder) is not null;
    }

    private static bool ReadPotionHolderIsUsable(object holder)
    {
        var isUsable = GetPropertyValue(holder, "IsPotionUsable");
        if (isUsable is bool result)
        {
            return result;
        }

        return ReadPotionHolderHasPotion(holder);
    }

    private static string ReadPotionName(object? model)
    {
        if (model is null)
        {
            return "Unknown potion";
        }

        var title = ReadLocStringText(GetPropertyValue(model, "Title"));
        if (!string.IsNullOrWhiteSpace(title))
        {
            return title;
        }

        var name = GetPropertyValue(model, "Name")?.ToString();
        return string.IsNullOrWhiteSpace(name) ? model.GetType().Name : name;
    }

    private static string ReadPotionText(object model)
    {
        foreach (var memberName in new[] { "SmartDescription", "Description", "DynamicDescription", "StaticDescription", "SelectionScreenPrompt" })
        {
            try
            {
                var text = ReadLocStringText(GetPropertyValue(model, memberName));
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
            catch
            {
                // Ignore bad localization getters and try the next one.
            }
        }

        return string.Empty;
    }

    private static string ReadPotionUsage(object model)
    {
        return GetPropertyValue(model, "Usage")?.ToString() ?? string.Empty;
    }

    private static string ReadPotionRarity(object model)
    {
        return GetPropertyValue(model, "Rarity")?.ToString() ?? string.Empty;
    }

    private static string ReadPotionTargetType(object model)
    {
        return GetPropertyValue(model, "TargetType")?.ToString() ?? string.Empty;
    }

    private static bool PotionNeedsTarget(string targetTypeName)
    {
        if (string.IsNullOrWhiteSpace(targetTypeName))
        {
            return false;
        }

        return !targetTypeName.Contains("None", StringComparison.OrdinalIgnoreCase)
               && !targetTypeName.Contains("Self", StringComparison.OrdinalIgnoreCase)
               && !targetTypeName.Contains("AllEnemies", StringComparison.OrdinalIgnoreCase)
               && !targetTypeName.Contains("AllAllies", StringComparison.OrdinalIgnoreCase)
               && !targetTypeName.Contains("Allies", StringComparison.OrdinalIgnoreCase);
    }

    private static int EstimatePotionDamage(object model)
    {
        foreach (var memberName in new[] { "CalculatedDamage", "Damage", "BaseDamage", "DisplayedDamage" })
        {
            var value = ReadIntProperty(model, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        var text = NormalizeRuleText(ReadPotionText(model));
        return ContainsAnyToken(text, "DAMAGE", "DEGATS")
            ? Math.Max(0, ExtractFirstPositiveInteger(text))
            : 0;
    }

    private static int EstimatePotionEffectAmount(object model, string effectName, params string[] fallbackTokens)
    {
        var dynamicValue = ReadDynamicVarInt(model, effectName);
        if (dynamicValue > 0)
        {
            return dynamicValue;
        }

        foreach (var memberName in new[]
                 {
                     $"Current{effectName}",
                     effectName,
                     $"Base{effectName}",
                     $"Displayed{effectName}"
                 })
        {
            var value = ReadIntProperty(model, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        var ruleText = NormalizeRuleText(ReadPotionText(model));
        return ContainsAnyToken(ruleText, fallbackTokens)
            ? Math.Max(1, ExtractFirstPositiveInteger(ruleText))
            : 0;
    }

    private int EvaluateDefenseNeed(int incomingThreat, int playerHp, int playerBlock)
    {
        var missingDefense = Math.Max(0, incomingThreat - playerBlock);
        if (missingDefense <= 0)
        {
            return 0;
        }

        var lowHpBonus = playerHp <= _policy.DefenseNeedLowHpHighThreshold
            ? _policy.DefenseNeedLowHpHighBonus
            : playerHp <= _policy.DefenseNeedLowHpMediumThreshold
                ? _policy.DefenseNeedLowHpMediumBonus
                : 0;
        return Math.Min(_policy.DefenseNeedCap, missingDefense * _policy.DefenseNeedPerPoint) + lowHpBonus;
    }

    private int EstimateIncomingThreat(object? combatState)
    {
        if (combatState is null)
        {
            return 0;
        }

        return BuildEnemyProfiles(combatState).Sum(enemy => enemy.Threat);
    }

    private static int ReadCreatureThreat(object creature)
    {
        var baseDamage = 0;
        foreach (var memberName in new[]
                 {
                     "IntentDamage",
                     "DisplayedDamage",
                     "CurrentMoveDamage",
                     "MoveDamage",
                     "Damage"
                 })
        {
            baseDamage = Math.Max(baseDamage, ReadIntProperty(creature, memberName));
        }

        var hits = 1;
        foreach (var memberName in new[]
                 {
                     "IntentHitCount",
                     "DisplayedHitCount",
                     "MoveHitCount",
                     "HitCount",
                     "Hits"
                 })
        {
            hits = Math.Max(hits, ReadIntProperty(creature, memberName));
        }

        if (baseDamage <= 0)
        {
            var monster = GetPropertyValue(creature, "Monster");
            var intendsToAttack = monster is not null && ReadBoolMember(monster, "IntendsToAttack");
            if (!intendsToAttack)
            {
                return 0;
            }

            baseDamage = 6;
        }

        return baseDamage * hits;
    }

    private static int ReadCreatureEffectiveHp(object creature)
    {
        return Math.Max(0, ReadCreatureCurrentHp(creature) + ReadCreatureCurrentBlock(creature));
    }

    private static int ReadCreatureCurrentHp(object creature)
    {
        foreach (var memberName in new[]
                 {
                     "CurrentHp",
                     "Hp",
                     "Health",
                     "CurrentHealth"
                 })
        {
            var value = ReadIntProperty(creature, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        return 0;
    }

    private static int ReadCreatureCurrentBlock(object creature)
    {
        foreach (var memberName in new[]
                 {
                     "CurrentBlock",
                     "Block",
                     "Shield"
                 })
        {
            var value = ReadIntProperty(creature, memberName);
            if (value >= 0)
            {
                return value;
            }
        }

        return 0;
    }

    private static int ReadPlayerCurrentHp(object player)
    {
        var creature = GetPropertyValue(player, "Creature");
        return creature is null ? 0 : ReadCreatureCurrentHp(creature);
    }

    private static int ReadPlayerMaxHp(object player)
    {
        var creature = GetPropertyValue(player, "Creature");
        if (creature is null)
        {
            return 0;
        }

        foreach (var memberName in new[] { "MaxHealth", "MaxHp", "HealthMax", "MaxLife" })
        {
            var value = ReadIntProperty(creature, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        return ReadCreatureCurrentHp(creature);
    }

    private static int ReadPlayerCurrentBlock(object player)
    {
        var creature = GetPropertyValue(player, "Creature");
        return creature is null ? 0 : ReadCreatureCurrentBlock(creature);
    }

    private static int ReadPlayerCurrentEnergy(object player)
    {
        var playerCombatState = GetPropertyValue(player, "PlayerCombatState")
                               ?? GetPropertyValue(player, "CombatState");
        foreach (var target in new[] { playerCombatState, player })
        {
            if (target is null)
            {
                continue;
            }

            foreach (var memberName in new[] { "CurrentEnergy", "Energy", "AvailableEnergy", "EnergyThisTurn" })
            {
                var value = ReadIntProperty(target, memberName);
                if (value >= 0)
                {
                    return value;
                }
            }
        }

        return 0;
    }

    private static int ReadPlayerDrawPileCount(object player)
    {
        var playerCombatState = GetPropertyValue(player, "PlayerCombatState")
                               ?? GetPropertyValue(player, "CombatState");
        var drawPile = GetPropertyValue(playerCombatState, "DrawPile");
        return drawPile is null ? 0 : GetEnumerableProperty(drawPile, "Cards").Count();
    }

    private static bool IsKillable(object creature, int damage)
    {
        return damage > 0 && ReadCreatureEffectiveHp(creature) <= damage;
    }

    private CardProfile DescribeCard(object card)
    {
        var typeName = ReadCardType(card);
        var targetTypeName = ReadTargetType(card);
        var cardId = ReadCardId(card);
        _codexCards.TryGetValue(cardId, out var codexCard);
        var text = ReadCardText(card);
        if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(codexCard?.Description))
        {
            text = codexCard.Description!;
        }

        var name = ReadCardName(card);
        if (string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(codexCard?.Name))
        {
            name = codexCard.Name!;
        }

        if (string.IsNullOrWhiteSpace(typeName) && !string.IsNullOrWhiteSpace(codexCard?.Type))
        {
            typeName = codexCard.Type!;
        }

        if (string.IsNullOrWhiteSpace(targetTypeName) && !string.IsNullOrWhiteSpace(codexCard?.Target))
        {
            targetTypeName = codexCard.Target!;
        }

        var ruleText = NormalizeRuleText($"{name} {text} {typeName} {targetTypeName} {codexCard?.Description}");
        var estimatedDamage = EstimateCardDamage(card);
        if (estimatedDamage <= 0 && codexCard?.Damage is int codexDamage)
        {
            estimatedDamage = Math.Max(0, codexDamage * Math.Max(1, codexCard.Hit_Count ?? 1));
        }

        var estimatedBlock = EstimateCardBlock(card);
        if (estimatedBlock <= 0 && codexCard?.Block is int codexBlock)
        {
            estimatedBlock = Math.Max(0, codexBlock);
        }

        var estimatedWeak = EstimateCardEffectAmount(card, "Weak", "WEAK", "FAIBLESSE", "FAIBLE");
        if (estimatedWeak <= 0)
        {
            estimatedWeak = GetCodexAppliedPowerAmount(codexCard, "WEAK", "FAIBLESSE", "FAIBLE");
        }

        var estimatedVulnerable = EstimateCardEffectAmount(card, "Vulnerable", "VULNERABLE");
        if (estimatedVulnerable <= 0)
        {
            estimatedVulnerable = GetCodexAppliedPowerAmount(codexCard, "VULNERABLE");
        }

        var estimatedPoison = EstimateCardEffectAmount(card, "Poison", "POISON", "DOOM");
        if (estimatedPoison <= 0)
        {
            estimatedPoison = GetCodexAppliedPowerAmount(codexCard, "POISON", "DOOM");
        }

        var estimatedDraw = EstimateCardEffectAmount(card, "Cards", "DRAW", "PIOCHE");
        if (estimatedDraw <= 0 && codexCard?.Cards_Draw is int codexDraw)
        {
            estimatedDraw = Math.Max(0, codexDraw);
        }

        return new CardProfile
        {
            Card = card,
            Name = name,
            TypeName = typeName,
            TargetTypeName = targetTypeName,
            Text = text,
            RuleText = ruleText,
            IsPlayable = ReadCardPlayable(card),
            NeedsTarget = CardNeedsTarget(card),
            GainsBlock = ReadBoolMember(card, "GainsBlock") || estimatedBlock > 0,
            IsAttack = typeName.Contains("Attack", StringComparison.OrdinalIgnoreCase),
            IsSkill = typeName.Contains("Skill", StringComparison.OrdinalIgnoreCase),
            IsPower = typeName.Contains("Power", StringComparison.OrdinalIgnoreCase),
            IsXCost = ReadBoolMember(card, "HasEnergyCostX") || codexCard?.Is_X_Cost == true,
            TargetsEnemy = targetTypeName.Contains("Enemy", StringComparison.OrdinalIgnoreCase),
            TargetsAllEnemies = targetTypeName.Contains("AllEnemies", StringComparison.OrdinalIgnoreCase),
            EnergyCost = ReadIntProperty(card, "CanonicalEnergyCost") is var cost && cost != 0 ? cost : (codexCard?.Cost ?? 0),
            EstimatedDamage = estimatedDamage,
            EstimatedBlock = estimatedBlock,
            EstimatedWeak = estimatedWeak,
            EstimatedVulnerable = estimatedVulnerable,
            EstimatedPoison = estimatedPoison,
            EstimatedDraw = estimatedDraw
        };
    }

    private PotionProfile DescribePotion(object holder)
    {
        var model = ResolvePotionModel(holder) ?? throw new InvalidOperationException("Potion holder has no model.");
        var targetTypeName = ReadPotionTargetType(model);
        var potionId = ReadPotionId(model);
        _codexPotions.TryGetValue(potionId, out var codexPotion);
        var text = ReadPotionText(model);
        if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(codexPotion?.Description))
        {
            text = codexPotion.Description!;
        }

        var name = ReadPotionName(model);
        if (string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(codexPotion?.Name))
        {
            name = codexPotion.Name!;
        }

        var usageName = ReadPotionUsage(model);
        var rarityName = ReadPotionRarity(model);
        if (string.IsNullOrWhiteSpace(rarityName) && !string.IsNullOrWhiteSpace(codexPotion?.Rarity))
        {
            rarityName = codexPotion.Rarity!;
        }

        var ruleText = NormalizeRuleText($"{name} {text} {usageName} {targetTypeName} {rarityName}");

        return new PotionProfile
        {
            Holder = holder,
            Model = model,
            Name = name,
            Text = text,
            RuleText = ruleText,
            UsageName = usageName,
            TargetTypeName = targetTypeName,
            RarityName = rarityName,
            IsUsable = ReadPotionHolderHasPotion(holder) && ReadPotionHolderIsUsable(holder),
            NeedsTarget = PotionNeedsTarget(targetTypeName),
            TargetsEnemy = targetTypeName.Contains("Enemy", StringComparison.OrdinalIgnoreCase),
            TargetsAllEnemies = targetTypeName.Contains("AllEnemies", StringComparison.OrdinalIgnoreCase),
            TargetsSelf = targetTypeName.Contains("Self", StringComparison.OrdinalIgnoreCase)
                          || targetTypeName.Contains("Owner", StringComparison.OrdinalIgnoreCase)
                          || targetTypeName.Contains("Allies", StringComparison.OrdinalIgnoreCase),
            IsCombatOnly = usageName.Contains("CombatOnly", StringComparison.OrdinalIgnoreCase),
            IsRare = rarityName.Contains("Rare", StringComparison.OrdinalIgnoreCase),
            EstimatedDamage = EstimatePotionDamage(model),
            EstimatedBlock = EstimatePotionEffectAmount(model, "Block", "BLOCK", "ARMURE", "BLOC"),
            EstimatedHeal = EstimatePotionEffectAmount(model, "Heal", "HEAL", "SOIGNE", "RESTORE", "RECOVERS"),
            EstimatedDraw = EstimatePotionEffectAmount(model, "Draw", "DRAW", "PIOCHE"),
            EstimatedEnergy = EstimatePotionEffectAmount(model, "Energy", "ENERGY", "ENERGIE"),
            EstimatedWeak = EstimatePotionEffectAmount(model, "Weak", "WEAK", "FAIBLE", "FAIBLESSE"),
            EstimatedVulnerable = EstimatePotionEffectAmount(model, "Vulnerable", "VULNERABLE"),
            EstimatedStrength = EstimatePotionEffectAmount(model, "Strength", "STRENGTH", "FORCE"),
            EstimatedDexterity = EstimatePotionEffectAmount(model, "Dexterity", "DEXTERITY", "DEXTERITE")
        };
    }

    private List<EnemyProfile> BuildEnemyProfiles(object? combatState)
    {
        if (combatState is null)
        {
            return new List<EnemyProfile>();
        }

        var enemies = GetEnumerableProperty(combatState, "HittableEnemies").ToList();
        if (enemies.Count == 0)
        {
            enemies = GetEnumerableProperty(combatState, "Enemies").ToList();
        }

        var result = new List<EnemyProfile>(enemies.Count);
        foreach (var enemy in enemies)
        {
            var enemyId = ReadCreatureId(enemy);
            _codexMonsters.TryGetValue(enemyId, out var codexMonster);
            var powers = ReadCreaturePowerProfiles(enemy).ToList();
            result.Add(new EnemyProfile
            {
                Creature = enemy,
                Name = !string.IsNullOrWhiteSpace(codexMonster?.Name) ? codexMonster.Name! : ReadCreatureName(enemy),
                CurrentHp = ReadCreatureCurrentHp(enemy),
                CurrentBlock = ReadCreatureCurrentBlock(enemy),
                EffectiveHp = ReadCreatureEffectiveHp(enemy),
                Threat = ReadCreatureThreat(enemy),
                WeakAmount = GetPowerAmount(powers, "WEAK", "FAIBLESSE", "FAIBLE"),
                VulnerableAmount = GetPowerAmount(powers, "VULNERABLE"),
                PoisonAmount = GetPowerAmount(powers, "POISON", "DOOM"),
                IsAlive = ReadBoolMember(enemy, "IsAlive") || !ReadBoolMember(enemy, "IsDead")
            });
        }

        return result;
    }

    private IEnumerable<PowerProfile> ReadPlayerPowerProfiles(object player)
    {
        var creature = GetPropertyValue(player, "Creature");
        return ReadCreaturePowerProfiles(creature);
    }

    private IEnumerable<PowerProfile> ReadCreaturePowerProfiles(object? creature)
    {
        if (creature is null)
        {
            yield break;
        }

        foreach (var power in GetEnumerableProperty(creature, "Powers"))
        {
            var powerId = ReadPowerId(power);
            _codexPowers.TryGetValue(powerId, out var codexPower);
            var name = ReadLocStringText(GetPropertyValue(power, "Title"));
            if (string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(codexPower?.Name))
            {
                name = codexPower.Name!;
            }

            var description = ReadLocStringText(GetPropertyValue(power, "SmartDescription"));
            if (string.IsNullOrWhiteSpace(description))
            {
                description = ReadLocStringText(GetPropertyValue(power, "Description"));
            }
            if (string.IsNullOrWhiteSpace(description) && !string.IsNullOrWhiteSpace(codexPower?.Description))
            {
                description = codexPower.Description!;
            }

            yield return new PowerProfile
            {
                Name = string.IsNullOrWhiteSpace(name) ? power.GetType().Name : name,
                Text = description,
                RuleText = NormalizeRuleText($"{name} {description}"),
                Amount = ReadIntProperty(power, "Amount")
            };
        }
    }

    private static int EstimateTriggeredBlockFromPowers(CardProfile profile, IEnumerable<PowerProfile> powers)
    {
        var bonusBlock = 0;
        foreach (var power in powers)
        {
            if (!ContainsAnyToken(power.RuleText, "BLOCK", "ARMURE", "BLOC"))
            {
                continue;
            }

            var appliesToAttack = profile.IsAttack && ContainsAnyToken(power.RuleText, "ATTACK", "ATTAQUE");
            var appliesToSkill = profile.IsSkill && ContainsAnyToken(power.RuleText, "SKILL", "COMPETENCE");
            var appliesToPower = profile.IsPower && ContainsAnyToken(power.RuleText, "POWER", "POUVOIR");
            var appliesToAnyCard = ContainsAnyToken(power.RuleText, "PLAY A CARD", "WHENEVER YOU PLAY", "EVERY TIME YOU PLAY", "JOUEZ UNE CARTE", "CHAQUE FOIS QUE VOUS JOUEZ");

            if (appliesToAttack || appliesToSkill || appliesToPower || appliesToAnyCard)
            {
                bonusBlock += Math.Max(1, power.Amount);
            }
        }

        return bonusBlock;
    }

    private static int EstimateLethalThreatPrevention(CardProfile profile, EnemyProfile? target, IReadOnlyList<EnemyProfile> enemies)
    {
        if (profile.EstimatedDamage <= 0)
        {
            return 0;
        }

        if (profile.TargetsAllEnemies)
        {
            return enemies
                .Where(enemy => enemy.IsAlive && enemy.EffectiveHp > 0 && enemy.EffectiveHp <= profile.EstimatedDamage)
                .Sum(enemy => enemy.Threat);
        }

        return target is not null && target.EffectiveHp > 0 && target.EffectiveHp <= profile.EstimatedDamage
            ? target.Threat
            : 0;
    }

    private static int EstimatePotionLethalThreatPrevention(PotionProfile profile, EnemyProfile? target, IReadOnlyList<EnemyProfile> enemies)
    {
        if (profile.EstimatedDamage <= 0)
        {
            return 0;
        }

        if (profile.TargetsAllEnemies)
        {
            return enemies
                .Where(enemy => enemy.IsAlive && enemy.EffectiveHp > 0 && enemy.EffectiveHp <= profile.EstimatedDamage)
                .Sum(enemy => enemy.Threat);
        }

        return target is not null && target.EffectiveHp > 0 && target.EffectiveHp <= profile.EstimatedDamage
            ? target.Threat
            : 0;
    }

    private static int EstimateThreatReductionFromCard(CardProfile profile, EnemyProfile? target)
    {
        if (target is null || target.Threat <= 0)
        {
            return 0;
        }

        var prevented = 0;

        if (profile.EstimatedWeak > 0)
        {
            prevented += target.WeakAmount > 0
                ? Math.Max(1, target.Threat / 10)
                : Math.Max(2, (int)Math.Ceiling(target.Threat * 0.25));
        }

        if (profile.RuleText.Contains("LOSE STRENGTH") || (profile.RuleText.Contains("PERD") && profile.RuleText.Contains("FORCE")))
        {
            prevented += Math.Max(1, ExtractFirstPositiveInteger(profile.Text));
        }

        if (profile.RuleText.Contains("STUN") || profile.RuleText.Contains("ETOURD"))
        {
            prevented += target.Threat;
        }

        return prevented;
    }

    private static int EstimateThreatReductionFromPotion(PotionProfile profile, EnemyProfile? target)
    {
        if (target is null || target.Threat <= 0)
        {
            return 0;
        }

        var prevented = 0;

        if (profile.EstimatedWeak > 0)
        {
            prevented += target.WeakAmount > 0
                ? Math.Max(1, target.Threat / 10)
                : Math.Max(2, (int)Math.Ceiling(target.Threat * 0.25));
        }

        if (profile.RuleText.Contains("LOSE STRENGTH") || (profile.RuleText.Contains("PERD") && profile.RuleText.Contains("FORCE")))
        {
            prevented += Math.Max(1, ExtractFirstPositiveInteger(profile.Text));
        }

        if (profile.RuleText.Contains("STUN") || profile.RuleText.Contains("ETOURD"))
        {
            prevented += target.Threat;
        }

        return prevented;
    }

    private int EstimatePowerSetupValue(CardProfile profile, int incomingThreat, int remainingThreatAfterCard, int otherAttackDamage)
    {
        var score = _policy.PowerSetupBase;

        if (ContainsAnyToken(profile.RuleText, "STRENGTH", "FORCE", "DEXTERITY", "DEXTERITE"))
        {
            score += _policy.PowerStrengthDexBonus;
        }

        if (ContainsAnyToken(profile.RuleText, "BLOCK", "ARMURE", "SHROUD", "LURK"))
        {
            score += _policy.PowerDefenseKeywordBonus;
        }

        if (ContainsAnyToken(profile.RuleText, "DRAW", "PIOCHE", "ENERGY", "ENERGIE"))
        {
            score += _policy.PowerResourceKeywordBonus;
        }

        if (otherAttackDamage > 0 && ContainsAnyToken(profile.RuleText, "ATTACK", "ATTAQUE", "DAMAGE", "DEGATS"))
        {
            score += Math.Min(_policy.PowerAttackSynergyCap, otherAttackDamage * _policy.PowerAttackSynergyMultiplier);
        }

        if (incomingThreat > 0 && remainingThreatAfterCard > incomingThreat / 2)
        {
            score -= _policy.PowerThreatPenalty;
        }

        return score;
    }

    private static int ReadDynamicVarInt(object target, string propertyName)
    {
        var dynamicVars = GetPropertyValue(target, "DynamicVars");
        if (dynamicVars is null)
        {
            return 0;
        }

        var varObject = GetPropertyValue(dynamicVars, propertyName);
        if (varObject is null)
        {
            return 0;
        }

        foreach (var memberName in new[] { "IntValue", "PreviewValue", "EnchantedValue", "BaseValue" })
        {
            var value = ReadIntProperty(varObject, memberName);
            if (value > 0)
            {
                return value;
            }
        }

        return 0;
    }

    private static string ReadCardText(object card)
    {
        foreach (var memberName in new[] { "SmartDescription", "Description", "SelectionScreenPrompt" })
        {
            try
            {
                var text = ReadLocStringText(GetPropertyValue(card, memberName));
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
            catch
            {
                // Fall through to the next localization source.
            }
        }

        return string.Empty;
    }

    private static string ReadLocStringText(object? locString)
    {
        if (locString is null)
        {
            return string.Empty;
        }

        var targetType = locString.GetType();
        foreach (var methodName in new[] { "GetRawText", "GetFormattedText" })
        {
            var method = targetType.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (method is null || method.GetParameters().Length != 0)
            {
                continue;
            }

            try
            {
                if (method.Invoke(locString, null) is string text && !string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
            catch
            {
                // Ignore localization method failures and keep probing.
            }
        }

        try
        {
            var locEntryKey = GetPropertyValue(locString, "LocEntryKey")?.ToString();
            if (!string.IsNullOrWhiteSpace(locEntryKey))
            {
                return locEntryKey!;
            }
        }
        catch
        {
            // Fall back to the final safe string path below.
        }

        try
        {
            return locString.ToString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string NormalizeRuleText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.ToString();
    }

    private static bool ContainsAnyToken(string haystack, params string[] needles)
    {
        if (string.IsNullOrWhiteSpace(haystack))
        {
            return false;
        }

        foreach (var needle in needles)
        {
            if (haystack.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static int GetPowerAmount(IEnumerable<PowerProfile> powers, params string[] tokens)
    {
        return powers
            .Where(power => tokens.Any(token => power.RuleText.Contains(token, StringComparison.OrdinalIgnoreCase)))
            .Sum(power => Math.Max(1, power.Amount));
    }

    private static int ExtractFirstPositiveInteger(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var value = 0;
        var found = false;
        foreach (var character in text)
        {
            if (char.IsDigit(character))
            {
                value = (value * 10) + (character - '0');
                found = true;
                continue;
            }

            if (found)
            {
                break;
            }
        }

        return found ? value : 0;
    }

    private static bool TryInvokeBool(object target, string methodName, object[] args, out bool result)
    {
        result = false;
        var method = target.GetType().GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            args.Select(arg => arg.GetType()).ToArray(),
            null);
        if (method is null)
        {
            method = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(candidate => candidate.Name == methodName && candidate.GetParameters().Length == args.Length);
        }

        if (method is null)
        {
            return false;
        }

        try
        {
            if (method.Invoke(target, args) is bool value)
            {
                result = value;
                return true;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }

    private static object? CreateChoiceContext(Assembly sts2Assembly)
    {
        foreach (var typeName in new[]
                 {
                     "MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext",
                     "MegaCrit.Sts2.Core.GameActions.Multiplayer.ThrowingPlayerChoiceContext",
                     "MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext"
                 })
        {
            var type = sts2Assembly.GetType(typeName);
            if (type is null)
            {
                continue;
            }

            try
            {
                var instance = Activator.CreateInstance(type);
                if (instance is not null)
                {
                    Log.Info($"AutoBattler: created {type.FullName}.");
                    return instance;
                }
            }
            catch
            {
                // Try the next concrete choice-context type.
            }
        }

        return null;
    }

    private object? FindChoiceContext(Assembly sts2Assembly, object? combatState, object? player)
    {
        var choiceContextType = sts2Assembly.GetType("MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext");
        if (choiceContextType is null)
        {
            return null;
        }

        var created = CreateChoiceContext(sts2Assembly);
        if (created is not null)
        {
            return created;
        }

        _loggedChoiceContextSearch = false;
        var visited = new HashSet<int>();
        foreach (var root in new object?[] { player, combatState, _combatManager })
        {
            var existing = FindChoiceContextInObjectGraph(root, choiceContextType, visited, depthRemaining: 4, path: root?.GetType().Name ?? "null");
            if (existing is not null)
            {
                return existing;
            }
        }

        return null;
    }

    private object? FindChoiceContextInObjectGraph(object? root, Type choiceContextType, HashSet<int> visited, int depthRemaining, string path)
    {
        if (root is null || depthRemaining < 0)
        {
            return null;
        }

        var objectId = RuntimeHelpers.GetHashCode(root);
        if (!visited.Add(objectId))
        {
            return null;
        }

        if (choiceContextType.IsInstanceOfType(root))
        {
            Log.Info($"AutoBattler: found choice context at {path}.");
            return root;
        }

        var targetType = root.GetType();
        if (!IsRelevantRuntimeType(targetType))
        {
            return null;
        }

        if (!_loggedChoiceContextSearch)
        {
            Log.Info($"AutoBattler: scanning {path} [{targetType.FullName}] for choice context.");
            _loggedChoiceContextSearch = true;
        }

        if (root is IEnumerable enumerable
            && root is not string
            && depthRemaining > 0)
        {
            var index = 0;
            foreach (var item in enumerable)
            {
                if (item is null)
                {
                    continue;
                }

                if (!IsRelevantRuntimeType(item.GetType()))
                {
                    index++;
                    continue;
                }

                var nested = FindChoiceContextInObjectGraph(item, choiceContextType, visited, depthRemaining - 1, $"{path}[{index}]");
                if (nested is not null)
                {
                    return nested;
                }

                index++;
                if (index >= 16)
                {
                    break;
                }
            }
        }

        foreach (var property in targetType.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            object? value;
            try
            {
                value = property.GetValue(root);
            }
            catch
            {
                continue;
            }

            if (value is null)
            {
                continue;
            }

            if (!IsRelevantRuntimeType(value.GetType()) && !choiceContextType.IsInstanceOfType(value))
            {
                continue;
            }

            if (ShouldLogChoiceCandidate(property.PropertyType, property.Name))
            {
                Log.Info($"AutoBattler: candidate property {path}.{property.Name} [{property.PropertyType.FullName}]");
            }

            if (choiceContextType.IsInstanceOfType(value))
            {
                Log.Info($"AutoBattler: found choice context at {path}.{property.Name}.");
                return value;
            }

            if (depthRemaining == 0 || IsTerminalType(value.GetType()))
            {
                continue;
            }

            var nested = FindChoiceContextInObjectGraph(value, choiceContextType, visited, depthRemaining - 1, path + "." + property.Name);
            if (nested is not null)
            {
                return nested;
            }
        }

        foreach (var field in targetType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
        {
            object? value;
            try
            {
                value = field.GetValue(root);
            }
            catch
            {
                continue;
            }

            if (value is null)
            {
                continue;
            }

            if (!IsRelevantRuntimeType(value.GetType()) && !choiceContextType.IsInstanceOfType(value))
            {
                continue;
            }

            if (ShouldLogChoiceCandidate(field.FieldType, field.Name))
            {
                Log.Info($"AutoBattler: candidate field {path}.{field.Name} [{field.FieldType.FullName}]");
            }

            if (choiceContextType.IsInstanceOfType(value))
            {
                Log.Info($"AutoBattler: found choice context at {path}.{field.Name}.");
                return value;
            }

            if (depthRemaining == 0 || IsTerminalType(value.GetType()))
            {
                continue;
            }

            var nested = FindChoiceContextInObjectGraph(value, choiceContextType, visited, depthRemaining - 1, path + "." + field.Name);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static bool ShouldLogChoiceCandidate(Type memberType, string memberName)
    {
        var typeName = memberType.FullName ?? memberType.Name;
        return memberName.Contains("Choice", StringComparison.OrdinalIgnoreCase)
               || memberName.Contains("Context", StringComparison.OrdinalIgnoreCase)
               || memberName.Contains("Action", StringComparison.OrdinalIgnoreCase)
               || typeName.Contains("ChoiceContext", StringComparison.OrdinalIgnoreCase)
               || typeName.Contains("GameAction", StringComparison.OrdinalIgnoreCase)
               || typeName.Contains("ActionManager", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTerminalType(Type type)
    {
        return type.IsPrimitive
               || type.IsEnum
               || type == typeof(string)
               || type == typeof(decimal)
               || type == typeof(DateTime)
               || type == typeof(TimeSpan)
               || type == typeof(Guid)
               || type == typeof(CultureInfo);
    }

    private static bool IsRelevantRuntimeType(Type type)
    {
        if (IsTerminalType(type) || typeof(Delegate).IsAssignableFrom(type))
        {
            return false;
        }

        if (type == typeof(object))
        {
            return false;
        }

        var fullName = type.FullName ?? string.Empty;
        if (fullName.StartsWith("System.Reflection.", StringComparison.Ordinal)
            || fullName.StartsWith("System.Runtime.", StringComparison.Ordinal)
            || fullName.StartsWith("System.Threading.", StringComparison.Ordinal)
            || fullName.StartsWith("System.Linq.", StringComparison.Ordinal)
            || fullName.StartsWith("Godot.", StringComparison.Ordinal))
        {
            return false;
        }

        return fullName.StartsWith("MegaCrit.", StringComparison.Ordinal)
               || typeof(IEnumerable).IsAssignableFrom(type);
    }

    private void EnqueueDebugLine(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _debugLines.Enqueue(line);
        while (_debugLines.Count > MaxDebugLines)
        {
            _debugLines.Dequeue();
        }

        if (_debugLogLabel is not null)
        {
            _debugLogLabel.Text = string.Join("\n", _debugLines);
            var lineCount = _debugLogLabel.GetLineCount();
            if (lineCount > 0)
            {
                _debugLogLabel.ScrollToLine(lineCount - 1);
            }
        }
    }

    private void RefreshHandScoreOverlays()
    {
        var handNode = GetLiveHandNode();
        if (handNode is null)
        {
            return;
        }

        foreach (var holder in GetEnumerableProperty(handNode, "ActiveHolders"))
        {
            if (holder is not Control holderControl)
            {
                continue;
            }

            var badge = GetOrCreateScoreBadge(holderControl);
            var cardModel = GetPropertyValue(holder, "CardModel")
                            ?? GetPropertyValue(GetPropertyValue(holder, "CardNode"), "Model")
                            ?? GetPropertyValue(GetPropertyValue(holder, "CardNode"), "CardModel");

            if (cardModel is null || !_latestHandScores.TryGetValue(GetObjectId(cardModel), out var decision))
            {
                badge.Visible = false;
                continue;
            }

            badge.Visible = true;
            badge.TooltipText = $"{decision.CardName}\n{decision.Reasoning}";

            var label = badge.GetNodeOrNull<Label>("Value");
            if (label is null)
            {
                continue;
            }

            label.Text = decision.Score.ToString(CultureInfo.InvariantCulture);
            label.Modulate = GetDecisionColor(decision);
        }
    }

    private static object? GetLiveHandNode()
    {
        var handType = typeof(CombatManager).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand");
        return handType?.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
    }

    private static PanelContainer GetOrCreateScoreBadge(Control holderControl)
    {
        var existing = holderControl.GetNodeOrNull<PanelContainer>("CodexScoreBadge");
        if (existing is not null)
        {
            return existing;
        }

        var badge = new PanelContainer
        {
            Name = "CodexScoreBadge",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(58.0f, 24.0f),
            TooltipText = string.Empty
        };
        badge.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        badge.Position = new Vector2(-66.0f, 10.0f);

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.08f, 0.10f, 0.95f),
            BorderColor = BorderColor,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 2,
            ContentMarginTop = 1,
            ContentMarginRight = 2,
            ContentMarginBottom = 1
        };
        badge.AddThemeStyleboxOverride("panel", style);

        var valueLabel = new Label
        {
            Name = "Value",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Text = "0"
        };

        badge.AddChild(valueLabel);
        holderControl.AddChild(badge);
        return badge;
    }

    private static Color GetDecisionColor(CardDecision decision)
    {
        if (!decision.IsPlayable)
        {
            return DisabledColor;
        }

        return decision.Category switch
        {
            "power" => new Color(0.79f, 0.63f, 0.95f, 1.0f),
            "debuff" => new Color(0.95f, 0.53f, 0.60f, 1.0f),
            "block" => new Color(0.47f, 0.80f, 0.98f, 1.0f),
            "attack" => new Color(0.99f, 0.63f, 0.40f, 1.0f),
            _ => DebugTextColor
        };
    }

    private static string DescribeException(Exception exception)
    {
        var inner = exception is TargetInvocationException invocation && invocation.InnerException is not null
            ? invocation.InnerException
            : exception;

        var stack = inner.StackTrace;
        if (string.IsNullOrWhiteSpace(stack))
        {
            return $"{inner.GetType().Name}: {inner.Message}";
        }

        var firstStackLine = stack.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        return $"{inner.GetType().Name}: {inner.Message} @ {firstStackLine}";
    }

    private static object CreateAutoPlayType(Assembly sts2Assembly)
    {
        var autoPlayType = sts2Assembly.GetType("MegaCrit.Sts2.Core.Entities.Cards.AutoPlayType");
        if (autoPlayType is null || !autoPlayType.IsEnum)
        {
            return 1;
        }

        try
        {
            return Enum.Parse(autoPlayType, "Default");
        }
        catch
        {
            return Enum.GetValues(autoPlayType).GetValue(0) ?? 0;
        }
    }

    private static IEnumerable<object> GetEnumerableProperty(object target, string propertyName)
    {
        var value = GetPropertyValue(target, propertyName);
        if (value is IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                if (item is not null)
                {
                    yield return item;
                }
            }
        }
    }

    private static int GetObjectId(object value) => RuntimeHelpers.GetHashCode(value);

    private static IEnumerable<string> ReadHandCardNames(object player)
    {
        foreach (var card in ReadHandCards(player))
        {
            var name = ReadCardName(card);
            if (!string.IsNullOrWhiteSpace(name))
            {
                yield return name;
            }
        }
    }

    private static string ReadCardName(object card)
    {
        var name = ReadLocStringText(GetPropertyValue(card, "Title"));
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        var fallback = GetPropertyValue(card, "DisplayName")
                   ?? GetPropertyValue(card, "Name")
                   ?? GetPropertyValue(card, "Id");
        return fallback?.ToString() ?? card.GetType().Name;
    }

    private string ReadCardId(object card)
    {
        foreach (var candidate in new[]
                 {
                     GetPropertyValue(card, "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(card, "CardInfo"), "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(card, "Data"), "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(card, "Definition"), "Id")?.ToString()
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return NormalizeCodexId(candidate!);
            }
        }

        return ConvertTypeNameToId(card.GetType().Name);
    }

    private static string ReadPlayerName(object player)
    {
        var character = GetPropertyValue(player, "Character");
        var characterName = character?.ToString();
        if (!string.IsNullOrWhiteSpace(characterName))
        {
            return characterName!;
        }

        var creature = GetPropertyValue(player, "Creature");
        var slotName = GetPropertyValue(creature, "SlotName")?.ToString();
        if (!string.IsNullOrWhiteSpace(slotName))
        {
            return slotName!;
        }

        var netId = GetPropertyValue(player, "NetId")?.ToString();
        return string.IsNullOrWhiteSpace(netId) ? "Player" : $"Player {netId}";
    }

    private static string ReadCreatureName(object creature)
    {
        var slotName = GetPropertyValue(creature, "SlotName")?.ToString();
        if (!string.IsNullOrWhiteSpace(slotName))
        {
            return slotName!;
        }

        var name = GetPropertyValue(creature, "DisplayName")?.ToString()
                   ?? GetPropertyValue(creature, "Name")?.ToString()
                   ?? GetPropertyValue(creature, "Id")?.ToString();
        return string.IsNullOrWhiteSpace(name) ? creature.GetType().Name : name;
    }

    private string ReadCreatureId(object creature)
    {
        foreach (var candidate in new[]
                 {
                     GetPropertyValue(creature, "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(creature, "Model"), "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(creature, "Data"), "Id")?.ToString()
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return NormalizeCodexId(candidate!);
            }
        }

        return ConvertTypeNameToId(creature.GetType().Name);
    }

    private string ReadPowerId(object power)
    {
        foreach (var candidate in new[]
                 {
                     GetPropertyValue(power, "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(power, "Data"), "Id")?.ToString()
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return NormalizeCodexId(candidate!);
            }
        }

        var typeName = power.GetType().Name;
        if (typeName.EndsWith("Power", StringComparison.OrdinalIgnoreCase))
        {
            typeName = typeName[..^5];
        }

        return ConvertTypeNameToId(typeName);
    }

    private string ReadPotionId(object model)
    {
        foreach (var candidate in new[]
                 {
                     GetPropertyValue(model, "Id")?.ToString(),
                     GetPropertyValue(GetPropertyValue(model, "Data"), "Id")?.ToString()
                 })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return NormalizeCodexId(candidate!);
            }
        }

        return ConvertTypeNameToId(model.GetType().Name);
    }

    private static string NormalizeCodexId(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        return raw.Replace(" ", "_", StringComparison.Ordinal)
            .Replace("-", "_", StringComparison.Ordinal)
            .Trim()
            .ToUpperInvariant();
    }

    private static string ConvertTypeNameToId(string typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(typeName.Length * 2);
        for (var index = 0; index < typeName.Length; index++)
        {
            var character = typeName[index];
            if (index > 0
                && char.IsUpper(character)
                && (char.IsLower(typeName[index - 1]) || (index + 1 < typeName.Length && char.IsLower(typeName[index + 1]))))
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.ToString();
    }

    private static object? GetPropertyValue(object? target, string propertyName)
    {
        if (target is null)
        {
            return null;
        }

        var targetType = target.GetType();
        var property = targetType.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        if (property is not null)
        {
            try
            {
                return property.GetValue(target);
            }
            catch
            {
                return null;
            }
        }

        var field = targetType.GetField(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        try
        {
            return field?.GetValue(target);
        }
        catch
        {
            return null;
        }
    }

    private static int ReadIntProperty(object? target, string propertyName)
    {
        var value = GetPropertyValue(target, propertyName);
        if (value is null)
        {
            return 0;
        }

        try
        {
            return Convert.ToInt32(value);
        }
        catch
        {
            return 0;
        }
    }

    private void UpdateStatus(string status)
    {
        if (_statusLabel is not null)
        {
            _statusLabel.Text = status;
            _statusLabel.Modulate = _autoEnabled ? EnabledColor : DisabledColor;
        }
    }

    private void UpdateUi()
    {
        if (_toggleButton is not null)
        {
            _toggleButton.Text = _autoEnabled ? "Auto: On" : "Auto: Off";
        }

        if (_aiNameLabel is not null)
        {
            _aiNameLabel.Text = GetDisplayedAiName();
        }

        UpdateStatus(_autoEnabled ? "Auto ready" : "Auto battler off");
    }

    private string GetDisplayedAiName()
    {
        return string.Equals(_policy.DisplayName, DefaultAiDisplayName, StringComparison.Ordinal)
            ? _policy.DisplayName
            : $"{_policy.DisplayName} | {DefaultAiDisplayName}";
    }
}
