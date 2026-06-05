using System.Globalization;
using System.Text;

namespace Licență_sper.AiBenchmark.Reporting
{
    /// <summary>
    /// Scrie rezultatele într-un CSV cu o linie pe (partidă × jucător) —
    /// formatul cel mai ușor de încărcat în Excel/Python pentru analiză.
    /// Folosește CultureInvariant pentru separator zecimal `.` (compatibil cu pandas).
    /// </summary>
    public class CsvWriter
    {
        private readonly string _path;
        private readonly StreamWriter _writer;

        public CsvWriter(string path)
        {
            _path = path;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            _writer = new StreamWriter(path, append: false, Encoding.UTF8);
            WriteHeader();
        }

        private void WriteHeader()
        {
            _writer.WriteLine(string.Join(",",
                "match_id",
                "config",
                "seed",
                "player_count",
                "seat",
                "strategy",
                "rank",
                "won",
                "final_score",
                "base_points",
                "route_points",
                "destinations_total",
                "destinations_completed",
                "completion_rate",
                "routes_claimed",
                "pieces_used",
                "turns_played",
                "draw_card_actions",
                "claim_actions",
                "draw_destinations_actions",
                "total_match_turns",
                "duration_ms",
                "last_round_trigger_seat",
                "aborted"));
        }

        public void AppendMatch(MatchResult match)
        {
            foreach (var p in match.Players)
            {
                _writer.WriteLine(string.Join(",",
                    match.MatchId,
                    EscapeCsv(match.Configuration),
                    match.Seed.ToString(CultureInfo.InvariantCulture),
                    match.PlayerCount.ToString(CultureInfo.InvariantCulture),
                    p.Seat.ToString(CultureInfo.InvariantCulture),
                    EscapeCsv(p.Strategy),
                    p.Rank.ToString(CultureInfo.InvariantCulture),
                    p.Won ? "1" : "0",
                    p.FinalScore.ToString(CultureInfo.InvariantCulture),
                    p.BasePoints.ToString(CultureInfo.InvariantCulture),
                    p.RoutePoints.ToString(CultureInfo.InvariantCulture),
                    p.DestinationsTotal.ToString(CultureInfo.InvariantCulture),
                    p.DestinationsCompleted.ToString(CultureInfo.InvariantCulture),
                    p.CompletionRate.ToString("F4", CultureInfo.InvariantCulture),
                    p.RoutesClaimed.ToString(CultureInfo.InvariantCulture),
                    p.PiecesUsed.ToString(CultureInfo.InvariantCulture),
                    p.TurnsPlayed.ToString(CultureInfo.InvariantCulture),
                    p.DrawCardActions.ToString(CultureInfo.InvariantCulture),
                    p.ClaimActions.ToString(CultureInfo.InvariantCulture),
                    p.DrawDestinationsActions.ToString(CultureInfo.InvariantCulture),
                    match.TotalTurns.ToString(CultureInfo.InvariantCulture),
                    match.DurationMs.ToString(CultureInfo.InvariantCulture),
                    match.LastRoundTriggerSeat.ToString(CultureInfo.InvariantCulture),
                    match.Aborted ? "1" : "0"));
            }
            _writer.Flush();
        }

        private static string EscapeCsv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Contains(',') || s.Contains('"') || s.Contains('\n'))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public void Close() => _writer.Dispose();
        public string Path => _path;
    }
}
