using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Baseline aleator. La fiecare decizie enumerează acțiunile LEGALE (respectând
    /// regulile jocului — nu emite acțiuni invalide) și alege UNIFORM ALEATOR
    /// una dintre ele. Pentru destinații, păstrează o submulțime aleatoare cu
    /// minim 1 element.
    ///
    /// Rol: lower-bound baseline. Dacă strategia euristică nu o bate consistent,
    /// înseamnă că nu adaugă valoare peste „decizie întâmplătoare legală".
    /// </summary>
    public class RandomAiStrategy : IAiStrategy
    {
        private readonly Random _rng;
        private readonly RouteCatalog _routes;
        public string Name { get; }

        public RandomAiStrategy(Random rng, RouteCatalog routes, string name = "Random")
        {
            _rng = rng;
            _routes = routes;
            Name = name;
        }

        public List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => PickRandomSubsetWithMinimum(offered);

        public List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => PickRandomSubsetWithMinimum(offered);

        private List<string> PickRandomSubsetWithMinimum(List<DestinationCard> offered)
        {
            if (offered == null || offered.Count == 0) return new List<string>();
            var shuffled = offered.OrderBy(_ => _rng.Next()).ToList();
            int minimum = 1;
            int extra = _rng.Next(0, offered.Count); // 0..count-1 extra cards on top of minimum
            int totalToKeep = Math.Min(offered.Count, minimum + extra);
            return shuffled.Take(totalToKeep).Select(d => d.Id).ToList();
        }

        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            int jokers = counts.GetValueOrDefault("joker", 0);

            var candidates = new List<AiAction>();

            foreach (var edge in _routes.Edges)
            {
                if (game.ClaimedRoutes.ContainsKey(edge.Id)) continue;
                if (ai.Pieces < edge.Segments) continue;
                var claim = TryComposeAnyValidClaim(edge, counts, jokers);
                if (claim != null) candidates.Add(claim);
            }

            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                if (!string.IsNullOrEmpty(game.FaceUpCards[i]))
                    candidates.Add(new AiDrawFaceUp(i));
            }

            candidates.Add(new AiDrawBlind());

            int destAvail = game.RouteDeck.Count + game.RouteDiscard.Count;
            if (destAvail >= 1) candidates.Add(new AiDrawDestinations());

            if (candidates.Count == 0) return new AiDrawBlind();
            return candidates[_rng.Next(candidates.Count)];
        }

        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
        {
            var validSlots = new List<int>();
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (string.IsNullOrEmpty(c) || c == "joker") continue;
                validSlots.Add(i);
            }
            if (validSlots.Count == 0) return null;
            return validSlots[_rng.Next(validSlots.Count)];
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private static Dictionary<string, int> HandCounts(GamePlayer ai)
        {
            var d = new Dictionary<string, int>();
            foreach (var c in ai.Hand) d[c] = d.GetValueOrDefault(c, 0) + 1;
            return d;
        }

        private AiClaimRoute? TryComposeAnyValidClaim(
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
