using Licență_sper.Models;

namespace Licență_sper.Services
{
    public class GameService
    {
        private readonly object _lock = new();

        private readonly Dictionary<string, Lobby> _lobbies = new();
        /// <summary>cod normalizat (fără spații, upper) → lobbyId</summary>
        private readonly Dictionary<string, string> _joinCodeToLobbyId = new();

        private readonly Dictionary<string, GameState> _games = new();
        private readonly Dictionary<string, string> _connToLobby = new();
        private readonly Dictionary<string, string> _connToGame = new();
        /// <summary>ConnectionId vechi (după refresh/disconnect în meci) → lobbyId, până la Resume sau expirare.</summary>
        private readonly Dictionary<string, string> _disconnectToGame = new();

        /// <summary>
        /// Lobby-uri pentru care există un loop de monitorizare a pauzei (RunPauseLoop) în desfășurare.
        /// Garantăm un singur loop per joc — orice nouă deconectare în același joc nu pornește un al
        /// doilea loop (evităm tick-uri concurente care alternează numele jucătorilor offline pe UI).
        /// </summary>
        private readonly HashSet<string> _pauseLoopOwners = new();

        private static readonly string[] PlayerColors =
            { "#3fe0ff", "#ff4444", "#ffcc00", "#44ff88", "#cc44ff" };

        private static readonly string[] CardColors =
            { "white", "blue", "purple", "magenta", "red", "orange", "yellow", "green" };

        /// <summary>
        /// Pool de nume tematice spațiale folosite pentru AI-uri în singleplayer.
        /// Sunt amestecate aleatoriu per meci pentru a evita ca utilizatorul să vadă
        /// mereu aceleași nume în aceeași ordine.
        /// </summary>
        private static readonly string[] AiNamePool =
        {
            "Robo-Cassini", "AI-Galileo", "Bot-Kepler", "NEMO-7", "Mecha-Hubble",
            "Capt-Voyager", "Orion-X", "Pilot-Nova", "Astro-Bot", "Stellar-AI",
            "Nebula-9", "Quasar-Bot", "Cosmo-Pilot", "AI-Sirius", "Drone-Lyra",
            "Bot-Tycho", "Comet-AI", "AI-Polaris", "Galaxy-Bot", "Pulsar-Pilot"
        };

        private static List<string> BuildDrawDeck()
        {
            var deck = new List<string>();
            foreach (var c in CardColors)
                for (int i = 0; i < 12; i++) deck.Add(c);
            for (int i = 0; i < 14; i++) deck.Add("joker");
            return deck.OrderBy(_ => Guid.NewGuid()).ToList();
        }

        private static readonly List<DestinationCard> AllDestCards = new()
        {
            new() { Id="sc1",  From="Shaula",    To="Polaris",  Points=13, Type="small", Image="smallroute_1.png"  },
            new() { Id="sc2",  From="Shaula",    To="Regulus",  Points=5,  Type="small", Image="smallroute_2.png"  },
            new() { Id="sc3",  From="Sarin",     To="Castor",   Points=10, Type="small", Image="smallroute_3.png"  },
            new() { Id="sc4",  From="Pluto",     To="Capella",  Points=7,  Type="small", Image="smallroute_4.png"  },
            new() { Id="sc5",  From="Kraz",      To="Deneb",    Points=5,  Type="small", Image="smallroute_5.png"  },
            new() { Id="sc6",  From="Hadar",     To="Procyon",  Points=9,  Type="small", Image="smallroute_6.png"  },
            new() { Id="sc7",  From="Naos",      To="Earth",    Points=9,  Type="small", Image="smallroute_7.png"  },
            new() { Id="sc8",  From="Naos",      To="Neptune",  Points=12, Type="small", Image="smallroute_8.png"  },
            new() { Id="sc9",  From="Sirius",    To="Vega",     Points=8,  Type="small", Image="smallroute_9.png"  },
            new() { Id="sc10", From="Sirius",    To="Aldebaran",Points=7,  Type="small", Image="smallroute_10.png" },
            new() { Id="sc11", From="Haedi",     To="Zibal",    Points=11, Type="small", Image="smallroute_11.png" },
            new() { Id="sc12", From="Betelgeuse",To="Mimosa",   Points=8,  Type="small", Image="smallroute_12.png" },
            new() { Id="sc13", From="Naos",      To="Keid",     Points=8,  Type="small", Image="smallroute_13.png" },
            new() { Id="sc14", From="Hadar",     To="Betelgeuse",Points=8, Type="small", Image="smallroute_14.png" },
            new() { Id="sc15", From="Mars",      To="Zibal",    Points=12, Type="small", Image="smallroute_15.png" },
            new() { Id="sc16", From="Haedi",     To="Alya",     Points=5,  Type="small", Image="smallroute_16.png" },
            new() { Id="sc17", From="Merope",    To="Alya",     Points=10, Type="small", Image="smallroute_17.png" },
            new() { Id="sc18", From="Uranus",    To="Mars",     Points=7,  Type="small", Image="smallroute_18.png" },
            new() { Id="sc19", From="Polaris",   To="Venus",    Points=6,  Type="small", Image="smallroute_19.png" },
            new() { Id="sc20", From="Saturn",    To="Earth",    Points=8,  Type="small", Image="smallroute_20.png" },
            new() { Id="sc21", From="Saturn",    To="Kraz",     Points=5,  Type="small", Image="smallroute_21.png" },
            new() { Id="sc22", From="Spica",     To="Deneb",    Points=6,  Type="small", Image="smallroute_22.png" },
            new() { Id="sc23", From="Miram",     To="Polaris",  Points=8,  Type="small", Image="smallroute_23.png" },
            new() { Id="sc24", From="Capella",   To="Mercury",  Points=7,  Type="small", Image="smallroute_24.png" },
            new() { Id="sc25", From="Spica",     To="Gacrux",   Points=6,  Type="small", Image="smallroute_25.png" },
            new() { Id="sc26", From="Maia",      To="Zosma",    Points=8,  Type="small", Image="smallroute_26.png" },
            new() { Id="sc27", From="Nihal",     To="Miram",    Points=5,  Type="small", Image="smallroute_27.png" },
            new() { Id="sc28", From="Jupiter",   To="Sun",      Points=11, Type="small", Image="smallroute_28.png" },
            new() { Id="sc29", From="Vega",      To="Furud",    Points=10, Type="small", Image="smallroute_29.png" },
            new() { Id="sc30", From="Altair",    To="Rigel",    Points=8,  Type="small", Image="smallroute_30.png" },
            new() { Id="sc31", From="Pollux",    To="Sun",      Points=10, Type="small", Image="smallroute_31.png" },
            new() { Id="sc32", From="Zaniah",    To="Furud",    Points=8,  Type="small", Image="smallroute_32.png" },
            new() { Id="sc33", From="Sarin",     To="Aldebaran",Points=8,  Type="small", Image="smallroute_33.png" },
            new() { Id="sc34", From="Castor",    To="Aldebar",  Points=6,  Type="small", Image="smallroute_34.png" },
            new() { Id="sc35", From="Pollux",    To="Naos",     Points=7,  Type="small", Image="smallroute_35.png" },
            new() { Id="sc36", From="Castor",    To="Auva",     Points=8,  Type="small", Image="smallroute_36.png" },
            new() { Id="sc37", From="Altair",    To="Spica",    Points=8,  Type="small", Image="smallroute_37.png" },
            new() { Id="sc38", From="Capella",   To="Sun",      Points=8,  Type="small", Image="smallroute_38.png" },
            new() { Id="sc39", From="Arcturus",  To="Keid",     Points=10, Type="small", Image="smallroute_39.png" },
            new() { Id="sc40", From="Mercury",   To="Gacrux",   Points=6,  Type="small", Image="smallroute_40.png" },

            new() { Id="lc1",  From="Pluto",     To="Haedi",    Points=21, Type="long",  Image="longroute_1.png"   },
            new() { Id="lc2",  From="Sirius",    To="Aldebar",  Points=20, Type="long",  Image="longroute_2.png"   },
            new() { Id="lc3",  From="Regulus",   To="Nihal",    Points=21, Type="long",  Image="longroute_3.png"   },
            new() { Id="lc4",  From="Antares",   To="Procyon",  Points=20, Type="long",  Image="longroute_4.png"   },
            new() { Id="lc5",  From="Zaniah",    To="Neptune",  Points=20, Type="long",  Image="longroute_5.png"   },
            new() { Id="lc6",  From="Jupiter",   To="Canopus",  Points=21, Type="long",  Image="longroute_6.png"   },
        };

        private static readonly Dictionary<int, int> ScoreMap = new()
        {
            {1,1},{2,2},{3,4},{4,7},{5,10},{6,15},{7,18},{8,21}
        };
        private static int Pts(int n) =>
            ScoreMap.TryGetValue(n, out var p) ? p : (n > 8 ? 21 + (n - 8) * 3 : 0);

        // ── Lobby ──────────────────────────────────────────────────────────────

        public static string NormalizeJoinCode(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return "";
            var chars = code.Trim().ToUpperInvariant()
                .Where(c => c != '-' && !char.IsWhiteSpace(c));
            return new string(chars.ToArray());
        }

        /// <summary>Dacă pleacă VIP-ul, primul jucător rămas în listă devine host (VIP).</summary>
        private static void TransferVipIfHostLeft(Lobby lobby, string leavingConnectionId)
        {
            if (lobby.VipConnectionId != leavingConnectionId) return;
            if (lobby.Players.Count == 0) return;
            lobby.VipConnectionId = lobby.Players[0].ConnectionId;
        }

        private string GenerateUniqueJoinCodeUnlocked()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            for (var attempt = 0; attempt < 300; attempt++)
            {
                var chars = new char[6];
                for (var i = 0; i < 6; i++)
                    chars[i] = alphabet[Random.Shared.Next(alphabet.Length)];
                var code = new string(chars);
                if (!_joinCodeToLobbyId.ContainsKey(code))
                    return code;
            }
            return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        }

        private LobbyPlayer AddPlayerToLobby(Lobby lobby, string connectionId, string username, string? userId)
        {
            var player = new LobbyPlayer
            {
                ConnectionId = connectionId,
                UserId = userId ?? "",
                Username = username,
                Color = PlayerColors[lobby.Players.Count % PlayerColors.Length]
            };
            lobby.Players.Add(player);
            _connToLobby[connectionId] = lobby.Id;
            return player;
        }

        /// <summary>Lobby privat cu cod; creator = VIP.</summary>
        public (Lobby lobby, LobbyPlayer player, bool shouldStartTimer) CreatePrivateLobby(string connectionId, string username, string? userId)
        {
            lock (_lock)
            {
                var code = GenerateUniqueJoinCodeUnlocked();
                var lobby = new Lobby
                {
                    JoinCode = code,
                    VipConnectionId = connectionId,
                    TimeLeftSeconds = 180
                };
                _lobbies[lobby.Id] = lobby;
                _joinCodeToLobbyId[code] = lobby.Id;

                var player = AddPlayerToLobby(lobby, connectionId, username, userId);
                var startTimer = !lobby.LobbyTimerStarted;
                if (startTimer) lobby.LobbyTimerStarted = true;
                return (lobby, player, startTimer);
            }
        }

        /// <summary>
        /// Validează codul, apoi părăsește lobby-ul vechi și intră în cel țintă (atomic în lock).
        /// </summary>
        public (string? oldGroupId, Lobby? broadcastOld, Lobby? joined, string? error) TrySwitchToLobbyByCode(
            string connectionId, string username, string? codeRaw, string? userId)
        {
            var norm = NormalizeJoinCode(codeRaw);
            if (norm.Length < 6)
                return (null, null, null, "Cod invalid (6 caractere).");

            lock (_lock)
            {
                if (!_joinCodeToLobbyId.TryGetValue(norm, out var targetLobbyId))
                    return (null, null, null, "Nu există lobby cu acest cod.");

                if (!_lobbies.TryGetValue(targetLobbyId, out var target))
                    return (null, null, null, "Lobby indisponibil.");

                if (target.GameStarted)
                    return (null, null, null, "Jocul a început deja.");

                if (target.Players.Count >= 5)
                    return (null, null, null, "Lobby plin.");

                if (_connToLobby.TryGetValue(connectionId, out var curId) && curId == targetLobbyId
                                                                          && target.Players.Any(p =>
                                                                              p.ConnectionId ==
                                                                              connectionId))
                    return (null, null, target, null);

                string? oldGroupId = null;
                Lobby? broadcastOld = null;
                if (_connToLobby.TryGetValue(connectionId, out var oldId))
                {
                    oldGroupId = oldId;
                    _connToLobby.Remove(connectionId);
                    if (_lobbies.TryGetValue(oldId, out var oldLobby))
                    {
                        oldLobby.Players.RemoveAll(p => p.ConnectionId == connectionId);
                        TransferVipIfHostLeft(oldLobby, connectionId);

                        if (oldLobby.Players.Count == 0)
                        {
                            if (oldLobby.JoinCode != null)
                                _joinCodeToLobbyId.Remove(NormalizeJoinCode(oldLobby.JoinCode));
                            _lobbies.Remove(oldId);
                        }
                        else
                            broadcastOld = oldLobby;
                    }
                }

                AddPlayerToLobby(target, connectionId, username, userId);
                return (oldGroupId, broadcastOld, target, null);
            }
        }

        /// <summary>Un singur lobby public cu loc sau lobby nou; primul jucător = VIP.</summary>
        public (Lobby lobby, LobbyPlayer player, bool shouldStartTimer) JoinRandomPublicLobby(string connectionId, string username, string? userId)
        {
            lock (_lock)
            {
                var target = _lobbies.Values.FirstOrDefault(l =>
                    l.JoinCode == null && !l.GameStarted && l.Players.Count < 5);

                if (target != null)
                {
                    if (target.Players.Any(p => p.ConnectionId == connectionId))
                        return (target, target.Players.First(p => p.ConnectionId == connectionId), false);

                    var pl = AddPlayerToLobby(target, connectionId, username, userId);
                    return (target, pl, false);
                }

                var lobby = new Lobby
                {
                    JoinCode = null,
                    VipConnectionId = connectionId,
                    TimeLeftSeconds = 180
                };
                _lobbies[lobby.Id] = lobby;
                var player = AddPlayerToLobby(lobby, connectionId, username, userId);
                var startTimer = !lobby.LobbyTimerStarted;
                if (startTimer) lobby.LobbyTimerStarted = true;
                return (lobby, player, startTimer);
            }
        }

        public Lobby? TryGetLobbyForHostStart(string connectionId)
        {
            lock (_lock)
            {
                if (!_connToLobby.TryGetValue(connectionId, out var lobbyId)) return null;
                if (!_lobbies.TryGetValue(lobbyId, out var lobby)) return null;
                if (lobby.GameStarted) return null;
                if (lobby.VipConnectionId != connectionId) return null;
                // Host-ul TREBUIE să fie Ready ca să poată porni jocul. Altfel,
                // CreateGame îl kick-ează ca non-Ready și jocul începe fără el
                // (vezi log: „players=2" deși erau 3 în lobby).
                var host = lobby.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
                if (host == null || !host.IsReady) return null;
                // Minim 2 jucători în lobby ȘI TOȚI trebuie să fie Ready. Versiunea
                // veche („minim 2 Ready") permitea kick-ul tăcut al jucătorilor
                // care încă nu apăsaseră Ready; preferăm să blocăm Start-ul până
                // toată lumea confirmă.
                if (lobby.Players.Count < 2) return null;
                if (lobby.Players.Any(p => !p.IsReady)) return null;
                if (lobby.TimeLeftSeconds <= 0) return null;
                return lobby;
            }
        }

        public Lobby? SetReady(string connectionId, bool isReady)
        {
            lock (_lock)
            {
                if (!_connToLobby.TryGetValue(connectionId, out var lobbyId)) return null;
                var lobby = GetLobby(lobbyId);
                // Dacă jocul a pornit deja, lobby-ul nu mai e consultat — ignorăm SetReady
                // ca să nu permitem modificarea state-ului lui după CreateGame (defensiv).
                if (lobby == null || lobby.GameStarted) return null;
                var player = lobby.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
                if (player == null) return null;
                player.IsReady = isReady;
                return lobby;
            }
        }

        public Lobby? RemovePlayer(string connectionId)
        {
            lock (_lock)
            {
                if (!_connToLobby.TryGetValue(connectionId, out var lobbyId)) return null;
                _connToLobby.Remove(connectionId);
                if (!_lobbies.TryGetValue(lobbyId, out var lobby)) return null;

                lobby.Players.RemoveAll(p => p.ConnectionId == connectionId);
                TransferVipIfHostLeft(lobby, connectionId);

                if (lobby.Players.Count == 0)
                {
                    if (lobby.JoinCode != null)
                        _joinCodeToLobbyId.Remove(NormalizeJoinCode(lobby.JoinCode));
                    _lobbies.Remove(lobbyId);
                }

                return lobby;
            }
        }

        /// <summary>Reintră în același lobby (ex. lobby public) după refresh, după ID-ul stabil al lobby-ului.</summary>
        public (string? oldGroupId, Lobby? broadcastOld, Lobby? joined, string? error) TryJoinLobbyById(
            string connectionId, string username, string? lobbyIdRaw, string? userId)
        {
            if (string.IsNullOrWhiteSpace(lobbyIdRaw))
                return (null, null, null, "Lobby invalid.");

            var lobbyId = lobbyIdRaw.Trim();

            lock (_lock)
            {
                if (!_lobbies.TryGetValue(lobbyId, out var target))
                    return (null, null, null, "Nu mai există acest lobby.");

                if (target.GameStarted)
                    return (null, null, null, "Jocul a început deja.");

                if (target.Players.Count >= 5)
                    return (null, null, null, "Lobby plin.");

                if (_connToLobby.TryGetValue(connectionId, out var curId) && curId == lobbyId
                                                                          && target.Players.Any(p =>
                                                                              p.ConnectionId ==
                                                                              connectionId))
                    return (null, null, target, null);

                string? oldGroupId = null;
                Lobby? broadcastOld = null;
                if (_connToLobby.TryGetValue(connectionId, out var oldId))
                {
                    oldGroupId = oldId;
                    _connToLobby.Remove(connectionId);
                    if (_lobbies.TryGetValue(oldId, out var oldLobby))
                    {
                        oldLobby.Players.RemoveAll(p => p.ConnectionId == connectionId);
                        TransferVipIfHostLeft(oldLobby, connectionId);

                        if (oldLobby.Players.Count == 0)
                        {
                            if (oldLobby.JoinCode != null)
                                _joinCodeToLobbyId.Remove(NormalizeJoinCode(oldLobby.JoinCode));
                            _lobbies.Remove(oldId);
                        }
                        else
                            broadcastOld = oldLobby;
                    }
                }

                AddPlayerToLobby(target, connectionId, username, userId);
                return (oldGroupId, broadcastOld, target, null);
            }
        }

        public Lobby? GetLobby(string lobbyId) =>
            _lobbies.TryGetValue(lobbyId, out var l) ? l : null;

        public void MarkLobbyStarted(string lobbyId)
        {
            lock (_lock)
            {
                if (_lobbies.TryGetValue(lobbyId, out var lobby))
                    lobby.GameStarted = true;
            }
        }

        // ── Creare joc ─────────────────────────────────────────────────────────

        /// <summary>Intră în meci doar jucătorii cu Ready; ceilalți sunt scoși din lobby.</summary>
        public (GameState? game, List<string> KickedConnectionIds) CreateGame(Lobby lobby)
        {
            lock (_lock)
            {
                var kicked = new List<string>();
                if (lobby.Players.Count(p => p.IsReady) < 2)
                    return (null, kicked);

                foreach (var p in lobby.Players.Where(x => !x.IsReady).ToList())
                {
                    kicked.Add(p.ConnectionId);
                    _connToLobby.Remove(p.ConnectionId);
                    lobby.Players.RemoveAll(x => x.ConnectionId == p.ConnectionId);
                }

                var deck = BuildDrawDeck();
                var game = new GameState { LobbyId = lobby.Id };

                foreach (var lp in lobby.Players)
                {
                    var gp = new GamePlayer
                    {
                        ConnectionId = lp.ConnectionId,
                        UserId = lp.UserId,
                        Username = lp.Username,
                        Color = lp.Color
                    };
                    for (int i = 0; i < 4 && deck.Count > 0; i++)
                    {
                        gp.Hand.Add(deck[^1]);
                        deck.RemoveAt(deck.Count - 1);
                    }
                    game.Players.Add(gp);
                    _connToGame[lp.ConnectionId] = lobby.Id;
                }

                game.DrawDeck = deck;

                for (int i = 0; i < 5; i++)
                {
                    if (game.DrawDeck.Count == 0) { game.FaceUpCards[i] = null; continue; }
                    game.FaceUpCards[i] = game.DrawDeck[^1];
                    game.DrawDeck.RemoveAt(game.DrawDeck.Count - 1);
                }

                var shortPool = AllDestCards.Where(c => c.Type == "small")
                    .OrderBy(_ => Guid.NewGuid()).ToList();
                var longPool = AllDestCards.Where(c => c.Type == "long")
                    .OrderBy(_ => Guid.NewGuid()).ToList();

                if (longPool.Count < game.Players.Count)
                    throw new InvalidOperationException(
                        $"Not enough long routes configured: have {longPool.Count}, need {game.Players.Count}.");

                var neededShort = game.Players.Count * 3;
                if (shortPool.Count < neededShort)
                    throw new InvalidOperationException(
                        $"Not enough short routes configured: have {shortPool.Count}, need {neededShort}.");

                foreach (var gp in game.Players)
                {
                    // 3 rute scurte din care alege (minim 1)
                    var offeredShort = shortPool.Take(3).ToList();
                    shortPool.RemoveRange(0, Math.Min(3, shortPool.Count));
                    game.PendingInitialRoutes[gp.ConnectionId] = offeredShort;

                    // 1 rută lungă primită automat (nu se alege) — unică.
                    var forced = longPool[0];
                    longPool.RemoveAt(0);
                    gp.DestinationCards.Add(forced);
                    game.ForcedInitialLongRoute[gp.ConnectionId] = forced;
                }

                // în timpul jocului: tragerile de rute sunt DOAR scurte
                game.RouteDeck = shortPool;

                _games[lobby.Id] = game;
                return (game, kicked);
            }
        }

        // ── Singleplayer (vs AI) ───────────────────────────────────────────────

        /// <summary>
        /// Creează un meci singleplayer cu 1 jucător uman + aiCount AI-uri.
        /// Reutilizează <see cref="CreateGame"/> pentru a păstra EXACT aceleași
        /// reguli ca multiplayer (deal de cărți, destinații scurte/lungi, scoring,
        /// AdvanceTurn etc.). Diferența: jucătorii AI au <c>IsAi=true</c> și un
        /// ConnectionId sintetic <c>ai-{lobbyId}-{n}</c> care nu corespunde unei
        /// conexiuni SignalR reale (hub-ul nu le trimite YourTurn / TurnChanged /
        /// RouteSelectionPhase; acțiunile lor sunt orchestrate server-side).
        /// Lobby-ul nu are JoinCode → nu apare în „Join Random" și nici la share-uri.
        ///
        /// NU schimbă nimic din path-ul multiplayer existent.
        /// </summary>
        public (Lobby lobby, GameState game) CreateSingleplayerGame(
            string humanConnectionId,
            string humanUserId,
            string humanUsername,
            int aiCount)
        {
            if (aiCount < 1 || aiCount > 4)
                throw new ArgumentException($"aiCount trebuie 1..4, primit {aiCount}");
            if (string.IsNullOrWhiteSpace(humanConnectionId))
                throw new ArgumentException("humanConnectionId gol");

            lock (_lock)
            {
                // Defensiv: curățăm orice mapping anterior pe această conexiune
                // (utilizatorul ar fi putut veni dintr-un lobby pe care nu l-a închis).
                _connToLobby.Remove(humanConnectionId);

                // 1) Lobby ascuns (fără JoinCode, deci nu apare niciodată la Join Random).
                var lobby = new Lobby
                {
                    JoinCode = null,
                    VipConnectionId = humanConnectionId
                };

                // 2) Omul ca prim jucător (Color[0], Ready=true automat).
                var humanLp = new LobbyPlayer
                {
                    ConnectionId = humanConnectionId,
                    UserId = humanUserId,
                    Username = string.IsNullOrWhiteSpace(humanUsername) ? "Commander" : humanUsername,
                    Color = PlayerColors[0],
                    IsReady = true
                };
                lobby.Players.Add(humanLp);
                _connToLobby[humanConnectionId] = lobby.Id;

                // 3) AI-urile cu ConnectionId sintetic, nume random, culori diferite,
                // toate Ready. NU le mapăm în _connToLobby (n-au SignalR).
                var aiNames = AiNamePool.OrderBy(_ => Guid.NewGuid()).ToList();
                for (int i = 0; i < aiCount; i++)
                {
                    var aiConn = $"ai-{lobby.Id}-{i + 1}";
                    var aiLp = new LobbyPlayer
                    {
                        ConnectionId = aiConn,
                        UserId = $"ai-{i + 1}",
                        Username = aiNames[i % aiNames.Count],
                        Color = PlayerColors[(i + 1) % PlayerColors.Length],
                        IsReady = true
                    };
                    lobby.Players.Add(aiLp);
                }

                _lobbies[lobby.Id] = lobby;
                lobby.GameStarted = true;

                // 4) Reutilizăm complet CreateGame — toate validările / dealul de cărți /
                // destinațiile scurte + ruta lungă forțată / face-up etc. trec identic.
                var (game, _kicked) = CreateGame(lobby);
                if (game == null)
                    throw new InvalidOperationException("CreateGame a eșuat pentru singleplayer (improbabil — toți Ready).");

                // 5) Marchez IsAi pe GamePlayer-ii corespondenți (CreateGame copiază
                // doar câmpurile din LobbyPlayer; flag-ul IsAi e nou și locală GamePlayer-ului).
                foreach (var gp in game.Players)
                {
                    if (gp.ConnectionId.StartsWith("ai-", StringComparison.Ordinal))
                        gp.IsAi = true;
                }

                return (lobby, game);
            }
        }

        /// <summary>
        /// True dacă în meciul curent (după ce humanul a devenit ghost/disconnected)
        /// nu mai există niciun jucător uman activ. Folosit de hub ca să încheie
        /// jocul singleplayer la disconnect (nu are sens să continue cu doar AI-uri).
        /// </summary>
        public bool HasNoActiveHumans(GameState game)
        {
            if (game == null) return true;
            lock (_lock)
            {
                return !game.Players.Any(p => !p.IsAi && !p.IsGhost && !p.IsDisconnected);
            }
        }

        /// <summary>
        /// True dacă meciul este de tip singleplayer (există cel puțin un AI și
        /// exact un jucător uman). Detectat după flag-ul <see cref="GamePlayer.IsAi"/>
        /// (setat doar în <see cref="CreateSingleplayerGame"/>).
        /// </summary>
        public bool IsSingleplayerGame(GameState game)
        {
            if (game == null) return false;
            lock (_lock)
            {
                return game.Players.Any(p => p.IsAi);
            }
        }

        /// <summary>
        /// Caută TOATE jocurile SP unde utilizatorul (după Identity UserId) e prezent
        /// ca jucător uman (indiferent dacă e conectat, deconectat sau ghost) și le
        /// șterge complet (din <c>_games</c>, <c>_lobbies</c>, <c>_connToGame</c>,
        /// <c>_disconnectToGame</c>). Folosit la „Renunță la jocul anterior" și la
        /// „Joc SP nou" — un utilizator nu trebuie să aibă mai mult de un meci SP
        /// activ în memorie odată, ca să nu se acumuleze meciuri orfane.
        /// </summary>
        /// <returns>numărul de meciuri SP abandonate.</returns>
        public int AbandonSingleplayerGamesForUser(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return 0;
            lock (_lock)
            {
                var toRemove = new List<string>();
                foreach (var kv in _games)
                {
                    var game = kv.Value;
                    if (!game.Players.Any(p => p.IsAi)) continue; // doar SP
                    if (!game.Players.Any(p =>
                        !p.IsAi &&
                        string.Equals(p.UserId, userId, StringComparison.Ordinal))) continue;
                    toRemove.Add(kv.Key);
                }

                foreach (var lobbyId in toRemove)
                {
                    if (_games.TryGetValue(lobbyId, out var game))
                    {
                        foreach (var p in game.Players)
                        {
                            _connToGame.Remove(p.ConnectionId);
                            _disconnectToGame.Remove(p.ConnectionId);
                        }
                        _games.Remove(lobbyId);
                    }
                    if (_lobbies.TryGetValue(lobbyId, out var lobby))
                    {
                        foreach (var lp in lobby.Players)
                            _connToLobby.Remove(lp.ConnectionId);
                        if (lobby.JoinCode != null)
                            _joinCodeToLobbyId.Remove(NormalizeJoinCode(lobby.JoinCode));
                        _lobbies.Remove(lobbyId);
                    }
                }
                return toRemove.Count;
            }
        }

        public void LeaveActiveGame(string connectionId)
        {
            lock (_lock)
            {
                if (!_connToGame.TryGetValue(connectionId, out var lobbyId)) return;
                if (!_games.TryGetValue(lobbyId, out var game))
                {
                    _connToGame.Remove(connectionId);
                    return;
                }

                // Mid-game integrity: dacă mai există jucători activi, NU eliminăm fizic
                // jucătorul (s-ar strica modulo în AdvanceTurn și s-ar pierde stările lui).
                // Îl marcăm ca ghost — jocul continuă și turele lui sunt sărite. Doar dacă
                // ar rămâne un singur jucător activ după plecare (sau zero), eliberăm jocul.
                var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
                if (p != null)
                {
                    var otherActive = game.Players.Count(x =>
                        x.ConnectionId != connectionId && !x.IsGhost && !x.IsDisconnected);

                    if (otherActive >= 2)
                    {
                        p.IsGhost = true;
                        p.IsDisconnected = false;
                        p.DisconnectedAtUtc = null;
                        p.DisconnectDeadlineUtc = null;
                        _connToGame.Remove(connectionId);

                        // Dacă jocul era pauzat din cauza acestui jucător, îl de-pauzăm
                        // pentru ca ceilalți să poată continua.
                        if (game.IsPaused && game.PausedPlayerConnectionId == connectionId)
                        {
                            game.IsPaused = false;
                            game.PausedPlayerConnectionId = "";
                            game.PausedPlayerName = "";
                            game.PauseEndsAtUtc = null;
                            game.TurnStartUtc = DateTime.UtcNow;
                        }
                        return;
                    }
                }

                game.Players.RemoveAll(p => p.ConnectionId == connectionId);
                _connToGame.Remove(connectionId);
                if (game.Players.Count == 0)
                    _games.Remove(lobbyId);
            }
        }

        public GameState? GetGameByConnection(string connectionId)
        {
            lock (_lock)
            {
                if (!_connToGame.TryGetValue(connectionId, out var lobbyId)) return null;
                return _games.TryGetValue(lobbyId, out var g) ? g : null;
            }
        }

        /// <summary>
        /// True dacă această conexiune (sau acest UserId) este deja în meciul activ
        /// din <paramref name="lobbyId"/> ca jucător real (non-ghost). Folosit pentru a
        /// trata silent re-invocările de Join după un Resume reușit, în loc să răspundem
        /// cu „Jocul a început deja".
        /// </summary>
        public bool IsConnectionAlreadyInActiveGame(string connectionId, string? userId, string lobbyId)
        {
            if (string.IsNullOrWhiteSpace(lobbyId)) return false;
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return false;
                return game.Players.Any(p =>
                    !p.IsGhost &&
                    ((p.ConnectionId == connectionId) ||
                     (!string.IsNullOrWhiteSpace(userId) &&
                      !string.IsNullOrWhiteSpace(p.UserId) &&
                      string.Equals(p.UserId, userId, StringComparison.Ordinal))));
            }
        }

        /// <summary>Returnează lobbyId-ul pentru un cod (sau null dacă nu există).</summary>
        public string? LobbyIdForJoinCode(string? joinCodeRaw)
        {
            var norm = NormalizeJoinCode(joinCodeRaw);
            if (norm.Length < 6) return null;
            lock (_lock)
            {
                return _joinCodeToLobbyId.TryGetValue(norm, out var lid) ? lid : null;
            }
        }

        public GameState? GetGameByLobby(string lobbyId)
        {
            lock (_lock)
            {
                return _games.TryGetValue(lobbyId, out var g) ? g : null;
            }
        }

        /// <summary>
        /// Construiește un snapshot al stării jocului pentru BroadcastGameState. Acest
        /// snapshot este FIX (independent de game), deci JSON-serialization-ul nu poate
        /// întâlni „Collection was modified during enumeration" chiar dacă alt thread
        /// mutează game.Players / game.ClaimedRoutes între timp.
        /// </summary>
        public object? SnapshotGameStateForBroadcast(GameState game)
        {
            if (game == null) return null;
            lock (_lock)
            {
                var triggerName = "";
                if (!string.IsNullOrEmpty(game.LastRoundTriggerPlayerId))
                {
                    var trp = game.Players.FirstOrDefault(p => p.ConnectionId == game.LastRoundTriggerPlayerId);
                    if (trp != null) triggerName = trp.Username;
                }

                // Faza curentă din perspectiva jucătorului curent (cei care nu sunt la rând
                // ignoră oricum câmpul; pentru cel curent indică dacă trebuie să-și
                // finalizeze tragerea face-up sau confirme rutele înainte de orice altă acțiune).
                var cur = game.CurrentPlayer;
                string currentTurnPhase = "not_my_turn";
                if (cur != null && !cur.IsGhost && !cur.IsDisconnected && !game.IsPaused)
                {
                    if (game.PendingTurnRoutes.ContainsKey(cur.ConnectionId))
                        currentTurnPhase = "must_confirm_routes";
                    else if (cur.CardDrawsThisTurn > 0 && cur.CardDrawsThisTurn < 2)
                        currentTurnPhase = "must_finish_face_up";
                    else
                        currentTurnPhase = "free";
                }

                return new
                {
                    players = game.Players.Select(p => new
                    {
                        id = p.ConnectionId,
                        username = p.Username,
                        color = p.Color,
                        score = p.Score,
                        pieces = p.Pieces,
                        cardCount = p.Hand.Count,
                        destinationCount = p.DestinationCards.Count
                    }).ToList(),
                    claimedRoutes = game.ClaimedRoutes.ToDictionary(
                        kv => kv.Key,
                        kv => new { playerId = kv.Value.PlayerId, color = kv.Value.Color }),
                    faceUpCards = (string?[])game.FaceUpCards.Clone(),
                    currentPlayerId = game.CurrentPlayer?.ConnectionId,
                    currentTurnPhase,
                    lastRound = game.LastRound,
                    finalLastRoundTurnsRemaining = game.FinalLastRoundTurnsRemaining,
                    lastRoundTriggerName = triggerName,
                    drawDeckCount = game.DrawDeck.Count,
                    cardDiscardCount = game.CardDiscard.Count,
                    routeDeckCount = game.RouteDeck.Count,
                    routeDiscardCount = game.RouteDiscard.Count
                };
            }
        }

        /// <summary>
        /// Guard atomic pentru AdvanceTurn: returnează true DOAR pentru primul apelant
        /// care intră, iar restul apelanților concurenți (timer server + TimeoutAction
        /// client + acțiune-care-încheie-tura) văd flag-ul deja setat și ies imediat.
        /// Fără asta, fiecare apel ar incrementa <see cref="GameState.CurrentPlayerIndex"/>
        /// și jocul ar „sări" peste jucători (în 3-player se ajunge înapoi la cel care
        /// tocmai jucase => „acțiuni infinite").
        /// </summary>
        public bool TryStartAdvanceTurn(GameState game)
        {
            if (game == null) return false;
            lock (_lock)
            {
                if (game.IsAdvancingTurn) return false;
                game.IsAdvancingTurn = true;
                return true;
            }
        }

        public void EndAdvanceTurn(GameState game)
        {
            if (game == null) return;
            lock (_lock)
            {
                game.IsAdvancingTurn = false;
            }
        }

        /// <summary>
        /// Voluntar: jucătorul iese complet din UI dar rămâne ca ghost (cărți/piese păstrate, tura sărită).
        /// </summary>
        public GameState? ExitAsGhost(string connectionId)
        {
            lock (_lock)
            {
                var game = GetGameByConnection(connectionId);
                if (game == null) return null;
                var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
                if (p == null) return null;
                p.IsGhost = true;
                p.IsDisconnected = false;
                p.DisconnectedAtUtc = null;
                p.DisconnectDeadlineUtc = null;

                // dacă era în pauză pentru el, anulăm pauza
                if (game.IsPaused && game.PausedPlayerConnectionId == connectionId)
                {
                    game.IsPaused = false;
                    game.PausedPlayerConnectionId = "";
                    game.PausedPlayerName = "";
                    game.PauseEndsAtUtc = null;
                }

                _connToGame.Remove(connectionId);
                _disconnectToGame.Remove(connectionId);
                return game;
            }
        }

        /// <summary>
        /// Deconectare accidentală/refresh în meci: pune jocul pe pauză 60s și permite Resume cu vechiul ConnectionId.
        /// </summary>
        public (GameState? game, GamePlayer? player) SuspendOnDisconnect(string connectionId, int graceSeconds)
        {
            lock (_lock)
            {
                var game = GetGameByConnection(connectionId);
                if (game == null) return (null, null);
                var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
                if (p == null) return (null, null);

                p.IsDisconnected = true;
                p.DisconnectedAtUtc = DateTime.UtcNow;
                p.DisconnectDeadlineUtc = DateTime.UtcNow.AddSeconds(graceSeconds);

                // Pauză globală (dacă nu e deja pauzat)
                if (!game.IsPaused)
                {
                    game.IsPaused = true;
                    game.PausedPlayerConnectionId = connectionId;
                    game.PausedPlayerName = p.Username;
                    game.PauseEndsAtUtc = p.DisconnectDeadlineUtc;

                    // îngheață timerul turei curente
                    var elapsed = (int)Math.Floor((DateTime.UtcNow - game.TurnStartUtc).TotalSeconds);
                    game.TurnSecondsLeft = Math.Max(0, game.TurnSecondsLeft - elapsed);
                }

                _connToGame.Remove(connectionId);
                _disconnectToGame[connectionId] = game.LobbyId;
                return (game, p);
            }
        }

        /// <summary>Reia jocul după refresh/reconnect (în fereastra de grație).</summary>
        public GameState? TryResumeGame(string newConnectionId, string previousConnectionId)
        {
            lock (_lock)
            {
                if (!_disconnectToGame.TryGetValue(previousConnectionId, out var lobbyId)) return null;
                if (!_games.TryGetValue(lobbyId, out var game))
                {
                    _disconnectToGame.Remove(previousConnectionId);
                    return null;
                }

                var p = game.Players.FirstOrDefault(x => x.ConnectionId == previousConnectionId);
                if (p == null) { _disconnectToGame.Remove(previousConnectionId); return null; }
                if (p.IsGhost) { _disconnectToGame.Remove(previousConnectionId); return null; }
                if (p.DisconnectDeadlineUtc != null && DateTime.UtcNow > p.DisconnectDeadlineUtc.Value)
                    return null;

                RemapConnection(game, previousConnectionId, newConnectionId);
                p.IsDisconnected = false;
                p.DisconnectedAtUtc = null;
                p.DisconnectDeadlineUtc = null;

                _disconnectToGame.Remove(previousConnectionId);
                _connToGame[newConnectionId] = lobbyId;

                // De-pauzăm DOAR dacă acest reconnect a curățat ultimul jucător offline din joc.
                // Dacă mai e altcineva deconectat, jocul rămâne pauzat și pentru cel reconectat —
                // loop-ul global de pauză (RunPauseLoop) continuă să tick-uie cu noul snapshot.
                if (game.IsPaused && !game.Players.Any(x => x.IsDisconnected && !x.IsGhost))
                {
                    game.IsPaused = false;
                    game.PausedPlayerConnectionId = "";
                    game.PausedPlayerName = "";
                    game.PauseEndsAtUtc = null;
                    game.TurnStartUtc = DateTime.UtcNow; // reluăm timerul de la TurnSecondsLeft
                }

                return game;
            }
        }

        /// <summary>
        /// Reia jocul după reconnect când clientul NU mai are vechiul ConnectionId (ex: browser închis).
        /// Se bazează pe ASP.NET Identity UserId + lobby (prin id/cod).
        /// </summary>
        public GameState? TryResumeGameByUserId(string newConnectionId, string userId, string lobbyId)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(lobbyId)) return null;

            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return null;

                var p = game.Players.FirstOrDefault(x =>
                    !x.IsGhost &&
                    x.IsDisconnected &&
                    !string.IsNullOrWhiteSpace(x.UserId) &&
                    string.Equals(x.UserId, userId, StringComparison.Ordinal));
                if (p == null) return null;
                if (p.DisconnectDeadlineUtc != null && DateTime.UtcNow > p.DisconnectDeadlineUtc.Value)
                    return null;

                var oldId = p.ConnectionId;
                RemapConnection(game, oldId, newConnectionId);

                p.IsDisconnected = false;
                p.DisconnectedAtUtc = null;
                p.DisconnectDeadlineUtc = null;

                _disconnectToGame.Remove(oldId);
                _connToGame[newConnectionId] = lobbyId;

                if (game.IsPaused && !game.Players.Any(x => x.IsDisconnected && !x.IsGhost))
                {
                    game.IsPaused = false;
                    game.PausedPlayerConnectionId = "";
                    game.PausedPlayerName = "";
                    game.PauseEndsAtUtc = null;
                    game.TurnStartUtc = DateTime.UtcNow;
                }

                return game;
            }
        }

        public GameState? TryResumeGameByJoinCode(string newConnectionId, string userId, string? joinCodeRaw)
        {
            var norm = NormalizeJoinCode(joinCodeRaw);
            if (norm.Length < 6) return null;
            lock (_lock)
            {
                if (!_joinCodeToLobbyId.TryGetValue(norm, out var lobbyId)) return null;
                return TryResumeGameByUserId(newConnectionId, userId, lobbyId);
            }
        }

        public bool MakeGhostIfStillDisconnected(string lobbyId, string connectionId)
        {
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return false;
                var p = game.Players.FirstOrDefault(x => x.ConnectionId == connectionId);
                if (p == null) return false;
                if (!p.IsDisconnected) return false;
                p.IsDisconnected = false;
                p.IsGhost = true;
                p.DisconnectedAtUtc = null;
                p.DisconnectDeadlineUtc = null;
                _disconnectToGame.Remove(connectionId);
                return true;
            }
        }

        // ── Pause-loop helpers (suport multi-disconnect simultan) ─────────────

        public record DisconnectedSnapshot(string ConnectionId, string Username, int SecondsLeft);

        /// <summary>
        /// Listă snapshot a tuturor jucătorilor offline (IsDisconnected) dintr-un joc, cu secunde rămase
        /// până la expirarea fiecăruia. Goală dacă nu mai e nimeni offline (loop-ul poate de-pauza).
        /// </summary>
        public List<DisconnectedSnapshot> GetDisconnectedSnapshot(string lobbyId)
        {
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return new();
                var now = DateTime.UtcNow;
                return game.Players
                    .Where(p => p.IsDisconnected && !p.IsGhost)
                    .Select(p =>
                    {
                        var deadline = p.DisconnectDeadlineUtc ?? now;
                        var secondsLeft = Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds));
                        return new DisconnectedSnapshot(p.ConnectionId, p.Username, secondsLeft);
                    })
                    .ToList();
            }
        }

        /// <summary>
        /// Pentru fiecare jucător offline cu deadline expirat: îl marchează ghost și-l elimină din
        /// `_disconnectToGame`. Întoarce username-urile celor făcuți ghost ACUM (pentru broadcast).
        /// </summary>
        public List<string> ExpireOverdueDisconnects(string lobbyId)
        {
            var became = new List<string>();
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return became;
                var now = DateTime.UtcNow;
                foreach (var p in game.Players)
                {
                    if (!p.IsDisconnected || p.IsGhost) continue;
                    if (!p.DisconnectDeadlineUtc.HasValue) continue;
                    if (now < p.DisconnectDeadlineUtc.Value) continue;

                    var oldConn = p.ConnectionId;
                    p.IsDisconnected = false;
                    p.IsGhost = true;
                    p.DisconnectedAtUtc = null;
                    p.DisconnectDeadlineUtc = null;
                    _disconnectToGame.Remove(oldConn);
                    became.Add(p.Username);
                }
            }
            return became;
        }

        /// <summary>
        /// True dacă mai există vreun jucător offline (IsDisconnected, non-ghost) în joc.
        /// </summary>
        public bool HasAnyDisconnectedPlayer(string lobbyId)
        {
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return false;
                return game.Players.Any(p => p.IsDisconnected && !p.IsGhost);
            }
        }

        /// <summary>
        /// Setează `IsPaused = false` și curăță câmpurile de pauză dacă nu mai e niciun jucător offline.
        /// Întoarce true dacă pauza a fost efectiv eliminată acum (pentru a decide broadcast-ul `GameResumed`).
        /// </summary>
        public bool ClearPauseIfNoDisconnects(string lobbyId)
        {
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return false;
                if (!game.IsPaused) return false;
                if (game.Players.Any(p => p.IsDisconnected && !p.IsGhost)) return false;
                game.IsPaused = false;
                game.PausedPlayerConnectionId = "";
                game.PausedPlayerName = "";
                game.PauseEndsAtUtc = null;
                game.TurnStartUtc = DateTime.UtcNow;
                return true;
            }
        }

        /// <summary>Număr de umani încă activi (nu ghost, nu deconectat). Folosit pentru a decide
        /// dacă jocul mai are sens să continue când toți cad simultan.</summary>
        public int GetActiveHumanCount(string lobbyId)
        {
            lock (_lock)
            {
                if (!_games.TryGetValue(lobbyId, out var game)) return 0;
                return game.Players.Count(p => !p.IsAi && !p.IsGhost && !p.IsDisconnected);
            }
        }

        /// <summary>
        /// Pretinde dreptul de a rula loop-ul de monitorizare a pauzei pentru un anumit lobby.
        /// Întoarce true doar dacă apelantul este primul (deci trebuie să pornească loop-ul).
        /// Apelurile ulterioare în timpul rulării întorc false — așa rămâne UN SINGUR loop / joc.
        /// </summary>
        public bool TryClaimPauseLoop(string lobbyId)
        {
            lock (_lock) { return _pauseLoopOwners.Add(lobbyId); }
        }

        public void ReleasePauseLoop(string lobbyId)
        {
            lock (_lock) { _pauseLoopOwners.Remove(lobbyId); }
        }

        private static void RemapConnection(GameState game, string oldId, string newId)
        {
            if (oldId == newId) return;

            foreach (var p in game.Players)
            {
                if (p.ConnectionId == oldId)
                    p.ConnectionId = newId;
            }

            if (game.PendingInitialRoutes.TryGetValue(oldId, out var init))
            {
                game.PendingInitialRoutes.Remove(oldId);
                game.PendingInitialRoutes[newId] = init;
            }
            if (game.ForcedInitialLongRoute.TryGetValue(oldId, out var forced))
            {
                game.ForcedInitialLongRoute.Remove(oldId);
                game.ForcedInitialLongRoute[newId] = forced;
            }
            if (game.PendingTurnRoutes.TryGetValue(oldId, out var turn))
            {
                game.PendingTurnRoutes.Remove(oldId);
                game.PendingTurnRoutes[newId] = turn;
            }
            if (game.PlayersConfirmedRoutes.Remove(oldId))
                game.PlayersConfirmedRoutes.Add(newId);

            foreach (var kv in game.ClaimedRoutes)
            {
                if (kv.Value.PlayerId == oldId)
                    kv.Value.PlayerId = newId;
            }

            if (game.IsPaused && game.PausedPlayerConnectionId == oldId)
                game.PausedPlayerConnectionId = newId;
        }

        /// <summary>Șterge lobby-ul după meci; apelat după RemoveGame.</summary>
        public void DisbandLobbyAfterMatch(string lobbyId)
        {
            lock (_lock)
            {
                if (!_lobbies.TryGetValue(lobbyId, out var lobby)) return;
                foreach (var p in lobby.Players.ToList())
                    _connToLobby.Remove(p.ConnectionId);
                if (lobby.JoinCode != null)
                    _joinCodeToLobbyId.Remove(NormalizeJoinCode(lobby.JoinCode));
                _lobbies.Remove(lobbyId);
            }
        }

        // ── Confirmare rute inițiale ───────────────────────────────────────────

        public (GameState? game, bool shouldStartTurnPhase) ConfirmInitialRoutes(string connectionId, List<string> keptIds)
        {
            lock (_lock)
            {
                var game = GetGameByConnection(connectionId);
                if (game == null) return (null, false);
                if (!game.PendingInitialRoutes.TryGetValue(connectionId, out var offered)) return (null, false);
                if (keptIds == null || keptIds.Count < 1) return (null, false);

                // Anti-cheat: respinge ID-uri care nu erau în setul oferit (vezi nota din ConfirmRoutes).
                var offeredIds = new HashSet<string>(offered.Select(c => c.Id), StringComparer.Ordinal);
                if (keptIds.Any(id => !offeredIds.Contains(id))) return (null, false);

                var player = game.Players.First(p => p.ConnectionId == connectionId);
                foreach (var card in offered)
                {
                    if (keptIds.Contains(card.Id)) player.DestinationCards.Add(card);
                    else game.RouteDiscard.Add(card);
                }

                game.PendingInitialRoutes.Remove(connectionId);
                game.PlayersConfirmedRoutes.Add(connectionId);

                // Decide INSIDE the lock dacă această confirmare este cea care a încheiat
                // setul, ca să garantăm că BeginTurnPhase rulează exact o singură dată chiar
                // dacă mai mulți jucători apasă „Confirm” aproape simultan.
                var shouldStart = !game.TurnPhaseStarted && game.AllPlayersConfirmedRoutes();
                if (shouldStart) game.TurnPhaseStarted = true;

                return (game, shouldStart);
            }
        }

        // ── Acțiuni de tură ───────────────────────────────────────────────────

        private static void ReshuffleCardDiscardIntoDrawPileIfNeeded(GameState game)
        {
            if (game.DrawDeck.Count > 0) return;
            if (game.CardDiscard.Count == 0) return;
            var pile = game.CardDiscard.OrderBy(_ => Guid.NewGuid()).ToList();
            game.CardDiscard.Clear();
            foreach (var c in pile) game.DrawDeck.Add(c);
        }

        private static void TopUpEmptyFaceUpSlots(GameState game)
        {
            for (int s = 0; s < 5; s++)
            {
                if (!string.IsNullOrEmpty(game.FaceUpCards[s])) continue;
                ReshuffleCardDiscardIntoDrawPileIfNeeded(game);
                if (game.DrawDeck.Count == 0) return;
                game.FaceUpCards[s] = game.DrawDeck[^1];
                game.DrawDeck.RemoveAt(game.DrawDeck.Count - 1);
            }
        }

        public (DrawResult? result, TurnActionRejection reason) DrawFaceUpCard(string connectionId, int slotIndex)
        {
            lock (_lock)
            {
                var (game, player, turnReason) = ValidateTurn(connectionId);
                if (game == null || player == null) return (null, turnReason);
                if (HasPendingRouteChoice(game, connectionId)) return (null, TurnActionRejection.PendingRouteSelection);
                if (HasCommittedActionThisTurn(player)) return (null, TurnActionRejection.AlreadyTookAction);
                if (player.CardDrawsThisTurn >= 2) return (null, TurnActionRejection.MaxFaceUpDrawsReached);
                if (slotIndex < 0 || slotIndex > 4) return (null, TurnActionRejection.InvalidFaceUpSlot);

                ReshuffleCardDiscardIntoDrawPileIfNeeded(game);
                var card = game.FaceUpCards[slotIndex];
                if (string.IsNullOrEmpty(card)) return (null, TurnActionRejection.EmptyFaceUpSlot);

                // Regulă: dacă deja ai luat o carte colorată, a doua nu poate fi joker face-up.
                // (joker face-up = 2 cărți consumă acțiunea, deci se ia doar ca primă tragere)
                if (player.CardDrawsThisTurn >= 1 && card == "joker") return (null, TurnActionRejection.SecondFaceUpCannotBeJoker);

                player.Hand.Add(card);
                player.CardDrawsThisTurn++;
                player.HasTakenTurnAction = true;

                if (game.DrawDeck.Count > 0)
                {
                    game.FaceUpCards[slotIndex] = game.DrawDeck[^1];
                    game.DrawDeck.RemoveAt(game.DrawDeck.Count - 1);
                }
                else
                    game.FaceUpCards[slotIndex] = null;

                TopUpEmptyFaceUpSlots(game);

                bool turnEnded = card == "joker" || player.CardDrawsThisTurn >= 2;
                if (turnEnded) player.CardDrawsThisTurn = 0;

                return (new DrawResult { Game = game, DrawnCards = new() { card }, TurnEnded = turnEnded }, TurnActionRejection.None);
            }
        }

        public (DrawResult? result, TurnActionRejection reason) DrawBlindCards(string connectionId)
        {
            lock (_lock)
            {
                var (game, player, turnReason) = ValidateTurn(connectionId);
                if (game == null || player == null) return (null, turnReason);
                if (HasPendingRouteChoice(game, connectionId)) return (null, TurnActionRejection.PendingRouteSelection);
                if (player.CardDrawsThisTurn > 0) return (null, TurnActionRejection.MustFinishFaceUpDraw);
                if (player.HasTakenTurnAction) return (null, TurnActionRejection.AlreadyTookAction);
                player.HasTakenTurnAction = true;

                var drawn = new List<string>();
                for (int i = 0; i < 2; i++)
                {
                    ReshuffleCardDiscardIntoDrawPileIfNeeded(game);
                    if (game.DrawDeck.Count == 0) break;
                    var card = game.DrawDeck[^1];
                    game.DrawDeck.RemoveAt(game.DrawDeck.Count - 1);
                    player.Hand.Add(card);
                    drawn.Add(card);
                }

                TopUpEmptyFaceUpSlots(game);

                player.CardDrawsThisTurn = 0;
                return (new DrawResult { Game = game, DrawnCards = drawn, TurnEnded = true }, TurnActionRejection.None);
            }
        }

        public (ClaimResult? result, TurnActionRejection reason) ClaimRoute(string connectionId, string routeId, string color, int useColor, int useJoker)
        {
            lock (_lock)
            {
                var (game, player, turnReason) = ValidateTurn(connectionId);
                if (game == null || player == null) return (null, turnReason);
                if (HasPendingRouteChoice(game, connectionId)) return (null, TurnActionRejection.PendingRouteSelection);
                if (player.CardDrawsThisTurn > 0) return (null, TurnActionRejection.MustFinishFaceUpDraw);
                if (player.HasTakenTurnAction) return (null, TurnActionRejection.AlreadyTookAction);
                if (game.ClaimedRoutes.ContainsKey(routeId)) return (null, TurnActionRejection.RouteAlreadyClaimed);

                if (player.Hand.Count(c => c == color) < useColor) return (null, TurnActionRejection.NotEnoughColorCards);
                if (player.Hand.Count(c => c == "joker") < useJoker) return (null, TurnActionRejection.NotEnoughJokers);

                int segments = GetRouteSegments(routeId);
                // fallback: dacă serverul nu cunoaște ruta (RouteSegs incomplet), folosește suma trimisă de client,
                // dar cu limită rezonabilă, ca să nu poată cere 99 segmente.
                if (segments <= 0)
                    segments = useColor + useJoker;
                if (segments < 1 || segments > 8) return (null, TurnActionRejection.InvalidSegmentCount);
                if (useColor + useJoker != segments) return (null, TurnActionRejection.InvalidCardCount);
                if (player.Pieces < segments) return (null, TurnActionRejection.NotEnoughPieces);

                // Cărțile folosite NU dispar — merg în pila de discard, ca atunci când deck-ul
                // se golește să le putem reameșeca (12 din fiecare culoare, 14 jokeri, mereu păstrate).
                var usedCards = new List<string>(segments);
                for (int i = 0; i < useColor; i++)
                {
                    player.Hand.Remove(color);
                    game.CardDiscard.Add(color);
                    usedCards.Add(color);
                }
                for (int i = 0; i < useJoker; i++)
                {
                    player.Hand.Remove("joker");
                    game.CardDiscard.Add("joker");
                    usedCards.Add("joker");
                }

                player.Pieces -= segments;
                player.Score += Pts(segments);

                var beganLast = false;
                if (!game.LastRound && player.Pieces <= 2)
                {
                    var active = game.Players.Count(p => !p.IsGhost);
                    if (active < 1) active = 1;
                    game.LastRound = true;
                    game.FinalLastRoundTurnsRemaining = active;
                    game.LastRoundTriggerPlayerId = connectionId;
                    beganLast = true;
                }

                game.ClaimedRoutes[routeId] = new ClaimInfo
                {
                    PlayerId = connectionId,
                    Color = player.Color
                };

                TopUpEmptyFaceUpSlots(game);

                player.CardDrawsThisTurn = 0;
                player.HasTakenTurnAction = true;
                return (new ClaimResult
                {
                    Game = game,
                    BeganLastRound = beganLast,
                    LastRoundTriggerUsername = beganLast ? player.Username : null,
                    UsedCards = usedCards
                }, TurnActionRejection.None);
            }
        }

        public (RouteDrawResult? result, TurnActionRejection reason) DrawRouteCards(string connectionId)
        {
            lock (_lock)
            {
                var (game, player, turnReason) = ValidateTurn(connectionId);
                if (game == null || player == null) return (null, turnReason);
                if (HasPendingRouteChoice(game, connectionId)) return (null, TurnActionRejection.PendingRouteSelection);
                if (player.CardDrawsThisTurn > 0) return (null, TurnActionRejection.MustFinishFaceUpDraw);
                if (player.HasTakenTurnAction) return (null, TurnActionRejection.AlreadyTookAction);

                // Reshuffle Discard → Deck dacă mai sunt necesare cărți.
                if (game.RouteDeck.Count < 3)
                {
                    game.RouteDeck.AddRange(game.RouteDiscard.OrderBy(_ => Guid.NewGuid()));
                    game.RouteDiscard.Clear();
                }

                // Edge-case: dacă AMBELE colecții sunt goale (toate destinațiile distribuite),
                // NU consumăm acțiunea — jucătorul ar rămâne stuck în starea "must confirm" cu 0
                // rute de ales. Returnăm o respingere clară și păstrăm HasTakenTurnAction=false
                // ca jucătorul să poată alege o altă acțiune.
                if (game.RouteDeck.Count == 0)
                    return (null, TurnActionRejection.NoDestinationsLeft);

                player.HasTakenTurnAction = true;

                var drawn = game.RouteDeck.Take(3).ToList();
                game.RouteDeck.RemoveRange(0, Math.Min(3, game.RouteDeck.Count));
                game.PendingTurnRoutes[connectionId] = drawn;

                return (new RouteDrawResult { Game = game, Routes = drawn }, TurnActionRejection.None);
            }
        }

        public GameState? ConfirmRoutes(string connectionId, List<string> keptIds)
        {
            lock (_lock)
            {
                var game = GetGameByConnection(connectionId);
                if (game == null) return null;
                if (!game.PendingTurnRoutes.TryGetValue(connectionId, out var offered)) return null;

                var player = game.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
                if (player == null) return null;

                // Anti-cheat: clientul nu poate cere să păstreze ID-uri care nu erau în setul oferit.
                // Înainte de fix, ID-urile inventate erau ignorate silent (foreach iterează doar peste
                // `offered`), dar generam o desincronizare între ce credea clientul că păstrează și
                // ce primea efectiv serverul. Respingem clar ca un protocol error.
                var offeredIds = new HashSet<string>(offered.Select(c => c.Id), StringComparer.Ordinal);
                if (keptIds.Any(id => !offeredIds.Contains(id))) return null;

                foreach (var card in offered)
                {
                    if (keptIds.Contains(card.Id)) player.DestinationCards.Add(card);
                    else game.RouteDiscard.Add(card);
                }

                game.PendingTurnRoutes.Remove(connectionId);
                player.CardDrawsThisTurn = 0;
                return game;
            }
        }

        // ── Helpers ────────────────────────────────────────────────────────────

        public void RemoveGame(string lobbyId)
        {
            lock (_lock)
            {
                if (_games.TryGetValue(lobbyId, out var game))
                {
                    foreach (var p in game.Players) _connToGame.Remove(p.ConnectionId);
                    _games.Remove(lobbyId);
                }
            }
        }

        private (GameState? game, GamePlayer? player, TurnActionRejection reason) ValidateTurn(string connectionId)
        {
            var game = GetGameByConnection(connectionId);
            var player = game?.CurrentPlayer;
            if (game == null || player == null) return (null, null, TurnActionRejection.NotYourTurn);
            if (game.IsPaused) return (null, null, TurnActionRejection.GamePaused);
            if (player.ConnectionId != connectionId) return (null, null, TurnActionRejection.NotYourTurn);
            if (player.IsGhost || player.IsDisconnected) return (null, null, TurnActionRejection.NotYourTurn);
            return (game, player, TurnActionRejection.None);
        }

        /// <summary>
        /// Determină faza curentă a turei pentru un anumit jucător. Folosit de hub pentru a trimite
        /// clientului starea exactă (acțiuni disponibile / blocate). Nu modifică starea.
        /// </summary>
        public TurnPhase GetTurnPhase(string connectionId)
        {
            lock (_lock)
            {
                var game = GetGameByConnection(connectionId);
                if (game == null) return TurnPhase.NotMyTurn;
                if (game.IsPaused) return TurnPhase.NotMyTurn;

                var current = game.CurrentPlayer;
                if (current == null || current.ConnectionId != connectionId) return TurnPhase.NotMyTurn;
                if (current.IsGhost || current.IsDisconnected) return TurnPhase.NotMyTurn;

                if (game.PendingTurnRoutes.ContainsKey(connectionId)) return TurnPhase.MustConfirmRoutes;
                if (current.CardDrawsThisTurn > 0 && current.CardDrawsThisTurn < 2) return TurnPhase.MustCompleteFaceUpDraw;

                return TurnPhase.Free;
            }
        }

        private static bool HasPendingRouteChoice(GameState game, string connectionId) =>
            game.PendingTurnRoutes.ContainsKey(connectionId);

        private static bool MidFaceUpDraw(GamePlayer player) =>
            player.CardDrawsThisTurn > 0 && player.CardDrawsThisTurn < 2;

        private static bool HasCommittedActionThisTurn(GamePlayer player) =>
            player.HasTakenTurnAction && player.CardDrawsThisTurn == 0;

        private static readonly Dictionary<string, int> RouteSegs = new()
        {
            {"pluto-pollux-1771600397200",4},{"pluto-pollux-1771600539492",4},
            {"pollux-rigel-1771600591847",2},{"pollux-rigel-1771600656881",2},
            {"rigel-sirius-1771600744740",2},{"pollux-mars-1771600838994",2},
            {"sirius-capella-1771600911545",3},{"rigel-capella-1771600987476",1},
            {"rigel-hadar-1771601193393",2},{"mars-hadar-1771601245866",1},
            {"sirius-uranus-1771601306222",4},{"capella-uranus-1771601482305",4},
            {"capella-uranus-1771601749897",4},{"altair-uranus-1771601819350",3},
            {"altair-uranus-1771601925557",3},{"altair-betelgeuse-1771602060197",2},
            {"altair-antares-1771602229710",3},{"canopus-antares-1771602659935",2},
            {"canopus-altair-1771602719509",3},{"uranus-betelgeuse-1771602858674",2},
            {"aldebaran-betelgeuse-1771602901196",4},{"aldebaran-capella-1771603060626",4},
            {"aldebaran-uranus-1771603155129",4},{"aldebaran-earth-1771603276692",4},
            {"capella-spica-1771603443171",3},{"aldebaran-spica-1771603554597",2},
            {"vega-spica-1771603650764",2},{"mimosa-spica-1771603721916",2},
            {"mimosa-vega-1771603771899",2},{"capella-shaula-1771603892059",3},
            {"capella-shaula-1771604064321",3},{"capella-hadar-1771604186086",2},
            {"capella-hadar-1771604273713",2},{"shaula-hadar-1771604362378",2},
            {"shaula-mars-1771604472436",2},{"sarin-mars-1771604562925",3},
            {"sarin-shaula-1771604638915",2},{"naos-shaula-1771604740595",3},
            {"naos-shaula-1771604795685",3},{"mimosa-shaula-1771604882770",2},
            {"mimosa-sun-1771604952658",3},{"sarin-regulus-1771605123366",3},
            {"sarin-regulus-1771605165484",3},{"jupiter-regulus-1771605207572",3},
            {"jupiter-regulus-1771605273670",3},{"sarin-naos-1771605400003",2},
            {"venus-naos-1771605505196",4},{"venus-naos-1771605574301",4},
            {"procyon-naos-1771605717985",4},{"procyon-venus-1771605803142",2},
            {"sun-venus-1771605949139",4},{"sun-naos-1771606185514",3},
            {"sun-deneb-1771606253817",1},{"sun-deneb-1771606285999",1},
            {"sun-mercury-1771606337904",2},{"vega-mercury-1771606393316",2},
            {"deneb-mercury-1771606451950",2},{"vega-earth-1771606503944",2},
            {"gacrux-earth-1771606652777",2},{"gacrux-zaniah-1771606767919",3},
            {"earth-zaniah-1771606905845",4},{"zaniah-saturn-1771606996143",6},
            {"haedi-gacrux-1771607124466",4},{"haedi-zosma-1771607249673",4},
            {"haedi-kraz-1771607307548",3},{"zosma-kraz-1771607372479",2},
            {"zosma-mercury-1771607430304",3},{"zosma-deneb-1771607504743",3},
            {"haedi-saturn-1771607583287",2},{"furud-saturn-1771607629307",2},
            {"furud-alya-1771607664237",2},{"saturn-alya-1771607706171",3},
            {"nihal-alya-1771607768647",4},{"nihal-auva-1771607872325",3},
            {"miram-auva-1771607951351",2},{"miram-merope-1771608002630",2},
            {"kraz-furud-1771608047046",3},{"kraz-keid-1771608147892",2},
            {"furud-keid-1771608269306",3},{"maia-nihal-1771608349317",4},
            {"maia-furud-1771608423473",4},{"maia-auva-1771608483958",2},
            {"maia-miram-1771608521360",4},{"maia-keid-1771608631626",4},
            {"deneb-keid-1771608809741",4},{"deneb-castor-1771609133067",6},
            {"keid-castor-1771609230250",4},{"merope-castor-1771609297299",4},
            {"merope-neptune-1771609407946",4},{"polaris-neptune-1771609536937",2},
            {"polaris-castor-1771609591190",3},{"venus-castor-1771609658549",4},
            {"zibal-castor-1771609747442",2},{"zibal-venus-1771609844541",3},
            {"zibal-polaris-1771609938740",3},{"zibal-arcturus-1771609987087",4},
            {"procyon-arcturus-1771610078513",3},{"aldebar-arcturus-1771610128060",4},
            {"aldebar-neptune-1771610167493",4},{"aldebar-zibal-1771610242994",4},
            {"aldebar-jupiter-1771610307084",8},
        };

        private static int GetRouteSegments(string routeId) =>
            RouteSegs.TryGetValue(routeId, out var n) ? n : 0;

        // ── Evaluarea destinațiilor la finalul jocului ────────────────────────
        //
        // Pentru fiecare jucător construim un graf neorientat cu:
        //   – noduri: orașele (folosim numele orașului, lowercase)
        //   – muchii: rutele revendicate de jucător (din ClaimedRoutes)
        // Pentru fiecare carte de destinație (From → To), verificăm dacă ambele
        // capete sunt în aceeași componentă conexă. Folosim Union–Find cu
        // path compression, în O(α(n)) per operație – în practică, instant.
        //
        // Capetele unei rute le derivăm din formatul ID-ului rutei:
        //   "<orașA>-<orașB>-<timestamp>"  →  (orașA, orașB)

        private static (string a, string b) ParseRouteEndpoints(string routeId)
        {
            if (string.IsNullOrEmpty(routeId)) return ("", "");
            var parts = routeId.Split('-');
            if (parts.Length < 2) return ("", "");
            return (parts[0].Trim().ToLowerInvariant(), parts[1].Trim().ToLowerInvariant());
        }

        private sealed class DSU
        {
            private readonly Dictionary<string, string> _parent = new();
            private readonly Dictionary<string, int> _rank = new();

            public void EnsureNode(string x)
            {
                if (!_parent.ContainsKey(x))
                {
                    _parent[x] = x;
                    _rank[x] = 0;
                }
            }

            public string Find(string x)
            {
                EnsureNode(x);
                // path compression iterativ (evită overflow pe lanțuri lungi)
                var root = x;
                while (_parent[root] != root) root = _parent[root];
                var cur = x;
                while (_parent[cur] != root)
                {
                    var next = _parent[cur];
                    _parent[cur] = root;
                    cur = next;
                }
                return root;
            }

            public void Union(string a, string b)
            {
                var ra = Find(a);
                var rb = Find(b);
                if (ra == rb) return;

                // Union by rank: arborele cu înălțime mai mică se atașează la cel cu
                // înălțime mai mare. Doar la ranks egale înălțimea totală crește cu 1.
                // Împreună cu path compression din Find, dă complexitatea amortizată
                // O(α(n)) unde α e funcția inversă Ackermann (practic constantă).
                if (_rank[ra] < _rank[rb])
                {
                    _parent[ra] = rb;
                }
                else if (_rank[ra] > _rank[rb])
                {
                    _parent[rb] = ra;
                }
                else
                {
                    _parent[rb] = ra;
                    _rank[ra]++;
                }
            }

            public bool Connected(string a, string b) =>
                _parent.ContainsKey(a) && _parent.ContainsKey(b) && Find(a) == Find(b);
        }

        public List<PlayerScoreBreakdown> EvaluateAllPlayers(GameState game)
        {
            var result = new List<PlayerScoreBreakdown>();

            foreach (var player in game.Players)
            {
                var dsu = new DSU();
                // adunăm toate orașele atinse de jucător, pe componente conexe.
                var nodes = new HashSet<string>();

                foreach (var kv in game.ClaimedRoutes)
                {
                    if (!string.Equals(kv.Value.PlayerId, player.ConnectionId, StringComparison.Ordinal))
                        continue;
                    var (a, b) = ParseRouteEndpoints(kv.Key);
                    if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) continue;
                    dsu.Union(a, b);
                    nodes.Add(a);
                    nodes.Add(b);
                }

                // pre-calculăm componenta fiecărui nod (root → listă noduri)
                var components = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var n in nodes)
                {
                    var root = dsu.Find(n);
                    if (!components.TryGetValue(root, out var list))
                        components[root] = list = new List<string>();
                    list.Add(n);
                }

                List<string> CompFor(string node)
                {
                    if (string.IsNullOrEmpty(node) || !nodes.Contains(node))
                        return new List<string>();
                    var root = dsu.Find(node);
                    return components.TryGetValue(root, out var list)
                        ? list.OrderBy(x => x, StringComparer.Ordinal).ToList()
                        : new List<string>();
                }

                var breakdown = new PlayerScoreBreakdown
                {
                    Player = player,
                    BasePoints = player.Score
                };

                int routePts = 0;
                foreach (var dc in player.DestinationCards)
                {
                    var from = (dc.From ?? "").Trim().ToLowerInvariant();
                    var to = (dc.To ?? "").Trim().ToLowerInvariant();
                    var connected = !string.IsNullOrEmpty(from)
                                    && !string.IsNullOrEmpty(to)
                                    && dsu.Connected(from, to);

                    breakdown.Destinations.Add(new DestinationEvaluation
                    {
                        Card = dc,
                        Completed = connected,
                        FromComponent = CompFor(from),
                        ToComponent   = CompFor(to)
                    });
                    routePts += connected ? dc.Points : -dc.Points;
                }
                breakdown.RoutePoints = routePts;
                result.Add(breakdown);
            }

            return result;
        }
    }
}
