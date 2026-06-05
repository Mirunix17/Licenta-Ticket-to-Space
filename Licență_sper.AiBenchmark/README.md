# Licență_sper.AiBenchmark

Cadru de evaluare empirică a AI-urilor din proiectul *Ticket to Space*. Rulează partide simulate „headless" (fără SignalR, fără UI, fără delay-uri artificiale) între diferite strategii și exportă rezultatele într-un CSV pentru analiză.

## Scopul

Lucrarea de licență include o componentă de AI bazată pe euristică (planificare cu Dijkstra + funcție de utilitate). Pentru a justifica empiric această alegere și a verifica eficiența ei, executăm trei tipuri de experimente:

1. **Self-play** (4 instanțe identice ale euristicii) — măsoară varianță, echitate pozițională, lipsa bug-urilor.
2. **Vs. baseline-uri** (Random, Greedy) — măsoară valoarea adăugată față de strategii naive.
3. **Ablații** (versiuni ale euristicii cu componente dezactivate) — măsoară contribuția fiecărei componente.
4. **Variante candidate** (Tuned, Aggressive, Defensive) — explorează dacă există o variantă mai bună decât cea curentă.

## Strategii incluse

| Strategie | Descriere | Rol |
|---|---|---|
| `Heuristic` | Algoritmul de producție din `AiPlayerService` (Dijkstra + valoare-bazată). | Referință |
| `Random` | Alege uniform aleator dintre acțiunile **legale**. | Baseline minim |
| `Greedy` | Revendică mereu ruta cea mai lungă posibilă. Ignoră destinațiile. | Baseline rezonabil |
| `Heuristic_NoDestPlan` | Euristic fără bonusurile pentru planificare destinații. | Ablație |
| `Heuristic_NoEndgame` | Euristic fără bonusurile de endgame. | Ablație |
| `Heuristic_NoJokerCost` | Euristic care nu penalizează cheltuirea de jokeri. | Ablație |
| `Heuristic_Tuned` | Ponderi reglate manual (intuiție + teoria jocului). | Variantă candidată |
| `Heuristic_Aggressive` | Trage cărți de destinație mai des și mai târziu. | Variantă candidată |
| `Heuristic_Defensive` | Blochează adversarii pe rute scurte din zone „hot". | Variantă candidată |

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

# Full (~2-3 ore, 1000 partide/configurație) — pentru CSV-ul final al lucrării
dotnet run --project Licență_sper.AiBenchmark -c Release -- full

# Numeric explicit
dotnet run --project Licență_sper.AiBenchmark -c Release -- 100
```

### Argumente CLI

| Argument | Efect |
|---|---|
| `<mode>` | `smoke` / `quick` / `medium` / `full` / `<număr>`. Default: `quick`. |
| `--scenario=<substr>` | Rulează doar scenariile care conțin acest substring. Ex: `--scenario=ablation`. |
| `--out=<dir>` | Directorul de output pentru CSV. Default: `Licență_sper.AiBenchmark/Output/`. |

### Exemple

```pwsh
# Doar ablațiile, full
dotnet run --project Licență_sper.AiBenchmark -c Release -- full --scenario=ablation

# Doar self-play, în alt folder
dotnet run --project Licență_sper.AiBenchmark -c Release -- medium --scenario=self --out=C:\Tmp\BenchOut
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

Pentru scenariile de self-play, se afișează în plus **bias-ul pozițional** (procent de victorii per scaun).

## Cum interpretezi rezultatele pentru lucrare

### 1. „AI-ul euristic merită complexitatea?" — citește `1H-vs-1G` și `1H-vs-3G`

Dacă `Heuristic` bate `Greedy` cu o marjă semnificativă (e.g. win rate ≥65% în head-to-head, ≥70% în 1-vs-3), atunci **componenta de planificare a destinațiilor (Dijkstra) adaugă valoare măsurabilă**.

Citat sugerat pentru lucrare:

> „În 1000 de partide head-to-head Heuristic vs Greedy, rata de câștig a euristicii a fost de X%, cu scor mediu +Y puncte. Diferența vine din destinațiile completate (+Z pct în medie), confirmând că planificarea bazată pe Dijkstra justifică complexitatea suplimentară a algoritmului."

### 2. „Care componentă a euristicii este cea mai importantă?" — citește scenariile `ablation-*`

Compară scorul mediu al `Heuristic` vs `Heuristic_NoDestPlan` (etc.). Cu cât diferența este mai mare, cu atât componenta respectivă este mai esențială.

### 3. „Există o variantă mai bună?" — citește `improved-*`

Pentru fiecare variantă candidată, verifică dacă are scor mediu și win rate strict mai bune decât `Heuristic`. Dacă DA, este o îmbunătățire posibilă (validează pe `full` înainte de a o adopta în producție). Dacă NU, scrie în lucrare că ai testat empiric variante alternative și ai confirmat că versiunea curentă este (cvasi-)optimă în spațiul de design explorat.

### 4. „Există bias pozițional?" — citește `self-4H` la secțiunea „Seat bias"

Dacă scaunul 1 câștigă semnificativ mai des decât scaunul 4 (e.g. 30% vs 18%), există un avantaj de pornire — important de menționat ca limitare a jocului.

## Reproducibilitate

Toate rngs folosesc seed-uri deterministe pornind de la 42. **Aceeași rulare va produce exact aceleași rezultate** atâta timp cât codul AI nu s-a modificat. Pentru a regenera CSV-urile lucrării după modificări:

```pwsh
dotnet run --project Licență_sper.AiBenchmark -c Release -- full
```

## Smoke tests (xUnit)

Proiectul `Licență_sper.Tests` conține teste rapide de regresie. Rulează:

```pwsh
dotnet test Licență_sper.Tests/Licență_sper.Tests.csproj
```

Aceste teste verifică:
- Nicio configurație nu intră în loop infinit.
- Toate AI-urile produc scoruri valide și rang-uri corecte.
- Greedy bate Random în ≥70% din meciuri (sanity check).
- Heuristic bate Random în ≥80% din meciuri 1-vs-3 (sanity check).
- Ablația `NoDestPlan` scade scorul mediu față de full Heuristic (validare ipoteză).

## Note tehnice

- O partidă durează ~50-100 ms pe CPU modern (vs ~10-20 minute în producție cu delay-uri artificiale).
- Total `full` benchmark: ~17 scenarii × 1000 partide ≈ 17000 partide ≈ 25-30 minute pe Ryzen 5 / i5.
- AI-ul folosit este **identic** cu cel din producție (`AiPlayerService` referențiat direct).
- Întârzierile UX din `RunAiTurn` din `GameHub` (10-20s sleep) NU se aplică aici — sunt strict pentru perceperea în interfața utilizatorului.

## Limitări cunoscute

- Niciuna dintre strategii nu „știe" mâinile sau destinațiile adversarilor (informație ascunsă completă, ca în jocul real).
- Defensive face inferențe slabe pe baza claim-urilor publice ale adversarilor; rezultatul evaluării (vezi `improved-Defensive`) va decide dacă această abordare merită promovată în producție.
- Variantele „tuned" folosesc ponderi alese pe baza intuiției. O îmbunătățire viitoare ar fi un grid search automat sau coordonată Bayesian optimization a ponderilor.
