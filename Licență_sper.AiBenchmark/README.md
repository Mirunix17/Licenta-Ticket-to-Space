# Licență_sper.AiBenchmark

Cadru de evaluare empirică a AI-ului din proiectul *Ticket to Space*. Rulează partide simulate „headless" (fără SignalR, fără UI, fără delay-uri artificiale) între strategiile descrise în documentație și exportă rezultatele într-un CSV pentru analiză.

## Scopul

Componenta de AI a aplicației este bazată pe euristică (planificare cu Dijkstra + funcție de utilitate). Pentru a justifica empiric această alegere, comparăm AI-ul de producție cu două baseline-uri naïve (Random și Greedy) în cele 5 scenarii din Anexa „Cadrul de evaluare empirică".

## Strategii incluse

| Strategie | Descriere | Rol |
|---|---|---|
| `Heuristic` | Algoritmul de producție din `AiPlayerService` (Dijkstra + scoring euristic ponderat). | Referință absolută |
| `Random` | Alege uniform aleator dintre acțiunile **legale**. | Baseline minim |
| `Greedy` | Revendică mereu ruta cea mai lungă posibilă. Ignoră destinațiile. | Baseline rezonabil |

## Configurațiile rulate

Cele 5 scenarii din documentație:

| Cod | Setup |
|---|---|
| `1H-vs-1R` | 1 Heuristic vs 1 Random — head-to-head |
| `1H-vs-1G` | 1 Heuristic vs 1 Greedy — head-to-head |
| `1H-vs-3R` | 1 Heuristic vs 3 Random — asimetric |
| `1H-vs-3G` | 1 Heuristic vs 3 Greedy — asimetric |
| `2H-vs-2G` | 2 Heuristic + 2 Greedy — mixt |

## Rulare

### Compilare

```pwsh
dotnet build Licență_sper.AiBenchmark/Licență_sper.AiBenchmark.csproj -c Release
```

### Moduri de execuție

```pwsh
# Smoke test (~1 minut)
dotnet run --project Licență_sper.AiBenchmark -c Release -- smoke

# Quick (~5 minute, 50 partide/configurație) — RECOMANDAT pentru iterație
dotnet run --project Licență_sper.AiBenchmark -c Release -- quick

# Medium (~30 minute, 250 partide/configurație)
dotnet run --project Licență_sper.AiBenchmark -c Release -- medium

# Full (~1 oră, 1000 partide/configurație) — pentru CSV-ul final al lucrării
dotnet run --project Licență_sper.AiBenchmark -c Release -- full

# Numeric explicit
dotnet run --project Licență_sper.AiBenchmark -c Release -- 100
```

### Argumente CLI

| Argument | Efect |
|---|---|
| `<mode>` | `smoke` / `quick` / `medium` / `full` / `<număr>`. Default: `quick`. |
| `--scenario=<substr>` | Rulează doar scenariile care conțin acest substring. Ex: `--scenario=3R`. |
| `--out=<dir>` | Directorul de output pentru CSV. Default: `Licență_sper.AiBenchmark/Output/`. |

### Exemple

```pwsh
# Doar 1H-vs-3R, full
dotnet run --project Licență_sper.AiBenchmark -c Release -- full --scenario=3R

# Toate cele 5, în alt folder
dotnet run --project Licență_sper.AiBenchmark -c Release -- medium --out=C:\Tmp\BenchOut
```

## Output

### CSV (`Output/results_YYYYMMDD_HHMMSS.csv`)

O linie pe (partidă × jucător), cu coloanele:

```
match_id, config, seed, player_count, seat, strategy, rank, won,
final_score, base_points, route_points,
destinations_total, destinations_completed, completion_rate,
routes_claimed, pieces_used, turns_played,
draw_card_actions, claim_actions, draw_destinations_actions,
total_match_turns, duration_ms, last_round_trigger_seat, aborted
```

### Tabele de sumar în consolă

Pentru fiecare scenariu și pentru ansamblu, se afișează:
- Numărul de partide jucate / câștigate per strategie
- Win rate (%)
- Scor mediu, median, deviație standard, min, max
- Rangul mediu
- Rata de completare a destinațiilor (%)

## Reproducibilitate

Toate rngs folosesc seed-uri deterministe pornind de la 42. **Aceeași rulare va produce exact aceleași rezultate** atâta timp cât codul AI nu s-a modificat. Pentru a regenera CSV-urile lucrării după modificări:

```pwsh
dotnet run --project Licență_sper.AiBenchmark -c Release -- full
```

## Smoke tests (xUnit)

Proiectul `Licență_sper.Tests` conține teste rapide de regresie:

```pwsh
dotnet test Licență_sper.Tests/Licență_sper.Tests.csproj
```

Acestea verifică:
- Nicio configurație nu intră în loop infinit.
- Toate AI-urile produc scoruri valide și rang-uri corecte.
- Greedy bate Random în ≥70% din meciuri (sanity check).
- Heuristic bate Random în ≥80% din meciuri 1-vs-3 (sanity check).

## Note tehnice

- O partidă durează ~50-100 ms pe CPU modern (vs ~10-20 minute în producție cu delay-uri artificiale).
- Total `full` benchmark: 5 scenarii × 1000 partide ≈ 5000 partide ≈ 10-15 minute pe Ryzen 5 / i5.
- AI-ul folosit este **identic** cu cel din producție (`AiPlayerService` referențiat direct).
- Întârzierile UX din `RunAiTurn` din `GameHub` (10-20s sleep) NU se aplică aici — sunt strict pentru perceperea în interfața utilizatorului.

## Limitări cunoscute

- Niciuna dintre strategii nu „știe" mâinile sau destinațiile adversarilor (informație ascunsă completă, ca în jocul real).
- Random și Greedy sunt singurele baseline-uri evaluate; comparații cu strategii MCTS / ISMCTS sunt menționate în secțiunea de dezvoltări viitoare a lucrării.
