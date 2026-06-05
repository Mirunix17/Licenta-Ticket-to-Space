using Licență_sper.AiBenchmark;
using Licență_sper.AiBenchmark.Infrastructure;
using Licență_sper.AiBenchmark.Strategies;
using Licență_sper.Services;
using Xunit;

namespace Licență_sper.Tests
{
    /// <summary>
    /// Smoke tests pentru benchmark — rulează puține partide la fiecare test,
    /// pentru a prinde rapid regresii grave în AI fără să dureze prea mult.
    /// Sunt destinate ca să verifice „nicio configurație nu crăpă", NU pentru
    /// a măsura performanța AI (asta o face benchmark-ul propriu-zis).
    /// </summary>
    public class BenchmarkRegressionTests
    {
        private static (HeadlessGameRunner runner, AiPlayerService ai, RouteCatalog routes) BuildHarness()
        {
            var env = FakeWebHostEnvironment.FindForMainProject();
            var aiService = new AiPlayerService(env);
            var gameService = new GameService();
            var routes = new RouteCatalog(env.WebRootPath);
            var runner = new HeadlessGameRunner(gameService);
            return (runner, aiService, routes);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void HeuristicSelfPlay_ProducesValidResults_ForAllPlayerCounts(int playerCount)
        {
            var (runner, ai, _) = BuildHarness();
            var strategies = Enumerable.Range(0, playerCount)
                .Select(_ => (IAiStrategy)new HeuristicAiStrategy(ai))
                .ToList();

            var result = runner.RunMatch(strategies, gameSeed: 42 + playerCount);

            Assert.False(result.Aborted, $"Partida cu {playerCount} jucători a fost ABANDONATĂ (probabil loop infinit).");
            Assert.Equal(playerCount, result.Players.Count);
            Assert.Equal(playerCount, result.PlayerCount);
            Assert.True(result.TotalTurns > 5, "Partida s-a încheiat prea repede.");
            Assert.True(result.TotalTurns < 400, "Partida s-a întins prea mult.");

            // Exact 1 câștigător.
            Assert.Equal(1, result.Players.Count(p => p.Won));
            // Rangurile sunt 1..N fără gap-uri.
            var ranks = result.Players.Select(p => p.Rank).OrderBy(r => r).ToList();
            Assert.Equal(Enumerable.Range(1, playerCount).ToList(), ranks);

            foreach (var p in result.Players)
            {
                Assert.True(p.PiecesUsed >= 0 && p.PiecesUsed <= 48, "Piese folosite în afara intervalului [0,48].");
                Assert.True(p.DestinationsTotal >= 1, "Fiecare jucător are minim 1 destinație (ruta lungă).");
                Assert.InRange(p.CompletionRate, 0, 1);
            }
        }

        [Fact]
        public void Random_DoesNotCrash_Or_LoopForever()
        {
            var (runner, _, routes) = BuildHarness();
            var rng = new Random(123);
            var strategies = new List<IAiStrategy>
            {
                new RandomAiStrategy(rng, routes),
                new RandomAiStrategy(rng, routes),
                new RandomAiStrategy(rng, routes),
                new RandomAiStrategy(rng, routes),
            };
            var result = runner.RunMatch(strategies, gameSeed: 7);
            Assert.False(result.Aborted, "Random a creat loop infinit.");
            Assert.Equal(4, result.Players.Count);
        }

        [Fact]
        public void Greedy_BeatsRandom_InMajorityOfHeadToHeads()
        {
            var (runner, _, routes) = BuildHarness();
            var greedy = new GreedyAiStrategy(routes);
            int greedyWins = 0, totalGames = 20;

            for (int i = 0; i < totalGames; i++)
            {
                // Alternăm scaunul pentru a anula bias-ul pozițional.
                IAiStrategy s1 = i % 2 == 0 ? (IAiStrategy)greedy : new RandomAiStrategy(new Random(i), routes);
                IAiStrategy s2 = i % 2 == 0 ? new RandomAiStrategy(new Random(i), routes) : (IAiStrategy)greedy;

                var result = runner.RunMatch(new List<IAiStrategy> { s1, s2 }, gameSeed: i);
                if (result.Aborted) continue;
                var greedyResult = result.Players.First(p => p.Strategy == "Greedy");
                if (greedyResult.Won) greedyWins++;
            }

            // Greedy ar trebui să bată Random clar — peste 70%.
            Assert.True(greedyWins >= 14, $"Greedy a câștigat doar {greedyWins}/{totalGames} vs Random — sub pragul de 70%.");
        }

        [Fact]
        public void Heuristic_BeatsRandom_OverwhelminglyIn1H_vs_3R()
        {
            var (runner, ai, routes) = BuildHarness();
            var heuristic = new HeuristicAiStrategy(ai);
            int heurWins = 0, totalGames = 10;

            for (int i = 0; i < totalGames; i++)
            {
                var strategies = new List<IAiStrategy>
                {
                    heuristic,
                    new RandomAiStrategy(new Random(i * 2 + 1), routes),
                    new RandomAiStrategy(new Random(i * 2 + 2), routes),
                    new RandomAiStrategy(new Random(i * 2 + 3), routes),
                };
                var result = runner.RunMatch(strategies, gameSeed: i);
                if (result.Aborted) continue;
                var hr = result.Players.First(p => p.Strategy == "Heuristic");
                if (hr.Won) heurWins++;
            }

            // Heuristic ar trebui să bate Random aproape mereu (>= 80%).
            Assert.True(heurWins >= 8, $"Heuristic a câștigat doar {heurWins}/{totalGames} vs 3×Random — sub pragul de 80%.");
        }

        [Fact]
        public void TunableHeuristic_DefaultPreset_DoesNotCrash()
        {
            var (runner, _, routes) = BuildHarness();
            var strategies = new List<IAiStrategy>
            {
                new TunableHeuristicAiStrategy(routes, "Default", TunableHeuristicAiStrategy.Preset.Default),
                new TunableHeuristicAiStrategy(routes, "Default", TunableHeuristicAiStrategy.Preset.Default),
            };
            var result = runner.RunMatch(strategies, gameSeed: 99);
            Assert.False(result.Aborted);
            Assert.Equal(2, result.Players.Count);
        }

        [Fact]
        public void Ablation_NoDestPlanning_ScoresBelow_FullHeuristic()
        {
            // Verifică ipoteza ablației: AI fără planificare de destinații
            // ar trebui să aibă scor mediu mai mic decât AI full.
            var (runner, ai, routes) = BuildHarness();
            int games = 8;
            var fullScores = new List<int>();
            var ablatedScores = new List<int>();

            for (int i = 0; i < games; i++)
            {
                var s = new List<IAiStrategy>
                {
                    new HeuristicAiStrategy(ai, "Full"),
                    new TunableHeuristicAiStrategy(routes, "NoDestPlan",
                        TunableHeuristicAiStrategy.Preset.NoDestinationPlanning),
                };
                var result = runner.RunMatch(s, gameSeed: i);
                if (result.Aborted) continue;
                fullScores.Add(result.Players.First(p => p.Strategy == "Full").FinalScore);
                ablatedScores.Add(result.Players.First(p => p.Strategy == "NoDestPlan").FinalScore);
            }

            double meanFull = fullScores.Average();
            double meanAblated = ablatedScores.Average();

            Assert.True(meanFull > meanAblated,
                $"Full ({meanFull:F1}) NU bate NoDestPlan ({meanAblated:F1}) — ablația nu degradează!");
        }
    }
}
