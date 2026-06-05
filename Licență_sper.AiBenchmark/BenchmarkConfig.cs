using Licență_sper.AiBenchmark.Strategies;

namespace Licență_sper.AiBenchmark
{
    /// <summary>
    /// O configurație de benchmark = un set de strategii (în ordinea scaunelor)
    /// + numărul de partide de rulat.
    /// </summary>
    public class BenchmarkConfig
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public List<Func<int, IAiStrategy>> StrategyFactories { get; set; } = new();
        public int MatchCount { get; set; }
        /// <summary>Rotim ordinea scaunelor între meciuri pentru a anula bias-ul pozițional.</summary>
        public bool RotateSeats { get; set; } = true;
    }
}
