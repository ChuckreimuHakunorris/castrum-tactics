#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using CastrumTactics.AI;
using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;
using CastrumTactics.Match;
using CastrumTactics.RenderingBenchmarks;
using Godot;

public partial class Main
{
    private RenderBenchmarkRunner? _benchmark;
    private CpuMatchCoordinator.DecisionSource? _benchmarkCpu;
    private int? _benchmarkSeed;
    private MainPhaseState? _benchmarkFixture;
    private MainPhaseState? _forestUpdateExtraPiece;
    private MainPhaseState? _forestUpdateInitial;
    private BridgeReviewFixture? _bridgeReview;
    private TerrainOverflowReviewFixture? _overflowReview;
    private readonly Dictionary<string, TerrainOverflowReviewFixture> _overflowFixtures = [];
    private readonly Dictionary<string, SettlementReviewFixture> _settlementFixtures = [];
    private SettlementReviewFixture? _settlementReview;
    private bool _benchmarkSynthetic;
    private bool _replaceAfterRestart;

    private bool TryStartRenderingBenchmark()
    {
        RenderBenchmarkRequest? request;
        try
        {
            request = RenderBenchmarkRequest.Take();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            GD.PushError($"Invalid rendering benchmark request: {exception.Message}");
            GetTree().Quit(1);
            return true;
        }

        if (request is null) return false;
        if (request.Options.UsesCamera && !_board.CameraEnabled)
        {
            GD.PushError("Camera benchmarks require the Android battlefield or explicit debug review.");
            GetTree().Quit(1);
            return true;
        }
        _benchmark = new RenderBenchmarkRunner(this, request);
        _board.SetKnightIdleTuning(KnightIdleSettings.Defaults with { Enabled = false });
        if (request.Options.UsesCamera)
        {
            _board.BenchmarkCameraUpdate = started => _benchmark.Mark("camera-transform", started);
            _board.BenchmarkCameraReveal = (started, mode) => _benchmark.Mark("camera-reveal-plan", started, mode);
        }
        _board.BenchmarkSpriteSync = started => _benchmark.Mark("sprite-sync", started);
        if (request.Options.BoardTimings)
            _board.BenchmarkBoardTiming = (name, started, changed) => _benchmark.Mark(name, started, changed?.ToString());
        _board.BenchmarkWaterSetup = started => _benchmark.MarkSetup("water-mesh-depth-lookup", started);
        _board.BenchmarkOverflowSync = (started, building) =>
        {
            if (building) _benchmark.MarkSetup("terrain-overflow-bind", started);
            else _benchmark.Mark("terrain-overflow-local", started);
        };
        AddChild(_benchmark);
        return true;
    }

    internal void PrepareBenchmarkCase(string scenario, RenderBenchmarkOptions options, RenderBenchmarkCapture capture)
    {
        _board.SetCastleTiling(options.CastleTiling ?? BoardRenderer.DefaultCastleTiling);
        bool cpu = scenario is "monster" or "extended";
        _benchmarkSeed = options.Seed;
        _benchmarkCpu = cpu ? capture.CpuSource(options.CpuDiagnostics) : null;
        _benchmarkFixture = null;
        _benchmarkSynthetic = RenderBenchmarkFixtures.IsSynthetic(scenario);
        _replaceAfterRestart = false;
        _background.MotionEnabled = options.AnimateAmbient;
        _board.ApplyPreferences(new PresentationPreferences(options.ShowOpponent, !options.AnimateLegal));
        _board.SetReflectionRendering(options.Reflections ?? true);
        _board.SetFoamRendering(options.ShoreFoam ?? true);
        _board.SetShorelineTuning(ShorelineSettings.Defaults with { Enabled = options.ModularShoreline ?? true });
        _board.SetBridgeTuning(BridgeSettings.Defaults with { Railings = options.BridgeRailings ?? true });
        _board.SetTerrainOverflow(TerrainOverflowSettings.Defaults with { Enabled = options.TerrainOverflow ?? true });
        _board.SetForestTuning(ForestSettings.Defaults with
        {
            Enabled = options.ForestRendering != "legacy",
            Connections = options.ForestRendering != "primary",
        });
        _banner.SetReducedMotion(!options.AnimateTube);

        _configuration = new MatchConfiguration(cpu ? GameMode.VersusCpu : GameMode.LocalMultiplayer,
            difficulty: cpu ? CpuDifficulty.Monster : CpuDifficulty.Normal,
            ruleSet: cpu ? RuleSet.KnightSupport : RuleSet.Classic);
        foreach (var button in new[] { _playerOne, _playerTwo })
        {
            button.Disabled = cpu;
            button.MouseFilter = cpu ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            button.FocusMode = cpu ? FocusModeEnum.None : FocusModeEnum.All;
            if (cpu)
            {
                button.AddThemeStyleboxOverride("disabled", button.GetThemeStylebox("normal"));
                button.AddThemeColorOverride("font_disabled_color", button.GetThemeColor("font_color"));
            }
            else
            {
                button.RemoveThemeStyleboxOverride("disabled");
                button.RemoveThemeColorOverride("font_disabled_color");
            }
        }

        _playerButtonMinimum = MeasurePlayerButtonMinimum(_playerOne, PlayerId.PlayerOne)
            .Max(MeasurePlayerButtonMinimum(_playerTwo, PlayerId.PlayerTwo));
        string mapId = scenario switch
        {
            "turns" when options.UsesCamera => "great-divide",
            "small" or "turns" or "lifecycle" => "demonstration",
            "water-dry" => "open-meadow",
            "water-lake" => "blockhouse",
            "water-corners" => "island-keep",
            "water-heavy" => "twin-basins",
            "snow-frostcrag" => "crag-cross",
            "snow-flintmoor" => "pale-flintmoor",
            _ => "great-divide",
        };
        _mapChoice = PredefinedMapCatalog.BuiltIn.Get(mapId);
        StartMatch(_configuration);
        _board.ConfigureWater(options.WaterEffects switch
        {
            "static" => WaterMode.Static,
            "ripples" => WaterMode.Ripples,
            "lapping" => WaterMode.Lapping,
            "refraction" => WaterMode.Refraction,
            "caustics" => WaterMode.Caustics,
            "all" => WaterMode.All,
            _ => WaterMode.Default,
        });

        if (RenderBenchmarkFixtures.ReflectionScenarios.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            SetReflectionFixture(scenario, 0, true);
            return;
        }

        if (scenario is "water-mixed-shoreline" or "water-snow-shoreline")
        {
            _benchmarkSynthetic = true;
            LoadShorelineFixture(scenario == "water-mixed-shoreline" ? "mixed-bridge" : "snow-bridges", -1);
            return;
        }

        if (ShorelineReviewFixtures.DesertCases.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            LoadShorelineFixture(scenario, -1);
            return;
        }

        if (SettlementReviewFixture.Cases.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            SetSettlementReview(scenario);
            return;
        }

        if (TerrainOverflowReviewFixture.Cases.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            SetOverflowReview(scenario);
            return;
        }

        if (BridgeReviewFixture.Cases.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            var (shape, width, length, ground) = scenario switch
            {
                "bridge-ew" => ("ew", 1, 3, "grass"),
                "bridge-ns" => ("ns", 1, 3, "snow"),
                "bridge-wide" or "bridge-updates" => ("ew", 4, 5, "mixed"),
                "bridge-irregular" => ("irregular", 0, 0, "mixed"),
                _ => ("damage", 0, 0, "grass"),
            };
            SetBridgeReview(shape, width, length, ground, scenario is "bridge-ew" or "bridge-ns" ? 0 : 1);
            return;
        }

        if (ForestReviewFixtures.Scenarios.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            SetForestFixture(scenario);
            if (scenario == "forest-updates")
            {
                _forestUpdateInitial = _benchmarkFixture;
                _forestUpdateExtraPiece = ForestReviewFixtures.Create(scenario, additionalPiece: true).State;
            }
            return;
        }

        if (SnowReviewFixtures.SyntheticCases.Contains(scenario))
        {
            _benchmarkSynthetic = true;
            SetSnowFixture(scenario);
            if (scenario == "snow-updates")
            {
                _forestUpdateInitial = _benchmarkFixture;
                _forestUpdateExtraPiece = SnowReviewFixtures.Create(scenario, additionalPiece: true).State;
            }
            return;
        }

        if (scenario == "damage" || _benchmarkSynthetic)
        {
            var state = _benchmarkFixture = _benchmarkSynthetic ? RenderBenchmarkFixtures.Create(scenario) : RenderBenchmarkFixtures.ReplayHeavyDamage();
            if (_benchmarkSynthetic) _board.SetVisuals(null);
            _board.SetMatchBoard(state.Board, state.GetLegalSelections(PlayerId.PlayerOne), state.GetLegalSelections(PlayerId.PlayerTwo),
                state.Territory, PlayerId.PlayerOne);
            _banner.ShowTerritory(state.Board, state.Territory);
            if (_benchmarkSynthetic) _activeMap.Text = "Synthetic benchmark — 12 × 12";
            _phase.Text = "Main · Benchmark";
            return;
        }

        if (scenario is not ("small" or "large") && !scenario.StartsWith("water-", StringComparison.Ordinal) &&
            !SnowReviewFixtures.WinterCases.Contains(scenario)) return;
        while (_displayed.Phase == MatchPhase.Opening)
        {
            var starts = _displayed.EligiblePositions;
            BenchmarkSubmit(PlayerId.PlayerOne, starts[0]);
            BenchmarkSubmit(PlayerId.PlayerTwo, starts[1]);
        }
    }

    internal void AdvanceBenchmarkMatch(string scenario, int step)
    {
        if (_turns.Active) return;
        if (scenario == "settlement-village" && _settlementReview is { } settlement)
        {
            long started = Stopwatch.GetTimestamp();
            PublishForestFixture(settlement.State((step + 1) % 4));
            _benchmark?.Mark("board-sync", started);
            return;
        }
        if (scenario == "overflow-damage" && _overflowReview is { } overflow)
        {
            long started = Stopwatch.GetTimestamp();
            PublishForestFixture(overflow.State((step + 1) % 4));
            _benchmark?.Mark("board-sync", started);
            return;
        }
        if (scenario == "bridge-updates" && _bridgeReview is { } bridge)
        {
            long started = Stopwatch.GetTimestamp();
            PublishForestFixture(bridge.State((step + 1) % 3));
            _benchmark?.Mark("board-sync", started);
            return;
        }
        if (scenario == "reflections-updates")
        {
            long started = Stopwatch.GetTimestamp();
            SetReflectionFixture(scenario, (step + 1) % 5, false);
            _benchmark?.Mark("board-sync", started);
            return;
        }
        if (scenario is "forest-updates" or "snow-updates")
        {
            long started = Stopwatch.GetTimestamp();
            PublishForestFixture(step % 2 == 0 ? _forestUpdateExtraPiece! : _forestUpdateInitial!);
            _benchmark?.Mark("board-sync", started);
            return;
        }
        if (_match.Cpu?.Failure is { } failure) throw new InvalidOperationException("Benchmark CPU failed.", failure);
        if (_replaceAfterRestart)
        {
            _replaceAfterRestart = false;
            _mapChoice = PredefinedMapCatalog.BuiltIn.Get(_mapChoice?.Id == "demonstration" ? "open-meadow" : "demonstration");
            long started = Stopwatch.GetTimestamp();
            StartMatch(_configuration);
            _benchmark?.Mark("replacement", started, _mapChoice.Id);
            return;
        }

        if (!MatchConfiguration.IsPlayable(_displayed.Phase))
        {
            long started = Stopwatch.GetTimestamp();
            var result = _match.Session!.RestartDraft(_displayed.RoundId);
            if (result != SessionCommandResult.Accepted) throw new InvalidOperationException($"Benchmark restart was rejected: {result}.");
            _benchmark?.Mark("restart", started);
            _replaceAfterRestart = scenario == "lifecycle";
            return;
        }

        if (_configuration.CpuPlayer.HasValue)
        {
            if (!_displayed.HasSubmitted(PlayerId.PlayerOne))
            {
                // Waiting for a slower CPU should change elapsed time, not the scripted choice for a resolved state.
                int round = _displayed.ResolvedRounds + _displayed.ResolvedMainTurns;
                BenchmarkSubmit(PlayerId.PlayerOne, BenchmarkChoice(PlayerId.PlayerOne, round));
            }
            return;
        }

        bool collide = scenario == "lifecycle" && _displayed.Phase == MatchPhase.Opening;
        var first = BenchmarkChoice(PlayerId.PlayerOne, step);
        var second = collide ? first : BenchmarkChoice(PlayerId.PlayerTwo, step + 1);
        if (_benchmark?.Options.CameraMotion is "auto-pan" or "auto-zoom" && scenario == "turns")
            (first, second) = ChooseCameraBenchmarkActions(first);
        BenchmarkSubmit(PlayerId.PlayerOne, first);
        BenchmarkSubmit(PlayerId.PlayerTwo, second);
    }

    internal void SetBenchmarkCameraZoom(float zoom) => _board.FocusCamera(zoom, _board.GetRenderedGridBounds().GetCenter());

    internal float? BenchmarkCameraZoom => _board.CameraEnabled ? _board.CameraPosition.Zoom : null;

    internal void AdvanceCameraBenchmark(string motion, double elapsed, float zoom) => _board.DriveCameraBenchmark(motion, elapsed, zoom);

    private (BoardPosition, BoardPosition) ChooseCameraBenchmarkActions(BoardPosition first)
    {
        var options = _benchmark!.Options;
        var opposing = _displayed.Phase == MatchPhase.Opening
            ? _displayed.EligiblePositions : _displayed.GetMainPhaseLegalSelections(PlayerId.PlayerTwo).OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
        var second = options.CameraMotion == "auto-pan"
            ? opposing.MinBy(p => Distance(first, p)) : opposing.MaxBy(p => Distance(first, p));
        var bounds = _board.GetRenderedGridBounds();
        var far = new Vector2(first.X + second.X > _displayed.Board.Width - 1 ? bounds.Position.X : bounds.End.X,
            first.Y + second.Y > _displayed.Board.Height - 1 ? bounds.Position.Y : bounds.End.Y);
        _board.FocusCamera(options.CameraZoom ?? (options.CameraMotion == "auto-pan" ? 1.75f : 3f), far);
        return (first, second);

        static int Distance(BoardPosition a, BoardPosition b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }

    private void LoadReflectionReview(string scenario, int stage, bool refreshVisuals)
    {
        if (OS.IsDebugBuild()) SetReflectionFixture(scenario, stage, refreshVisuals);
    }

    private void LoadForestReview(string scenario)
    {
        if (OS.IsDebugBuild()) SetForestFixture(scenario);
    }

    private void LoadSnowReview(string scenario)
    {
        if (OS.IsDebugBuild()) SetSnowFixture(scenario);
    }

    private void LoadBridgeReview(string shape, int width, int length, string ground, int stage)
    {
        if (OS.IsDebugBuild()) SetBridgeReview(shape, width, length, ground, stage);
    }

    private void LoadBridgeWaterReference(string shape, int width, int length, string ground)
    {
        if (OS.IsDebugBuild()) SetBridgeReview(shape, width, length, ground, 0, waterReference: true);
    }

    private void SetBridgeReview(string shape, int width, int length, string ground, int stage, bool waterReference = false)
    {
        var fixture = _bridgeReview = BridgeReviewFixture.Create(shape, width, length, ground, waterReference);
        _board.SetVisuals(fixture.Visuals);
        PublishForestFixture(fixture.State(stage));
        _activeMap.Text = shape switch { "ew" => "East–west bridge", "ns" => "North–south bridge", _ => "Wooden bridge review" };
        _phase.Text = "Main";
    }

    private void SetBridgeReviewDamage(int stage)
    {
        if (OS.IsDebugBuild() && _bridgeReview is { } bridge) PublishForestFixture(bridge.State(stage));
    }

    private void LoadShorelineReview(string scenario, int authored)
    {
        if (OS.IsDebugBuild()) LoadShorelineFixture(scenario, authored);
    }

    private void LoadOverflowReview(string scenario)
    {
        if (OS.IsDebugBuild()) SetOverflowReview(scenario);
    }

    private void LoadSettlementReview(string scenario)
    {
        if (OS.IsDebugBuild()) SetSettlementReview(scenario);
    }

    private void SetSettlementReview(string scenario)
    {
        long start = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        bool reused = _settlementFixtures.TryGetValue(scenario, out var fixture);
        if (fixture is null)
        {
            fixture = SettlementReviewFixture.Create(scenario);
            _settlementFixtures.Add(scenario, fixture);
        }
        _benchmark?.MarkSetup(reused ? "settlement-fixture-reuse" : "settlement-appearance", start);
        _settlementReview = fixture;
        _board.SetVisuals(fixture.Visuals);
        start = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        PublishForestFixture(fixture.State(0));
        _benchmark?.MarkSetup("settlement-board-sync", start);
        _activeMap.Text = "Settlement review";
        _phase.Text = "Main";
    }

    private void SetSettlementReviewDamage(int stage)
    {
        if (OS.IsDebugBuild() && _settlementReview is { } fixture) PublishForestFixture(fixture.State(stage));
    }

    private Control? ShowSettlementReviewPreview()
    {
        if (!OS.IsDebugBuild() || _settlementReview is not { } fixture) return null;
        var preview = new MapPreview { Size = new Vector2(510, 420), ZIndex = 50 };
        AddChild(preview);
        preview.ShowMap(fixture.Map, fixture.Visuals);
        return preview;
    }

    private void SetOverflowReview(string scenario)
    {
        long started = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        bool reused = _overflowFixtures.TryGetValue(scenario, out var fixture);
        if (fixture is null)
        {
            fixture = TerrainOverflowReviewFixture.Create(scenario);
            _overflowFixtures.Add(scenario, fixture);
        }
        _overflowReview = fixture;
        _benchmark?.MarkSetup(reused ? "terrain-overflow-fixture-reuse" : "terrain-overflow-fixture-layout", started);
        _board.SetVisuals(fixture.Visuals);
        PublishForestFixture(fixture.State(0));
        _activeMap.Text = "Terrain overflow review";
        _phase.Text = "Main";
    }

    private void SetOverflowReviewDamage(int stage)
    {
        if (OS.IsDebugBuild() && _overflowReview is { } fixture) PublishForestFixture(fixture.State(stage));
    }

    private void LoadShorelineFixture(string scenario, int authored)
    {
        ShorelineFamily? family = authored < 0 ? null : (ShorelineFamily)authored;
        long started = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        var (state, visuals) = ShorelineReviewFixtures.Create(scenario, family);
        _benchmark?.MarkSetup("shoreline-fixture-layout", started);
        _board.SetVisuals(visuals);
        started = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        PublishForestFixture(state);
        _benchmark?.MarkSetup("shoreline-fixture-board-sync", started);
        _activeMap.Text = scenario.StartsWith("desert-", StringComparison.Ordinal) ? "Desert terrain review" : "Shoreline review";
        _phase.Text = "Main";
    }

    private void PlaySnowReview(int turns)
    {
        if (!OS.IsDebugBuild() || _configuration.Mode != GameMode.LocalMultiplayer) return;
        while (_displayed.Phase == MatchPhase.Opening)
        {
            var starts = _displayed.EligiblePositions;
            BenchmarkSubmit(PlayerId.PlayerOne, starts[starts.Count / 2 - 1]);
            BenchmarkSubmit(PlayerId.PlayerTwo, starts[starts.Count / 2]);
        }

        var board = _displayed.Board;
        int CenterDistance(BoardPosition position) =>
            Math.Abs(2 * position.X + 1 - board.Width) + Math.Abs(2 * position.Y + 1 - board.Height);
        for (int i = 0; i < turns && MatchConfiguration.IsPlayable(_displayed.Phase); i++)
        {
            var one = _displayed.GetMainPhaseLegalSelections(PlayerId.PlayerOne)
                .OrderBy(CenterDistance).ThenBy(p => p.Y).ThenBy(p => p.X).ToArray();
            var two = _displayed.GetMainPhaseLegalSelections(PlayerId.PlayerTwo)
                .OrderBy(CenterDistance).ThenBy(p => p.Y).ThenBy(p => p.X).ToArray();
            if (one.Length == 0 || two.Length == 0) break;
            var contested = one.Intersect(two).Take(1).ToArray();
            BenchmarkSubmit(PlayerId.PlayerOne, contested.Length == 1 ? contested[0] : one[0]);
            BenchmarkSubmit(PlayerId.PlayerTwo, contested.Length == 1 ? contested[0] : two[0]);
        }
    }

    private void SetSnowFixture(string scenario)
    {
        var (state, visuals) = SnowReviewFixtures.Create(scenario);
        _board.SetVisuals(visuals);
        PublishForestFixture(state);
        _activeMap.Text = "Snow review — 12 × 12";
        _phase.Text = "Main";
    }

    private void SetForestFixture(string scenario)
    {
        var (state, visuals) = ForestReviewFixtures.Create(scenario);
        _board.SetVisuals(visuals);
        PublishForestFixture(state);
        _activeMap.Text = "Forest review — 10 × 8";
        _phase.Text = "Main";
    }

    private void PublishForestFixture(MainPhaseState state)
    {
        _benchmarkFixture = state;
        _board.SetMatchBoard(state.Board, state.GetLegalSelections(PlayerId.PlayerOne), state.GetLegalSelections(PlayerId.PlayerTwo),
            state.Territory, PlayerId.PlayerOne);
        _banner.ShowTerritory(state.Board, state.Territory);
    }

    private void SetReflectionFixture(string scenario, int stage, bool refreshVisuals)
    {
        var (state, visuals) = RenderBenchmarkFixtures.Reflections(scenario, stage);
        _benchmarkFixture = state;
        if (refreshVisuals) _board.SetVisuals(visuals);
        _board.SetMatchBoard(state.Board, state.GetLegalSelections(PlayerId.PlayerOne), state.GetLegalSelections(PlayerId.PlayerTwo),
            state.Territory, PlayerId.PlayerOne);
        _banner.ShowTerritory(state.Board, state.Territory);
        _activeMap.Text = "Shoreline reflection review";
        _phase.Text = "Main";
    }

    private BoardPosition BenchmarkChoice(PlayerId player, int step)
    {
        var targets = _displayed.Phase == MatchPhase.Opening
            ? _displayed.EligiblePositions
            : _displayed.GetMainPhaseLegalSelections(player).OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
        return targets[step % targets.Count];
    }

    private void BenchmarkSubmit(PlayerId player, BoardPosition position)
    {
        long started = Stopwatch.GetTimestamp();
        var result = MatchConfiguration.Submit(_match.Session!, player, position, _displayed.Phase, _displayed.RoundId);
        if (result != SessionCommandResult.Accepted) throw new InvalidOperationException($"Benchmark selection was rejected: {result}.");
        _benchmark?.Mark("scripted-submit", started, $"{player}:{position.X},{position.Y}");
    }

    internal object BenchmarkBoardDigest()
    {
        var board = _benchmarkFixture?.Board ?? _displayed.Board;
        var one = _benchmarkFixture?.GetLegalSelections(PlayerId.PlayerOne) ?? _displayed.GetMainPhaseLegalSelections(PlayerId.PlayerOne);
        var two = _benchmarkFixture?.GetLegalSelections(PlayerId.PlayerTwo) ?? _displayed.GetMainPhaseLegalSelections(PlayerId.PlayerTwo);
        var cells = new byte[board.Width * board.Height * 4];
        int offset = 0, pieces = 0, damageMarkers = 0;
        for (int y = 0; y < board.Height; y++)
            for (int x = 0; x < board.Width; x++)
            {
                var cell = board.GetCell(new BoardPosition(x, y));
                cells[offset++] = (byte)cell.Terrain;
                cells[offset++] = (byte)cell.Piece;
                cells[offset++] = (byte)(cell.Owner ?? 0);
                cells[offset++] = (byte)cell.GroundHealth;
                if (cell.Piece != PieceType.None) pieces++;
                damageMarkers += TerrainCatalog.DamageMarkerCount(cell);
            }

        return new
        {
            map = _benchmarkSynthetic ? "synthetic" : _mapChoice?.Id,
            board.Width,
            board.Height,
            pieces,
            damageMarkers,
            phase = _benchmarkFixture is null ? _displayed.Phase.ToString() : "Main",
            rules = _configuration.RuleSet.ToString(),
            mode = _configuration.Mode.ToString(),
            difficulty = _configuration.CpuPlayer.HasValue ? _configuration.Difficulty.ToString() : null,
            round = _benchmarkFixture is null ? (long?)_displayed.RoundId : null,
            oneLegal = one.Count,
            twoLegal = two.Count,
            sharedLegal = one.Count(two.Contains),
            digest = Convert.ToHexString(SHA256.HashData(cells)),
        };
    }
}
