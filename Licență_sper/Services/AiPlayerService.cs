using System.Text.Json;
using Licență_sper.Models;

namespace Licență_sper.Services
{
    // ── Discriminated AI actions ──────────────────────────────────────────────
    // Reprezintă DECIZIA AI-ului pentru un tur. Orchestrator-ul din hub o
    // traduce în apeluri către GameService (DrawBlindCards / DrawFaceUpCard /
    // ClaimRoute), păstrând toate regulile server-side intacte.

    public abstract record AiAction;
    public sealed record AiDrawBlind() : AiAction;
    public sealed record AiDrawFaceUp(int Slot) : AiAction;
    public sealed record AiClaimRoute(string RouteId, string Color, int UseColor, int UseJoker) : AiAction;

    /// <summary>
    /// Logica de decizie pentru AI-uri în singleplayer.
    ///
    /// Modelul AI:
    /// - Vede DOAR ce vede un jucător uman: propria mână, propriile destinații,
    ///   face-up cards, ClaimedRoutes (publice), countul deck-urilor. NU
    ///   citește mâinile altora și NU se uită în deck.
    /// - Folosește Dijkstra peste graful rutelor neclaimate (sau claimate de
    ///   el însuși) ca să planifice drumuri spre destinațiile sale, apoi
    ///   alege fie un Claim pe o rută din plan, fie tragere de cărți de
    ///   culoarea de care are nevoie.
    /// </summary>
    public class AiPlayerService
    {
        public record RouteEdge(
            string Id,
            string FromCity,
            string ToCity,
            string Color,
            int Segments);

        private List<RouteEdge>? _edges;
        private Dictionary<string, List<RouteEdge>>? _adjAll;
        private readonly object _initLock = new();
        private readonly IWebHostEnvironment _env;

        public AiPlayerService(IWebHostEnvironment env)
        {
            _env = env;
        }

        // ── Lazy-loading al grafului din routes.json ──────────────────────────

        private List<RouteEdge> Edges
        {
            get
            {
                if (_edges != null) return _edges;
                lock (_initLock)
                {
                    if (_edges != null) return _edges;
                    _edges = LoadEdges();
                    BuildAdjacency();
                    return _edges;
                }
            }
        }

        private List<RouteEdge> LoadEdges()
        {
            var path = Path.Combine(_env.WebRootPath ?? "wwwroot", "images", "routes.json");
            if (!File.Exists(path))
            {
                Console.WriteLine($"[AI] routes.json LIPSEȘTE la {path} — AI-ul va folosi graf gol (face-up/blind doar).");
                return new List<RouteEdge>();
            }

            var list = new List<RouteEdge>();
            try
            {
                var json = File.ReadAllText(path);
                using var doc = JsonDocument.Parse(json);

                // Structura fișierului e { "routes": [ {…}, … ] } — NU un array la root.
                // Dacă cumva schimbă structura, fallback la rootul ca array (pentru compatibilitate).
                JsonElement arr;
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    arr = doc.RootElement;
                else if (doc.RootElement.TryGetProperty("routes", out var routesProp) && routesProp.ValueKind == JsonValueKind.Array)
                    arr = routesProp;
                else
                {
                    Console.WriteLine($"[AI] routes.json are structură neașteptată (root={doc.RootElement.ValueKind}). AI-ul va folosi graf gol.");
                    return list;
                }

                foreach (var item in arr.EnumerateArray())
                {
                    if (!item.TryGetProperty("id", out var idEl)) continue;
                    var id = idEl.GetString() ?? "";
                    if (id.Length == 0) continue;

                    var color = item.TryGetProperty("color", out var colorEl) ? (colorEl.GetString() ?? "gray") : "gray";
                    int segCount = 0;
                    if (item.TryGetProperty("segments", out var segsEl) && segsEl.ValueKind == JsonValueKind.Array)
                        segCount = segsEl.GetArrayLength();
                    if (segCount <= 0) continue;

                    // ID-urile au formatul "city1-city2-timestamp". ParseRouteEndpoints
                    // din GameService folosește exact aceleași 2 prefixe lowercase
                    // pentru scoring (Union-Find la final). Deci pentru AI e CRITIC
                    // să folosim aceleași string-uri ca să planificăm pe același
                    // graf pe care se face și scoringul.
                    var parts = id.Split('-');
                    if (parts.Length < 2) continue;
                    var fromCity = parts[0].Trim().ToLowerInvariant();
                    var toCity = parts[1].Trim().ToLowerInvariant();
                    if (fromCity.Length == 0 || toCity.Length == 0) continue;

                    list.Add(new RouteEdge(id, fromCity, toCity, color.ToLowerInvariant(), segCount));
                }
                Console.WriteLine($"[AI] Graf rute încărcat: {list.Count} muchii din {path}");
            }
            catch (Exception ex)
            {
                // Nu lăsăm o eroare de I/O sau JSON să dărâme StartSingleplayerGame —
                // AI-ul va trage orb / face-up și jocul va merge oricum.
                Console.WriteLine($"[AI] EROARE la încărcare routes.json: {ex.Message}. AI-ul va folosi graf gol.");
                return new List<RouteEdge>();
            }
            return list;
        }

        private void BuildAdjacency()
        {
            _adjAll = new Dictionary<string, List<RouteEdge>>();
            foreach (var e in _edges!)
            {
                if (!_adjAll.TryGetValue(e.FromCity, out var listA))
                    _adjAll[e.FromCity] = listA = new List<RouteEdge>();
                listA.Add(e);
                if (!_adjAll.TryGetValue(e.ToCity, out var listB))
                    _adjAll[e.ToCity] = listB = new List<RouteEdge>();
                listB.Add(e);
            }
        }

        // ── Public API — folosită de orchestrator-ul din hub ──────────────────

        /// <summary>
        /// La startul jocului, AI-ul primește 3 rute scurte oferite și o rută
        /// lungă forțată (deja în mână). Trebuie să păstreze minim 1 din cele 3.
        /// Strategia: alegem un număr RANDOM între 1 și 3 (la fel ca un om care
        /// decide câte vrea să țină) și păstrăm pe cele mai bune N după ratio
        /// puncte/segmente (cu cât drumul cel mai scurt necesită mai puține piese,
        /// cu atât e mai realist de completat).
        /// </summary>
        public List<string> PickInitialRoutesToKeep(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> offered)
        {
            if (offered == null || offered.Count == 0) return new List<string>();

            var scored = new List<(DestinationCard card, double score)>();
            foreach (var d in offered)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var path = FindShortestPath(from, to, ai, game);
                if (path == null)
                {
                    scored.Add((d, -100));
                    continue;
                }
                var ratio = d.Points / Math.Max(1.0, path.Value.totalSegments);
                scored.Add((d, ratio));
            }

            // Pick random count 1..3 — exact ca un jucător uman care decide:
            // uneori păstrează doar 1 (sigur), uneori toate 3 (lacom). Apoi luăm
            // cele mai bune N după ratio.
            int keepCount = Math.Min(offered.Count, Random.Shared.Next(1, 4));
            return scored
                .OrderByDescending(x => x.score)
                .Take(keepCount)
                .Select(x => x.card.Id)
                .ToList();
        }

        /// <summary>
        /// Decide acțiunea principală pentru turul unui AI activ.
        /// Returnează una dintre <see cref="AiClaimRoute"/>, <see cref="AiDrawFaceUp"/>
        /// sau <see cref="AiDrawBlind"/>. NU returnează DrawRoutes (AI-ul nu trage
        /// destinații suplimentare — joacă doar cu cele inițiale, e mai sigur și
        /// suficient de bun la nivel Hard).
        /// </summary>
        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var openDests = GetOpenDestinations(ai, game);
            var counts = HandCounts(ai);
            var jokers = counts.GetValueOrDefault("joker", 0);

            // 1) Calculăm cel mai scurt drum pentru fiecare destinație neîncheiată.
            // Sortăm planurile după cost (drumuri scurte primele = mai aproape de finalizare).
            var plans = new List<(DestinationCard dest, int cost, List<RouteEdge> path)>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var path = FindShortestPath(from, to, ai, game);
                if (path == null) continue;
                plans.Add((d, path.Value.totalSegments, path.Value.path));
            }
            plans = plans.OrderBy(p => p.cost).ToList();

            // 2) Strângem ID-urile rutelor relevante (în ordinea priorității) și
            // cele de pe drumuri ca să știm și culorile de care avem nevoie.
            var routesInPlan = new List<RouteEdge>();
            foreach (var (_, _, path) in plans)
                foreach (var e in path)
                    if (!game.ClaimedRoutes.ContainsKey(e.Id) && !routesInPlan.Any(x => x.Id == e.Id))
                        routesInPlan.Add(e);

            // 3) Dacă putem revendica o rută de pe drumul planificat — facem asta.
            // Preferăm rute mai SCURTE pe planuri prioritare (cost mic per claim).
            foreach (var edge in routesInPlan)
            {
                if (ai.Pieces < edge.Segments) continue;
                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim != null) return claim;
            }

            // 3.5) GREEDY FALLBACK: dacă nimic din plan nu e claimable, încearcă
            // orice rută neclaimată de pe tablă care e accesibilă (puncte/segmente
            // bune și destule cărți în mână). Asta:
            //  - face AI-ul vizibil mai activ (userul vede mutări de claim mai des),
            //  - blochează adversarii pe rute strategice chiar dacă nu sunt pe drumul
            //    nostru, ceea ce e o strategie defensivă rezonabilă.
            // Sortăm după valoare/segmente desc, apoi după segmente asc (rute scurte ușor de revendicat).
            var allUnclaimed = Edges
                .Where(e => !game.ClaimedRoutes.ContainsKey(e.Id))
                .Where(e => ai.Pieces >= e.Segments)
                .OrderByDescending(e => SegmentValue(e.Segments) / (double)e.Segments) // puncte/piesă desc
                .ThenBy(e => e.Segments)
                .ToList();
            foreach (var edge in allUnclaimed)
            {
                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim != null) return claim;
            }

            // 4) Nici greedy nu găsește o rută — tragem cărți.
            // 4a) Identificăm culorile de care avem nevoie pe rutele din plan.
            var neededColors = new HashSet<string>();
            foreach (var edge in routesInPlan)
            {
                if (edge.Color == "gray") continue; // gray e flexibil, nu o culoare anume
                neededColors.Add(edge.Color);
            }

            // 4b) Dacă există o carte face-up de culoarea necesară (sau joker), o luăm.
            // Joker e mereu util DAR nu poate fi tras ca a doua carte; orchestrator-ul
            // gestionează asta când caută slot 2.
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null) continue;
                if (c == "joker") return new AiDrawFaceUp(i);
                if (neededColors.Contains(c)) return new AiDrawFaceUp(i);
            }

            // 4c) Niciun face-up util — tragem orb (deck). Garantat 2 cărți, încheie turul.
            return new AiDrawBlind();
        }

        /// <summary>
        /// Punctele câștigate pentru claim-uirea unei rute cu n segmente.
        /// REPLICĂ exactă a tabelului din <see cref="GameService"/> (Pts).
        /// </summary>
        private static int SegmentValue(int n) => n switch
        {
            1 => 1,
            2 => 2,
            3 => 4,
            4 => 7,
            5 => 10,
            6 => 15,
            7 => 18,
            8 => 21,
            _ => n > 8 ? 21 + (n - 8) * 3 : 0,
        };

        /// <summary>
        /// Alege un slot pentru a DOUA tragere face-up. Joker e interzis ca a doua carte.
        /// Preferă culori utile; fallback: orice non-joker; dacă nu există, returnează null
        /// (orchestrator-ul va ignora și turul se va încheia natural când CardDrawsThisTurn=2
        /// nu mai poate fi atins — server-ul oricum nu va lăsa joker ca a 2-a).
        /// </summary>
        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
        {
            // Re-calculăm planurile o singură dată — e ieftin.
            var openDests = GetOpenDestinations(ai, game);
            var neededColors = new HashSet<string>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var path = FindShortestPath(from, to, ai, game);
                if (path == null) continue;
                foreach (var e in path.Value.path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    if (e.Color != "gray") neededColors.Add(e.Color);
                }
            }

            int? fallbackNonJoker = null;
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null) continue;
                if (c == "joker") continue; // ilegal ca a 2-a tragere
                if (neededColors.Contains(c)) return i;
                fallbackNonJoker ??= i;
            }
            return fallbackNonJoker;
        }

        // ── Dijkstra ──────────────────────────────────────────────────────────

        /// <summary>
        /// Cel mai scurt drum (în număr de segmente) între două orașe, prin rute
        /// neclaimate sau claimate de noi. Costul rutelor noastre = 0 (deja le
        /// avem), costul rutelor neclaimate = segments. Cele claimate de alți
        /// jucători sunt excluse complet (nu se pot folosi).
        /// </summary>
        private (int totalSegments, List<RouteEdge> path)? FindShortestPath(
            string fromCity, string toCity, GamePlayer ai, GameState game)
        {
            _ = Edges; // forțează lazy-init
            if (_adjAll == null) return null;
            if (string.IsNullOrEmpty(fromCity) || string.IsNullOrEmpty(toCity)) return null;
            if (fromCity == toCity) return (0, new List<RouteEdge>());
            if (!_adjAll.ContainsKey(fromCity) || !_adjAll.ContainsKey(toCity)) return null;

            var dist = new Dictionary<string, int> { [fromCity] = 0 };
            var prev = new Dictionary<string, (string from, RouteEdge edge)>();
            var pq = new PriorityQueue<string, int>();
            pq.Enqueue(fromCity, 0);

            while (pq.TryDequeue(out var node, out var d))
            {
                if (d > dist[node]) continue;
                if (node == toCity) break;
                if (!_adjAll.TryGetValue(node, out var neighbors)) continue;

                foreach (var e in neighbors)
                {
                    // Determinăm dacă putem folosi muchia:
                    int cost;
                    if (game.ClaimedRoutes.TryGetValue(e.Id, out var info))
                    {
                        if (info.PlayerId != ai.ConnectionId) continue; // claimată de un adversar
                        cost = 0; // deja a noastră
                    }
                    else
                    {
                        cost = e.Segments;
                    }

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

            var path = new List<RouteEdge>();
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

        // ── Helpers ───────────────────────────────────────────────────────────

        private static Dictionary<string, int> HandCounts(GamePlayer ai)
        {
            var d = new Dictionary<string, int>();
            foreach (var c in ai.Hand)
                d[c] = d.GetValueOrDefault(c, 0) + 1;
            return d;
        }

        /// <summary>
        /// Destinațiile care NU sunt încă complete (From și To nu sunt în aceeași
        /// componentă conexă în graful rutelor revendicate de noi). Folosește
        /// același Union-Find ca <c>EvaluateAllPlayers</c>.
        /// </summary>
        private List<DestinationCard> GetOpenDestinations(GamePlayer ai, GameState game)
        {
            var myRouteEndpoints = new List<(string a, string b)>();
            foreach (var kv in game.ClaimedRoutes)
            {
                if (kv.Value.PlayerId != ai.ConnectionId) continue;
                var parts = kv.Key.Split('-');
                if (parts.Length < 2) continue;
                myRouteEndpoints.Add((parts[0].Trim().ToLowerInvariant(), parts[1].Trim().ToLowerInvariant()));
            }

            // Union-Find simplu pe orașele atinse de rutele noastre
            var parent = new Dictionary<string, string>();
            string Find(string x)
            {
                if (!parent.ContainsKey(x)) { parent[x] = x; return x; }
                if (parent[x] == x) return x;
                parent[x] = Find(parent[x]);
                return parent[x];
            }
            void Union(string x, string y) { var rx = Find(x); var ry = Find(y); if (rx != ry) parent[rx] = ry; }
            foreach (var (a, b) in myRouteEndpoints) { Find(a); Find(b); Union(a, b); }

            var result = new List<DestinationCard>();
            foreach (var d in ai.DestinationCards)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) continue;
                // Dacă vreun capăt nu apare deloc în rutele noastre → cu siguranță nu e încă conex.
                if (!parent.ContainsKey(from) || !parent.ContainsKey(to)) { result.Add(d); continue; }
                if (Find(from) != Find(to)) result.Add(d);
            }
            return result;
        }

        /// <summary>
        /// Încearcă să compună un claim valid pentru o rută folosind cărțile din mână:
        /// dacă rută are culoare fixă → folosim acea culoare + jokeri pentru rest;
        /// dacă rută e gray → alegem culoarea cu cele mai multe cărți (minimizăm jokerii).
        /// Returnează null dacă nu putem (nu sunt destule cărți).
        /// </summary>
        private static AiAction? TryComposeClaim(
            RouteEdge edge, Dictionary<string, int> counts, int jokers)
        {
            var seg = edge.Segments;
            if (seg < 1) return null;

            if (edge.Color != "gray")
            {
                var have = counts.GetValueOrDefault(edge.Color, 0);
                if (have + jokers < seg) return null;
                var useColor = Math.Min(have, seg);
                var useJoker = seg - useColor;
                return new AiClaimRoute(edge.Id, edge.Color, useColor, useJoker);
            }
            else
            {
                // Gray: alegem culoarea cu cele mai multe cărți (≠ joker).
                var bestColor = "";
                int bestCount = 0;
                foreach (var kv in counts)
                {
                    if (kv.Key == "joker") continue;
                    if (kv.Value > bestCount) { bestCount = kv.Value; bestColor = kv.Key; }
                }
                if (bestColor.Length == 0)
                {
                    // Doar jokeri în mână — încercăm claim cu 0 cărți de culoare + jokeri.
                    if (jokers >= seg) return new AiClaimRoute(edge.Id, "white", 0, seg);
                    return null;
                }
                if (bestCount + jokers < seg) return null;
                var useColor = Math.Min(bestCount, seg);
                var useJoker = seg - useColor;
                return new AiClaimRoute(edge.Id, bestColor, useColor, useJoker);
            }
        }
    }
}
