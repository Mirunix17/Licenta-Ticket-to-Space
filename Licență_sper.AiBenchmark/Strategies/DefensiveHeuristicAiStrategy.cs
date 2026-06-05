using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Variantă „defensivă" a euristicii — încearcă să ANTICIPEZE și să blocheze
    /// adversarii. Delegă decizia primară către <see cref="AiPlayerService"/>,
    /// dar dacă acțiunea propusă este un draw (nu un claim) și există o rută
    /// SCURTĂ care ar bloca un adversar într-o regiune cheie, preferă acel claim.
    ///
    /// Euristica de blocare:
    ///   - Identifică „bottleneck-uri" = orașe cu ≤2 conexiuni de care un
    ///     adversar pare să se apropie (adversarul a revendicat ≥2 rute lângă).
    ///   - Dacă există o rută neclaimată în bottleneck pe care o putem revendica
    ///     cu mâna curentă și care folosește ≤3 piese, alegem să o luăm.
    ///
    /// Rol: explorăm dacă jocul defensiv în TtR ajută (TtR e cunoscut că
    /// recompensează jocul propriu, nu interferența — vom verifica).
    /// </summary>
    public class DefensiveHeuristicAiStrategy : IAiStrategy
    {
        private readonly AiPlayerService _ai;
        private readonly RouteCatalog _routes;
        public string Name { get; }

        public DefensiveHeuristicAiStrategy(AiPlayerService ai, RouteCatalog routes, string name)
        {
            _ai = ai;
            _routes = routes;
            Name = name;
        }

        public List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => _ai.PickInitialRoutesToKeep(game, ai, offered);

        public List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => _ai.PickInTurnRoutesToKeep(game, ai, offered);

        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
            => _ai.PickSecondFaceUpSlot(game, ai);

        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var primary = _ai.DecideTurnAction(game, ai);

            // Dacă decizia primară este deja un claim, o respectăm.
            if (primary is AiClaimRoute) return primary;

            // Altfel încercăm să găsim o oportunitate de blocaj.
            var block = TryFindBlockingClaim(game, ai);
            if (block != null) return block;

            return primary;
        }

        private AiClaimRoute? TryFindBlockingClaim(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            int jokers = counts.GetValueOrDefault("joker", 0);

            // 1) Pentru fiecare adversar, identifică orașele „active" (de la care
            //    pleacă rutele lui revendicate).
            var opponentActiveCities = new Dictionary<string, int>();
            foreach (var kv in game.ClaimedRoutes)
            {
                if (kv.Value.PlayerId == ai.ConnectionId) continue;
                var parts = kv.Key.Split('-');
                if (parts.Length < 2) continue;
                var a = parts[0].Trim().ToLowerInvariant();
                var b = parts[1].Trim().ToLowerInvariant();
                opponentActiveCities[a] = opponentActiveCities.GetValueOrDefault(a, 0) + 1;
                opponentActiveCities[b] = opponentActiveCities.GetValueOrDefault(b, 0) + 1;
            }

            // 2) Caută rute scurte (≤3 segmente) atașate la orașe „hot" pentru adversari
            //    pe care le putem revendica acum.
            AiClaimRoute? best = null;
            int bestScore = -1;

            foreach (var edge in _routes.Edges)
            {
                if (game.ClaimedRoutes.ContainsKey(edge.Id)) continue;
                if (edge.Segments > 3) continue; // blocaj mai eficient pe rute scurte
                if (ai.Pieces < edge.Segments) continue;

                int aHot = opponentActiveCities.GetValueOrDefault(edge.FromCity, 0);
                int bHot = opponentActiveCities.GetValueOrDefault(edge.ToCity, 0);
                int hotness = aHot + bHot;
                if (hotness < 2) continue; // nu blocăm dacă nu e zonă cu activitate adversară

                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim == null) continue;
                if (claim.UseJoker > 0) continue; // nu cheltui jokeri pe blocaj

                if (hotness > bestScore)
                {
                    bestScore = hotness;
                    best = claim;
                }
            }
            return best;
        }

        private static Dictionary<string, int> HandCounts(GamePlayer ai)
        {
            var d = new Dictionary<string, int>();
            foreach (var c in ai.Hand) d[c] = d.GetValueOrDefault(c, 0) + 1;
            return d;
        }

        private static AiClaimRoute? TryComposeClaim(
            RouteCatalog.RouteEdge edge, Dictionary<string, int> counts, int jokers)
        {
            int seg = edge.Segments;
            if (edge.Color != "gray")
            {
                int have = counts.GetValueOrDefault(edge.Color, 0);
                if (have + jokers < seg) return null;
                int useColor = Math.Min(have, seg);
                int useJoker = seg - useColor;
                return new AiClaimRoute(edge.Id, edge.Color, useColor, useJoker);
            }
            else
            {
                string bestColor = "";
                int bestCount = 0;
                foreach (var kv in counts)
                {
                    if (kv.Key == "joker") continue;
                    if (kv.Value > bestCount) { bestCount = kv.Value; bestColor = kv.Key; }
                }
                if (bestColor.Length == 0)
                {
                    if (jokers >= seg) return new AiClaimRoute(edge.Id, "white", 0, seg);
                    return null;
                }
                if (bestCount + jokers < seg) return null;
                int useColor = Math.Min(bestCount, seg);
                int useJoker = seg - useColor;
                return new AiClaimRoute(edge.Id, bestColor, useColor, useJoker);
            }
        }
    }
}
