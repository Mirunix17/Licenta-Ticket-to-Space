using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Licență_sper.Services;
using Licență_sper.Models;
using System.Security.Claims;

namespace Licență_sper.Hubs
{
    [Authorize]
    public class GameHub : Hub
    {
        private const int TurnDurationSeconds = 120;
        private const int DisconnectGraceSeconds = 60;

        private readonly GameService _game;
        private readonly IHubContext<GameHub> _hubContext; // ← necesar pentru background tasks

        public GameHub(GameService game, IHubContext<GameHub> hubContext)
        {
            _game = game;
            _hubContext = hubContext;
        }

        private string? GetUserId() =>
            Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        // ── Lobby ────────────────────────────────────────────────────────────

        private async Task LeavePreviousLobbyGroup()
        {
            _game.LeaveActiveGame(Context.ConnectionId);
            var left = _game.RemovePlayer(Context.ConnectionId);
            if (left == null) return;
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, left.Id);
            if (left.Players.Count > 0)
                await BroadcastLobbyState(left);
        }

        private static bool NeedAddToNewGroup(string? oldGroupId, string joinedId) =>
            oldGroupId == null || !string.Equals(oldGroupId, joinedId, StringComparison.Ordinal);

        public async Task CreatePrivateLobby()
        {
            var username = Context.User?.Identity?.Name?.Trim();
            if (string.IsNullOrEmpty(username))
                username = "Player";

            await LeavePreviousLobbyGroup();

            var (lobby, _, shouldStartTimer) = _game.CreatePrivateLobby(Context.ConnectionId, username, GetUserId());

            if (NeedAddToNewGroup(null, lobby.Id))
                await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Id);
            await BroadcastLobbyState(lobby);

            if (shouldStartTimer)
                _ = RunLobbyTimer(lobby.Id);
        }

        public async Task JoinLobbyByCode(string? joinCode)
        {
            var username = Context.User?.Identity?.Name?.Trim();
            if (string.IsNullOrEmpty(username))
                username = "Player";

            // Dacă era în meci și s-a deconectat (browser închis), încearcă să reia jocul pe baza UserId + cod.
            var uid = GetUserId();
            if (!string.IsNullOrWhiteSpace(uid))
            {
                var resumed = _game.TryResumeGameByJoinCode(Context.ConnectionId, uid!, joinCode);
                if (resumed != null)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, resumed.LobbyId);
                    // Trimitem GameResumed ÎNAINTE de GameState ca toți clienții să închidă
                    // overlay-ul de pauză înainte de re-sincronizarea acțiunilor (altfel butoanele
                    // rămân blocate după pauză, chiar dacă isMyTurn redevine true).
                    if (!resumed.IsPaused)
                        await _hubContext.Clients.Group(resumed.LobbyId).SendAsync("GameResumed");
                    await BroadcastGameState(resumed);
                    await SendHandStateToCaller(resumed, Context.ConnectionId);
                    await SendDestinationsToCaller(resumed, Context.ConnectionId);
                    await SendTurnStateToCaller(resumed);
                    _ = RunTurnTimeout(resumed, resumed.CurrentPlayer?.ConnectionId, resumed.TurnNonce, resumed.TurnSecondsLeft);
                    return;
                }

                // No-op silent: dacă un ResumeActiveGame anterior tocmai ne-a băgat în meciul
                // activ (același user / același connection), nu mai cădem în TrySwitchToLobbyByCode
                // care ar răspunde cu "Jocul a început deja." Acoperă race-ul din auto-restore
                // (ResumeActiveGame + JoinLobbyByCode invocate consecutiv din client).
                var lobbyIdForCode = _game.LobbyIdForJoinCode(joinCode);
                if (lobbyIdForCode != null &&
                    _game.IsConnectionAlreadyInActiveGame(Context.ConnectionId, uid, lobbyIdForCode))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, lobbyIdForCode);
                    return;
                }
            }

            var (oldGid, broadcastOld, joined, err) =
                _game.TrySwitchToLobbyByCode(Context.ConnectionId, username, joinCode, uid);
            if (err != null || joined == null)
            {
                await Clients.Caller.SendAsync("Error", err ?? "Nu te poți alătura lobby-ului.");
                return;
            }

            if (oldGid != null)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, oldGid);
                if (broadcastOld != null)
                    await BroadcastLobbyState(broadcastOld);
            }

            if (NeedAddToNewGroup(oldGid, joined.Id))
                await Groups.AddToGroupAsync(Context.ConnectionId, joined.Id);
            await BroadcastLobbyState(joined);
        }

        /// <summary>Reintrare după refresh în același lobby (în special lobby public, după lobbyId).</summary>
        public async Task JoinLobbyById(string? lobbyId)
        {
            var username = Context.User?.Identity?.Name?.Trim();
            if (string.IsNullOrEmpty(username))
                username = "Player";

            var uid = GetUserId();
            if (!string.IsNullOrWhiteSpace(uid) && !string.IsNullOrWhiteSpace(lobbyId))
            {
                var resumed = _game.TryResumeGameByUserId(Context.ConnectionId, uid!, lobbyId.Trim());
                if (resumed != null)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, resumed.LobbyId);
                    if (!resumed.IsPaused)
                        await _hubContext.Clients.Group(resumed.LobbyId).SendAsync("GameResumed");
                    await BroadcastGameState(resumed);
                    await SendHandStateToCaller(resumed, Context.ConnectionId);
                    await SendDestinationsToCaller(resumed, Context.ConnectionId);
                    await SendTurnStateToCaller(resumed);
                    _ = RunTurnTimeout(resumed, resumed.CurrentPlayer?.ConnectionId, resumed.TurnNonce, resumed.TurnSecondsLeft);
                    return;
                }

                // No-op silent: vezi nota din JoinLobbyByCode — același race auto-restore.
                if (_game.IsConnectionAlreadyInActiveGame(Context.ConnectionId, uid, lobbyId!.Trim()))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, lobbyId.Trim());
                    return;
                }
            }

            var (oldGid, broadcastOld, joined, err) =
                _game.TryJoinLobbyById(Context.ConnectionId, username, lobbyId, uid);
            if (err != null || joined == null)
            {
                await Clients.Caller.SendAsync("Error", err ?? "Nu te poți alătura lobby-ului.");
                return;
            }

            if (oldGid != null)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, oldGid);
                if (broadcastOld != null)
                    await BroadcastLobbyState(broadcastOld);
            }

            if (NeedAddToNewGroup(oldGid, joined.Id))
                await Groups.AddToGroupAsync(Context.ConnectionId, joined.Id);
            await BroadcastLobbyState(joined);
        }

        public async Task JoinRandomPublicLobby()
        {
            var username = Context.User?.Identity?.Name?.Trim();
            if (string.IsNullOrEmpty(username))
                username = "Player";

            await LeavePreviousLobbyGroup();

            var (lobby, _, shouldStartTimer) = _game.JoinRandomPublicLobby(Context.ConnectionId, username, GetUserId());

            if (NeedAddToNewGroup(null, lobby.Id))
                await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Id);
            await BroadcastLobbyState(lobby);

            if (shouldStartTimer)
                _ = RunLobbyTimer(lobby.Id);
        }

        public async Task HostStartGame()
        {
            var lobby = _game.TryGetLobbyForHostStart(Context.ConnectionId);
            if (lobby == null)
            {
                await Clients.Caller.SendAsync("Error",
                    "Doar host-ul (VIP) poate da Start, și DOAR dacă el însuși a apăsat Ready, cu minim 2 jucători Ready în total.");
                return;
            }

            if (!await StartGame(lobby))
                await Clients.Caller.SendAsync("Error", "Sunt necesari minim 2 jucători cu Ready.");
        }

        public async Task SetReady(bool isReady)
        {
            var lobby = _game.SetReady(Context.ConnectionId, isReady);
            if (lobby == null) return;

            await BroadcastLobbyState(lobby);

            if (lobby.Players.Count == 5 && lobby.Players.All(p => p.IsReady))
                await StartGame(lobby);
        }

        public async Task LeaveLobby()
        {
            _game.LeaveActiveGame(Context.ConnectionId);
            var lobby = _game.RemovePlayer(Context.ConnectionId);
            if (lobby != null)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, lobby.Id);
                if (lobby.Players.Count > 0)
                    await BroadcastLobbyState(lobby);
            }
        }

        // ── Route selection ──────────────────────────────────────────────────

        public async Task ConfirmInitialRoutes(List<string> keptRouteIds)
        {
            var (game, shouldStart) = _game.ConfirmInitialRoutes(Context.ConnectionId, keptRouteIds);
            if (game == null) return;

            await SendDestinationsToCaller(game, Context.ConnectionId);

            // Idempotent: doar UNA dintre Hub-method-invocations care detectează ultimul confirmer
            // pornește faza de ture. Fără asta, dacă 2 jucători confirmau aproape simultan, două
            // BeginTurnPhase-uri puteau rula => 2x YourTurn pentru player 1 si 2x RunTurnTimeout.
            if (shouldStart)
                await BeginTurnPhase(game);
        }

        // ── Turn actions ─────────────────────────────────────────────────────

        public async Task DrawFaceUpCard(int slotIndex)
        {
            Console.WriteLine($"[MP] DrawFaceUpCard from conn={Context.ConnectionId} slot={slotIndex}");
            var result = _game.DrawFaceUpCard(Context.ConnectionId, slotIndex);
            if (result == null)
            {
                Console.WriteLine($"[MP] DrawFaceUpCard REJECTED for conn={Context.ConnectionId} (not your turn / committed / pending route choice / >=2 draws / invalid slot)");
                await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return;
            }

            Console.WriteLine($"[MP] DrawFaceUpCard OK conn={Context.ConnectionId} card={string.Join(",", result.DrawnCards)} turnEnded={result.TurnEnded} currentIdx={result.Game.CurrentPlayerIndex}");

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });

            if (result.TurnEnded) await AdvanceTurn(result.Game);
            else await BroadcastGameState(result.Game);
        }

        public async Task DrawBlindCards()
        {
            Console.WriteLine($"[MP] DrawBlindCards from conn={Context.ConnectionId}");
            var result = _game.DrawBlindCards(Context.ConnectionId);
            if (result == null)
            {
                Console.WriteLine($"[MP] DrawBlindCards REJECTED for conn={Context.ConnectionId}");
                await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return;
            }

            Console.WriteLine($"[MP] DrawBlindCards OK; current idx={result.Game.CurrentPlayerIndex}, currentConn={result.Game.CurrentPlayer?.ConnectionId}, players={result.Game.Players.Count}");

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });
            await AdvanceTurn(result.Game);
        }

        public async Task ClaimRoute(string routeId, string color, int useColor, int useJoker)
        {
            Console.WriteLine($"[MP] ClaimRoute from conn={Context.ConnectionId} route={routeId}");
            var result = _game.ClaimRoute(Context.ConnectionId, routeId, color, useColor, useJoker);
            if (result == null) { Console.WriteLine($"[MP] ClaimRoute REJECTED for conn={Context.ConnectionId}"); await Clients.Caller.SendAsync("Error", "Nu poți revendica această rută."); return; }

            await Clients.Caller.SendAsync("ActionResult", new { type = "ClaimRoute", routeId, color, usedCards = result.UsedCards });
            await SendHandStateToCaller(result.Game, Context.ConnectionId);
            await BroadcastGameState(result.Game);
            if (result.BeganLastRound)
            {
                await _hubContext.Clients.Group(result.Game.LobbyId).SendAsync("LastRound", new
                {
                    message = "LAST ROUND — think about your best move! The player who reached 2 pieces or fewer will take the last action.",
                    triggerUsername = result.LastRoundTriggerUsername ?? ""
                });
            }
            await AdvanceTurn(result.Game);
        }

        public async Task DrawRouteCards()
        {
            Console.WriteLine($"[MP] DrawRouteCards from conn={Context.ConnectionId}");
            var result = _game.DrawRouteCards(Context.ConnectionId);
            if (result == null) { Console.WriteLine($"[MP] DrawRouteCards REJECTED for conn={Context.ConnectionId}"); await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return; }

            Console.WriteLine($"[MP] DrawRouteCards OK conn={Context.ConnectionId} routes={result.Routes.Count}");

            await Clients.Caller.SendAsync("ActionResult", new
            {
                type = "DrawRoutes",
                routes = result.Routes.Select(r => new { id = r.Id, from = r.From, to = r.To, points = r.Points, type = r.Type, image = r.Image })
            });
            // Broadcast pentru ca badge-ul „Draw Routes” să reflecte imediat deck-ul mai mic
            // (eventualul reshuffle automat din Used Routes s-a aplicat deja în service).
            await BroadcastGameState(result.Game);
        }

        public async Task ConfirmRoutes(List<string> keptRouteIds)
        {
            Console.WriteLine($"[MP] ConfirmRoutes from conn={Context.ConnectionId} kept={(keptRouteIds == null ? 0 : keptRouteIds.Count)}");
            if (keptRouteIds == null || keptRouteIds.Count < 1)
            {
                await Clients.Caller.SendAsync("Error", "Trebuie să păstrezi minim 1 rută.");
                return;
            }
            var game = _game.ConfirmRoutes(Context.ConnectionId, keptRouteIds);
            if (game == null) { Console.WriteLine($"[MP] ConfirmRoutes REJECTED for conn={Context.ConnectionId} (no pending routes / not in game)"); return; }
            await SendDestinationsToCaller(game, Context.ConnectionId);
            await AdvanceTurn(game);
        }

        public async Task TimeoutAction()
        {
            var game = _game.GetGameByConnection(Context.ConnectionId);
            if (game?.CurrentPlayer?.ConnectionId == Context.ConnectionId)
                await AdvanceTurn(game);
        }

        /// <summary>Apelat după refresh/reconnect: clientul trimite vechiul ConnectionId.</summary>
        public async Task<bool> ResumeActiveGame(string? previousConnectionId)
        {
            if (string.IsNullOrWhiteSpace(previousConnectionId)) return false;
            var game = _game.TryResumeGame(Context.ConnectionId, previousConnectionId.Trim());
            if (game == null) return false;

            await Groups.AddToGroupAsync(Context.ConnectionId, game.LobbyId);

            // GameResumed înainte de GameState ca clienții să închidă overlay-ul de pauză
            // înainte ca handler-ul de GameState să decidă re-activarea butoanelor.
            if (!game.IsPaused)
                await _hubContext.Clients.Group(game.LobbyId).SendAsync("GameResumed");

            await BroadcastGameState(game);
            await SendHandStateToCaller(game, Context.ConnectionId);
            await SendDestinationsToCaller(game, Context.ConnectionId);
            await SendTurnStateToCaller(game);
            _ = RunTurnTimeout(game, game.CurrentPlayer?.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
            return true;
        }

        /// <summary>Iese din joc (revine la Play), dar rămâne ghost în meci.</summary>
        public async Task ExitGame()
        {
            var game = _game.ExitAsGhost(Context.ConnectionId);
            if (game == null) return;

            await Groups.RemoveFromGroupAsync(Context.ConnectionId, game.LobbyId);

            // Dacă era rândul lui, trecem mai departe. Dacă nu, doar re-broadcast state.
            await BroadcastGameState(game);
            if (game.CurrentPlayer?.IsGhost == true)
                await AdvanceTurn(game);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            // dacă e în meci, îl marcăm disconnected + pauză (60s). Dacă nu, îl scoatem din lobby normal.
            var (game, player) = _game.SuspendOnDisconnect(Context.ConnectionId, DisconnectGraceSeconds);
            if (game != null && player != null)
            {
                await _hubContext.Clients.Group(game.LobbyId).SendAsync("GamePaused", new
                {
                    username = player.Username,
                    secondsLeft = DisconnectGraceSeconds
                });
                _ = RunDisconnectGraceCountdown(game.LobbyId, player.ConnectionId);
            }
            else
            {
                _game.LeaveActiveGame(Context.ConnectionId);
                var lobby = _game.RemovePlayer(Context.ConnectionId);
                if (lobby != null && lobby.Players.Count > 0)
                    await BroadcastLobbyState(lobby);
            }

            await base.OnDisconnectedAsync(exception);
        }

        // ── Private helpers ──────────────────────────────────────────────────

        private async Task BroadcastLobbyState(Lobby lobby)
        {
            await _hubContext.Clients.Group(lobby.Id).SendAsync("LobbyUpdated", new
            {
                lobbyId = lobby.Id,
                players = lobby.Players.Select(p => new
                {
                    id = p.ConnectionId,
                    username = p.Username,
                    color = p.Color,
                    isReady = p.IsReady
                }),
                timeLeft = lobby.TimeLeftSeconds,
                joinCode = lobby.JoinCode,
                isPublic = lobby.JoinCode == null,
                vipConnectionId = lobby.VipConnectionId
            });
        }

        private async Task BroadcastGameState(GameState game)
        {
            // Snapshot-ul se face cu lock-ul service-ului ținut, ca SerDes JSON din
            // SendAsync să NU itereze peste colecții care pot fi mutate concurent
            // (claim simultan, exit-as-ghost, resume etc.). Cu 2 jucători șansa de
            // coliziune e mică; cu 3+ jucători crește vizibil — și o singură
            // excepție „Collection was modified" rupe broadcast-ul (clienții nu mai
            // primesc GameState, deci nu se mai actualizează currentPlayerId →
            // jocul pare blocat / „tură infinită").
            var snap = _game.SnapshotGameStateForBroadcast(game);
            if (snap == null) return;
            await _hubContext.Clients.Group(game.LobbyId).SendAsync("GameState", snap);
        }

        private async Task SendHandStateToCaller(GameState game, string connectionId)
        {
            var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
            if (p == null) return;
            await _hubContext.Clients.Client(connectionId).SendAsync("HandState", new
            {
                hand = p.Hand
            });
        }

        /// <summary>
        /// Trimite lista canonică de cărți de destinație ale jucătorului.
        /// Apelată la resume și după fiecare confirmare, ca starea client-ului
        /// să fie mereu sincronizată cu serverul (în caz contrar, după refresh
        /// panel-ul „Routes” rămâne gol fiindcă info e privată și nu vine cu GameState).
        /// </summary>
        private async Task SendDestinationsToCaller(GameState game, string connectionId)
        {
            var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
            if (p == null) return;
            await _hubContext.Clients.Client(connectionId).SendAsync("MyDestinations", new
            {
                cards = p.DestinationCards.Select(c => new
                {
                    id = c.Id,
                    from = c.From,
                    to = c.To,
                    points = c.Points,
                    type = c.Type,
                    image = c.Image
                })
            });
        }

        private async Task<bool> StartGame(Lobby lobby)
        {
            GameState? game;
            List<string> kicked;
            try
            {
                (game, kicked) = _game.CreateGame(lobby);
            }
            catch (InvalidOperationException ex)
            {
                await _hubContext.Clients.Group(lobby.Id).SendAsync("Error",
                    "Config rute invalidă: " + ex.Message);
                return false;
            }
            if (game == null)
                return false;

            _game.MarkLobbyStarted(lobby.Id);

            foreach (var cid in kicked)
            {
                await Groups.RemoveFromGroupAsync(cid, lobby.Id);
                await _hubContext.Clients.Client(cid).SendAsync("RemovedFromLobby",
                    new { reason = "Nu erai gata (Ready) la startul meciului." });
            }

            await _hubContext.Clients.Group(lobby.Id).SendAsync("GameStarting");

            foreach (var player in game.Players)
            {
                var routes = game.GetInitialRoutesForPlayer(player.ConnectionId);
                game.ForcedInitialLongRoute.TryGetValue(player.ConnectionId, out var forcedLong);
                await _hubContext.Clients.Client(player.ConnectionId).SendAsync("RouteSelectionPhase", new
                {
                    routes = routes.Select(r => new { id = r.Id, from = r.From, to = r.To, points = r.Points, type = r.Type, image = r.Image }),
                    forcedLong = forcedLong == null ? null : new { id = forcedLong.Id, from = forcedLong.From, to = forcedLong.To, points = forcedLong.Points, type = forcedLong.Type, image = forcedLong.Image },
                    timeSeconds = 120
                });
                await SendHandStateToCaller(game, player.ConnectionId);
            }

            return true;
        }

        private async Task BeginTurnPhase(GameState game)
        {
            await BroadcastGameState(game);
            await NotifyCurrentPlayer(game);
            _ = RunTurnTimeout(game, game.CurrentPlayer?.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
        }

        private async Task AdvanceTurn(GameState game)
        {
            // Guard atomic împotriva apelurilor concurente. Scenariul real care a stricat
            // jocul cu 3 jucători: client-ul P1 cheamă TimeoutAction la t=120s, FIX în
            // același timp RunTurnTimeout server fire-ează AdvanceTurn, plus dacă P1
            // tocmai a apăsat o acțiune care încheie tura, hub-ul cheamă AdvanceTurn a
            // 3-a oară. Fără guard, fiecare apel face CurrentPlayerIndex++ și se sare
            // peste P2/P3 (cu 3 jucători, 3 incrementări readuc la P1, etc.).
            if (!_game.TryStartAdvanceTurn(game))
            {
                Console.WriteLine($"[MP] AdvanceTurn SKIPPED (concurrent advance in progress) lobby={game.LobbyId} idx={game.CurrentPlayerIndex}");
                return;
            }
            try
            {
                await AdvanceTurnCore(game);
            }
            finally
            {
                _game.EndAdvanceTurn(game);
            }
        }

        private async Task AdvanceTurnCore(GameState game)
        {
            Console.WriteLine($"[MP] AdvanceTurn called. idx_before={game.CurrentPlayerIndex} players={game.Players.Count} ghost={string.Join(",", game.Players.Select(p => p.IsGhost ? "G" : (p.IsDisconnected ? "D" : "A")))} lastRound={game.LastRound}/{game.FinalLastRoundTurnsRemaining}");

            if (game.LastRound && game.FinalLastRoundTurnsRemaining == 0)
            {
                Console.WriteLine($"[MP] AdvanceTurn -> EndGame (LastRound exhausted)");
                await EndGame(game);
                return;
            }

            // CRITIC: dacă a mai rămas <= 1 jucător activ (non-ghost & non-disconnected),
            // jocul nu mai poate continua într-un mod corect.  Fără gardul ăsta,
            // bucla de mai jos „găsește” mereu același singur jucător activ și îl
            // notifică cu YourTurn la nesfârșit (efect: acțiuni infinite pentru el).
            var activeCount = game.Players.Count(p => !p.IsGhost && !p.IsDisconnected);
            if (activeCount <= 1)
            {
                Console.WriteLine($"[MP] AdvanceTurn -> EndGame (only {activeCount} active player)");
                await EndGame(game);
                return;
            }

            // avansează până găsește un jucător activ (non-ghost); dacă dă peste ghost, afișează "- out" 1s.
            for (var i = 0; i < Math.Max(1, game.Players.Count); i++)
            {
                game.AdvanceTurn();
                Console.WriteLine($"[MP] AdvanceTurn loop i={i}, after AdvanceTurn idx={game.CurrentPlayerIndex}, currentConn={game.CurrentPlayer?.ConnectionId}");
                var cur = game.CurrentPlayer;
                if (cur == null) break;

                if (cur.IsGhost)
                {
                    await _hubContext.Clients.Group(game.LobbyId).SendAsync("TurnChanged", new
                    {
                        currentPlayerId = cur.ConnectionId,
                        currentPlayerName = cur.Username,
                        timeSeconds = 1,
                        isOut = true
                    });
                    await Task.Delay(1000);
                    continue;
                }

                if (cur.IsDisconnected)
                {
                    // în mod normal jocul ar fi pauzat; fallback: tratează ca ghost după expirare
                    continue;
                }

                await BroadcastGameState(game);
                await NotifyCurrentPlayer(game);
                _ = RunTurnTimeout(game, game.CurrentPlayer?.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
                return;
            }

            // Dacă toți sunt ghost/disconnected, termină jocul.
            await EndGame(game);
        }

        private async Task NotifyCurrentPlayer(GameState game)
        {
            var current = game.CurrentPlayer;
            if (current == null) return;

            // Ultimul rând de ture deja epuizat: nu notifica o tură orfană
            if (game.LastRound && game.FinalLastRoundTurnsRemaining == 0)
                return;

            if (game.LastRound && game.FinalLastRoundTurnsRemaining > 0)
                game.FinalLastRoundTurnsRemaining--;

            Console.WriteLine($"[MP] NotifyCurrentPlayer -> {current.Username} (conn={current.ConnectionId}) lobby={game.LobbyId}, totalPlayers={game.Players.Count}");

            // reset per-turn state (o singură acțiune per tură)
            current.CardDrawsThisTurn = 0;
            current.HasTakenTurnAction = false;

            game.TurnNonce++;
            game.TurnStartUtc = DateTime.UtcNow;
            // O tură nouă pleacă MEREU de la TurnDurationSeconds — altfel,
            // dacă turul precedent fusese tăiat de o pauză (SuspendOnDisconnect
            // scade TurnSecondsLeft), valoarea redusă s-ar transfera la jucătorul
            // următor și ar primi mai puțin timp decât trebuie.
            game.TurnSecondsLeft = TurnDurationSeconds;

            var tr = !string.IsNullOrEmpty(game.LastRoundTriggerPlayerId) &&
                string.Equals(current.ConnectionId, game.LastRoundTriggerPlayerId, StringComparison.Ordinal);

            await _hubContext.Clients.Client(current.ConnectionId)
                .SendAsync("YourTurn", new { timeSeconds = game.TurnSecondsLeft, lastRound = game.LastRound, isLastAsTrigger = tr });

            await _hubContext.Clients.GroupExcept(game.LobbyId, current.ConnectionId)
                .SendAsync("TurnChanged", new
                {
                    currentPlayerId = current.ConnectionId,
                    currentPlayerName = current.Username,
                    timeSeconds = game.TurnSecondsLeft,
                    isOut = false,
                    lastRound = game.LastRound,
                    isLastAsTrigger = tr
                });
        }

        private async Task SendTurnStateToCaller(GameState game)
        {
            var cur = game.CurrentPlayer;
            if (cur == null) return;
            if (cur.ConnectionId == Context.ConnectionId)
                await Clients.Caller.SendAsync("YourTurn", new { timeSeconds = game.TurnSecondsLeft });
            else
                await Clients.Caller.SendAsync("TurnChanged", new { currentPlayerId = cur.ConnectionId, currentPlayerName = cur.Username, timeSeconds = game.TurnSecondsLeft, isOut = false });
        }

        private async Task EndGame(GameState game)
        {
            var lobbyId = game.LobbyId;

            // Evaluează destinațiile fiecărui jucător (Union–Find pe graful rutelor revendicate).
            var breakdowns = _game.EvaluateAllPlayers(game);

            var rankings = breakdowns
                .OrderByDescending(b => b.FinalPoints)
                .ThenBy(b => b.Player.Username, StringComparer.Ordinal)
                .Select(b => new
                {
                    username = b.Player.Username,
                    color = b.Player.Color,
                    basePoints = b.BasePoints,
                    routePoints = b.RoutePoints,
                    score = b.FinalPoints,
                    destinations = b.Destinations.Select(d => new
                    {
                        from = d.Card.From,
                        to = d.Card.To,
                        points = d.Card.Points,
                        type = d.Card.Type,
                        completed = d.Completed,
                        fromComponent = d.FromComponent,
                        toComponent = d.ToComponent
                    }).ToList()
                })
                .ToList();

            await _hubContext.Clients.Group(lobbyId).SendAsync("GameOver", new { rankings });

            foreach (var p in game.Players)
                await Groups.RemoveFromGroupAsync(p.ConnectionId, lobbyId);

            _game.RemoveGame(lobbyId);
            _game.DisbandLobbyAfterMatch(lobbyId);
        }

        // ── Background timers ────────────────────────────────────────────────

        private async Task RunLobbyTimer(string lobbyId)
        {
            var remaining = 180;

            while (remaining > 0)
            {
                await Task.Delay(1000);
                remaining--;

                var lobby = _game.GetLobby(lobbyId);
                if (lobby == null || lobby.GameStarted) return;

                lobby.TimeLeftSeconds = remaining;

                // Broadcast la fiecare secundă pentru sincronizare exactă
                await BroadcastLobbyState(lobby);
            }

            // Timer ajuns la 0
            var finalLobby = _game.GetLobby(lobbyId);
            if (finalLobby == null || finalLobby.GameStarted) return;

            if (finalLobby.Players.Count(p => p.IsReady) >= 2)
            {
                if (!await StartGame(finalLobby))
                {
                    finalLobby.TimeLeftSeconds = 180;
                    _ = RunLobbyTimer(lobbyId);
                }
            }
            else
            {
                finalLobby.TimeLeftSeconds = 180;
                _ = RunLobbyTimer(lobbyId);
            }
        }

        private async Task RunTurnTimeout(GameState game, string? expectedPlayerId, int nonce, int seconds)
        {
            if (seconds <= 0) seconds = TurnDurationSeconds;
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            if (game.IsPaused) return;
            if (game.TurnNonce != nonce) return;
            if (game.CurrentPlayer?.ConnectionId == expectedPlayerId && game.CurrentPlayer is { IsGhost: false, IsDisconnected: false })
                await AdvanceTurn(game);
        }

        private async Task RunDisconnectGraceCountdown(string lobbyId, string pausedPlayerConnectionId)
        {
            while (true)
            {
                await Task.Delay(1000);
                var game = _game.GetGameByLobby(lobbyId);
                if (game == null) return;
                if (!game.IsPaused) return;
                if (!string.Equals(game.PausedPlayerConnectionId, pausedPlayerConnectionId, StringComparison.Ordinal))
                    return;

                var ends = game.PauseEndsAtUtc ?? DateTime.UtcNow;
                var left = (int)Math.Ceiling((ends - DateTime.UtcNow).TotalSeconds);
                left = Math.Max(0, left);

                await _hubContext.Clients.Group(lobbyId).SendAsync("GamePausedTick", new
                {
                    username = game.PausedPlayerName,
                    secondsLeft = left
                });

                if (left <= 0)
                {
                    // expirare: devine ghost și jocul continuă
                    _game.MakeGhostIfStillDisconnected(lobbyId, pausedPlayerConnectionId);
                    game.IsPaused = false;
                    game.PausedPlayerConnectionId = "";
                    game.PausedPlayerName = "";
                    game.PauseEndsAtUtc = null;
                    game.TurnStartUtc = DateTime.UtcNow;

                    await _hubContext.Clients.Group(lobbyId).SendAsync("PlayerBecameGhost", new { username = game.Players.FirstOrDefault(p => p.ConnectionId == pausedPlayerConnectionId)?.Username ?? "Player" });
                    await BroadcastGameState(game);

                    // dacă era rândul ghost-ului, trecem; altfel reluăm rândul curent cu secunde rămase
                    if (game.CurrentPlayer?.IsGhost == true)
                        await AdvanceTurn(game);
                    else
                    {
                        await NotifyCurrentPlayer(game);
                        _ = RunTurnTimeout(game, game.CurrentPlayer?.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
                    }
                    return;
                }
            }
        }
    }
}
