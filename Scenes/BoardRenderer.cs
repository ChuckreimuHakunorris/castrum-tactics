#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CastrumTactics.Domain;
using Godot;

/// <summary>Presents the board snapshot, including terrain, territory, pieces, and selection highlights.</summary>
/// <remarks>
/// Uses the same square cells for drawing, sprite placement, and hit testing.
/// Terrain, secured territory, and the tile grid draw beneath the pieces. Turn indicators draw above them.
/// </remarks>
public partial class BoardRenderer : Control
{
    internal const bool DefaultCastleTiling = false;
    private const int GridLayer = 1;
    private const int PieceLayer = 2;
    private const int BridgeRailingLayer = 3;
    private const int ForestPieceLayer = 4;
    private const int DamageLayer = 5;
    private const int LegalTargetLayer = 6;
    private const int SelectionLayer = 7;
    private const float GraveFootprint = 1f;
    private const float FrameReserve = 6f;
    private static readonly Color GridColor = new("#18200d55");
    private static readonly Color SelectionColor = new("#defaff");

    private BoardState? _board;
    private BoardVisuals? _visuals;
    private BoardVisuals? _anonymousVisuals;
    private WaterSurface? _waterSurface;
    private IReadOnlyDictionary<string, Variant>? _waterTuning;
    private Node2D? _waterForeground;
    private BridgeSettings _bridgeSettings = BridgeSettings.Defaults;
    private BridgeRailingOverlay? _bridgeRailings;
    private bool _bridgePiecesDirty;
    private ForestSurface? _forestSurface;
    private ForestPieceOverlay? _forestPieceOverlay;
    private ForestSettings _forestSettings = ForestSettings.Defaults;
    private SnowSettings _snowSettings = SnowSettings.Defaults;
    private SandSettings _sandSettings = SandSettings.Defaults;
    private SettlementSettings _settlements = SettlementSettings.Defaults;
    private TerrainOverflowSettings _overflowSettings = TerrainOverflowSettings.Defaults;
    private TerrainOverflowSurface? _overflow;
    private ShorelineSettings _shorelineSettings = ShorelineSettings.Defaults;
    private bool _castleTiling = DefaultCastleTiling;
    private WaterMode _waterMode;
    internal Action<long>? BenchmarkWaterSetup { get; set; }
    internal Action<long, bool>? BenchmarkOverflowSync { get; set; }
    private readonly List<WaterReflection> _reflectedSources = [];
    private bool _reflectionsDirty;
    private bool _reflectionRendering = true;
    private bool _foamRendering = true;
    private TerritoryAnalysis? _territory;
    private HashSet<BoardPosition> _eligiblePositions = [];
    private readonly List<(BoardPosition Position, Sprite2D Sprite, float Footprint)> _pieceSprites = [];
    private RenderedPiece?[,]? _piecesByCell;
    private HashSet<BoardPosition> _opposingPositions = [];
    private PlayerId _activePlayer = PlayerId.PlayerOne;
    private PresentationPreferences _preferences = new();
    private FactionPieceArt? _knightArt;
    private FactionPieceArt? _castleArt;
    private readonly Dictionary<int, FactionPieceArt> _wallArt = [];
    private Texture2D? _graveTexture;
    private float? _graveBottomInset;
    private Node2D? _gridOverlay;
    private Node2D? _damageOverlay;
    private Node2D? _legalOverlay;
    private Node2D? _selectionOverlay;
    private Texture2D _tileQuad = null!;
    private ShaderMaterial _gridMaterial = null!;
    private ShaderMaterial _legalMaterial = null!;
    private Shader _animatedLegalShader = null!;
    private Shader _staticLegalShader = null!;
    private StyleBoxFlat _frameStyle = null!;
    private TerritoryScoreBanner? _scoreBanner;
    internal Action<long>? BenchmarkSpriteSync { get; set; }
    internal Action<string, long, int?>? BenchmarkBoardTiming { get; set; }

    /// <summary>Gets the provisional selection for the current view, if any.</summary>
    public BoardPosition? SelectedPosition { get; private set; }

    /// <summary>Reports that a player highlighted a different eligible board position.</summary>
    public event Action? SelectionChanged;

    /// <summary>Requests confirmation when the current provisional square is pressed again while it is still eligible.</summary>
    /// <remarks>The renderer leaves the highlight in place for the caller to submit or clear.</remarks>
    public event Action? SelectionConfirmed;

    /// <summary>Gets the fitted square-cell grid bounds in the renderer's local coordinates.</summary>
    /// <returns>The grid rectangle at fit, or an empty rectangle before a board is assigned.</returns>
    public Rect2 GetRenderedGridBounds() => _board is { } board ? GetGeometry(board).Bounds : default;

    /// <summary>Displays the supplied board, updates its pieces, and clears the provisional selection.</summary>
    /// <param name="board">The snapshot providing the board's dimensions, terrain, and pieces.</param>
    /// <param name="eligiblePositions">
    /// The targets for the active player. Pass an empty collection or null to disable selection.
    /// </param>
    /// <param name="territory">The territory analysis for the same snapshot, or null during the opening draft.</param>
    /// <exception cref="ArgumentNullException"><paramref name="board"/> is null.</exception>
    public void SetBoard(BoardState board, IEnumerable<BoardPosition>? eligiblePositions = null, TerritoryAnalysis? territory = null)
    {
        if (_visuals is null && !ReferenceEquals(_board, board)) _anonymousVisuals = null;
        SetMatchBoard(board, eligiblePositions, [], territory, PlayerId.PlayerOne);
    }

    internal void SetVisuals(BoardVisuals? visuals)
    {
        if (!ReferenceEquals(_visuals, visuals)) _overflow?.Hide();
        if (!ReferenceEquals(_visuals?.Bridges, visuals?.Bridges))
        {
            _bridgePiecesDirty = true;
            _bridgeRailings?.Hide();
        }
        _visuals = visuals;
        _visuals?.SetSnowTuning(_snowSettings);
        _visuals?.SetSandTuning(_sandSettings);
        _anonymousVisuals = null;
        if (visuals?.Water is { } water)
        {
            long setupStarted = BenchmarkWaterSetup is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
            _reflectionsDirty = true;
            if (_waterSurface is null)
            {
                _waterSurface = new(BattlefieldContent);
                _waterForeground = new Node2D { Name = "WaterForeground" };
                _waterForeground.Draw += DrawWaterForeground;
                BattlefieldContent.AddChild(_waterForeground);
            }
            _waterSurface.Use(water);
            _waterSurface.SetBridgeReflections(visuals.Bridges, _bridgeSettings);
            _waterSurface.SetShoreline(_shorelineSettings);
            _waterSurface.SetReflectionRendering(_reflectionRendering);
            _waterSurface.SetFoamRendering(_foamRendering);
            _waterSurface.SetEffects(_waterMode, !_preferences.ReduceMotion);
            if (_waterTuning is not null) _waterSurface.SetTuning(_waterTuning);
            _waterForeground!.Show();
            BenchmarkWaterSetup?.Invoke(setupStarted);
        }
        else
        {
            _waterSurface?.Hide();
            _waterForeground?.Hide();
        }
        SetForestLayout(visuals?.Forest);
        RedrawTerrain();
    }

    internal void SetMatchBoard(BoardState board, IEnumerable<BoardPosition>? eligiblePositions,
        IEnumerable<BoardPosition> opposing, TerritoryAnalysis? territory, PlayerId activePlayer)
    {
        ArgumentNullException.ThrowIfNull(board);

        long boardStarted = StartBoardTiming();
        _opposingPositions = new HashSet<BoardPosition>(opposing);
        _eligiblePositions = eligiblePositions is null ? [] : new HashSet<BoardPosition>(eligiblePositions);
        _activePlayer = activePlayer;
        bool piecesMayHaveChanged = _bridgePiecesDirty || !ReferenceEquals(_board, board);
        bool dimensionsChanged = _board is not { } previous || previous.Width != board.Width || previous.Height != board.Height;
        if (dimensionsChanged) _anonymousVisuals = null;
        if (_visuals is null && _anonymousVisuals is null)
            _anonymousVisuals = BoardVisuals.Anonymous(board);
        _board = board;
        _territory = territory;
        UpdateTerrainOverflow(board);
        ApplyLegalMaterial();

        if (piecesMayHaveChanged)
        {
            if (!CameraEnabled) LayoutBanner(board);
            else if (dimensionsChanged) RefreshBattlefieldCamera();
            long syncStart = BenchmarkSpriteSync is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
            UpdatePieceSprites(board);
            UpdateWaterReflections(board);
            BenchmarkSpriteSync?.Invoke(syncStart);
            _gridOverlay?.QueueRedraw();
            _damageOverlay?.QueueRedraw();
        }
        else if (_reflectionsDirty) UpdateWaterReflections(board);

        UpdateLastMovePulse();
        RedrawTerrain();
        _waterForeground?.QueueRedraw();
        _forestSurface?.Canvas.QueueRedraw();
        ClearSelection();
        BenchmarkBoardTiming?.Invoke("renderer-board-sync", boardStarted, null);
    }

    internal void ApplyPreferences(PresentationPreferences preferences)
    {
        bool reducedMotionChanged = _preferences.ReduceMotion != preferences.ReduceMotion;
        bool changed = _preferences.ShowOpponentLegalTargets != preferences.ShowOpponentLegalTargets ||
            reducedMotionChanged;
        bool pulseMotionChanged = reducedMotionChanged ||
            _preferences.PlayTurnResolutionAnimations != preferences.PlayTurnResolutionAnimations;
        _preferences = preferences;
        if (reducedMotionChanged && _knightIdleSettings.Enabled) RefreshKnightIdleMaterials();
        if (pulseMotionChanged) ApplyLastMoveMotion();
        if (!changed) return;
        ApplyLegalMaterial();
        _waterSurface?.SetEffects(_waterMode, !_preferences.ReduceMotion);
        RedrawIndicators();
    }

    internal void ConfigureWater(WaterMode mode)
    {
        _waterMode = mode;
        _waterSurface?.SetEffects(mode, !_preferences.ReduceMotion);
    }

    private void SetWaterReviewMode(int mode) => ConfigureWater((WaterMode)mode);

    internal void SetShorelineTuning(ShorelineSettings settings)
    {
        _shorelineSettings = settings;
        _waterSurface?.SetShoreline(settings);
    }

    internal void SetBridgeTuning(BridgeSettings settings)
    {
        if (_bridgeSettings == settings) return;
        bool lowerRailsChanged = _bridgeSettings.Railings != settings.Railings ||
            _bridgeSettings.HorizontalHeight != settings.HorizontalHeight;
        _bridgeSettings = settings;
        _waterForeground?.QueueRedraw();
        if (lowerRailsChanged)
        {
            if (_board is { } board) UpdateBridgeRailingOverlay(board);
            _waterSurface?.SetBridgeReflections(_visuals?.Bridges, settings);
        }
    }

    private void UpdateBridgeRailingOverlay(BoardState board)
    {
        var layout = _visuals?.Bridges;
        long started = StartBoardTiming();
        if (_bridgeRailings is null)
        {
            if (!_bridgeSettings.Railings || layout?.Railings.Any(edge => edge.Side == BridgeSide.South) != true) return;
            _bridgeRailings = new BridgeRailingOverlay(BattlefieldContent, BridgeRailingLayer);
            var geometry = GetGeometry(board);
            if (geometry.CellPitch > 0) _bridgeRailings.Fit(geometry.Bounds.Position, geometry.CellPitch);
        }
        _bridgeRailings.Update(layout, _bridgeSettings, _pieceSprites);
        BenchmarkBoardTiming?.Invoke("bridge-overlay-sync", started, null);
    }

    internal void SetWaterTuning(IReadOnlyDictionary<string, Variant> values)
    {
        _waterTuning = values;
        _waterSurface?.SetTuning(values);
    }

    internal void SetForestTuning(ForestSettings settings)
    {
        if (settings == _forestSettings) return;
        _forestSettings = settings;
        SetForestLayout(_visuals?.Forest);
        if (_board is { } board) UpdateWaterReflections(board);
        RedrawTerrain();
    }

    internal void SetSandTuning(SandSettings settings)
    {
        if (settings == _sandSettings) return;
        _sandSettings = settings;
        _visuals?.SetSandTuning(settings);
        RedrawTerrain();
    }

    internal void SetSnowTuning(SnowSettings settings)
    {
        if (settings == _snowSettings) return;
        _snowSettings = settings;
        _visuals?.SetSnowTuning(settings);
        if (_board is { } board) UpdateTerrainOverflow(board, floorChanged: true);
        RedrawTerrain();
    }

    internal void SetTerrainOverflow(TerrainOverflowSettings settings)
    {
        if (_overflowSettings == settings) return;
        _overflowSettings = settings;
        if (_gridOverlay is { } grid) grid.Visible = settings.Grid;
        if (_board is { } board) UpdateTerrainOverflow(board);
        RedrawTerrain();
    }

    internal void SetSettlements(SettlementSettings settings)
    {
        _settlements = settings;
        RedrawTerrain();
        _overflow?.Foreground.QueueRedraw();
    }

    private string ReadSettlementTexture(int x, int y)
    {
        var visual = (_visuals ?? _anonymousVisuals)?.At(new(x, y)) ?? default;
        var look = _settlements.Apply(visual.Settlement);
        return look.Object == SettlementObject.None ? "" : SettlementTerrain.TexturePath(look);
    }

    private bool ReadPavingVisible(int x, int y)
    {
        var position = new BoardPosition(x, y);
        return _board is { } board && SettlementTerrain.ShowsPaving(board.GetCell(position),
            (_visuals ?? _anonymousVisuals)?.At(position) ?? default, _settlements);
    }

    private void UpdateTerrainOverflow(BoardState board, bool floorChanged = false)
    {
        if (_visuals?.Overflow is not { } layout || layout.Width != board.Width || layout.Height != board.Height)
        {
            _overflow?.Hide();
            _waterSurface?.SetOverflowShoreline(null);
            return;
        }
        bool enabled = _overflowSettings.Shows(OverflowFamily.Snow) || _overflowSettings.Shows(OverflowFamily.Grass);
        if (_overflow is null && !enabled) return;
        bool building = !ReferenceEquals(_overflow?.State?.Layout, layout);
        long started = BenchmarkOverflowSync is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
        _overflow ??= new TerrainOverflowSurface(BattlefieldContent, DrawOverflowForeground);
        bool shoreChanged = _overflow.Sync(layout, _overflowSettings, board, _visuals.At, floorChanged);
        if (shoreChanged && _visuals.Water is { } water)
            _waterSurface?.SetOverflowShoreline(_overflow.Active ?
                _overflow.State?.ResolveShoreline(water, _visuals.At, _overflowSettings) : null);
        if (enabled && (_overflow.State?.LastUpdated > 0 || building))
            BenchmarkOverflowSync?.Invoke(started, building);
    }

    private int ReadOverflowTiles() => _overflow is { Active: true, State: { } state } ? state.ActiveReceivers : 0;
    private int ReadOverflowUpdatedTiles() => _overflow?.State?.LastUpdated ?? 0;

    internal void SetCastleTiling(bool enabled)
    {
        if (enabled == _castleTiling) return;
        _castleTiling = enabled;
        if (_board is not { } board) return;
        UpdatePieceSprites(board);
        UpdateLastMovePulse();
        UpdateWaterReflections(board);
    }

    private void SetForestLayout(ForestLayout? layout)
    {
        if (layout is not null)
        {
            _forestSurface ??= new ForestSurface(BattlefieldContent, DrawForestTerritory);
            // The grid and pieces use higher Z indices. Within terrain, leave the bridge deck above trees.
            if (_waterForeground is not null)
            {
                BattlefieldContent.MoveChild(_forestSurface.Canvas, -1);
                BattlefieldContent.MoveChild(_waterForeground, -1);
            }
        }
        _forestSurface?.Use(layout, _forestSettings);
        UpdateForestPieceOverlay();
    }

    private void UpdateForestPieceOverlay()
    {
        if (_forestSurface is not { } forest) return;
        long started = StartBoardTiming();
        if (forest.Trees.Count > 0 && _forestPieceOverlay is null)
            _forestPieceOverlay = new ForestPieceOverlay(BattlefieldContent, ForestPieceLayer, ForestArtwork.Atlas);
        if (_forestPieceOverlay is { } overlay)
        {
            overlay.Update(forest.Trees, _pieceSprites);
            BenchmarkBoardTiming?.Invoke("forest-overlay-sync", started, null);
        }
    }

    private bool DrawsTrees => _forestSettings.Enabled && _visuals?.Forest is not null;

    private int ReadForestTreeCount() => _forestSurface?.Trees.Count ?? 0;

    private int ReadWaterAtlasIndex(int x, int y) => _visuals?.Water?.At(new(x, y))?.Shape.AtlasIndex ?? -1;

    private int ReadWaterReflectionCount() => _visuals?.Water is null ? 0 : _waterSurface?.ReflectionCount ?? 0;

    private int ReadBridgeRailingCount() => _visuals?.Bridges?.Railings.Count ?? 0;

    private bool ReadPieceSpriteVisible(int x, int y) => _pieceSprites.Exists(entry => entry.Position == new BoardPosition(x, y));

    internal void SetReflectionRendering(bool enabled)
    {
        _reflectionRendering = enabled;
        _waterSurface?.SetReflectionRendering(enabled);
        if (_board is { } board) UpdateWaterReflections(board);
    }

    internal void SetFoamRendering(bool enabled)
    {
        _foamRendering = enabled;
        _waterSurface?.SetFoamRendering(enabled);
    }

    private void ApplyLegalMaterial()
    {
        if (_legalOverlay is null) return;

        bool showFrames = _territory is not null && (_eligiblePositions.Count > 0 ||
            (_preferences.ShowOpponentLegalTargets && _opposingPositions.Count > 0));
        _legalOverlay.Material = showFrames ? _legalMaterial : null;
        if (!showFrames) return;

        var shader = _preferences.ReduceMotion ? _staticLegalShader : _animatedLegalShader;
        if (_legalMaterial.Shader != shader) _legalMaterial.Shader = shader;
        PlayerId opposing = _activePlayer == PlayerId.PlayerOne ? PlayerId.PlayerTwo : PlayerId.PlayerOne;
        _legalMaterial.SetShaderParameter("active_color", FactionPalette.GetColor(_activePlayer));
        _legalMaterial.SetShaderParameter("opposing_color", FactionPalette.GetColor(opposing));
    }

    /// <summary>Removes the provisional highlight and restores the usual legal frame.</summary>
    public void ClearSelection()
    {
        SelectedPosition = null;
        RedrawIndicators();
    }

    /// <summary>Initializes the grid and indicator layers and keeps them aligned during resize.</summary>
    public override void _Ready()
    {
        _scoreBanner = GetNodeOrNull<TerritoryScoreBanner>("TerritoryScoreBanner");
        TextureFilter = TextureFilterEnum.Linear;
        InitializeBattlefieldCamera();
        var shader = GD.Load<Shader>("res://Shaders/selection_indicator.gdshader");
        // Textured quads give the shader a full 0–1 UV range for every tile.
        using var pixel = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        pixel.Fill(Colors.White);
        _tileQuad = ImageTexture.CreateFromImage(pixel);
        _gridMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/tile_grid.gdshader") };
        _gridMaterial.SetShaderParameter("grid_color", GridColor);
        _gridOverlay = new Node2D
        {
            Name = "TileGrid",
            ZIndex = GridLayer,
            Material = _gridMaterial,
        };
        _animatedLegalShader = GD.Load<Shader>("res://Shaders/legal_frame.gdshader");
        _staticLegalShader = GD.Load<Shader>("res://Shaders/legal_frame_static.gdshader");
        _legalMaterial = new ShaderMaterial();
        _frameStyle = new StyleBoxFlat
        {
            BgColor = new Color("#cbdff5"),
            ShadowColor = new Color("#0f264d52"),
            ShadowSize = 3,
            ShadowOffset = new Vector2(0, 1),
        };
        _frameStyle.SetCornerRadiusAll(4);
        _legalOverlay = new Node2D
        {
            Name = "LegalTargets",
            ZIndex = LegalTargetLayer,
        };
        _selectionOverlay = new Node2D
        {
            Name = "ProvisionalSelection",
            ZIndex = SelectionLayer,
            Material = CreateIndicatorMaterial(shader, SelectionColor, 0.10f),
        };
        _damageOverlay = new Node2D { Name = "GroundDamage", ZIndex = DamageLayer };
        _damageOverlay.Draw += DrawGroundDamage;
        _gridOverlay.Draw += DrawTileGrid;
        _legalOverlay.Draw += DrawLegalTargets;
        _selectionOverlay.Draw += DrawProvisionalSelection;
        BattlefieldContent.AddChild(_gridOverlay);
        BattlefieldContent.AddChild(_damageOverlay);
        BattlefieldContent.AddChild(_legalOverlay);
        BattlefieldContent.AddChild(_selectionOverlay);
        ApplyLegalMaterial();
        Resized += RefreshLayout;
        RefreshLayout();
    }

    /// <summary>Handles left-button and touch presses that reach the board after GUI input.</summary>
    /// <param name="inputEvent">A viewport event. Emulated, canceled, and release events are ignored.</param>
    /// <remarks>Misses preserve the highlight. An eligible hit consumes the event and highlights or confirms the square.</remarks>
    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (CameraEnabled || PresentationBlocked || _board is not { } board || _eligiblePositions.Count == 0 ||
            !IsVisibleInTree() || inputEvent.Device == InputEvent.DeviceIdEmulation)
        {
            return;
        }

        Vector2? viewportPoint = inputEvent switch
        {
            InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, Canceled: false } mouse => mouse.Position,
            InputEventScreenTouch { Pressed: true, Canceled: false } touch => touch.Position,
            _ => null,
        };
        if (viewportPoint is not { } point)
        {
            return;
        }

        SelectAt(board, MakeCanvasPositionLocal(point));
    }

    private void SelectAt(BoardState board, Vector2 fittedPoint)
    {
        if (PresentationBlocked || GetGeometry(board).HitTest(fittedPoint) is not { } position || !_eligiblePositions.Contains(position))
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        if (SelectedPosition == position)
        {
            SelectionConfirmed?.Invoke();
            return;
        }

        SelectedPosition = position;
        RedrawIndicators();
        SelectionChanged?.Invoke();
    }

    /// <summary>Draws the visible board frame and, on desktop, the battlefield beneath pieces and indicators.</summary>
    public override void _Draw()
    {
        if (_board is not { } board || _frameStyle is null) return;
        var geometry = GetGeometry(board);
        if (geometry.CellPitch <= 0) return;
        var frame = CameraEnabled ? _cameraWindow : geometry.Bounds;
        if (frame.HasArea()) DrawStyleBox(_frameStyle, frame.Grow(2));
        if (!CameraEnabled) DrawBattlefield(board, geometry);
    }

    private void DrawZoomedBattlefield()
    {
        if (_board is not { } board) return;
        var geometry = GetGeometry(board);
        if (geometry.CellPitch > 0) DrawBattlefield(board, geometry);
    }

    private void DrawBattlefield(BoardState board, BoardGeometry geometry)
    {
        _waterSurface?.Fit(geometry.Bounds, CameraEnabled);
        _bridgeRailings?.Fit(geometry.Bounds.Position, geometry.CellPitch);
        _forestSurface?.Fit(geometry.Bounds, CameraEnabled);
        _overflow?.Fit(geometry.Bounds, CameraEnabled);
        _forestPieceOverlay?.Fit(geometry.Bounds, new Vector2(board.Width, board.Height));
        var insets = GridInsets(geometry);
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var position = new BoardPosition(x, y);
                if (_visuals?.Water?.At(position) is not null) continue;
                Rect2 tile = geometry.GetCellRect(position);
                CellState cell = board.GetCell(position);
                TileVisual visual = (_visuals ?? _anonymousVisuals)?.At(position) ?? default;
                if (DrawsTrees && ForestLayout.FamilyOf(visual.Terrain) != ForestFamily.None)
                {
                    BoardTerrainArt.DrawForestFloor(BattlefieldContent, tile, visual);
                    continue;
                }
                Rect2? interior = null;
                bool rock = cell.Terrain == TerrainType.Inaccessible && visual.Terrain is null or "rock";
                if (_overflow is { Active: true, State.Layout: var overflowLayout } &&
                    overflowLayout.Participates(y * board.Width + x) &&
                    (rock || visual.Settlement.Object != SettlementObject.None || BoardTerrainArt.OverflowObjectSlot(visual) >= 0))
                {
                    BoardTerrainArt.DrawForestFloor(BattlefieldContent, tile, visual.Terrain == "forest" ? visual : default);
                    continue;
                }
                if (rock || visual.Settlement.Object >= SettlementObject.Wall)
                {
                    interior = TileInterior(board, position, tile, insets);
                }
                BoardTerrainArt.Draw(BattlefieldContent, tile, cell, visual, interior, _settlements);
                if (_overflow?.Active != true && SettlementTerrain.ShowsPaving(cell, visual, _settlements))
                    BoardTerrainArt.DrawPaving(BattlefieldContent, tile);
                if (!DrawsTrees && _overflow?.Active != true) DrawTerritory(tile, position, BattlefieldContent);
            }
        }
    }

    private void DrawOverflowForeground(CanvasItem canvas)
    {
        if (_board is not { } board || _visuals is not { } visuals || _overflow?.State is not { } state) return;
        var geometry = GetGeometry(board);
        if (geometry.CellPitch <= 0) return;
        var insets = GridInsets(geometry);
        for (int i = 0; i < board.Width * board.Height; i++)
        {
            var position = state.Layout.Position(i);
            if (visuals.Water?.At(position) is not null) continue;
            var tile = geometry.GetCellRect(position);
            var cell = board.GetCell(position);
            var visual = visuals.At(position);
            if (SettlementTerrain.ShowsPaving(cell, visual, _settlements)) BoardTerrainArt.DrawPaving(canvas, tile);
            if (state.Layout.Participates(i))
            {
                if (BoardTerrainArt.RockForeground(cell, visual) is { } rock)
                {
                    Rect2 room = TileInterior(board, position, tile, insets);
                    if (room.HasArea()) canvas.DrawTextureRect(rock, BoardTerrainArt.FitRock(rock, room), false);
                }
                else if (visual.Settlement.Object != SettlementObject.None)
                {
                    BoardTerrainArt.DrawSettlement(canvas, tile, TileInterior(board, position, tile, insets),
                        _settlements.Apply(visual.Settlement));
                }
                else if (BoardTerrainArt.OverflowObjectSlot(visual) is int slot && slot >= 0 &&
                    !(DrawsTrees && visual.Terrain == "forest"))
                {
                    BoardTerrainArt.DrawOverflowObject(canvas, tile, slot);
                }
                var family = state.Layout.Family(i);
                if (_overflowSettings.Boundaries && state.IsHealthy(i) && _overflowSettings.Shows(family))
                    canvas.DrawRect(tile.Grow(-1), family == OverflowFamily.Snow ? new Color("#cf9fff") : new Color("#32f395"),
                        filled: false, width: 1.5f);
            }
            if (!DrawsTrees) DrawTerritory(tile, position, canvas);
        }
    }

    private void DrawForestTerritory(CanvasItem canvas)
    {
        if (!DrawsTrees || _territory is null || _board is not { } board) return;
        var geometry = GetGeometry(board);
        for (int y = 0; y < board.Height; y++)
            for (int x = 0; x < board.Width; x++)
            {
                var position = new BoardPosition(x, y);
                if (_visuals?.Water?.At(position) is null)
                    DrawTerritory(geometry.GetCellRect(position), position, canvas);
            }
    }

    private (Vector2 Inner, Vector2 Outer) GridInsets(BoardGeometry geometry)
    {
        var transform = GetViewportTransform() * GetGlobalTransform();
        Vector2 pixel = Vector2.One / new Vector2(transform.X.Length(), transform.Y.Length());
        // Match tile_grid's proportional width, one-pixel minimum and half-pixel coverage fringe.
        float halfLinePixels = Mathf.Max(0.5f, 0.02f * geometry.CellPitch / Mathf.Max(pixel.X, pixel.Y));
        return (pixel * (halfLinePixels + 0.5f), pixel * (Mathf.Max(1, halfLinePixels) + 0.5f));
    }

    private static Rect2 TileInterior(BoardState board, BoardPosition p, Rect2 tile, (Vector2 Inner, Vector2 Outer) inset) =>
        tile.GrowIndividual(p.X == 0 ? -inset.Outer.X : -inset.Inner.X, p.Y == 0 ? -inset.Outer.Y : -inset.Inner.Y,
            p.X == board.Width - 1 ? -inset.Outer.X : -inset.Inner.X, p.Y == board.Height - 1 ? -inset.Outer.Y : -inset.Inner.Y);

    private void DrawWaterForeground()
    {
        if (_board is not { } board || _visuals?.Bridges is not { } bridges || _waterForeground is not { } foreground) return;
        var geometry = GetGeometry(board);
        foreach (var deck in bridges.Decks)
            BridgeArt.DrawDeck(foreground, geometry.GetCellRect(deck.Position), deck.Orientation, board.GetCell(deck.Position));
        // South rails draw above pieces on their own tile. The other rails stay in adjacent water.
        if (_bridgeSettings.Railings)
            foreach (var edge in bridges.Railings)
                if (edge.Side != BridgeSide.South)
                    BridgeArt.DrawRailing(foreground, geometry.GetCellRect(edge.Position), edge, _bridgeSettings);
        foreach (var deck in bridges.Decks)
            DrawTerritory(geometry.GetCellRect(deck.Position), deck.Position, foreground);
        if (!_bridgeSettings.Markers) return;
        foreach (var edge in bridges.Railings)
            BridgeArt.DrawMarker(foreground, geometry.GetCellRect(edge.Position), edge.Side, external: true);
        foreach (var edge in bridges.InternalEdges)
            BridgeArt.DrawMarker(foreground, geometry.GetCellRect(edge.Position), edge.Side, external: false);
    }

    private void DrawGroundDamage()
    {
        if (_board is not { } board || _damageOverlay is not { } overlay) return;
        var geometry = GetGeometry(board);
        if (geometry.CellPitch <= 0) return;

        for (int y = 0; y < board.Height; y++)
            for (int x = 0; x < board.Width; x++)
            {
                var position = new BoardPosition(x, y);
                int count = TerrainCatalog.DamageMarkerCount(board.GetCell(position));
                if (count == 0) continue;

                // Marks stay above pieces and tint, inside the legal frame, in the same corner on every surface.
                Rect2 tile = geometry.GetCellRect(position);
                for (int mark = 0; mark < count; mark++)
                {
                    Vector2 center = tile.Position + tile.Size * new Vector2(0.84f - mark * 0.16f, 0.84f);
                    float radius = geometry.CellPitch * 0.042f;
                    overlay.DrawCircle(center, radius * 1.28f, new Color("#362624"), antialiased: true);
                    overlay.DrawCircle(center, radius * 0.72f, new Color("#ffe3a2"), antialiased: true);
                }
            }
    }

    private string DescribeVisualTile(int x, int y)
    {
        var visual = _visuals?.At(new BoardPosition(x, y)) ?? default;
        return visual.Terrain is { } terrain ? $"{terrain}/{visual.ArtVariant}"
            : $"{visual.Variant}/{visual.NorthRockEdge}/{visual.StoneAccent}";
    }

    private int ReadDamageMarkerCount(int x, int y) =>
        _board is { } board ? TerrainCatalog.DamageMarkerCount(board.GetCell(new BoardPosition(x, y))) : 0;

    private int ReadGroundDamage(int x, int y) =>
        _board is { } board ? TerrainCatalog.Damage(board.GetCell(new BoardPosition(x, y))) : 0;

    private string ReadTerrainVariation(int x, int y) =>
        (_visuals ?? _anonymousVisuals)?.At(new BoardPosition(x, y)).Appearance?.ToString() ?? "";

    private string ReadTerrainTexture(int x, int y)
    {
        var position = new BoardPosition(x, y);
        return _board is { } board
            ? BoardTerrainArt.GetTexturePath(board.GetCell(position), (_visuals ?? _anonymousVisuals)?.At(position) ?? default)
            : "";
    }

    private string[] ReadTerrainCatalogPaths() => TerrainCatalog.Types
        .Where(pair => !SettlementTerrain.IsObject(pair.Key))
        .SelectMany(pair => pair.Value.Variants.SelectMany(variant =>
            Enumerable.Range(0, pair.Value.Playable ? TerrainCatalog.FullHealth + 1 : 1)
                .Select(damage => BoardTerrainArt.PathFor(pair.Key, variant, damage))))
        .Concat(SettlementTerrain.ArtworkPaths())
        .ToArray();

    private int ReadLegalTargetKind(int x, int y)
    {
        var position = new BoardPosition(x, y);
        return _territory is null ? 0 : (int)TargetKind(position);
    }

    private LegalTargetKind TargetKind(BoardPosition position) => MatchPresentation.Classify(
        _eligiblePositions.Contains(position), _opposingPositions.Contains(position), _preferences.ShowOpponentLegalTargets);

    private static ShaderMaterial CreateIndicatorMaterial(Shader shader, Color color, float borderWidth)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("indicator_color", color);
        material.SetShaderParameter("border_width", borderWidth);
        material.SetShaderParameter("fade_depth", 0.06f);
        material.SetShaderParameter("fade_opacity", 0.22f);
        return material;
    }

    private void DrawTileGrid()
    {
        if (_board is not { } board || _gridOverlay is not { } overlay || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        var geometry = GetGeometry(board);
        _gridMaterial.SetShaderParameter("grid_size", new Vector2(board.Width, board.Height));
        overlay.DrawTextureRect(_tileQuad, geometry.Bounds, tile: false);
    }

    private void DrawLegalTargets()
    {
        if (_board is not { } board || _legalOverlay is not { } overlay || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        var geometry = GetGeometry(board);
        foreach (BoardPosition position in _eligiblePositions)
        {
            if (!board.IsWithinBounds(position)) continue;

            Rect2 tile = geometry.GetCellRect(position);
            if (_territory is null)
            {
                DraftShield.Draw(overlay, tile);
                continue;
            }

            var kind = TargetKind(position);
            if (position != SelectedPosition || kind == LegalTargetKind.Shared)
            {
                DrawFrame(tile, kind);
            }
        }

        if (_territory is null || !_preferences.ShowOpponentLegalTargets) return;
        foreach (BoardPosition position in _opposingPositions)
        {
            if (!_eligiblePositions.Contains(position) && board.IsWithinBounds(position))
                DrawFrame(geometry.GetCellRect(position), LegalTargetKind.Opposing);
        }

        void DrawFrame(Rect2 tile, LegalTargetKind kind) =>
            overlay.DrawTextureRect(_tileQuad, tile, tile: false, new Color((int)kind / 4f, 0, 0));
    }

    private void DrawProvisionalSelection()
    {
        if (_board is { } board && _selectionOverlay is { } overlay &&
            SelectedPosition is { } position && Size.X > 0 && Size.Y > 0)
        {
            var geometry = GetGeometry(board);
            var tile = geometry.GetCellRect(position);
            if (_territory is not null && TargetKind(position) == LegalTargetKind.Shared)
                tile = tile.Grow(-geometry.CellPitch * 0.115f);
            overlay.DrawTextureRect(_tileQuad, tile, tile: false);
        }
    }

    private void RedrawIndicators()
    {
        _legalOverlay?.QueueRedraw();
        _selectionOverlay?.QueueRedraw();
    }

    private void UpdatePieceSprites(BoardState board)
    {
        long started = StartBoardTiming();
        bool bridgeLayoutChanged = _bridgePiecesDirty;
        _bridgePiecesDirty = false;
        int changed = 0;
        var pieces = _piecesByCell;
        if (pieces is null || pieces.GetLength(0) != board.Height || pieces.GetLength(1) != board.Width)
        {
            changed = _pieceSprites.Count;
            foreach (var (_, sprite, _) in _pieceSprites) RemovePieceSprite(sprite);
            _pieceSprites.Clear();
            pieces = _piecesByCell = new RenderedPiece?[board.Height, board.Width];
        }

        var geometry = GetGeometry(board);
        Func<BoardPosition, CellState>? castleCell = _castleTiling ? board.GetCell : null;
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var position = new BoardPosition(x, y);
                var cell = _placementSource is { } primary && (position == _placementOne || position == _placementTwo)
                    ? primary.GetCell(position) : board.GetCell(position);
                var previous = pieces[y, x];
                if (cell.Piece == PieceType.None ||
                    (cell.Piece == PieceType.Grave && BridgeArt.HideGrave(cell, _visuals?.At(position) ?? default)))
                {
                    if (previous is not { } removed) continue;
                    RemovePieceSprite(removed.Sprite);
                    pieces[y, x] = null;
                    changed++;
                    continue;
                }

                // A castle's artwork depends on the final board, including the state of its connected neighbors.
                int castleMask = castleCell is not null && cell is { Piece: PieceType.Castle, Owner: { } owner }
                    ? GetWallArtworkMasks(CastleTopology.ArtworkMask(position, owner, board.Width, board.Height, castleCell)).Base
                    : 0;
                var appearance = new PieceAppearance(cell.Piece, cell.Owner, castleMask);
                if (previous is { } kept && kept.Appearance == appearance) continue;
                if (previous is { } replaced) RemovePieceSprite(replaced.Sprite);

                var piece = CreatePieceSprite(appearance);
                if (appearance.Type == PieceType.Knight && _knightIdleSettings.UsesAnimation(_preferences.ReduceMotion))
                    ApplyKnightIdleMaterial(piece, position);
                piece.Sprite.ZIndex = PieceLayer;
                BattlefieldContent.AddChild(piece.Sprite);
                FactionPieceArt.Place(piece.Sprite, geometry.GetCellRect(position), piece.Footprint);
                pieces[y, x] = piece;
                changed++;
            }
        }

        if (changed > 0)
        {
            // Keep dependent draw inputs in board order regardless of when a piece was created.
            _pieceSprites.Clear();
            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                    if (pieces[y, x] is { } piece)
                        _pieceSprites.Add((new BoardPosition(x, y), piece.Sprite, piece.Footprint));
        }
        BenchmarkBoardTiming?.Invoke("piece-projection", started, changed);
        if (changed > 0 || bridgeLayoutChanged) UpdateBridgeRailingOverlay(board);
        if (changed > 0) UpdateForestPieceOverlay();
    }

    private long StartBoardTiming() => BenchmarkBoardTiming is null ? 0 : Stopwatch.GetTimestamp();

    private void RemovePieceSprite(Sprite2D sprite)
    {
        if (_lastMovePulse is { } pulse && pulse.GetParent() == sprite)
        {
            pulse.Hide();
            pulse.Reparent(BattlefieldContent, keepGlobalTransform: false);
        }
        BattlefieldContent.RemoveChild(sprite);
        sprite.QueueFree();
    }

    private RenderedPiece CreatePieceSprite(PieceAppearance appearance)
    {
        if (appearance.Type == PieceType.Grave)
        {
            _graveTexture ??= BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "grave.png");
            return new(appearance, new Sprite2D { Texture = _graveTexture }, GraveFootprint);
        }

        var art = appearance.CastleMask == 0 ? GetPieceArt(appearance.Type) : GetWallArt(appearance.CastleMask);
        return new(appearance, art.CreateSprite(appearance.Owner!.Value), art.CellFootprint);
    }

    private readonly record struct PieceAppearance(PieceType Type, PlayerId? Owner, int CastleMask);
    private readonly record struct RenderedPiece(PieceAppearance Appearance, Sprite2D Sprite, float Footprint);

    private FactionPieceArt GetPieceArt(PieceType piece) => piece switch
    {
        PieceType.Knight => _knightArt ??= new FactionPieceArt(
            BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "knight_base.png"),
            BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "knight_mask.png"),
            0.94f, linear: true),
        PieceType.Castle => _castleArt ??= new FactionPieceArt(
            BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "castle_base.png"),
            BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "castle_mask.png"),
            0.98f, linear: true),
        _ => throw new ArgumentOutOfRangeException(nameof(piece)),
    };

    private FactionPieceArt GetWallArt(int mask)
    {
        var (baseMask, tintMask) = GetWallArtworkMasks(mask);
        if (!_wallArt.TryGetValue(baseMask, out var art))
        {
            art = new FactionPieceArt(
                BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + $"wall-{baseMask}_base.png"),
                BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + $"wall-{tintMask}_mask.png"),
                1f, linear: true);
            _wallArt.Add(baseMask, art);
        }
        return art;
    }

    // Façades use the horizontal friendly connections. Roofs share the centered crystal mask.
    internal static (int Base, int Tint) GetWallArtworkMasks(int mask) => mask switch
    {
        1 => (1, 1),
        2 or 3 => (2, 2),
        8 or 9 => (8, 8),
        10 or 11 => (10, 10),
        _ => (mask, 15),
    };

    private void RefreshLayout()
    {
        if (_board is { } board)
        {
            if (!CameraEnabled) LayoutBanner(board);
            LayoutPieceSprites(board);
            RefreshKnightPlacementFrame();
            UpdateWaterReflections(board);
        }

        RefreshBattlefieldCamera();
        RedrawTerrain();
        _gridOverlay?.QueueRedraw();
        _damageOverlay?.QueueRedraw();
        _waterForeground?.QueueRedraw();
        RedrawIndicators();
    }

    private void LayoutPieceSprites(BoardState board)
    {
        var geometry = GetGeometry(board);
        foreach (var (position, sprite, footprint) in _pieceSprites)
        {
            FactionPieceArt.Place(sprite, geometry.GetCellRect(position), footprint);
        }
    }

    private void UpdateWaterReflections(BoardState board)
    {
        _reflectionsDirty = false;
        if (!_reflectionRendering || _visuals is not { Water: { } layout } visuals || _waterSurface is not { } surface) return;
        long started = StartBoardTiming();
        var geometry = GetGeometry(board);
        if (geometry.CellPitch <= 0 || layout.Width != board.Width || layout.Height != board.Height) return;

        _reflectedSources.Clear();
        foreach (var (source, sprite, footprint) in _pieceSprites)
        {
            if (WaterReflections.Target(layout, source) is not { } target) continue;
            var material = sprite.Material as ShaderMaterial;
            var mask = material?.GetShaderParameter("recolor_mask_linear").As<Texture2D>();
            Color faction = material?.GetShaderParameter("faction_color").AsColor() ?? Colors.White;
            Vector2 size = sprite.Texture.GetSize() * FactionPieceArt.GetScale(sprite.Texture.GetSize(), Vector2.One, footprint);
            Vector2 origin = (Vector2.One - size) / 2;
            if (layout.At(source) is { Bridge: true } && board.GetCell(source).Piece == PieceType.Grave)
            {
                if (_graveBottomInset is null)
                {
                    using var pixels = sprite.Texture.GetImage();
                    _graveBottomInset = 1f - (float)pixels.GetUsedRect().End.Y / pixels.GetHeight();
                }
                // Put the first visible part of the mirrored grave at the waterline.
                origin.Y = -size.Y * _graveBottomInset.Value;
            }
            _reflectedSources.Add(new(target, new(sprite.Texture, mask, faction), new(origin, size)));
        }

        var insets = GridInsets(geometry);
        for (int y = 0; y < board.Height - 1; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var source = new BoardPosition(x, y);
                if (WaterReflections.Target(layout, source) is not { } target ||
                    BoardTerrainArt.RockForeground(board.GetCell(source), visuals.At(source)) is not { } rock) continue;
                var tile = geometry.GetCellRect(source);
                var fit = BoardTerrainArt.FitRock(rock, TileInterior(board, source, tile, insets));
                if (!fit.HasArea()) continue;
                Vector2 size = fit.Size / tile.Size;
                Vector2 origin = new((fit.Position.X - tile.Position.X) / tile.Size.X, (tile.End.Y - fit.End.Y) / tile.Size.Y);
                _reflectedSources.Add(new(target, new(rock, null, Colors.White), new(origin, size)));
            }
        }
        if (_forestSurface is { } forest)
            foreach (var tree in forest.Trees)
            {
                if (tree.Placement.Connecting) continue;
                Vector2 center = tree.Placement.Center;
                var source = new BoardPosition((int)center.X, (int)center.Y);
                if (WaterReflections.Target(layout, source) is not { } target) continue;
                Rect2 footprint = tree.Footprint;
                var mirroredOrigin = new Vector2(footprint.Position.X - source.X, source.Y + 1 - footprint.End.Y);
                _reflectedSources.Add(new(target, new(ForestArtwork.TextureFor(tree.Placement.Family), null, Colors.White),
                    new Rect2(mirroredOrigin, footprint.Size), tree.Mirror));
            }
        surface.SetReflections(layout, _reflectedSources);
        BenchmarkBoardTiming?.Invoke("reflection-sync", started, null);
    }

    private float BannerReserve => _scoreBanner is null ? 0 : TerritoryScoreBanner.ReservedHeight(Size.Y);

    private BoardGeometry GetGeometry(BoardState board) => new(Size, board.Width, board.Height, BannerReserve, FrameReserve);

    private void LayoutBanner(BoardState board) => _scoreBanner?.AlignWith(GetGeometry(board).Bounds, BannerReserve);

    private void DrawTerritory(Rect2 tile, BoardPosition position, CanvasItem? canvas = null)
    {
        Color? factionColor = _territory?.GetControl(position) switch
        {
            TerritoryControl.SecuredByPlayerOne => FactionPalette.GetColor(PlayerId.PlayerOne),
            TerritoryControl.SecuredByPlayerTwo => FactionPalette.GetColor(PlayerId.PlayerTwo),
            _ => null
        };
        if (factionColor is { } color)
        {
            canvas ??= this;
            canvas.DrawRect(tile, new Color(color, 0.24f));
            // The edge distinguishes faction tint from degradation when their ground colors are similar.
            float edge = Mathf.Min(2.5f, tile.Size.Y * 0.07f);
            canvas.DrawRect(new Rect2(tile.Position.X, tile.End.Y - edge, tile.Size.X, edge), new Color(color, 0.68f));
        }
    }
}
