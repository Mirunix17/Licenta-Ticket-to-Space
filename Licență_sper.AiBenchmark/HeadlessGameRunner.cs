using Licență_sper.AiBenchmark.Strategies;
using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark
{
    /// <summary>
    /// Rulează o partidă completă „headless" (fără SignalR/Hub/UI) cu N strategii
    /// AI. Reutilizează GameService pentru toate regulile jocului — singura
    /// diferență față de producție este orchestrarea (în loc de async + delays
    /// + broadcast SignalR, totul e sync și determinist).
    ///
    /// O partidă durează în mod tipic 50-100 ms pe CPU modern, vs ~10-20 minute
    /// în producție (cu delay-uri artificiale per tură).
    /// </summary>
    public class HeadlessGameRunner
    {
        private readonly GameService _gameService;
        private static readonly string[] PlayerColors =
            { "#3fe0ff", "#ff4444", "#ffcc00", "#44ff88", "#cc44ff" };

        /// <summary>Limită defensivă: dacă o partidă depășește 800 ture totale, o oprim ca pe un bug (loop infinit).</summary>
        private const int MaxTurnsPerMatch = 800;

        public HeadlessGameRunner(GameService gameService)
        {
            _gameService = gameService;
        }

        /// <summary>
        /// Rulează o partidă cu strategiile date (ordinea = ordinea de joc).
        /// Returnează un <see cref="MatchResult"/> cu metrici per jucător.
        /// </summary>
        public MatchResult RunMatch(IReadOnlyList<IAiStrategy> strategies, int gameSeed)
        {
            if (strategies.Count < 2 || strategies.Count > 5)
                throw new ArgumentException("Necesar 2-5 strategii.");

            var originalOut = Console.Out;
            Console.SetOut(TextWriter.Null);
            try
            {
                return RunMatchInternal(strategies, gameSeed);
            }
            finally
            {
                Console.SetOut(originalOut);
            }
        }

        private MatchResult RunMatchInternal(IReadOnlyList<IAiStrategy> strategies, int gameSeed)
        {
            var matchStart = DateTime.UtcNow;
            var matchId = Guid.NewGuid().ToString("N")[..8];

            // ── 1) Folosim CreateSingleplayerGame ca să nu modificăm GameService:
            //    primul jucător e marcat ca „uman" (driven tot de strategies[0]),
            //    ceilalți ca AI. Loop-ul nostru tratează identic toți jucătorii.
            int aiCount = strategies.Count - 1;
            string humanConn = $"bench-{matchId}-h";
            string humanUserId = $"bench-{matchId}";
            string humanUsername = $"{strategies[0].Name}[1]";

            Lobby lobby;
            GameState game;
            try
            {
                (lobby, game) = _gameService.CreateSingleplayerGame(
                    humanConn, humanUserId, humanUsername, aiCount);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"CreateSingleplayerGame a eșuat pentru {strategies.Count} jucători: {ex.Message}", ex);
            }

            foreach (var p in game.Players) p.IsAi = true;

            // ── 2) Faza de selecție inițială destinații ──────────────────────
            foreach (var p in game.Players)
            {
                var strategy = StrategyFor(strategies, game, p);
                var offered = game.GetInitialRoutesForPlayer(p.ConnectionId);
                var keep = strategy.PickInitialRoutesToKeep(game, p, offered);
                if (keep == null || keep.Count == 0)
                    keep = new List<string> { offered.First().Id };
                _gameService.ConfirmInitialRoutes(p.ConnectionId, keep);
            }

            game.TurnPhaseStarted = true;

            // ── 3) Loop principal ─────────────────────────────────────────────
            var metrics = new Dictionary<string, PlayerMetricsAccumulator>();
            for (int i = 0; i < game.Players.Count; i++)
                metrics[game.Players[i].ConnectionId] = new PlayerMetricsAccumulator
                {
                    SeatIndex = i + 1,
                    StrategyName = strategies[i].Name
                };

            int safetyCounter = 0;
            bool aborted = false;

            while (true)
            {
                safetyCounter++;
                if (safetyCounter > MaxTurnsPerMatch)
                {
                    aborted = true;
                    break;
                }

                // Condiție de sfârșit: am consumat toate turele din LastRound.
                if (game.LastRound && game.FinalLastRoundTurnsRemaining == 0)
                    break;

                var current = game.CurrentPlayer;
                if (current == null) break;

                var strategy = StrategyFor(strategies, game, current);
                var acc = metrics[current.ConnectionId];
                acc.TurnsPlayed++;

                ExecuteOneTurn(game, current, strategy, acc);

                // Avansăm turul (folosind logica internă a GameState).
                if (game.LastRound && game.FinalLastRoundTurnsRemaining > 0)
                    game.FinalLastRoundTurnsRemaining--;

                game.AdvanceTurn();

                // Resetăm flag-urile de tură pentru următorul jucător.
                var next = game.CurrentPlayer;
                if (next != null)
                {
                    next.CardDrawsThisTurn = 0;
                    next.HasTakenTurnAction = false;
                }
            }

            // ── 4) Scoring final ─────────────────────────────────────────────
            var breakdowns = _gameService.EvaluateAllPlayers(game);

            // ── 5) Construim MatchResult ─────────────────────────────────────
            var result = new MatchResult
            {
                MatchId = matchId,
                Seed = gameSeed,
                StartedAtUtc = matchStart,
                DurationMs = (int)(DateTime.UtcNow - matchStart).TotalMilliseconds,
                Aborted = aborted,
                TotalTurns = safetyCounter,
                PlayerCount = strategies.Count,
                Configuration = string.Join("+", strategies.Select(s => s.Name)),
                LastRoundTriggerSeat = LookupTriggerSeat(game, metrics)
            };

            var ranking = breakdowns
                .OrderByDescending(b => b.FinalPoints)
                .ThenBy(b => b.Player.Username, StringComparer.Ordinal)
                .Select((b, idx) => (b, rank: idx + 1))
                .ToList();

            foreach (var (b, rank) in ranking)
            {
                var p = b.Player;
                var acc = metrics[p.ConnectionId];
                result.Players.Add(new PlayerResult
                {
                    Seat = acc.SeatIndex,
                    Strategy = acc.StrategyName,
                    Username = p.Username,
                    BasePoints = b.BasePoints,
                    RoutePoints = b.RoutePoints,
                    FinalScore = b.FinalPoints,
                    DestinationsTotal = b.Destinations.Count,
                    DestinationsCompleted = b.Destinations.Count(d => d.Completed),
                    RoutesClaimed = CountClaimedRoutes(game, p.ConnectionId),
                    PiecesUsed = 48 - p.Pieces,
                    TurnsPlayed = acc.TurnsPlayed,
                    DrawCardActions = acc.DrawCardActions,
                    ClaimActions = acc.ClaimActions,
                    DrawDestinationsActions = acc.DrawDestinationsActions,
                    Rank = rank,
                    Won = rank == 1
                });
            }

            // Cleanup
            _gameService.RemoveGame(lobby.Id);
            _gameService.DisbandLobbyAfterMatch(lobby.Id);

            return result;
        }

        private void ExecuteOneTurn(
            GameState game, GamePlayer current, IAiStrategy strategy, PlayerMetricsAccumulator acc)
        {
            AiAction action;
            try
            {
                action = strategy.DecideTurnAction(game, current);
            }
            catch
            {
                action = new AiDrawBlind();
            }

            switch (action)
            {
                case AiClaimRoute claim:
                    {
                        var (res, _) = _gameService.ClaimRoute(
                            current.ConnectionId, claim.RouteId, claim.Color, claim.UseColor, claim.UseJoker);
                        if (res == null) DoBlindDraw(game, current, acc);
                        else acc.ClaimActions++;
                        break;
                    }
                case AiDrawFaceUp fu:
                    {
                        var (res, _) = _gameService.DrawFaceUpCard(current.ConnectionId, fu.Slot);
                        if (res == null) { DoBlindDraw(game, current, acc); break; }
                        acc.DrawCardActions++;
                        if (!res.TurnEnded)
                        {
                            int? second = strategy.PickSecondFaceUpSlot(game, current);
                            if (second.HasValue)
                            {
                                var (r2, _) = _gameService.DrawFaceUpCard(current.ConnectionId, second.Value);
                                if (r2 == null) DoFallbackBlindMidDraw(game, current);
                            }
                            else
                            {
                                DoFallbackBlindMidDraw(game, current);
                            }
                        }
                        break;
                    }
                case AiDrawBlind:
                    DoBlindDraw(game, current, acc);
                    break;
                case AiDrawDestinations:
                    {
                        // Dacă deck-ul de destinații e gol, dest draw n-ar oferi nimic
                        // (acțiunea s-ar consuma în gol → risc de loop dacă AI o tot alege).
                        // Fallback la blind: o decizie validă mereu disponibilă.
                        int destAvail = game.RouteDeck.Count + game.RouteDiscard.Count;
                        if (destAvail == 0) { DoBlindDraw(game, current, acc); break; }

                        var (res, _) = _gameService.DrawRouteCards(current.ConnectionId);
                        if (res == null) { DoBlindDraw(game, current, acc); break; }
                        acc.DrawDestinationsActions++;
                        if (res.Routes.Count == 0)
                        {
                            // Trasaj inconsistent (n-ar trebui dacă destAvail>0) — siguranță.
                            break;
                        }
                        var keep = strategy.PickInTurnRoutesToKeep(game, current, res.Routes);
                        if (keep == null || keep.Count == 0)
                            keep = new List<string> { res.Routes.First().Id };
                        _gameService.ConfirmRoutes(current.ConnectionId, keep);
                        break;
                    }
                default:
                    DoBlindDraw(game, current, acc);
                    break;
            }
        }

        private void DoBlindDraw(GameState game, GamePlayer current, PlayerMetricsAccumulator acc)
        {
            var (res, _) = _gameService.DrawBlindCards(current.ConnectionId);
            if (res != null) acc.DrawCardActions++;
        }

        /// <summary>
        /// Dacă AI-ul a tras prima carte face-up dar nu poate alege o a doua
        /// validă, nu există fallback (deja a luat acțiunea), așa că lăsăm turul
        /// să se încheie. Resetăm CardDrawsThisTurn ca să nu blochăm următorul jucător.
        /// </summary>
        private static void DoFallbackBlindMidDraw(GameState game, GamePlayer current)
        {
            current.CardDrawsThisTurn = 0;
        }

        private static IAiStrategy StrategyFor(
            IReadOnlyList<IAiStrategy> strategies, GameState game, GamePlayer player)
        {
            int idx = game.Players.IndexOf(player);
            if (idx < 0 || idx >= strategies.Count) return strategies[0];
            return strategies[idx];
        }

        private static int CountClaimedRoutes(GameState game, string playerId) =>
            game.ClaimedRoutes.Count(kv => kv.Value.PlayerId == playerId);

        private static int LookupTriggerSeat(
            GameState game, Dictionary<string, PlayerMetricsAccumulator> metrics)
        {
            if (string.IsNullOrEmpty(game.LastRoundTriggerPlayerId)) return -1;
            return metrics.TryGetValue(game.LastRoundTriggerPlayerId, out var acc) ? acc.SeatIndex : -1;
        }

        private class PlayerMetricsAccumulator
        {
            public int SeatIndex { get; set; }
            public string StrategyName { get; set; } = "";
            public int TurnsPlayed { get; set; }
            public int DrawCardActions { get; set; }
            public int ClaimActions { get; set; }
            public int DrawDestinationsActions { get; set; }
        }
    }
}
