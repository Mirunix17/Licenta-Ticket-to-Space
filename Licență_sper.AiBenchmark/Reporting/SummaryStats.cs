using System.Globalization;

namespace Licență_sper.AiBenchmark.Reporting
{
    /// <summary>
    /// Calculează statistici sumare pentru un set de partide și le afișează
    /// formatat în consolă (tabel ASCII) — pentru a putea verifica rapid
    /// dacă datele „arată sensibile" înainte de a analiza CSV-ul.
    /// </summary>
    public static class SummaryStats
    {
        public class StrategyStats
        {
            public string Strategy { get; set; } = "";
            public int GamesPlayed { get; set; }
            public int Wins { get; set; }
            public double WinRate => GamesPlayed > 0 ? (double)Wins / GamesPlayed : 0;
            public double MeanScore { get; set; }
            public double MedianScore { get; set; }
            public double StdDevScore { get; set; }
            public double MinScore { get; set; }
            public double MaxScore { get; set; }
            public double MeanRank { get; set; }
            public double DestCompletionRate { get; set; }
            public double MeanBasePoints { get; set; }
            public double MeanRoutePoints { get; set; }
        }

        public static List<StrategyStats> Aggregate(IEnumerable<MatchResult> matches)
        {
            var byStrategy = new Dictionary<string, List<PlayerResult>>();
            foreach (var m in matches)
            {
                if (m.Aborted) continue;
                foreach (var p in m.Players)
                {
                    if (!byStrategy.TryGetValue(p.Strategy, out var list))
                        byStrategy[p.Strategy] = list = new List<PlayerResult>();
                    list.Add(p);
                }
            }

            var result = new List<StrategyStats>();
            foreach (var kv in byStrategy.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var rows = kv.Value;
                if (rows.Count == 0) continue;
                var scores = rows.Select(r => (double)r.FinalScore).OrderBy(x => x).ToArray();
                var mean = scores.Average();
                var sq = scores.Sum(x => (x - mean) * (x - mean));
                var std = scores.Length > 1 ? Math.Sqrt(sq / (scores.Length - 1)) : 0;
                var median = scores[scores.Length / 2];

                result.Add(new StrategyStats
                {
                    Strategy = kv.Key,
                    GamesPlayed = rows.Count,
                    Wins = rows.Count(r => r.Won),
                    MeanScore = mean,
                    MedianScore = median,
                    StdDevScore = std,
                    MinScore = scores.First(),
                    MaxScore = scores.Last(),
                    MeanRank = rows.Average(r => r.Rank),
                    DestCompletionRate = rows.Average(r => r.CompletionRate),
                    MeanBasePoints = rows.Average(r => r.BasePoints),
                    MeanRoutePoints = rows.Average(r => r.RoutePoints),
                });
            }
            return result;
        }

        public static void Print(string title, List<StrategyStats> stats)
        {
            Console.WriteLine();
            Console.WriteLine($"== {title} ==");
            Console.WriteLine(
                "{0,-30} {1,6} {2,6} {3,7} {4,7} {5,7} {6,7} {7,6} {8,7} {9,7} {10,7}",
                "Strategy", "Games", "Wins", "Win%", "Mean", "Med", "Std", "Min", "Max", "AvgRank", "Dest%");
            Console.WriteLine(new string('-', 110));
            foreach (var s in stats)
            {
                Console.WriteLine(
                    "{0,-30} {1,6} {2,6} {3,6}% {4,7} {5,7} {6,7} {7,6} {8,7} {9,7} {10,6}%",
                    Truncate(s.Strategy, 30),
                    s.GamesPlayed,
                    s.Wins,
                    (s.WinRate * 100).ToString("F1", CultureInfo.InvariantCulture),
                    s.MeanScore.ToString("F1", CultureInfo.InvariantCulture),
                    s.MedianScore.ToString("F0", CultureInfo.InvariantCulture),
                    s.StdDevScore.ToString("F1", CultureInfo.InvariantCulture),
                    s.MinScore.ToString("F0", CultureInfo.InvariantCulture),
                    s.MaxScore.ToString("F0", CultureInfo.InvariantCulture),
                    s.MeanRank.ToString("F2", CultureInfo.InvariantCulture),
                    (s.DestCompletionRate * 100).ToString("F1", CultureInfo.InvariantCulture));
            }
        }

        public static void PrintSeatBias(string title, List<MatchResult> matches)
        {
            Console.WriteLine();
            Console.WriteLine($"== {title} — Distribu\u021bia c\u00e2\u0219tigurilor pe scaun ==");
            var bySeat = new Dictionary<int, (int games, int wins)>();
            foreach (var m in matches.Where(x => !x.Aborted))
            {
                foreach (var p in m.Players)
                {
                    if (!bySeat.TryGetValue(p.Seat, out var v)) v = (0, 0);
                    v.games++;
                    if (p.Won) v.wins++;
                    bySeat[p.Seat] = v;
                }
            }
            Console.WriteLine("{0,-6} {1,8} {2,8} {3,8}", "Seat", "Games", "Wins", "Win%");
            Console.WriteLine(new string('-', 40));
            foreach (var kv in bySeat.OrderBy(k => k.Key))
            {
                var (games, wins) = kv.Value;
                double rate = games > 0 ? (double)wins / games * 100 : 0;
                Console.WriteLine("{0,-6} {1,8} {2,8} {3,7}%",
                    kv.Key, games, wins, rate.ToString("F1", CultureInfo.InvariantCulture));
            }
        }

        private static string Truncate(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";
    }
}
