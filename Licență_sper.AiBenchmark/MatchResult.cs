namespace Licență_sper.AiBenchmark
{
    /// <summary>Rezultatul unei singure partide simulate.</summary>
    public class MatchResult
    {
        public string MatchId { get; set; } = "";
        public int Seed { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public int DurationMs { get; set; }
        /// <summary>True dacă am întrerupt partida (probabil bug — loop infinit).</summary>
        public bool Aborted { get; set; }
        public int TotalTurns { get; set; }
        public int PlayerCount { get; set; }
        /// <summary>Compoziție în formă „Heuristic+Random+Random+Random" pentru CSV.</summary>
        public string Configuration { get; set; } = "";
        /// <summary>Scaunul jucătorului care a declanșat LastRound (1-based) sau -1.</summary>
        public int LastRoundTriggerSeat { get; set; } = -1;

        public List<PlayerResult> Players { get; set; } = new();
    }

    /// <summary>Metrici per jucător per partidă.</summary>
    public class PlayerResult
    {
        public int Seat { get; set; }
        public string Strategy { get; set; } = "";
        public string Username { get; set; } = "";

        public int BasePoints { get; set; }
        public int RoutePoints { get; set; }
        public int FinalScore { get; set; }

        public int DestinationsTotal { get; set; }
        public int DestinationsCompleted { get; set; }
        public double CompletionRate =>
            DestinationsTotal > 0 ? (double)DestinationsCompleted / DestinationsTotal : 0;

        public int RoutesClaimed { get; set; }
        public int PiecesUsed { get; set; }
        public int TurnsPlayed { get; set; }

        public int DrawCardActions { get; set; }
        public int ClaimActions { get; set; }
        public int DrawDestinationsActions { get; set; }

        public int Rank { get; set; }
        public bool Won { get; set; }
    }
}
