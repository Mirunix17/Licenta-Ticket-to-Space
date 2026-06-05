using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Reimplementare parametrizată a euristicii din AiPlayerService — folosită
    /// pentru ABLAȚII (DELUXE) și pentru a propune VARIANTE candidate îmbunătățite.
    /// Algoritmul este același (Dijkstra + funcție de utilitate value-based),
    /// dar ponderile sunt expuse explicit ca <see cref="HeuristicWeights"/>,
    /// permițând eliminarea selectivă a componentelor sau reglarea lor.
    /// </summary>
    public class TunableHeuristicAiStrategy : IAiStrategy
    {
        public string Name { get; }
        private readonly RouteCatalog _routes;
        private readonly HeuristicWeights _w;

        public TunableHeuristicAiStrategy(
            RouteCatalog routes, string name, HeuristicWeights weights)
        {
            _routes = routes;
            Name = name;
            _w = weights;
        }

        public TunableHeuristicAiStrategy(RouteCatalog routes, string name, Preset preset)
            : this(routes, name, PresetWeights(preset)) { }

        // ── IAiStrategy ──────────────────────────────────────────────────────

        public List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => PickRoutesToKeepCore(game, ai, offered, isInitial: true);

        public List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => PickRoutesToKeepCore(game, ai, offered, isInitial: false);

        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            int jokers = counts.GetValueOrDefault("joker", 0);
            var openDests = GetOpenDestinations(ai, game);

            var plans = new List<(DestinationCard dest, int cost, List<RouteCatalog.RouteEdge> path)>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var p = FindShortestPath(from, to, ai, game);
                if (p == null) continue;
                if (p.Value.totalSegments > ai.Pieces) continue;
                plans.Add((d, p.Value.totalSegments, p.Value.path));
            }

            var planRouteFreq = new Dictionary<string, int>();
            foreach (var (_, _, path) in plans)
                foreach (var e in path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    planRouteFreq[e.Id] = planRouteFreq.GetValueOrDefault(e.Id, 0) + 1;
                }

            var planColors = ComputePlanColors(plans, counts, jokers, game);

            var candidates = new List<(AiAction action, double value)>();

            foreach (var edge in _routes.Edges)
            {
                if (game.ClaimedRoutes.ContainsKey(edge.Id)) continue;
                if (ai.Pieces < edge.Segments) continue;
                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim is not AiClaimRoute c) continue;

                bool onPlan = planRouteFreq.ContainsKey(edge.Id);
                double v = SegmentValue(edge.Segments);

                if (onPlan)
                {
                    v += edge.Segments * _w.PlanRouteBonusPerSegment;
                    v += (planRouteFreq[edge.Id] - 1) * _w.PlanRouteSynergyBonus;
                }
                else if (openDests.Count > 0)
                {
                    v *= edge.Segments >= 4 ? _w.FillerLongScale : _w.FillerShortScale;
                }

                if (onPlan && DoesClaimCompleteDestination(edge, plans, ai, game))
                {
                    var completed = plans.FirstOrDefault(p => DoesClaimCompleteThisPlan(edge, p, ai, game));
                    if (completed.dest != null)
                        v += completed.dest.Points * _w.DestCompletionMultiplier;
                }

                v -= c.UseJoker * _w.JokerCost;

                if (ai.Pieces <= 4)
                {
                    v += _w.EndgameClaimBonus;
                    if (game.LastRound) v += _w.LastRoundClaimBonus;
                }

                candidates.Add((c, v));
            }

            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var card = game.FaceUpCards[i];
                if (card == null) continue;
                double v = ValueOfFaceUpCard(card, planColors, counts);
                candidates.Add((new AiDrawFaceUp(i), v));
            }

            {
                double v = _w.BlindDrawBase;
                if (ai.Hand.Count < 4) v += 1.5;
                candidates.Add((new AiDrawBlind(), v));
            }

            if (ShouldConsiderDestinationDraw(game, ai, openDests, plans))
            {
                double v = ValueOfDestinationDraw(ai, openDests, plans);
                candidates.Add((new AiDrawDestinations(), v));
            }

            if (candidates.Count == 0) return new AiDrawBlind();
            return candidates.OrderByDescending(c => c.value).First().action;
        }

        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            var openDests = GetOpenDestinations(ai, game);
            var planColors = new HashSet<string>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var p = FindShortestPath(from, to, ai, game);
                if (p == null) continue;
                foreach (var e in p.Value.path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    if (e.Color != "gray") planColors.Add(e.Color);
                }
            }

            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null || c == "joker") continue;
                if (planColors.Contains(c)) return i;
            }

            int? bestSlot = null;
            int bestCount = 0;
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null || c == "joker") continue;
                int have = counts.GetValueOrDefault(c, 0);
                if (have > bestCount) { bestCount = have; bestSlot = i; }
            }
            if (bestSlot != null) return bestSlot;

            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c != null && c != "joker") return i;
            }
            return null;
        }

        // ── Sub-componente parametrizate ─────────────────────────────────────

        private List<string> PickRoutesToKeepCore(
            GameState game, GamePlayer ai, List<DestinationCard> offered, bool isInitial)
        {
            if (offered == null || offered.Count == 0) return new();
            double midAdjust = isInitial ? 1.0 : 1.4;
            var scored = new List<(DestinationCard card, double ev)>();
            foreach (var d in offered)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var p = FindShortestPath(from, to, ai, game);
                if (p == null) { scored.Add((d, -d.Points * 2.0)); continue; }
                int seg = p.Value.totalSegments;
                double pFail = seg switch
                {
                    <= 3 => 0.04,
                    <= 5 => 0.08,
                    <= 7 => 0.15,
                    <= 10 => 0.30,
                    <= 13 => 0.50,
                    <= 16 => 0.70,
                    _ => 0.85
                };
                pFail *= midAdjust;
                if (seg > ai.Pieces) pFail = Math.Min(0.95, pFail + 0.3);
                if (pFail > 0.95) pFail = 0.95;
                double ev = (1 - 2 * pFail) * d.Points;
                scored.Add((d, ev));
            }
            var sorted = scored.OrderByDescending(x => x.ev).ToList();
            var kept = new List<string> { sorted[0].card.Id };
            foreach (var item in sorted.Skip(1))
                if (item.ev > _w.DestKeepThreshold) kept.Add(item.card.Id);
            return kept;
        }

        private double ValueOfFaceUpCard(
            string card, Dictionary<string, int> planColors, Dictionary<string, int> counts)
        {
            if (card == "joker") return _w.FaceUpJokerValue;
            double v = _w.FaceUpFillerBase;
            if (planColors.TryGetValue(card, out var needed) && needed > 0)
            {
                v = _w.FaceUpPlanColorBase;
                v += Math.Min(2.0, needed * 0.3);
            }
            else
            {
                int have = counts.GetValueOrDefault(card, 0);
                if (have >= 3) v = 3.0;
            }
            int hand = counts.GetValueOrDefault(card, 0);
            if (hand >= 6) v -= 1.5;
            return v;
        }

        private bool ShouldConsiderDestinationDraw(
            GameState game, GamePlayer ai, List<DestinationCard> openDests,
            List<(DestinationCard, int, List<RouteCatalog.RouteEdge>)> plans)
        {
            if (game.LastRound) return false;
            if (ai.Pieces < _w.MinPiecesForDestDraw) return false;
            int active = plans.Count;
            int open = openDests.Count;
            if (open == 0) return true;
            if (open > 0 && active == 0) return true;
            if (open <= 1 && ai.Pieces >= _w.PiecesForExtraDestDraw && active >= 1) return true;
            return false;
        }

        private double ValueOfDestinationDraw(
            GamePlayer ai, List<DestinationCard> openDests,
            List<(DestinationCard, int, List<RouteCatalog.RouteEdge>)> plans)
        {
            double v = _w.DestDrawBase;
            if (openDests.Count == 0) v += 6.0;
            if (ai.Pieces >= 22) v += 2.0;
            if (ai.Pieces < 16) v -= 5.0;
            return v;
        }

        private Dictionary<string, int> ComputePlanColors(
            List<(DestinationCard dest, int cost, List<RouteCatalog.RouteEdge> path)> plans,
            Dictionary<string, int> counts, int jokers, GameState game)
        {
            var planColors = new Dictionary<string, int>();
            foreach (var (_, _, path) in plans)
            {
                var localCounts = new Dictionary<string, int>(counts);
                int localJokers = jokers;
                foreach (var e in path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    var col = e.Color;
                    if (col == "gray") continue;
                    int have = localCounts.GetValueOrDefault(col, 0);
                    int need = Math.Max(0, e.Segments - have - localJokers);
                    if (need > 0) planColors[col] = planColors.GetValueOrDefault(col, 0) + need;
                    int useColor = Math.Min(have, e.Segments);
                    int useJoker = Math.Min(localJokers, e.Segments - useColor);
                    localCounts[col] = have - useColor;
                    localJokers -= useJoker;
                }
            }
            return planColors;
        }

        private bool DoesClaimCompleteDestination(
            RouteCatalog.RouteEdge edge,
            List<(DestinationCard dest, int cost, List<RouteCatalog.RouteEdge> path)> plans,
            GamePlayer ai, GameState game)
        {
            foreach (var p in plans)
                if (DoesClaimCompleteThisPlan(edge, p, ai, game)) return true;
            return false;
        }

        private bool DoesClaimCompleteThisPlan(
            RouteCatalog.RouteEdge edge,
            (DestinationCard dest, int cost, List<RouteCatalog.RouteEdge> path) plan,
            GamePlayer ai, GameState game)
        {
            foreach (var e in plan.path)
            {
                if (e.Id == edge.Id) continue;
                if (!game.ClaimedRoutes.TryGetValue(e.Id, out var info)) return false;
                if (info.PlayerId != ai.ConnectionId) return false;
            }
            return true;
        }

        // ── Dijkstra & utilitare (copie din AiPlayerService) ─────────────────

        private (int totalSegments, List<RouteCatalog.RouteEdge> path)? FindShortestPath(
            string fromCity, string toCity, GamePlayer ai, GameState game)
        {
            if (string.IsNullOrEmpty(fromCity) || string.IsNullOrEmpty(toCity)) return null;
            if (fromCity == toCity) return (0, new());
            if (!_routes.Adjacency.ContainsKey(fromCity) || !_routes.Adjacency.ContainsKey(toCity)) return null;

            var dist = new Dictionary<string, int> { [fromCity] = 0 };
            var prev = new Dictionary<string, (string from, RouteCatalog.RouteEdge edge)>();
            var pq = new PriorityQueue<string, int>();
            pq.Enqueue(fromCity, 0);

            while (pq.TryDequeue(out var node, out var d))
            {
                if (d > dist[node]) continue;
                if (node == toCity) break;
                if (!_routes.Adjacency.TryGetValue(node, out var neighbors)) continue;

                foreach (var e in neighbors)
                {
                    int cost;
                    if (game.ClaimedRoutes.TryGetValue(e.Id, out var info))
                    {
                        if (info.PlayerId != ai.ConnectionId) continue;
                        cost = 0;
                    }
                    else cost = e.Segments;

                    var other = e.FromCity == node ? e.ToCity : e.FromCity;
                    var newDist = d + cost;
                    if (!dist.TryGetValue(other, out var prevDist) || newDist < prevDist)
                    {
                        dist[other] = newDist;
                        prev[other] = (node, e);
                        pq.Enqueue(other, newDist);
                    }
                }
            }

            if (!dist.TryGetValue(toCity, out var finalDist)) return null;
            var path = new List<RouteCatalog.RouteEdge>();
            var cur = toCity;
            while (cur != fromCity)
            {
                if (!prev.TryGetValue(cur, out var p)) return null;
                path.Add(p.edge);
                cur = p.from;
            }
            path.Reverse();
            return (finalDist, path);
        }

        private List<DestinationCard> GetOpenDestinations(GamePlayer ai, GameState game)
        {
            var parent = new Dictionary<string, string>();
            string Find(string x)
            {
                if (!parent.ContainsKey(x)) { parent[x] = x; return x; }
                if (parent[x] == x) return x;
                parent[x] = Find(parent[x]);
                return parent[x];
            }
            void Union(string x, string y) { var rx = Find(x); var ry = Find(y); if (rx != ry) parent[rx] = ry; }

            foreach (var kv in game.ClaimedRoutes)
            {
                if (kv.Value.PlayerId != ai.ConnectionId) continue;
                var parts = kv.Key.Split('-');
                if (parts.Length < 2) continue;
                var a = parts[0].Trim().ToLowerInvariant();
                var b = parts[1].Trim().ToLowerInvariant();
                Find(a); Find(b); Union(a, b);
            }

            var result = new List<DestinationCard>();
            foreach (var d in ai.DestinationCards)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                if (!parent.ContainsKey(from) || !parent.ContainsKey(to)) { result.Add(d); continue; }
                if (Find(from) != Find(to)) result.Add(d);
            }
            return result;
        }

        private static int SegmentValue(int n) => n switch
        {
            1 => 1, 2 => 2, 3 => 4, 4 => 7, 5 => 10, 6 => 15, 7 => 18, 8 => 21,
            _ => n > 8 ? 21 + (n - 8) * 3 : 0
        };

        private static Dictionary<string, int> HandCounts(GamePlayer ai)
        {
            var d = new Dictionary<string, int>();
            foreach (var c in ai.Hand) d[c] = d.GetValueOrDefault(c, 0) + 1;
            return d;
        }

        private static AiAction? TryComposeClaim(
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

        // ── Presets ──────────────────────────────────────────────────────────

        public enum Preset
        {
            Default,
            NoDestinationPlanning,
            NoEndgameBonus,
            NoJokerCost,
            Tuned,
            AggressiveDestinations
        }

        public static HeuristicWeights PresetWeights(Preset p) => p switch
        {
            Preset.Default => new HeuristicWeights(),
            Preset.NoDestinationPlanning => new HeuristicWeights
            {
                PlanRouteBonusPerSegment = 0,
                PlanRouteSynergyBonus = 0,
                DestCompletionMultiplier = 0,
                FillerLongScale = 1.0,
                FillerShortScale = 1.0
            },
            Preset.NoEndgameBonus => new HeuristicWeights
            {
                EndgameClaimBonus = 0,
                LastRoundClaimBonus = 0
            },
            Preset.NoJokerCost => new HeuristicWeights { JokerCost = 0 },
            // Variante de TUNARE — bazate pe intuiție/teoria jocului. Vor fi
            // validate empiric prin benchmark.
            Preset.Tuned => new HeuristicWeights
            {
                PlanRouteBonusPerSegment = 7.0,       // +1.0 — încurajează planul
                DestCompletionMultiplier = 2.5,        // +0.5 — completion mai prioritar
                EndgameClaimBonus = 20,                // +5  — agresivitate în final
                JokerCost = 3.5,                       // -1.0 — jokerii sunt mai expresibili
                FaceUpJokerValue = 12.5                // +1.5
            },
            Preset.AggressiveDestinations => new HeuristicWeights
            {
                MinPiecesForDestDraw = 8,              // -6  — trage destinații chiar târziu
                PiecesForExtraDestDraw = 16,            // -6
                DestDrawBase = 8.5                      // +2.0
            },
            _ => new HeuristicWeights()
        };

        public class HeuristicWeights
        {
            public double PlanRouteBonusPerSegment { get; set; } = 6.0;
            public double PlanRouteSynergyBonus { get; set; } = 8.0;
            public double DestCompletionMultiplier { get; set; } = 2.0;
            public double FillerLongScale { get; set; } = 0.55;
            public double FillerShortScale { get; set; } = 0.30;
            public double JokerCost { get; set; } = 4.5;
            public double EndgameClaimBonus { get; set; } = 15;
            public double LastRoundClaimBonus { get; set; } = 10;
            public double FaceUpJokerValue { get; set; } = 11.0;
            public double FaceUpPlanColorBase { get; set; } = 5.5;
            public double FaceUpFillerBase { get; set; } = 1.8;
            public double BlindDrawBase { get; set; } = 4.5;
            public double DestDrawBase { get; set; } = 6.5;
            public double DestKeepThreshold { get; set; } = 0.5;
            public int MinPiecesForDestDraw { get; set; } = 14;
            public int PiecesForExtraDestDraw { get; set; } = 22;
        }
    }
}
