using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Licență_sper.Services;
using Licență_sper.Models;

namespace Licență_sper.Hubs
{
    [Authorize]
    public class GameHub : Hub
    {
        private readonly GameService _game;
        private readonly IHubContext<GameHub> _hubContext; // ← necesar pentru background tasks

        public GameHub(GameService game, IHubContext<GameHub> hubContext)
        {
            _game = game;
            _hubContext = hubContext;
        }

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

            var (lobby, _, shouldStartTimer) = _game.CreatePrivateLobby(Context.ConnectionId, username);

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

            var (oldGid, broadcastOld, joined, err) =
                _game.TrySwitchToLobbyByCode(Context.ConnectionId, username, joinCode);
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

            var (oldGid, broadcastOld, joined, err) =
                _game.TryJoinLobbyById(Context.ConnectionId, username, lobbyId);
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

            var (lobby, _, shouldStartTimer) = _game.JoinRandomPublicLobby(Context.ConnectionId, username);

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
                    "Doar primul intrat (VIP) poate da start, cu minim 2 jucători gata (Ready), în timpul lobby-ului.");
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
            var game = _game.ConfirmInitialRoutes(Context.ConnectionId, keptRouteIds);
            if (game == null) return;

            if (game.AllPlayersConfirmedRoutes())
                await BeginTurnPhase(game);
        }

        // ── Turn actions ─────────────────────────────────────────────────────

        public async Task DrawFaceUpCard(int slotIndex)
        {
            var result = _game.DrawFaceUpCard(Context.ConnectionId, slotIndex);
            if (result == null) { await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return; }

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });

            if (result.TurnEnded) await AdvanceTurn(result.Game);
            else await BroadcastGameState(result.Game);
        }

        public async Task DrawBlindCards()
        {
            var result = _game.DrawBlindCards(Context.ConnectionId);
            if (result == null) { await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return; }

            await Clients.Caller.SendAsync("ActionResult",
                new { type = "DrawCards", cards = result.DrawnCards });
            await AdvanceTurn(result.Game);
        }

        public async Task ClaimRoute(string routeId, string color, int useColor, int useJoker)
        {
            var result = _game.ClaimRoute(Context.ConnectionId, routeId, color, useColor, useJoker);
            if (result == null) { await Clients.Caller.SendAsync("Error", "Nu poți revendica această rută."); return; }

            await Clients.Caller.SendAsync("ActionResult", new { type = "ClaimRoute", routeId, color });
            await BroadcastGameState(result.Game);
            await AdvanceTurn(result.Game);
        }

        public async Task DrawRouteCards()
        {
            var result = _game.DrawRouteCards(Context.ConnectionId);
            if (result == null) { await Clients.Caller.SendAsync("Error", "Nu e rândul tău."); return; }

            await Clients.Caller.SendAsync("ActionResult", new
            {
                type = "DrawRoutes",
                routes = result.Routes.Select(r => new { id = r.Id, from = r.From, to = r.To, points = r.Points, type = r.Type, image = r.Image })
            });
        }

        public async Task ConfirmRoutes(List<string> keptRouteIds)
        {
            var game = _game.ConfirmRoutes(Context.ConnectionId, keptRouteIds);
            if (game == null) return;
            await AdvanceTurn(game);
        }

        public async Task TimeoutAction()
        {
            var game = _game.GetGameByConnection(Context.ConnectionId);
            if (game?.CurrentPlayer?.ConnectionId == Context.ConnectionId)
                await AdvanceTurn(game);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            _game.LeaveActiveGame(Context.ConnectionId);
            var lobby = _game.RemovePlayer(Context.ConnectionId);
            if (lobby != null && lobby.Players.Count > 0)
                await BroadcastLobbyState(lobby);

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
            await _hubContext.Clients.Group(game.LobbyId).SendAsync("GameState", new
            {
                players = game.Players.Select(p => new
                {
                    id = p.ConnectionId,
                    username = p.Username,
                    color = p.Color,
                    score = p.Score,
                    pieces = p.Pieces,
                    cardCount = p.Hand.Count
                }),
                claimedRoutes = game.ClaimedRoutes.ToDictionary(
                    kv => kv.Key,
                    kv => new { playerId = kv.Value.PlayerId, color = kv.Value.Color }),
                faceUpCards = game.FaceUpCards,
                currentPlayerId = game.CurrentPlayer?.ConnectionId
            });
        }

        private async Task<bool> StartGame(Lobby lobby)
        {
            var (game, kicked) = _game.CreateGame(lobby);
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
                await _hubContext.Clients.Client(player.ConnectionId).SendAsync("RouteSelectionPhase", new
                {
                    routes = routes.Select(r => new { id = r.Id, from = r.From, to = r.To, points = r.Points, type = r.Type, image = r.Image }),
                    timeSeconds = 120
                });
            }

            return true;
        }

        private async Task BeginTurnPhase(GameState game)
        {
            await BroadcastGameState(game);
            await NotifyCurrentPlayer(game);
        }

        private async Task AdvanceTurn(GameState game)
        {
            if (game.Players.Any(p => p.Pieces <= 2))
                game.LastRound = true;

            if (game.LastRound && game.RoundsAfterTrigger >= game.Players.Count)
            {
                await EndGame(game);
                return;
            }

            game.AdvanceTurn();
            await BroadcastGameState(game);
            await NotifyCurrentPlayer(game);
            _ = RunTurnTimeout(game, game.CurrentPlayer?.ConnectionId);
        }

        private async Task NotifyCurrentPlayer(GameState game)
        {
            var current = game.CurrentPlayer;
            if (current == null) return;

            await _hubContext.Clients.Client(current.ConnectionId)
                .SendAsync("YourTurn", new { timeSeconds = 120 });

            await _hubContext.Clients.GroupExcept(game.LobbyId, current.ConnectionId)
                .SendAsync("TurnChanged", new
                {
                    currentPlayerId = current.ConnectionId,
                    currentPlayerName = current.Username,
                    timeSeconds = 120
                });
        }

        private async Task EndGame(GameState game)
        {
            var lobbyId = game.LobbyId;
            var rankings = game.Players
                .OrderByDescending(p => p.Score)
                .Select(p => new { username = p.Username, score = p.Score, color = p.Color })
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

        private async Task RunTurnTimeout(GameState game, string? expectedPlayerId)
        {
            await Task.Delay(TimeSpan.FromMinutes(2));
            if (game.CurrentPlayer?.ConnectionId == expectedPlayerId)
                await AdvanceTurn(game);
        }
    }
}
