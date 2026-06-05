using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Strategie „lacomă" rezonabilă, dar fără planificare globală:
    ///   1) Dacă poate revendica o rută, alege ruta CEA MAI LUNGĂ posibilă
    ///      (= cele mai multe puncte conform curbei TtR). Tie-break: segmente
    ///      mari, apoi id alfabetic.
    ///   2) Altfel trage cărți face-up de culoarea pe care o are deja cel mai
    ///      mult (acumulare), sau blind dacă nu există carte utilă.
    ///   3) IGNORĂ destinațiile complet: la pick inițial păstrează minimul (1),
    ///      pe parcurs nu trage destinații noi niciodată.
    ///
    /// Rol: baseline „rezonabil-naiv". Reprezintă ce ar face un programator
    /// începător dacă ar implementa un AI fără să se gândească la planificarea
    /// pe destinații. Dacă strategia euristică o bate, **diferența reprezintă
    /// valoarea adăugată a componentei de planificare bazată pe Dijkstra**.
    /// </summary>
    public class GreedyAiStrategy : IAiStrategy
    {
        private readonly RouteCatalog _routes;
        public string Name { get; }

        public GreedyAiStrategy(RouteCatalog routes, string name = "Greedy")
        {
            _routes = routes;
            Name = name;
        }

        public List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => KeepOnlyShortestDestination(offered);

        public List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => KeepOnlyShortestDestination(offered);

        private static List<string> KeepOnlyShortestDestination(List<DestinationCard> offered)
        {
            if (offered == null || offered.Count == 0) return new();
            // Greedy nu se planifică pentru destinații — păstrăm minimul cerut de
            // joc (1) și alegem cea cu cele mai mici puncte (penalitate redusă
            // la final dacă rămâne neîncheiată). Egal: id alfabetic pentru determinism.
            var pick = offered.OrderBy(d => d.Points).ThenBy(d => d.Id, StringComparer.Ordinal).First();
            return new List<string> { pick.Id };
        }

        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            int jokers = counts.GetValueOrDefault("joker", 0);

            // 1) Caută cea mai lungă rută claimable.
            AiClaimRoute? bestClaim = null;
            int bestSegments = 0;
            string? bestId = null;

            foreach (var edge in _routes.Edges)
            {
                if (game.ClaimedRoutes.ContainsKey(edge.Id)) continue;
                if (ai.Pieces < edge.Segments) continue;
                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim == null) continue;

                bool better = edge.Segments > bestSegments
                    || (edge.Segments == bestSegments
                        && string.Compare(edge.Id, bestId, StringComparison.Ordinal) < 0);
                if (better)
                {
                    bestClaim = claim;
                    bestSegments = edge.Segments;
                    bestId = edge.Id;
                }
            }

            if (bestClaim != null) return bestClaim;

            // 2) Altfel: face-up util sau blind.
            int? bestSlot = PickGreedyFaceUp(game, counts);
            if (bestSlot.HasValue) return new AiDrawFaceUp(bestSlot.Value);
            return new AiDrawBlind();
        }

        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            return PickGreedyFaceUp(game, counts, allowJoker: false);
        }

        private static int? PickGreedyFaceUp(
            GameState game,
            Dictionary<string, int> counts,
            bool allowJoker = true)
        {
            // Preferă joker (cea mai versatilă carte) — dar doar pe prima tragere,
            // după regulile jocului. allowJoker=false pentru a 2-a tragere.
            if (allowJoker)
            {
                for (int i = 0; i < game.FaceUpCards.Length; i++)
                    if (game.FaceUpCards[i] == "joker") return i;
            }

            // Altfel: culoarea pe care o avem deja cel mai mult (concentrare).
            int? bestSlot = null;
            int bestHave = -1;
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (string.IsNullOrEmpty(c)) continue;
                if (c == "joker") continue;
                int have = counts.GetValueOrDefault(c, 0);
                if (have > bestHave)
                {
                    bestHave = have;
                    bestSlot = i;
                }
            }
            return bestSlot;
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
