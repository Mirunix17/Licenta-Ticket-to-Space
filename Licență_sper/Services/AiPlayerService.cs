using System.Text.Json;
using Licență_sper.Models;

namespace Licență_sper.Services
{
    // ── Discriminated AI actions ──────────────────────────────────────────────
    // Reprezintă DECIZIA AI-ului pentru un tur. Orchestrator-ul din hub o
    // traduce în apeluri către GameService (DrawBlindCards / DrawFaceUpCard /
    // ClaimRoute / DrawRouteCards + ConfirmRoutes), păstrând toate regulile
    // server-side intacte.

    public abstract record AiAction;
    public sealed record AiDrawBlind() : AiAction;
    public sealed record AiDrawFaceUp(int Slot) : AiAction;
    public sealed record AiClaimRoute(string RouteId, string Color, int UseColor, int UseJoker) : AiAction;
    public sealed record AiDrawDestinations() : AiAction;

    /// <summary>
    /// Logica de decizie pentru AI-uri în singleplayer.
    ///
    /// MODELUL AI (vede ce vede un jucător uman):
    /// - Propria mână de cărți / destinații, ClaimedRoutes publice, FaceUpCards,
    ///   countul deck-urilor, piesele rămase ale tuturor. NU citește mâinile
    ///   altora și NU se uită în deck.
    ///
    /// STRATEGIE (heuristic value-based, nu MCTS):
    /// - Calculează drumurile Dijkstra pentru fiecare destinație neîncheiată.
    /// - Evaluează FIECARE acțiune candidată (claim/draw face-up/draw blind/
    ///   draw destinations) printr-o funcție de utilitate care ține cont de:
    ///   * Punctele câștigate (curba TtR: 1→1, 2→2, 3→4, 4→7, 5→10, 6→15…).
    ///   * Progresul spre completarea destinațiilor (urgent: completionsare).
    ///   * Costul jokerilor consumați (jokerii sunt resurse rare).
    ///   * Faza de joc (early/mid/end) — endgame înseamnă dump pe orice.
    /// - Alege acțiunea cu valoarea maximă (decisive, nu probabilistic).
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
        /// La startul jocului, AI-ul primește 3 rute scurte oferite (plus 1 lungă
        /// forțată, deja adăugată în mână).  Trebuie să păstreze minim 1 din cele
        /// 3 oferite.  Strategia: scor expected-value = (1 − 2·prob_fail)·points,
        /// unde prob_fail crește cu lungimea drumului celui mai scurt prin graf.
        /// Păstrăm pe cele cu EV pozitiv (sau cea mai bună dacă toate sunt rele),
        /// fără limită superioară de 3 — mai multe destinații = mai multe puncte
        /// dacă le poți face.
        /// </summary>
        public List<string> PickInitialRoutesToKeep(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> offered)
            => PickRoutesToKeepCore(game, ai, offered, isInitial: true);

        /// <summary>
        /// În timpul jocului (DrawRouteCards), AI-ul primește 3 destinații dintre
        /// care trebuie să păstreze minim 1.  Aceeași logică ca la inițial dar
        /// mai conservativă — în mijlocul jocului pieselor le-au mai rămas mai
        /// puține și e mai greu să mai facă rute lungi.
        /// </summary>
        public List<string> PickInTurnRoutesToKeep(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> offered)
            => PickRoutesToKeepCore(game, ai, offered, isInitial: false);

        private List<string> PickRoutesToKeepCore(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> offered,
            bool isInitial)
        {
            if (offered == null || offered.Count == 0) return new List<string>();

            // Piesele rămase definește cât de „realiste" sunt rute lungi noi.
            int piecesAvail = ai.Pieces;
            // Penalizare suplimentară mid-game — am mai puține piese și timp.
            double midGameAdjust = isInitial ? 1.0 : 1.4;

            var scored = new List<(DestinationCard card, double ev, int segments)>();
            foreach (var d in offered)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var path = FindShortestPath(from, to, ai, game);
                if (path == null)
                {
                    // Nicio rută posibilă → eșec garantat. EV foarte negativ.
                    scored.Add((d, -d.Points * 2.0, 999));
                    continue;
                }
                int seg = path.Value.totalSegments;

                // Probabilitate empirică de eșec: crește cu lungimea, scade când
                // ai mai multe piese disponibile.
                double pFail = seg switch
                {
                    <= 3 => 0.04,
                    <= 5 => 0.08,
                    <= 7 => 0.15,
                    <= 10 => 0.30,
                    <= 13 => 0.50,
                    <= 16 => 0.70,
                    _ => 0.85,
                };
                pFail *= midGameAdjust;
                // Penalty când nu prea ai piese.
                if (seg > piecesAvail) pFail = Math.Min(0.95, pFail + 0.3);
                if (pFail > 0.95) pFail = 0.95;

                // EV = (1-p)*points - p*points = (1 - 2p) * points
                double ev = (1 - 2 * pFail) * d.Points;
                scored.Add((d, ev, seg));
            }

            // Forțat: păstrăm minim cea mai bună (regula jocului) ; restul DOAR
            // dacă EV-ul lor e clar pozitiv.
            var sorted = scored.OrderByDescending(x => x.ev).ToList();
            var kept = new List<string> { sorted[0].card.Id };
            foreach (var item in sorted.Skip(1))
            {
                if (item.ev > 0.5) kept.Add(item.card.Id);
            }
            Console.WriteLine($"[AI] {ai.Username} keeps {kept.Count}/{offered.Count} destinations (EVs: {string.Join(",", sorted.Select(s => $"{s.card.Id}={s.ev:F1}"))})");
            return kept;
        }

        /// <summary>
        /// Decide acțiunea principală pentru turul unui AI activ.  Folosește un
        /// sistem de evaluare value-based: fiecare acțiune candidată primește un
        /// scor numeric, iar cea cu scorul maxim e aleasă.  Acțiuni candidate:
        ///   • <see cref="AiClaimRoute"/> pentru fiecare rută claimable cu mâna curentă
        ///   • <see cref="AiDrawFaceUp"/> pentru fiecare slot ne-null din bank
        ///   • <see cref="AiDrawBlind"/> mereu disponibil
        ///   • <see cref="AiDrawDestinations"/> doar în anumite condiții
        /// </summary>
        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            var jokers = counts.GetValueOrDefault("joker", 0);
            var openDests = GetOpenDestinations(ai, game);

            // ── 1) Planuri Dijkstra pentru destinațiile încă deschise ──────
            var plans = new List<(DestinationCard dest, int cost, List<RouteEdge> path)>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var p = FindShortestPath(from, to, ai, game);
                if (p == null) continue;
                // Dacă drumul cere mai multe piese decât avem → DESTINAȚIE
                // ABANDONATĂ (n-o putem completa).  O excludem din plan ca să
                // nu construim mâna pentru ea inutil.
                if (p.Value.totalSegments > ai.Pieces) continue;
                plans.Add((d, p.Value.totalSegments, p.Value.path));
            }
            plans = plans.OrderBy(p => p.cost).ToList();

            // Set de ID-uri de rute pe planuri (neclaimate), cu multiplicitate
            // (de câte ori apare ruta — sinergie între destinații).
            var planRouteFreq = new Dictionary<string, int>();
            var planRouteEdges = new Dictionary<string, RouteEdge>();
            foreach (var (_, _, path) in plans)
                foreach (var e in path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    planRouteFreq[e.Id] = planRouteFreq.GetValueOrDefault(e.Id, 0) + 1;
                    planRouteEdges[e.Id] = e;
                }

            // Culorile de care AI-ul are nevoie (pe planuri).
            var planColors = new Dictionary<string, int>(); // color → cărți necesare cumulat
            foreach (var (_, _, path) in plans)
            {
                // Folosim cărțile pe care nu le avem deja.
                var localCounts = new Dictionary<string, int>(counts);
                int localJokers = jokers;
                foreach (var e in path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    var col = e.Color;
                    if (col == "gray")
                    {
                        // Gray → folosește orice culoare. Adaugă la „needed" o
                        // suprafață proporțională, dar nu e o culoare anume.
                        continue;
                    }
                    int have = localCounts.GetValueOrDefault(col, 0);
                    int need = Math.Max(0, e.Segments - have - localJokers);
                    if (need > 0) planColors[col] = planColors.GetValueOrDefault(col, 0) + need;
                    // simulează consumul ipotetic pentru următoarele rute
                    int useColor = Math.Min(have, e.Segments);
                    int useJoker = Math.Min(localJokers, e.Segments - useColor);
                    localCounts[col] = have - useColor;
                    localJokers -= useJoker;
                }
            }

            // ── 2) Identifică „ruta țintă" — cea mai aproape de a fi claimable ──
            // Definim deficitul = nr de cărți care lipsesc pentru a claim-ui.
            (RouteEdge? edge, int deficit) nextTarget = (null, int.MaxValue);
            foreach (var kv in planRouteEdges)
            {
                var edge = kv.Value;
                if (ai.Pieces < edge.Segments) continue;
                int def = ComputeCardDeficit(edge, counts, jokers);
                // Sinergie: rutele cu multiplicitate mai mare au prioritate.
                int adjustedDef = def - (planRouteFreq[edge.Id] - 1) * 2;
                if (adjustedDef < nextTarget.deficit)
                {
                    nextTarget = (edge, adjustedDef);
                }
            }

            // ── 3) Evaluăm toate acțiunile candidate ──
            var candidates = new List<(AiAction action, double value, string why)>();

            // 3a) ClaimRoute — pentru fiecare rută neclaimată ce poate fi compus claim valid
            foreach (var edge in Edges)
            {
                if (game.ClaimedRoutes.ContainsKey(edge.Id)) continue;
                if (ai.Pieces < edge.Segments) continue;
                var claim = TryComposeClaim(edge, counts, jokers);
                if (claim is not AiClaimRoute c) continue;

                bool onPlan = planRouteFreq.ContainsKey(edge.Id);
                bool completes = onPlan && DoesClaimCompleteDestination(edge, plans, ai, game);

                double v = SegmentValue(edge.Segments); // baza: puncte câștigate

                if (onPlan)
                {
                    // Bonus uriaș pentru rute pe drum: progres SIGUR spre destinații.
                    v += edge.Segments * 6;
                    // Sinergie: dacă ruta servește mai multe destinații, bonus extra.
                    v += (planRouteFreq[edge.Id] - 1) * 8;
                }
                else if (openDests.Count > 0)
                {
                    // Filler — nu ajută la destinații deschise, are pondere mai mică.
                    // Cu cât AI mai are destinații deschise, cu atât e mai risipitor
                    // să consume piese pe filler.
                    v *= edge.Segments >= 4 ? 0.55 : 0.30;
                }

                // Completare destinație → mare bonus (recuperăm punctele care
                // altfel ar fi devenit penalizare).
                if (completes)
                {
                    var completedDest = plans.FirstOrDefault(p => DoesClaimCompleteThisPlan(edge, p, ai, game));
                    if (completedDest.dest != null)
                        v += completedDest.dest.Points * 2.0; // +points la completion + scape penalitatea
                }

                // Cost joker — jokerii sunt valoroși; preferă să nu îi cheltui.
                v -= c.UseJoker * 4.5;

                // Endgame: piese ≤ 4 → claim agresiv pentru a goli; chiar și filler bun.
                if (ai.Pieces <= 4)
                {
                    v += 15; // bonus general pentru orice claim în endgame
                    if (game.LastRound) v += 10; // și mai urgent dacă deja s-a tras alarma
                }

                candidates.Add((c, v, onPlan ? (completes ? "claim+complete" : "claim plan") : "claim filler"));
            }

            // 3b) DrawFaceUp — pentru fiecare slot non-null
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var card = game.FaceUpCards[i];
                if (card == null) continue;
                double v = ValueOfFaceUpCard(card, planColors, nextTarget.edge, counts, ai, game);
                candidates.Add((new AiDrawFaceUp(i), v, $"face-up {card}"));
            }

            // 3c) DrawBlind — mereu disponibil
            {
                double v = ValueOfBlindDraw(ai, plans, planColors);
                candidates.Add((new AiDrawBlind(), v, "blind"));
            }

            // 3d) DrawDestinations — doar în condiții speciale
            if (ShouldConsiderDestinationDraw(game, ai, openDests, plans))
            {
                double v = ValueOfDestinationDraw(game, ai, openDests, plans);
                candidates.Add((new AiDrawDestinations(), v, "draw destinations"));
            }

            // ── 4) Pick best ──
            if (candidates.Count == 0)
            {
                // Fallback: blind este mereu legal.
                return new AiDrawBlind();
            }
            var best = candidates.OrderByDescending(c => c.value).First();
            Console.WriteLine(
                $"[AI] {ai.Username} pieces={ai.Pieces} hand=[{string.Join(",", ai.Hand)}] " +
                $"openDests={openDests.Count} planRoutes={planRouteFreq.Count} → " +
                $"chose '{best.why}' value={best.value:F1}");
            return best.action;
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
        /// Alege un slot pentru a DOUA tragere face-up. Joker e interzis ca a doua
        /// carte. Preferă culori utile (țintă / plan / mâna majoritară); fallback:
        /// orice non-joker; dacă nu există returnează null.
        /// </summary>
        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
        {
            var counts = HandCounts(ai);
            var jokers = counts.GetValueOrDefault("joker", 0);
            var openDests = GetOpenDestinations(ai, game);

            var plans = new List<(DestinationCard dest, int cost, List<RouteEdge> path)>();
            foreach (var d in openDests)
            {
                var from = (d.From ?? "").Trim().ToLowerInvariant();
                var to = (d.To ?? "").Trim().ToLowerInvariant();
                var p = FindShortestPath(from, to, ai, game);
                if (p == null) continue;
                if (p.Value.totalSegments > ai.Pieces) continue;
                plans.Add((d, p.Value.totalSegments, p.Value.path));
            }

            var planColors = new HashSet<string>();
            foreach (var (_, _, path) in plans)
                foreach (var e in path)
                {
                    if (game.ClaimedRoutes.ContainsKey(e.Id)) continue;
                    if (e.Color != "gray") planColors.Add(e.Color);
                }

            // Pasul 1: caută EXACT o culoare necesară pe plan.
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null) continue;
                if (c == "joker") continue;
                if (planColors.Contains(c)) return i;
            }

            // Pasul 2: caută culoarea pe care o AI deja mulți (≥2) — accumulation.
            int? bestSlot = null;
            int bestCount = 0;
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null) continue;
                if (c == "joker") continue;
                int have = counts.GetValueOrDefault(c, 0);
                if (have > bestCount)
                {
                    bestCount = have;
                    bestSlot = i;
                }
            }
            if (bestSlot != null && bestCount >= 2) return bestSlot;

            // Pasul 3: orice non-joker disponibil.
            for (int i = 0; i < game.FaceUpCards.Length; i++)
            {
                var c = game.FaceUpCards[i];
                if (c == null) continue;
                if (c == "joker") continue;
                return i;
            }
            return null;
        }

        // ── Funcții de evaluare a valorii (heuristic) ───────────────────────

        private double ValueOfFaceUpCard(
            string card,
            Dictionary<string, int> planColors,
            RouteEdge? targetEdge,
            Dictionary<string, int> counts,
            GamePlayer ai,
            GameState game)
        {
            // Joker: extrem de util (singura constrângere e că nu poate fi a 2-a
            // tragere — orchestrator-ul gestionează asta).
            if (card == "joker") return 11.0;

            double v = 1.8; // baza pentru orice carte

            // Culoarea exactă a țintei imediate → bonus mare.
            if (targetEdge != null && targetEdge.Color != "gray" && targetEdge.Color == card)
            {
                v = 9.0;
                // Cu cât suntem mai aproape de a claim-ui (deficit mic), cu atât e mai urgent.
                int deficit = ComputeCardDeficit(targetEdge, counts, counts.GetValueOrDefault("joker", 0));
                if (deficit <= 2) v += 3.0;
            }
            // Culoare necesară pe orice plan.
            else if (planColors.TryGetValue(card, out var needed) && needed > 0)
            {
                v = 5.5;
                v += Math.Min(2.0, needed * 0.3); // mai mult necesar → mai valoros
            }
            else
            {
                // Carte de o culoare pe care o AVEM mulți deja → util pentru filler / rute gray.
                int have = counts.GetValueOrDefault(card, 0);
                if (have >= 3) v = 3.0;
            }

            // Penalizare: dacă mâna e deja saturată cu culoarea asta, e redundant.
            int hand = counts.GetValueOrDefault(card, 0);
            if (hand >= 6) v -= 1.5;

            return v;
        }

        private double ValueOfBlindDraw(
            GamePlayer ai,
            List<(DestinationCard dest, int cost, List<RouteEdge> path)> plans,
            Dictionary<string, int> planColors)
        {
            // 2 cărți random. Valoarea așteptată = 2 × util mediu.
            // Cu cât AVEM mai puține cărți, cu atât blind e mai valoros (variety).
            double v = 4.5;
            if (ai.Hand.Count < 4) v += 1.5;
            // Dacă FaceUpCards arată numai joker / culori inutile, blind devine
            // automat mai bun ca alternativă.
            return v;
        }

        private bool ShouldConsiderDestinationDraw(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> openDests,
            List<(DestinationCard dest, int cost, List<RouteEdge> path)> plans)
        {
            // Nu trage destinații dacă jocul e în ultima rundă — nu ai timp să le faci.
            if (game.LastRound) return false;
            // Nu trage dacă ai prea puține piese — drumuri lungi noi ar fi sinucidere.
            if (ai.Pieces < 14) return false;
            // Dacă toate destinațiile sunt completate sau abandonate (nu sunt în plans)
            // ȘI mai ai piese suficiente — ai nevoie de scop nou.
            int activelyPursued = plans.Count;
            int openCount = openDests.Count;
            // Caz 1: toate destinațiile completate (openDests=0) → trage neapărat.
            if (openCount == 0) return true;
            // Caz 2: toate destinațiile rămase sunt ABANDONATE (în openDests dar
            // NU în plans, fiindcă plans le-a exclus când cost > pieces).
            if (openCount > 0 && activelyPursued == 0) return true;
            // Caz 3: 1 destinație ușoară aproape gata + multe piese → poți risca încă una.
            if (openCount <= 1 && ai.Pieces >= 22 && activelyPursued >= 1) return true;
            return false;
        }

        private double ValueOfDestinationDraw(
            GameState game,
            GamePlayer ai,
            List<DestinationCard> openDests,
            List<(DestinationCard dest, int cost, List<RouteEdge> path)> plans)
        {
            // Valoarea așteptată e moderată (3 destinații noi random, max 1-3 ținute).
            double v = 6.5;
            if (openDests.Count == 0) v += 6.0; // urgent: ai rămas fără scop
            if (ai.Pieces >= 22) v += 2.0;       // pot face rute lungi
            if (ai.Pieces < 16) v -= 5.0;        // risc de eșec
            return v;
        }

        /// <summary>
        /// Câte cărți IPOTENICE i-ar lipsi AI-ului pentru a revendica această
        /// rută acum (dacă ar avea pieselele suficiente).  Folosit la prioritizare.
        /// </summary>
        private static int ComputeCardDeficit(
            RouteEdge edge,
            Dictionary<string, int> counts,
            int jokers)
        {
            int seg = edge.Segments;
            if (edge.Color != "gray")
            {
                int have = counts.GetValueOrDefault(edge.Color, 0);
                int deficit = Math.Max(0, seg - have - jokers);
                return deficit;
            }
            else
            {
                // Gray → cu culoarea cea mai abundentă.
                int best = 0;
                foreach (var kv in counts)
                {
                    if (kv.Key == "joker") continue;
                    if (kv.Value > best) best = kv.Value;
                }
                return Math.Max(0, seg - best - jokers);
            }
        }

        /// <summary>Verifică dacă claim-uirea acestei rute închide TOATE rutele pe drumul unui plan.</summary>
        private bool DoesClaimCompleteDestination(
            RouteEdge edge,
            List<(DestinationCard dest, int cost, List<RouteEdge> path)> plans,
            GamePlayer ai,
            GameState game)
        {
            foreach (var p in plans)
                if (DoesClaimCompleteThisPlan(edge, p, ai, game))
                    return true;
            return false;
        }

        private bool DoesClaimCompleteThisPlan(
            RouteEdge edge,
            (DestinationCard dest, int cost, List<RouteEdge> path) plan,
            GamePlayer ai,
            GameState game)
        {
            // Toate rutele de pe drumul planului ar trebui să fie:
            //  - claimate deja de noi, SAU
            //  - exact muchia pe care vrem să o revendicăm acum.
            foreach (var e in plan.path)
            {
                if (e.Id == edge.Id) continue;
                if (!game.ClaimedRoutes.TryGetValue(e.Id, out var info)) return false;
                if (info.PlayerId != ai.ConnectionId) return false;
            }
            return true;
        }

        // ── Dijkstra ──────────────────────────────────────────────────────────

        /// <summary>
        /// Cel mai scurt drum (în număr de segmente) între două orașe, prin rute
        /// neclaimate sau claimate de noi. Costul rutelor noastre = 0, cel al
        /// rutelor neclaimate = segments. Cele claimate de alți jucători sunt
        /// excluse complet.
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
                    int cost;
                    if (game.ClaimedRoutes.TryGetValue(e.Id, out var info))
                    {
                        if (info.PlayerId != ai.ConnectionId) continue;
                        cost = 0;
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

        /// <summary>Destinațiile încă nedeschise (capete neconectate în graful nostru).</summary>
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
                var bestColor = "";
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
                var useColor = Math.Min(bestCount, seg);
                var useJoker = seg - useColor;
                return new AiClaimRoute(edge.Id, bestColor, useColor, useJoker);
            }
        }
    }
}
