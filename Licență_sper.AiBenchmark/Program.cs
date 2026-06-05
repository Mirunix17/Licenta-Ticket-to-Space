using Licență_sper.AiBenchmark;
using Licență_sper.AiBenchmark.Infrastructure;
using Licență_sper.AiBenchmark.Reporting;
using Licență_sper.AiBenchmark.Strategies;
using Licență_sper.Services;

// ── 1) Inițializare comună ────────────────────────────────────────────────────

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("=== Licență_sper.AiBenchmark ===");
Console.WriteLine($"Început: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

FakeWebHostEnvironment env;
try
{
    env = FakeWebHostEnvironment.FindForMainProject();
    Console.WriteLine($"WebRoot detectat: {env.WebRootPath}");
}
catch (DirectoryNotFoundException ex)
{
    Console.Error.WriteLine($"EROARE: {ex.Message}");
    return 1;
}

var aiService = new AiPlayerService(env);
var gameService = new GameService();
RouteCatalog routes;
try
{
    routes = new RouteCatalog(env.WebRootPath);
    Console.WriteLine($"Graf rute: {routes.Edges.Count} muchii, {routes.Adjacency.Count} orașe");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"EROARE la încărcarea grafului: {ex.Message}");
    return 1;
}

var runner = new HeadlessGameRunner(gameService);

// ── 2) Parsare CLI ────────────────────────────────────────────────────────────

string mode = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "quick";
string outputDir = args.FirstOrDefault(a => a.StartsWith("--out="))?.Substring(6)
                   ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Output");
outputDir = Path.GetFullPath(outputDir);
Directory.CreateDirectory(outputDir);

int matchesPerConfig = mode switch
{
    "smoke" => 5,
    "quick" => 50,
    "medium" => 250,
    "full" => 1000,
    _ => int.TryParse(mode, out var n) ? n : 50
};

string scenarioFilter = args.FirstOrDefault(a => a.StartsWith("--scenario="))?.Substring(11) ?? "";

Console.WriteLine($"Mod: {mode} → {matchesPerConfig} partide/configurație");
if (!string.IsNullOrEmpty(scenarioFilter))
    Console.WriteLine($"Filtru scenariu: {scenarioFilter}");
Console.WriteLine($"Output: {outputDir}");
Console.WriteLine();

// ── 3) Strategii (factori instanțiate per matchup pentru determinism) ─────────

var seedRng = new Random(42);

IAiStrategy Heuristic(int seat) => new HeuristicAiStrategy(aiService, "Heuristic");
IAiStrategy Random(int seat) => new RandomAiStrategy(new Random(seedRng.Next()), routes, "Random");
IAiStrategy Greedy(int seat) => new GreedyAiStrategy(routes, "Greedy");

// Ablații (DELUXE) — vom adăuga implementări concrete mai jos
IAiStrategy NoDestPlanning(int seat) => new TunableHeuristicAiStrategy(routes, "Heuristic_NoDestPlan", TunableHeuristicAiStrategy.Preset.NoDestinationPlanning);
IAiStrategy NoEndgame(int seat) => new TunableHeuristicAiStrategy(routes, "Heuristic_NoEndgame", TunableHeuristicAiStrategy.Preset.NoEndgameBonus);
IAiStrategy NoJokerCost(int seat) => new TunableHeuristicAiStrategy(routes, "Heuristic_NoJokerCost", TunableHeuristicAiStrategy.Preset.NoJokerCost);

// Variante „îmbunătățite" candidate
IAiStrategy Tuned(int seat) => new TunableHeuristicAiStrategy(routes, "Heuristic_Tuned", TunableHeuristicAiStrategy.Preset.Tuned);
IAiStrategy Aggressive(int seat) => new TunableHeuristicAiStrategy(routes, "Heuristic_Aggressive", TunableHeuristicAiStrategy.Preset.AggressiveDestinations);
IAiStrategy Defensive(int seat) => new DefensiveHeuristicAiStrategy(aiService, routes, "Heuristic_Defensive");

// ── 4) Configurații ───────────────────────────────────────────────────────────

var configs = new List<BenchmarkConfig>();

void Add(string name, string desc, params Func<int, IAiStrategy>[] factories)
{
    configs.Add(new BenchmarkConfig
    {
        Name = name,
        Description = desc,
        StrategyFactories = factories.ToList(),
        MatchCount = matchesPerConfig
    });
}

// RECOMANDAT: 6 configurații standard
Add("self-2H", "Self-play 2 jucători", Heuristic, Heuristic);
Add("self-3H", "Self-play 3 jucători", Heuristic, Heuristic, Heuristic);
Add("self-4H", "Self-play 4 jucători", Heuristic, Heuristic, Heuristic, Heuristic);
Add("self-5H", "Self-play 5 jucători", Heuristic, Heuristic, Heuristic, Heuristic, Heuristic);

Add("1H-vs-1R", "Heuristic head-to-head Random", Heuristic, Random);
Add("1H-vs-1G", "Heuristic head-to-head Greedy", Heuristic, Greedy);

Add("1H-vs-3R", "1 Heuristic vs 3 Random (4 player)", Heuristic, Random, Random, Random);
Add("1H-vs-3G", "1 Heuristic vs 3 Greedy (4 player)", Heuristic, Greedy, Greedy, Greedy);
Add("2H-vs-2G", "2 Heuristic + 2 Greedy (4 player)", Heuristic, Heuristic, Greedy, Greedy);

Add("control-4R", "Control: 4 Random (baseline absolut)", Random, Random, Random, Random);
Add("control-4G", "Control: 4 Greedy (baseline rezonabil)", Greedy, Greedy, Greedy, Greedy);

// DELUXE: ablații
Add("ablation-NoDestPlan", "Heuristic vs Heuristic[fără planificare destinații]",
    Heuristic, NoDestPlanning, Heuristic, NoDestPlanning);
Add("ablation-NoEndgame", "Heuristic vs Heuristic[fără bonus endgame]",
    Heuristic, NoEndgame, Heuristic, NoEndgame);
Add("ablation-NoJokerCost", "Heuristic vs Heuristic[fără cost joker]",
    Heuristic, NoJokerCost, Heuristic, NoJokerCost);

// DELUXE: variante candidate
Add("improved-Tuned", "Heuristic vs Heuristic[ponderi reglate]",
    Heuristic, Tuned, Heuristic, Tuned);
Add("improved-Aggressive", "Heuristic vs Heuristic[trage destinații mai agresiv]",
    Heuristic, Aggressive, Heuristic, Aggressive);
Add("improved-Defensive", "Heuristic vs Heuristic[blochează adversari]",
    Heuristic, Defensive, Heuristic, Defensive);

// Filtru scenariu (opțional)
if (!string.IsNullOrEmpty(scenarioFilter))
    configs = configs.Where(c => c.Name.Contains(scenarioFilter, StringComparison.OrdinalIgnoreCase)).ToList();

if (configs.Count == 0)
{
    Console.Error.WriteLine("Niciun scenariu nu se potrivește filtrului.");
    return 2;
}

// ── 5) Rulare ─────────────────────────────────────────────────────────────────

var csvPath = Path.Combine(outputDir, $"results_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
var csv = new CsvWriter(csvPath);
var allMatches = new List<MatchResult>();
var allByConfig = new Dictionary<string, List<MatchResult>>();

var totalStart = DateTime.Now;
int totalMatches = configs.Sum(c => c.MatchCount);
int doneMatches = 0;

foreach (var cfg in configs)
{
    Console.WriteLine($"\n--- {cfg.Name}: {cfg.Description} ({cfg.MatchCount} partide) ---");
    var local = new List<MatchResult>();
    var startConfig = DateTime.Now;

    for (int g = 0; g < cfg.MatchCount; g++)
    {
        // Rotim scaunele pentru a anula bias-ul pozițional.
        var factories = cfg.RotateSeats
            ? RotateBy(cfg.StrategyFactories, g % cfg.StrategyFactories.Count)
            : cfg.StrategyFactories;
        var strategies = factories.Select((f, i) => f(i)).ToList();

        MatchResult m;
        try
        {
            m = runner.RunMatch(strategies, seedRng.Next());
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"  partida {g + 1}/{cfg.MatchCount} EȘUATĂ: {ex.Message}");
            continue;
        }

        m.Configuration = cfg.Name;
        local.Add(m);
        allMatches.Add(m);
        csv.AppendMatch(m);
        doneMatches++;

        if ((g + 1) % Math.Max(1, cfg.MatchCount / 10) == 0 || g + 1 == cfg.MatchCount)
        {
            var pct = 100.0 * doneMatches / totalMatches;
            var elapsed = (DateTime.Now - totalStart).TotalSeconds;
            var eta = elapsed / Math.Max(1, doneMatches) * (totalMatches - doneMatches);
            Console.WriteLine($"  [{g + 1}/{cfg.MatchCount}] progres total {pct:F1}% (eta {eta:F0}s)");
        }
    }

    var elapsedConfig = (DateTime.Now - startConfig).TotalSeconds;
    Console.WriteLine($"  Terminat în {elapsedConfig:F1}s ({local.Count(m => m.Aborted)} aborted).");
    allByConfig[cfg.Name] = local;

    var stats = SummaryStats.Aggregate(local);
    SummaryStats.Print(cfg.Name, stats);
}

csv.Close();

// ── 6) Sumare globale ─────────────────────────────────────────────────────────

Console.WriteLine("\n=== SUMAR GLOBAL ===");
Console.WriteLine($"Total partide: {allMatches.Count} (aborted: {allMatches.Count(m => m.Aborted)})");
Console.WriteLine($"Durata totală: {(DateTime.Now - totalStart).TotalSeconds:F1}s");
Console.WriteLine($"CSV salvat: {csvPath}");

var globalStats = SummaryStats.Aggregate(allMatches);
SummaryStats.Print("GLOBAL", globalStats);

// Pentru self-play, afișează și bias-ul pozițional
foreach (var cfg in configs.Where(c => c.Name.StartsWith("self-")))
{
    if (allByConfig.TryGetValue(cfg.Name, out var local))
        SummaryStats.PrintSeatBias(cfg.Name, local);
}

return 0;

// ── Helpers locale ────────────────────────────────────────────────────────────

static List<Func<int, IAiStrategy>> RotateBy(List<Func<int, IAiStrategy>> list, int by)
{
    if (list.Count == 0 || by == 0) return list;
    by %= list.Count;
    return list.Skip(by).Concat(list.Take(by)).ToList();
}
