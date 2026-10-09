namespace Licență_sper.Models
{
    // ── Lobby ──────────────────────────────────────────────────────────────────

    public class Lobby
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
        /// <summary>Null = lobby public (join random). Cod unic pentru „play with friends”.</summary>
        public string? JoinCode { get; set; }
        public string VipConnectionId { get; set; } = "";
        public List<LobbyPlayer> Players { get; set; } = new();
        public int TimeLeftSeconds { get; set; } = 180;
        public bool GameStarted { get; set; }
        /// <summary>Timerul de lobby a fost pornit o singură dată pentru acest lobby.</summary>
        public bool LobbyTimerStarted { get; set; }
    }

    public class LobbyPlayer
    {
        public string ConnectionId { get; set; } = "";
        public string UserId { get; set; } = "";
        public string Username { get; set; } = "";
        public string Color { get; set; } = "#3fe0ff";
        public bool IsReady { get; set; } = false;
    }

    // ── Game State ─────────────────────────────────────────────────────────────

    public class GameState
    {
        public string LobbyId { get; set; } = "";
        public List<GamePlayer> Players { get; set; } = new();
        public List<string> DrawDeck { get; set; } = new();
        /// <summary>Carte folosite la rute, reameșecate când pachetul se golește (TtR).</summary>
        public List<string> CardDiscard { get; set; } = new();
        /// <summary>5 sloturi; null = fără carte (se completează din pachet / reameșecare).</summary>
        public string?[] FaceUpCards { get; set; } = new string[5];
        public List<DestinationCard> RouteDeck { get; set; } = new();
        public List<DestinationCard> RouteDiscard { get; set; } = new();
        public Dictionary<string, ClaimInfo> ClaimedRoutes { get; set; } = new();
        public int CurrentPlayerIndex { get; set; } = 0;
        public bool LastRound { get; set; } = false;
        /// <summary>Ultimele ture de notificat (un „YourTurn” per jucător non-ghost); 0 = gata, următorul Advance încheie jocul.</summary>
        public int FinalLastRoundTurnsRemaining { get; set; } = 0;
        public string LastRoundTriggerPlayerId { get; set; } = "";

        public Dictionary<string, List<DestinationCard>> PendingInitialRoutes { get; set; } = new();
        /// <summary>Ruta lungă primită automat la început (pe jucător).</summary>
        public Dictionary<string, DestinationCard> ForcedInitialLongRoute { get; set; } = new();
        public HashSet<string> PlayersConfirmedRoutes { get; set; } = new();
        public Dictionary<string, List<DestinationCard>> PendingTurnRoutes { get; set; } = new();

        /// <summary>True după ce am pornit faza de ture (BeginTurnPhase) — pentru idempotență.</summary>
        public bool TurnPhaseStarted { get; set; } = false;

        // ── Turn / pause state (multiplayer) ────────────────────────────────
        public bool IsPaused { get; set; } = false;
        public string PausedPlayerConnectionId { get; set; } = "";
        public string PausedPlayerName { get; set; } = "";
        public DateTime? PauseEndsAtUtc { get; set; }

        /// <summary>Nonce incrementat la fiecare tură notificată; folosit pentru a invalida timeouts vechi.</summary>
        public int TurnNonce { get; set; } = 0;
        public DateTime TurnStartUtc { get; set; } = DateTime.UtcNow;
        public int TurnSecondsLeft { get; set; } = 120;

        /// <summary>
        /// Guard atomic împotriva concurrent-AdvanceTurn (timer client TimeoutAction +
        /// RunTurnTimeout server + acțiune player care încheie turul = până la 3 apeluri
        /// simultane). Fără ăsta, fiecare cheamă <see cref="AdvanceTurn"/> și sare cu 1
        /// poziție în <see cref="CurrentPlayerIndex"/> => în 3-player se ajunge înapoi
        /// la același jucător, iar el „face acțiuni infinite".
        /// </summary>
        public bool IsAdvancingTurn { get; set; } = false;

        public GamePlayer? CurrentPlayer =>
            Players.Count > 0 ? Players[CurrentPlayerIndex % Players.Count] : null;

        public bool AllPlayersConfirmedRoutes() =>
            PlayersConfirmedRoutes.Count >= Players.Count;

        public void AdvanceTurn()
        {
            CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
        }

        public List<DestinationCard> GetInitialRoutesForPlayer(string connectionId) =>
            PendingInitialRoutes.TryGetValue(connectionId, out var r) ? r : new();
    }

    public class GamePlayer
    {
        public string ConnectionId { get; set; } = "";
        public string UserId { get; set; } = "";
        public string Username { get; set; } = "";
        public string Color { get; set; } = "#3fe0ff";
        public int Score { get; set; } = 0;
        public int Pieces { get; set; } = 48;
        public List<string> Hand { get; set; } = new();
        public List<DestinationCard> DestinationCards { get; set; } = new();
        public int CardDrawsThisTurn { get; set; } = 0;
        /// <summary>O singură acțiune pe tură (draw/claim/draw routes). Pentru face-up draw, permite 2 trageri în cadrul aceleiași acțiuni.</summary>
        public bool HasTakenTurnAction { get; set; } = false;

        /// <summary>Dacă devine ghost, rămâne în joc dar turele lui sunt sărite.</summary>
        public bool IsGhost { get; set; } = false;
        public bool IsDisconnected { get; set; } = false;
        public DateTime? DisconnectedAtUtc { get; set; }
        public DateTime? DisconnectDeadlineUtc { get; set; }

        /// <summary>
        /// True pentru jucătorii AI (singleplayer). ConnectionId-ul lor este sintetic
        /// (ex: "ai-1", "ai-2") și NU corespunde unui SignalR connection real, deci
        /// hub-ul nu le trimite YourTurn / TurnChanged / RouteSelectionPhase. Acțiunile
        /// lor sunt orchestrate server-side (AiPlayerService).
        /// </summary>
        public bool IsAi { get; set; } = false;
    }

    public class ClaimInfo
    {
        public string PlayerId { get; set; } = "";
        public string Color { get; set; } = "";
    }

    // ── Cards ──────────────────────────────────────────────────────────────────

    public class DestinationCard
    {
        public string Id { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public int Points { get; set; }
        public string Type { get; set; } = "small";
        public string Image { get; set; } = "";
    }

    // ── Turn phase & rejection codes ───────────────────────────────────────────

    /// <summary>
    /// Faza curentă a turei pentru jucătorul curent. Folosit de client pentru a (de)activa
    /// vizual acțiunile disponibile.
    /// </summary>
    public enum TurnPhase
    {
        NotMyTurn,
        Free,
        MustCompleteFaceUpDraw,
        MustConfirmRoutes
    }

    /// <summary>
    /// Motivul respingerii unei acțiuni; mapat în GameHub la mesaj user-friendly în engleză.
    /// </summary>
    public enum TurnActionRejection
    {
        None,
        NotYourTurn,
        GamePaused,
        PendingRouteSelection,
        AlreadyTookAction,
        MustFinishFaceUpDraw,
        MaxFaceUpDrawsReached,
        SecondFaceUpCannotBeJoker,
        InvalidFaceUpSlot,
        EmptyFaceUpSlot,
        RouteAlreadyClaimed,
        NotEnoughColorCards,
        NotEnoughJokers,
        InvalidCardCount,
        InvalidSegmentCount,
        NotEnoughPieces,
        UnknownRoute,
        NoDestinationsLeft
    }

    // ── Action Results ─────────────────────────────────────────────────────────

    public class DrawResult
    {
        public GameState Game { get; set; } = null!;
        public List<string> DrawnCards { get; set; } = new();
        public bool TurnEnded { get; set; } = false;
    }

    public class ClaimResult
    {
        public GameState Game { get; set; } = null!;
        public bool BeganLastRound { get; set; }
        public string? LastRoundTriggerUsername { get; set; }
        /// <summary>Cărțile folosite (color × useColor + joker × useJoker), pentru animații pe client.</summary>
        public List<string> UsedCards { get; set; } = new();
    }

    public class RouteDrawResult
    {
        public GameState Game { get; set; } = null!;
        public List<DestinationCard> Routes { get; set; } = new();
    }

    // ── End-of-game scoring breakdown ─────────────────────────────────────────

    /// <summary>Rezultatul evaluării unei carte de destinație pentru un jucător.</summary>
    public class DestinationEvaluation
    {
        public DestinationCard Card { get; set; } = null!;
        /// <summary>True dacă jucătorul are un drum continuu între capete (graf conex).</summary>
        public bool Completed { get; set; }
        /// <summary>Componenta conexă (orașele atinse de rutele jucătorului) ce conține nodul From.</summary>
        public List<string> FromComponent { get; set; } = new();
        /// <summary>Componenta conexă ce conține nodul To.</summary>
        public List<string> ToComponent { get; set; } = new();
    }

    /// <summary>Defalcarea scorului final per jucător: scor acumulat + scor net din rute.</summary>
    public class PlayerScoreBreakdown
    {
        public GamePlayer Player { get; set; } = null!;
        /// <summary>Punctele acumulate în timpul jocului (din rute revendicate).</summary>
        public int BasePoints { get; set; }
        /// <summary>Suma punctelor de destinație: +Points pentru complete, -Points pentru ratate.</summary>
        public int RoutePoints { get; set; }
        public int FinalPoints => BasePoints + RoutePoints;
        public List<DestinationEvaluation> Destinations { get; set; } = new();
    }
}
