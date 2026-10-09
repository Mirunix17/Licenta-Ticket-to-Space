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
        /// <summary>
        /// Grace mai larg la singleplayer: nu există adversari umani care să aștepte;
        /// AI-ul e oprit oricum pe pauză. 3 minute acoperă comod un refresh sau o
        /// pierdere temporară de conexiune (Wi-Fi flake, schimbare rețea). Close-tab
        /// / close-browser sunt out-of-scope intenționat — sessionStorage e per-tab
        /// și nu mai oferim auto-resume cross-tab.
        /// </summary>
        private const int SingleplayerDisconnectGraceSeconds = 180;

        private readonly GameService _game;
        private readonly AiPlayerService _ai;
        private readonly IHubContext<GameHub> _hubContext; // ← necesar pentru background tasks

        public GameHub(GameService game, AiPlayerService ai, IHubContext<GameHub> hubContext)
        {
            _game = game;
            _ai = ai;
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
                    await SendPendingTurnRoutesToCallerIfAny(resumed, Context.ConnectionId);
                    await SendTurnStateToCaller(resumed);
                    ResumeCurrentPlayerTurn(resumed);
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
                    await SendPendingTurnRoutesToCallerIfAny(resumed, Context.ConnectionId);
                    await SendTurnStateToCaller(resumed);
                    ResumeCurrentPlayerTurn(resumed);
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
                    "Doar host-ul (VIP) poate da Start, și DOAR dacă TOȚI jucătorii din lobby (minim 2) sunt Ready.");
                return;
            }

            if (!await StartGame(lobby))
                await Clients.Caller.SendAsync("Error", "Toți jucătorii din lobby trebuie să fie Ready.");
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

        // ── Singleplayer (vs AI) ─────────────────────────────────────────────

        /// <summary>
        /// Pornește un meci singleplayer împotriva a <paramref name="aiCount"/> AI-uri
        /// (1..4). Reutilizează complet flow-ul de joc al multiplayer-ului: același
        /// GameState, aceleași validări, același AdvanceTurn. Singura diferență e
        /// că jucătorii AI au IsAi=true și ConnectionId sintetic — turele lor sunt
        /// orchestrate server-side prin <see cref="RunAiTurn"/>.
        /// </summary>
        public async Task StartSingleplayerGame(int aiCount)
        {
            if (aiCount < 1 || aiCount > 4)
            {
                await Clients.Caller.SendAsync("Error", "Numărul de AI trebuie 1..4.");
                return;
            }

            // Iese curat din orice lobby/joc anterior înainte să pornească SP.
            await LeavePreviousLobbyGroup();

            var uid = GetUserId() ?? "";
            var username = Context.User?.Identity?.Name ?? "Commander";

            // Politică: păstrăm doar UN meci SP per utilizator. Dacă utilizatorul are
            // un meci SP anterior (eventual pe pauză după disconnect), îl șterge complet
            // aici, înainte să creăm unul nou. Asta evită acumularea de meciuri orfane
            // în memorie peste run-uri repetate de „Joc Nou".
            if (!string.IsNullOrEmpty(uid))
            {
                var abandoned = _game.AbandonSingleplayerGamesForUser(uid);
                if (abandoned > 0)
                    Console.WriteLine($"[SP] StartSingleplayerGame: abandonat {abandoned} meci(uri) SP anterior(e) pentru user {uid}.");
            }

            (Lobby lobby, GameState game) created;
            try
            {
                created = _game.CreateSingleplayerGame(Context.ConnectionId, uid, username, aiCount);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SP] CreateSingleplayerGame failed: {ex.Message}");
                await Clients.Caller.SendAsync("Error", "Nu am putut porni jocul singleplayer.");
                return;
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, created.lobby.Id);
            await Clients.Caller.SendAsync("GameStarting");

            // 1) Auto-confirm pentru AI-uri: alegem heuristic ce destinații țin
            //    și le marcăm confirmate. Asta ÎNAINTE să trimitem
            //    RouteSelectionPhase la om, ca în momentul în care omul confirmă
            //    el să fie ULTIMUL → BeginTurnPhase pornește instant.
            // Orice eroare în AiPlayerService aici nu trebuie să blocheze startul —
            // în pire-caz alegem prima rută oferită ca fallback.
            foreach (var ai in created.game.Players.Where(p => p.IsAi).ToList())
            {
                var offered = created.game.GetInitialRoutesForPlayer(ai.ConnectionId);
                List<string> keep;
                try
                {
                    keep = _ai.PickInitialRoutesToKeep(created.game, ai, offered);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SP] PickInitialRoutesToKeep EXCEPTION pentru {ai.Username}: {ex.Message}. Folosesc fallback.");
                    keep = new List<string>();
                }
                if (keep.Count == 0 && offered.Count > 0)
                    keep = new List<string> { offered[0].Id }; // minim 1 — fallback defensiv
                _game.ConfirmInitialRoutes(ai.ConnectionId, keep);
                Console.WriteLine($"[SP] AI {ai.Username} a auto-confirmat {keep.Count}/{offered.Count} destinații inițiale.");
            }

            // 2) Trimitem RouteSelectionPhase DOAR omului. AI-urile sunt deja confirmate.
            var humanPlayer = created.game.Players.First(p => !p.IsAi);
            var humanRoutes = created.game.GetInitialRoutesForPlayer(humanPlayer.ConnectionId);
            created.game.ForcedInitialLongRoute.TryGetValue(humanPlayer.ConnectionId, out var forcedLong);
            await Clients.Caller.SendAsync("RouteSelectionPhase", new
            {
                routes = humanRoutes.Select(r => new { id = r.Id, from = r.From, to = r.To, points = r.Points, type = r.Type, image = r.Image }),
                forcedLong = forcedLong == null ? null : new { id = forcedLong.Id, from = forcedLong.From, to = forcedLong.To, points = forcedLong.Points, type = forcedLong.Type, image = forcedLong.Image },
                timeSeconds = 120,
                isSingleplayer = true,
                lobbyId = created.lobby.Id   // permite refresh-ul de pagină să găsească meciul prin JoinLobbyById
            });
            await SendHandStateToCaller(created.game, Context.ConnectionId);

            // Broadcast inițial al stării (pentru ca UI-ul să vadă AI-urile în zona oponenților).
            await BroadcastGameState(created.game);
        }

        // ── Turn actions ─────────────────────────────────────────────────────

        public async Task DrawFaceUpCard(int slotIndex)
        {
            Console.WriteLine($"[MP] DrawFaceUpCard from conn={Context.ConnectionId} slot={slotIndex}");
            var (result, reason) = _game.DrawFaceUpCard(Context.ConnectionId, slotIndex);
            if (result == null)
            {
                Console.WriteLine($"[MP] DrawFaceUpCard REJECTED for conn={Context.ConnectionId} reason={reason}");
                await Clients.Caller.SendAsync("Error", RejectionToMessage(reason)); return;
            }

            Console.WriteLine($"[MP] DrawFaceUpCard OK conn={Context.ConnectionId} card={string.Join(",", result.DrawnCards)} turnEnded={result.TurnEnded} currentIdx={result.Game.CurrentPlayerIndex}");

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });

            // Notificăm OBSERVATORII (ceilalți jucători din lobby) că un coleg a
            // tras o carte face-up — pentru animația vizuală a cărții zburând din
            // bank-slot spre zona adversarului. Trebuie să fie ÎNAINTE de
            // BroadcastGameState/AdvanceTurn, ca handler-ul OpponentAction de pe
            // client să prindă încă vechea valoare a bank-slotului.
            var actor = result.Game.Players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);
            if (actor != null)
            {
                await _hubContext.Clients.GroupExcept(result.Game.LobbyId, Context.ConnectionId)
                    .SendAsync("OpponentAction", new
                    {
                        username = actor.Username,
                        color = actor.Color,
                        type = "DrawFaceUp",
                        slot = slotIndex,
                        card = result.DrawnCards.FirstOrDefault()
                    });
            }

            if (result.TurnEnded) await AdvanceTurn(result.Game);
            else await BroadcastGameState(result.Game);
        }

        public async Task DrawBlindCards()
        {
            Console.WriteLine($"[MP] DrawBlindCards from conn={Context.ConnectionId}");
            var (result, reason) = _game.DrawBlindCards(Context.ConnectionId);
            if (result == null)
            {
                Console.WriteLine($"[MP] DrawBlindCards REJECTED for conn={Context.ConnectionId} reason={reason}");
                await Clients.Caller.SendAsync("Error", RejectionToMessage(reason)); return;
            }

            Console.WriteLine($"[MP] DrawBlindCards OK; current idx={result.Game.CurrentPlayerIndex}, currentConn={result.Game.CurrentPlayer?.ConnectionId}, players={result.Game.Players.Count}");

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });

            // Notificăm ceilalți: el a tras 2 cărți face-down — pentru animația
            // pe care o au și AI-urile (carte „backcard" zboară din pachet spre
            // zona adversarului).
            var actor = result.Game.Players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);
            if (actor != null)
            {
                await _hubContext.Clients.GroupExcept(result.Game.LobbyId, Context.ConnectionId)
                    .SendAsync("OpponentAction", new
                    {
                        username = actor.Username,
                        color = actor.Color,
                        type = "DrawBlind",
                        count = result.DrawnCards.Count
                    });
            }

            await AdvanceTurn(result.Game);
        }

        public async Task ClaimRoute(string routeId, string color, int useColor, int useJoker)
        {
            Console.WriteLine($"[MP] ClaimRoute from conn={Context.ConnectionId} route={routeId}");
            var (result, reason) = _game.ClaimRoute(Context.ConnectionId, routeId, color, useColor, useJoker);
            if (result == null) { Console.WriteLine($"[MP] ClaimRoute REJECTED for conn={Context.ConnectionId} reason={reason}"); await Clients.Caller.SendAsync("Error", RejectionToMessage(reason)); return; }

            await Clients.Caller.SendAsync("ActionResult", new { type = "ClaimRoute", routeId, color, usedCards = result.UsedCards });

            // Notificăm ceilalți: adversarul a revendicat o rută — declanșează
            // pe client-ul lor animația de cărți zburând din zona adversarului
            // spre pila Used Cards. (Animația rachetelor zburând spre segmente
            // se declanșează automat din `maybeRefreshRockets3D` când GameState-ul
            // de mai jos sosește și adaugă ruta în `claimedRoutes`.)
            var actor = result.Game.Players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);
            if (actor != null)
            {
                await _hubContext.Clients.GroupExcept(result.Game.LobbyId, Context.ConnectionId)
                    .SendAsync("OpponentAction", new
                    {
                        username = actor.Username,
                        color = actor.Color,
                        type = "ClaimRoute",
                        routeId,
                        trainColor = color,
                        usedCards = result.UsedCards
                    });
            }

            await SendHandStateToCaller(result.Game, Context.ConnectionId);
            // NOTĂ: NU mai facem BroadcastGameState aici (cu currentPlayerId încă pe
            // jucătorul care a claimat). Motiv: pe client-ul lui, `onGameState` ar
            // seta `isMyTurn = (currentPlayerId === myPlayerId)` la TRUE, re-activând
            // butoanele în fereastra dintre acest broadcast și BroadcastGameState din
            // AdvanceTurn (currentPlayerId = următorul jucător). Asta îi permitea să
            // dea click pe alte acțiuni „infinit" până când AdvanceTurn ajungea pe
            // canal. AdvanceTurn va face un BroadcastGameState propriu, cu noile
            // claimedRoutes incluse, deci nu pierdem nimic vizual.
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
            var (result, reason) = _game.DrawRouteCards(Context.ConnectionId);
            if (result == null) { Console.WriteLine($"[MP] DrawRouteCards REJECTED for conn={Context.ConnectionId} reason={reason}"); await Clients.Caller.SendAsync("Error", RejectionToMessage(reason)); return; }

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
                await Clients.Caller.SendAsync("Error", "You must keep at least 1 destination card.");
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
            await SendPendingTurnRoutesToCallerIfAny(game, Context.ConnectionId);
            await SendTurnStateToCaller(game);
            ResumeCurrentPlayerTurn(game);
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
            // Detectăm SP înainte ca SuspendOnDisconnect să mute conexiunea din index.
            var preGame = _game.GetGameByConnection(Context.ConnectionId);
            var isSp = preGame != null && _game.IsSingleplayerGame(preGame);
            var grace = isSp ? SingleplayerDisconnectGraceSeconds : DisconnectGraceSeconds;

            var (game, player) = _game.SuspendOnDisconnect(Context.ConnectionId, grace);
            if (game != null && player != null)
            {
                // Trimitem un GamePaused cu LISTA tuturor jucătorilor offline (poate fi >1 dacă
                // mai mulți au pierdut conexiunea simultan). Câmpurile `username`/`secondsLeft`
                // sunt păstrate ca fallback pentru clienții vechi.
                var snap = _game.GetDisconnectedSnapshot(game.LobbyId);
                await _hubContext.Clients.Group(game.LobbyId).SendAsync("GamePaused", new
                {
                    players = snap.Select(s => new { username = s.Username, secondsLeft = s.SecondsLeft }),
                    username = player.Username,
                    secondsLeft = grace
                });
                // Loop unic per joc — apelurile ulterioare din alte deconectări sunt no-op.
                _ = RunPauseLoop(game.LobbyId);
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

        /// <summary>
        /// Mapează un cod de respingere (din GameService) la un mesaj user-friendly
        /// în engleză (toată aplicația este în engleză). Folosit pentru evenimentul
        /// "Error" trimis clientului care a încercat o acțiune ilegală — în loc de
        /// mesajul generic "Not your turn", clientul primește o explicație clară
        /// despre ce trebuie să facă în schimb.
        /// </summary>
        private static string RejectionToMessage(TurnActionRejection reason) => reason switch
        {
            TurnActionRejection.NotYourTurn               => "It's not your turn.",
            TurnActionRejection.GamePaused                => "The game is paused — wait for the other player to reconnect.",
            TurnActionRejection.PendingRouteSelection     => "You must confirm the destination cards you drew before doing anything else.",
            TurnActionRejection.AlreadyTookAction         => "You have already taken your action this turn.",
            TurnActionRejection.MustFinishFaceUpDraw      => "You already drew a face-up card. You must draw one more card (face-up or from the deck) — no other action is allowed.",
            TurnActionRejection.MaxFaceUpDrawsReached     => "You have already drawn 2 face-up cards this turn.",
            TurnActionRejection.SecondFaceUpCannotBeJoker => "You cannot take a joker as your second face-up card. Choose a colored card instead.",
            TurnActionRejection.InvalidFaceUpSlot         => "Invalid face-up slot.",
            TurnActionRejection.EmptyFaceUpSlot           => "That face-up slot is empty.",
            TurnActionRejection.RouteAlreadyClaimed       => "This route has already been claimed.",
            TurnActionRejection.NotEnoughColorCards       => "You don't have enough cards of that color.",
            TurnActionRejection.NotEnoughJokers           => "You don't have enough joker cards.",
            TurnActionRejection.InvalidCardCount          => "The number of cards used does not match the route length.",
            TurnActionRejection.InvalidSegmentCount       => "Invalid route length.",
            TurnActionRejection.NotEnoughPieces           => "You don't have enough pieces left to claim this route.",
            TurnActionRejection.UnknownRoute              => "Unknown route.",
            TurnActionRejection.NoDestinationsLeft        => "There are no destination cards left in the deck. Choose another action.",
            _                                             => "Action not allowed."
        };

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

        /// <summary>
        /// Apelat în path-urile de Resume: dacă jucătorul s-a deconectat în mijlocul unei
        /// acțiuni DrawRouteCards (a tras 3 rute, dar NU a confirmat încă), retrimite acele
        /// rute astfel încât clientul să poată redeschide modalul de selecție. Fără asta,
        /// `currentTurnPhase === 'must_confirm_routes'` blochează vizual toate acțiunile,
        /// iar utilizatorul nu mai are de unde să confirme — jocul „pare blocat".
        /// </summary>
        private async Task SendPendingTurnRoutesToCallerIfAny(GameState game, string connectionId)
        {
            if (!game.PendingTurnRoutes.TryGetValue(connectionId, out var pending)) return;
            if (pending == null || pending.Count == 0) return;
            await _hubContext.Clients.Client(connectionId).SendAsync("ActionResult", new
            {
                type = "DrawRoutes",
                routes = pending.Select(r => new
                {
                    id = r.Id,
                    from = r.From,
                    to = r.To,
                    points = r.Points,
                    type = r.Type,
                    image = r.Image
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
            // NotifyCurrentPlayer pornește deja RunAiTurn dacă jucătorul curent e AI.
            // RunTurnTimeout îl pornim DOAR pentru oameni (fallback de 120s la TimeoutAction).
            if (game.CurrentPlayer is { IsAi: false })
                _ = RunTurnTimeout(game, game.CurrentPlayer.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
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

            // SINGLEPLAYER: dacă există AI-uri în joc dar niciun om nu mai e activ
            // (a ieșit / a devenit ghost după grace de 60s), nu are sens să continue
            // jocul cu doar AI-uri. Încheiem direct (fără EndGame cu rankings, doar
            // disband — omul oricum nu vede ecranul de scor dacă e deconectat).
            if (game.Players.Any(p => p.IsAi) && _game.HasNoActiveHumans(game))
            {
                Console.WriteLine($"[SP] AdvanceTurn -> EndGame (singleplayer: niciun om activ)");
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
                    // În LastRound, contorul FinalLastRoundTurnsRemaining a fost setat la
                    // numărul de jucători non-ghost la momentul declanșării. Dacă cineva a
                    // devenit ghost între timp, NotifyCurrentPlayer nu se cheamă pentru el
                    // (sare aici cu `continue`) — deci contorul nu se mai decrementează.
                    // Compensăm aici ca să nu rămână o tură fantomă la finalul jocului.
                    if (game.LastRound && game.FinalLastRoundTurnsRemaining > 0)
                        game.FinalLastRoundTurnsRemaining--;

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
                    // În mod normal aici jocul ar fi pauzat (RunPauseLoop monitorizează).
                    // Fallback: dacă deadline-ul individual a expirat, fă-l ghost ACUM și
                    // anunță explicit ceilalți jucători (înainte se sărea silent → în UI
                    // jucătorul apărea „normal" deși nu mai juca niciodată).
                    if (cur.DisconnectDeadlineUtc.HasValue && DateTime.UtcNow >= cur.DisconnectDeadlineUtc.Value)
                    {
                        if (_game.MakeGhostIfStillDisconnected(game.LobbyId, cur.ConnectionId))
                        {
                            await _hubContext.Clients.Group(game.LobbyId)
                                .SendAsync("PlayerBecameGhost", new { username = cur.Username });
                            // Acum e ghost — același compensare ca pentru ghost-ul tradițional.
                            if (game.LastRound && game.FinalLastRoundTurnsRemaining > 0)
                                game.FinalLastRoundTurnsRemaining--;
                        }
                    }
                    continue;
                }

                await BroadcastGameState(game);
                await NotifyCurrentPlayer(game);
                // Pentru jucători umani pornim timer-ul de 120s (TimeoutAction fallback).
                // Pentru AI, orchestrator-ul își gestionează propriul timing (10-20s)
                // și încheie turul singur prin AdvanceTurn — RunTurnTimeout ar fi inutil.
                if (cur.IsAi == false)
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

            Console.WriteLine($"[MP] NotifyCurrentPlayer -> {current.Username} (conn={current.ConnectionId}) lobby={game.LobbyId}, totalPlayers={game.Players.Count}{(current.IsAi ? " [AI]" : "")}");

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

            // ── AI player ──
            // Nu există conexiune SignalR pentru AI, deci NU avem cui trimite YourTurn.
            // În schimb anunțăm restul jucătorilor (în singleplayer doar omul) că
            // urmează AI-ul, și pornim orchestrator-ul care va face acțiunea
            // după un delay random de 10-20s ca să simuleze "gândirea".
            if (current.IsAi)
            {
                // Folosim aceeași durată (TurnDurationSeconds) ca la jucătorii umani —
                // așa userul vede un timer normal de „tură curentă" și pentru turele AI.
                // În practică, RunAiTurn va termina mult mai repede (10-20s), iar bara
                // pur și simplu se resetează când vine următorul TurnChanged.
                await _hubContext.Clients.Group(game.LobbyId)
                    .SendAsync("TurnChanged", new
                    {
                        currentPlayerId = current.ConnectionId,
                        currentPlayerName = current.Username,
                        timeSeconds = game.TurnSecondsLeft,
                        isOut = false,
                        isAi = true,
                        lastRound = game.LastRound,
                        isLastAsTrigger = tr
                    });
                _ = RunAiTurn(game, current.ConnectionId, game.TurnNonce);
                return;
            }

            // ── Human player ── (path-ul existent multiplayer, neschimbat)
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

        // ── AI orchestrator (singleplayer) ────────────────────────────────────

        /// <summary>
        /// După un Resume (reconnect uman, sau end-of-disconnect-grace fără ghost),
        /// dacă jucătorul curent e:
        ///  - uman → pornim RunTurnTimeout standard (120s),
        ///  - AI   → pornim RunAiTurn cu nonce-ul curent (turul AI-ului fusese
        ///    suspendat de game.IsPaused; acum că IsPaused=false trebuie reluat).
        /// Înlocuiește direct chemările de RunTurnTimeout din path-urile de resume.
        /// </summary>
        private void ResumeCurrentPlayerTurn(GameState game)
        {
            var cur = game.CurrentPlayer;
            if (cur == null || cur.IsGhost || cur.IsDisconnected) return;
            if (cur.IsAi)
                _ = RunAiTurn(game, cur.ConnectionId, game.TurnNonce);
            else
                _ = RunTurnTimeout(game, cur.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
        }

        /// <summary>
        /// Rulează turul unui jucător AI. Așteaptă 10-20s, decide acțiunea prin
        /// <see cref="AiPlayerService"/>, o aplică prin GameService (cu validările
        /// normale), apoi avansează turul. Toate verificările defensive sunt
        /// active: dacă jocul s-a încheiat / e pe pauză / turul a fost deja avansat
        /// (de exemplu prin RunTurnTimeout fallback), orchestrator-ul iese fără
        /// efect — exact aceeași semantică de nonce ca <see cref="RunTurnTimeout"/>.
        /// </summary>
        private async Task RunAiTurn(GameState game, string aiConnectionId, int expectedNonce)
        {
            try
            {
                var delayMs = Random.Shared.Next(10000, 20001); // 10-20s
                await Task.Delay(delayMs);

                // ── Sanity checks după sleep ──
                if (game.IsPaused) return;
                if (game.TurnNonce != expectedNonce) return; // turul a fost deja avansat
                var ai = game.CurrentPlayer;
                if (ai == null || ai.ConnectionId != aiConnectionId) return;
                if (!ai.IsAi || ai.IsGhost || ai.IsDisconnected) return;
                if (_game.HasNoActiveHumans(game))
                {
                    Console.WriteLine($"[SP] RunAiTurn: niciun om activ, las jocul să se încheie natural.");
                    await AdvanceTurn(game);
                    return;
                }

                var action = _ai.DecideTurnAction(game, ai);
                Console.WriteLine($"[SP] AI {ai.Username} decide: {action.GetType().Name}");

                switch (action)
                {
                    case AiClaimRoute claim:
                        await ExecuteAiClaim(game, ai, claim);
                        break;
                    case AiDrawBlind:
                        await ExecuteAiDrawBlind(game, ai);
                        break;
                    case AiDrawFaceUp face:
                        await ExecuteAiDrawFaceUp(game, ai, face.Slot, expectedNonce);
                        break;
                    case AiDrawDestinations:
                        await ExecuteAiDrawDestinations(game, ai);
                        break;
                    default:
                        // safety fallback — n-ar trebui să ajungă aici
                        await AdvanceTurn(game);
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SP] RunAiTurn EXCEPTION: {ex}");
                // Best-effort: nu blocăm jocul. Încercăm să avansăm turul.
                try { await AdvanceTurn(game); } catch { /* ignore */ }
            }
        }

        private async Task ExecuteAiClaim(GameState game, GamePlayer ai, AiClaimRoute c)
        {
            Console.WriteLine($"[SP] AI {ai.Username} încearcă ClaimRoute route={c.RouteId} color={c.Color} useColor={c.UseColor} useJoker={c.UseJoker} hand=[{string.Join(",", ai.Hand)}]");
            var (result, _) = _game.ClaimRoute(ai.ConnectionId, c.RouteId, c.Color, c.UseColor, c.UseJoker);
            if (result == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} ClaimRoute REJECTED de server — încerc draw blind.");
                await ExecuteAiDrawBlind(game, ai);
                return;
            }
            Console.WriteLine($"[SP] AI {ai.Username} a revendicat OK {c.RouteId}, score={ai.Score} pieces={ai.Pieces} claimsTotal={result.Game.ClaimedRoutes.Count}");

            // 1) toast la grup (UX)
            await _hubContext.Clients.Group(game.LobbyId).SendAsync("AiAction", new
            {
                username = ai.Username,
                color = ai.Color,
                type = "ClaimRoute",
                routeId = c.RouteId,
                trainColor = c.Color,
                usedCards = result.UsedCards
            });

            // 2) Broadcast EXPLICIT al stării — la fel ca în path-ul human ClaimRoute.
            //    Astfel rutele revendicate apar IMEDIAT pe hartă, înainte ca AdvanceTurn
            //    să noteze următorul jucător.
            await BroadcastGameState(result.Game);

            if (result.BeganLastRound)
            {
                await _hubContext.Clients.Group(game.LobbyId).SendAsync("LastRound", new
                {
                    message = "LAST ROUND — think about your best move! The player who reached 2 pieces or fewer will take the last action.",
                    triggerUsername = result.LastRoundTriggerUsername ?? ""
                });
            }

            // Așteptăm să se termine animațiile client-side înainte să trecem la
            // următorul jucător: fiecare carte folosită zboară din zona AI-ului
            // spre pila Used Cards (≈550ms + ~130ms stagger între ele) + animația
            // de spawn 3D a rachetelor pe rută (≈600ms). Folosim un buffer ușor.
            var usedCount = result.UsedCards?.Count ?? c.UseColor + c.UseJoker;
            var claimAnimMs = 700 + Math.Max(0, usedCount) * 160 + 350;
            await Task.Delay(claimAnimMs);

            await AdvanceTurn(result.Game);
        }

        private async Task ExecuteAiDrawBlind(GameState game, GamePlayer ai)
        {
            var (result, _) = _game.DrawBlindCards(ai.ConnectionId);
            if (result == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} DrawBlind REJECTED — forțez AdvanceTurn.");
                await AdvanceTurn(game);
                return;
            }
            Console.WriteLine($"[SP] AI {ai.Username} a tras {result.DrawnCards.Count} cărți orb: {string.Join(",", result.DrawnCards)}");

            await _hubContext.Clients.Group(game.LobbyId).SendAsync("AiAction", new
            {
                username = ai.Username,
                color = ai.Color,
                type = "DrawBlind",
                count = result.DrawnCards.Count
            });
            await BroadcastGameState(result.Game);

            // Animația client-side: 2 cărți face-down zboară pe rând din deck spre
            // zona AI-ului (≈600ms fiecare, cu ~250ms stagger între ele). Așteptăm
            // suficient cât să se vadă pe ecran înainte de AdvanceTurn.
            await Task.Delay(1450);

            await AdvanceTurn(result.Game);
        }

        private async Task ExecuteAiDrawFaceUp(GameState game, GamePlayer ai, int slot, int expectedNonce)
        {
            // PRIMA tragere
            var (result, _) = _game.DrawFaceUpCard(ai.ConnectionId, slot);
            if (result == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} 1st DrawFaceUp slot={slot} REJECTED — fallback draw blind.");
                await ExecuteAiDrawBlind(game, ai);
                return;
            }
            Console.WriteLine($"[SP] AI {ai.Username} 1st face-up slot={slot} card={result.DrawnCards.First()} turnEnded={result.TurnEnded}");

            await _hubContext.Clients.Group(game.LobbyId).SendAsync("AiAction", new
            {
                username = ai.Username,
                color = ai.Color,
                type = "DrawFaceUp",
                slot,
                card = result.DrawnCards.First()
            });
            await BroadcastGameState(result.Game);

            if (result.TurnEnded)
            {
                // Joker tras ca 1st → tura se încheie automat. Așteptăm să se termine
                // animația client-side a cărții înainte să avansăm turul.
                await Task.Delay(750);
                await AdvanceTurn(result.Game);
                return;
            }

            // A 2-A TRAGERE — întotdeauna încercăm; dacă nu reușim, AdvanceTurn la final.
            // Așteptăm minim suficient cât animația primei cărți să se completeze
            // (≈600ms) plus încă o pauză de „gândire" naturală.
            await Task.Delay(Random.Shared.Next(1500, 3001));

            // OPRIM doar dacă jocul e pe pauză (om deconectat) — atunci RunAiTurn
            // reapelat la resume va relua de la 0. Verificarea de nonce a fost
            // ELIMINATĂ aici: între cele 2 trageri nimic nu schimbă legitim nonce-ul
            // (RunTurnTimeout e dezactivat pentru AI), iar dacă cumva s-a schimbat
            // tot vrem să încheiem turul prin AdvanceTurn — nu să rămânem suspendați.
            if (game.IsPaused)
            {
                Console.WriteLine($"[SP] AI {ai.Username} 2nd face-up: joc pe pauză, ies (resume va reporni RunAiTurn).");
                return;
            }

            var slot2 = _ai.PickSecondFaceUpSlot(game, ai);
            if (slot2 == null)
            {
                // Toate sloturile sunt joker (sau goale) → AI nu mai poate trage face-up legal.
                Console.WriteLine($"[SP] AI {ai.Username} 2nd face-up: niciun slot non-joker valid, AdvanceTurn forțat.");
                await AdvanceTurn(game);
                return;
            }

            var (res2, _) = _game.DrawFaceUpCard(ai.ConnectionId, slot2.Value);
            if (res2 == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} 2nd DrawFaceUp slot={slot2} REJECTED — AdvanceTurn fallback.");
                await AdvanceTurn(game);
                return;
            }
            Console.WriteLine($"[SP] AI {ai.Username} 2nd face-up slot={slot2} card={res2.DrawnCards.First()}");

            await _hubContext.Clients.Group(game.LobbyId).SendAsync("AiAction", new
            {
                username = ai.Username,
                color = ai.Color,
                type = "DrawFaceUp",
                slot = slot2.Value,
                card = res2.DrawnCards.First()
            });
            await BroadcastGameState(res2.Game);

            // Așteptăm să se termine animația celei de-a doua cărți (≈600ms) înainte
            // ca turul să avanseze la următorul jucător.
            await Task.Delay(750);

            await AdvanceTurn(res2.Game);
        }

        private async Task ExecuteAiDrawDestinations(GameState game, GamePlayer ai)
        {
            Console.WriteLine($"[SP] AI {ai.Username} trage destinații noi");
            var (drawResult, _) = _game.DrawRouteCards(ai.ConnectionId);
            if (drawResult == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} DrawRouteCards REJECTED — fallback blind.");
                await ExecuteAiDrawBlind(game, ai);
                return;
            }

            // Broadcast: toți jucătorii văd badge-ul de Routes Deck scăzând.
            await BroadcastGameState(drawResult.Game);

            // AI-ul decide ce destinații păstrează (minim 1).
            List<string> kept;
            try
            {
                kept = _ai.PickInTurnRoutesToKeep(drawResult.Game, ai, drawResult.Routes);
                if (kept.Count == 0) kept = new List<string> { drawResult.Routes[0].Id };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SP] PickInTurnRoutesToKeep EX: {ex.Message} — păstrez prima.");
                kept = new List<string> { drawResult.Routes[0].Id };
            }

            // Notificăm UX-ul printr-un AiAction (toast, fără animație de carte).
            await _hubContext.Clients.Group(game.LobbyId).SendAsync("AiAction", new
            {
                username = ai.Username,
                color = ai.Color,
                type = "DrawDestinations",
                count = kept.Count
            });

            // Mic delay ca toast-ul să fie vizibil înainte de progres.
            await Task.Delay(900);

            var afterConfirm = _game.ConfirmRoutes(ai.ConnectionId, kept);
            if (afterConfirm == null)
            {
                Console.WriteLine($"[SP] AI {ai.Username} ConfirmRoutes REJECTED — forțez AdvanceTurn.");
                await AdvanceTurn(game);
                return;
            }
            Console.WriteLine($"[SP] AI {ai.Username} a păstrat {kept.Count} destinații noi (total destinații={ai.DestinationCards.Count})");

            await BroadcastGameState(afterConfirm);
            await AdvanceTurn(afterConfirm);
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

        /// <summary>
        /// Loop unic per joc care monitorizează TOATE deconectările active. La fiecare secundă:
        ///   1) Marchează ghost pe oricine i-a expirat deadline-ul individual (poate fi mai mulți).
        ///   2) Broadcast `PlayerBecameGhost` pentru fiecare.
        ///   3) Trimite `GamePausedTick` cu lista LIVE de offline players (`{username, secondsLeft}`).
        ///   4) Dacă mai există umani activi: continuă; altfel încheie jocul (EndGame face cleanup).
        ///   5) Dacă lista de offline e goală: clear pause + broadcast `GameResumed` + continuă jocul.
        /// Idempotent prin `TryClaimPauseLoop` — alți triggeri nu pornesc un al doilea loop.
        /// </summary>
        private async Task RunPauseLoop(string lobbyId)
        {
            if (!_game.TryClaimPauseLoop(lobbyId)) return; // un alt task rulează deja
            try
            {
                while (true)
                {
                    await Task.Delay(1000);
                    var game = _game.GetGameByLobby(lobbyId);
                    if (game == null) return;

                    // 1) Expiră deadline-urile individuale → ghost
                    var becameGhost = _game.ExpireOverdueDisconnects(lobbyId);
                    foreach (var uname in becameGhost)
                    {
                        await _hubContext.Clients.Group(lobbyId)
                            .SendAsync("PlayerBecameGhost", new { username = uname });
                    }

                    // 2) Verifică dacă mai există umani capabili să continue jocul.
                    //    Toți offline + niciun reconnect → nu are sens să țin jocul în memorie.
                    if (_game.GetActiveHumanCount(lobbyId) == 0 && !_game.HasAnyDisconnectedPlayer(lobbyId))
                    {
                        Console.WriteLine($"[MP] RunPauseLoop: no active humans + no pending reconnects in lobby {lobbyId} → EndGame.");
                        await EndGame(game);
                        return;
                    }

                    var snap = _game.GetDisconnectedSnapshot(lobbyId);

                    // 3) Nimeni offline → de-pauză și reluare joc.
                    if (snap.Count == 0)
                    {
                        if (_game.ClearPauseIfNoDisconnects(lobbyId))
                        {
                            await _hubContext.Clients.Group(lobbyId).SendAsync("GameResumed");
                            await BroadcastGameState(game);

                            // dacă acel ghost expirat era jucătorul curent → trecem la următorul;
                            // altfel reluăm cu rândul intact.
                            if (game.CurrentPlayer?.IsGhost == true)
                            {
                                await AdvanceTurn(game);
                            }
                            else if (game.CurrentPlayer is { IsAi: false, IsDisconnected: false, IsGhost: false })
                            {
                                await NotifyCurrentPlayer(game);
                                _ = RunTurnTimeout(game, game.CurrentPlayer.ConnectionId, game.TurnNonce, game.TurnSecondsLeft);
                            }
                        }
                        return;
                    }

                    // 4) Tick cu lista LIVE — toți clienții văd numele + countdown-ul fiecărui offline.
                    await _hubContext.Clients.Group(lobbyId).SendAsync("GamePausedTick", new
                    {
                        players = snap.Select(s => new { username = s.Username, secondsLeft = s.SecondsLeft }),
                        username = snap[0].Username,
                        secondsLeft = snap[0].SecondsLeft
                    });
                }
            }
            finally
            {
                _game.ReleasePauseLoop(lobbyId);
            }
        }
    }
}
