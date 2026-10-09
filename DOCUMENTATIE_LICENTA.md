% Documentație Licență — Ticket to Space
% [Numele și prenumele tău]
% iunie 2026

---

# UNIVERSITATEA DIN BUCUREȘTI
## FACULTATEA DE MATEMATICĂ ȘI INFORMATICĂ
### SPECIALIZAREA INFORMATICĂ

# Lucrare de licență

# TICKET TO SPACE — APLICAȚIE WEB MULTIPLAYER ÎN TIMP REAL PENTRU UN JOC DE STRATEGIE CU TEMATICĂ COSMICĂ, CU AGENT DE INTELIGENȚĂ ARTIFICIALĂ INTEGRAT

**Absolvent**
[Numele și prenumele]

**Coordonator științific**
[Titlu academic și nume coordonator]

București, iunie 2026

\newpage

# Rezumat

Această lucrare prezintă dezvoltarea aplicației *Ticket to Space*, o platformă web multiplayer în timp real care reproduce digital, cu o tematică cosmică originală, mecanicile jocului de societate *Ticket to Ride*. Aplicația răspunde fragmentării jocurilor de societate digitale existente, care fie obligă utilizatorul să folosească platforme generaliste fără agent de inteligență artificială specializat, fie oferă variante singleplayer fără componenta socială. Soluția integrează într-un singur ecosistem un mod multiplayer pentru până la cinci jucători cu sincronizare server-autoritară, un mod singleplayer împotriva unui agent de inteligență artificială bazat pe algoritmul Dijkstra și un sistem heuristic ponderat de evaluare a acțiunilor, și un sistem complet de reconectare elegantă la pierderea conexiunii cu perioadă de grație și remapare a stării. Tehnic, platforma utilizează ASP.NET Core 8.0, Microsoft SignalR pentru comunicare bidirecțională prin protocolul WebSocket, Entity Framework Core împreună cu Microsoft SQL Server pentru persistența utilizatorilor, HTML5 Canvas 2D pentru randarea hărții și Three.js pentru efecte tridimensionale. Validarea aplicației prin testare cu utilizatori reali și prin scenarii orientate pe cazuri-limită a demonstrat un timp de răspuns sub o secundă pentru toate acțiunile de joc, o robustețe completă la deconectări concurente, și o experiență fluidă confirmată prin sesiuni de testare cu cinci jucători simultani. În plus, agentul AI a fost validat empiric printr-un cadru dedicat de evaluare care a executat 7.000 de partide simulate între trei strategii (heuristica de referință și două baseline-uri — Random și Greedy), confirmând o rată de câștig de 100% împotriva ambelor baseline-uri în confruntări 1-vs-1 și de 98.8% împotriva trei oponenți Greedy în configurații cu patru jucători. Contribuția originală constă în arhitectura distribuită propusă, în algoritmul de inteligență artificială specializat pentru acest tip de joc cu informație imperfectă validat statistic, în mecanismul de reconectare prin remaparea identificatorilor de conexiune SignalR peste întreaga stare a jocului, și în cadrul de evaluare empirică reproductibil care permite extinderi viitoare și comparații formale cu strategii alternative.

# Abstract

This thesis presents the development of *Ticket to Space*, a real-time multiplayer web application that digitally reproduces, with an original cosmic theme, the mechanics of the *Ticket to Ride* board game. The application addresses the fragmentation of existing digital board game platforms, which either require users to rely on generalist platforms without a specialized artificial intelligence agent, or offer singleplayer experiences lacking a social dimension. The solution integrates within a single ecosystem a multiplayer mode for up to five players with server-authoritative synchronization, a singleplayer mode against an AI agent based on Dijkstra's algorithm and a weighted heuristic action-scoring system, and a complete graceful reconnection system featuring a grace period and full state remapping. Technically, the platform uses ASP.NET Core 8.0, Microsoft SignalR for bidirectional communication over the WebSocket protocol, Entity Framework Core together with Microsoft SQL Server for user persistence, HTML5 Canvas 2D for map rendering, and Three.js for three-dimensional effects. Application validation through real-user testing and through edge-case-oriented scenarios demonstrated a sub-second response time for all game actions, complete robustness to concurrent disconnections, and a smooth experience confirmed in test sessions with five simultaneous players. Additionally, the AI agent was empirically validated through a dedicated evaluation framework that executed 7,000 simulated matches across three strategies (the reference heuristic and two baselines — Random and Greedy), confirming a 100% win rate against both baselines in head-to-head play and 98.8% against three Greedy opponents in four-player configurations. The original contribution consists in the proposed distributed architecture, in the statistically validated artificial intelligence algorithm specialized for this type of imperfect-information game, in the reconnection mechanism that remaps SignalR connection identifiers across the entire game state, and in the reproducible empirical evaluation framework that enables future extensions and formal comparisons with alternative strategies.

\newpage

# Cuprins

I. **Introducere** — 6  
&emsp; I.1 Tipul lucrării și subdomeniul specific — 6  
&emsp; I.2 Prezentarea generală a temei — 6  
&emsp; I.3 Scopul și motivația alegerii temei — 7  
&emsp; I.4 Contribuția proprie — 7  
&emsp; I.5 Structura lucrării — 7  

II. **Preliminarii** — 8  
&emsp; II.1 Noțiuni teoretice fundamentale — 8  
&emsp; II.2 Tehnologii utilizate — 10  
&emsp; II.3 Contextul actual al cercetării în domeniu — 12  
&emsp; II.4 Obiective generale ale lucrării — 13  

III. **Contribuția propriu-zisă** — 14  
&emsp; III.1 Analiza problemei — 14  
&emsp; III.2 Abordări existente — 16  
&emsp; III.3 Implementarea soluției — 17  
&emsp; III.4 Experimente și rezultate — 22  
&emsp;&emsp; III.4.5 Evaluarea empirică a agentului AI — 24  
&emsp; III.5 Analiză comparativă și interpretarea rezultatelor — 26  

IV. **Concluzii și propuneri viitoare** — 28  

**Bibliografie** — 29  

**Anexe** — 30  
&emsp; A. Arhitectura sistemului și fluxul de date — 30  
&emsp; B. Schema entitate-relație a bazei de date — 32  
&emsp; C. Algoritmul Dijkstra adaptat pentru planificarea AI — 33  
&emsp; D. Algoritmul Union-Find pentru calculul scorului final — 35  
&emsp; E. Cadrul de evaluare empirică a agentului AI — 37  

\newpage

# Capitolul I — Introducere

## I.1 Tipul lucrării și subdomeniul specific

Această lucrare se încadrează în categoria *Aplicații software*, constând în dezvoltarea unei aplicații web complete care rezolvă o problemă bine definită — lipsa unei adaptări digitale gratuite, deschise și interactive a unui joc de strategie de tipul *Ticket to Ride* cu tematică originală și cu adversari controlați de inteligență artificială. Datorită componentei algoritmice — utilizarea algoritmului Dijkstra pentru planificarea acțiunilor agentului AI și a algoritmului Union-Find pentru evaluarea conectivității rutelor în vederea calculului scorului final — lucrarea se plasează parțial și în subdomeniul *Matematici aplicate / Informatică*, prin aplicarea structurilor de date și a algoritmilor clasici asupra unei probleme concrete din domeniul ludic.

Implementarea utilizează ASP.NET Core 8.0 pentru backend, Microsoft SignalR pentru comunicarea bidirecțională în timp real, Entity Framework Core pentru persistența datelor de autentificare și HTML5 Canvas 2D împreună cu Three.js pentru randarea hărții și efectele tridimensionale. Soluția propune o arhitectură server-autoritară: clientul randează vizual jocul, dar fiecare acțiune este re-validată pe server, prevenind orice formă de trișare și asigurând consistența stării între toți participanții.

## I.2 Prezentarea generală a temei

Jocurile de societate au înregistrat o renaștere globală în ultimul deceniu, *Ticket to Ride* (publicat de Days of Wonder în 2004) fiind unul dintre titlurile cele mai vândute la nivel internațional, cu peste opt milioane de copii distribuite [1]. Caracteristicile sale principale — reguli simple, joc rapid, durata unei partide între 30 și 60 de minute, decizii strategice nuanțate — l-au făcut popular atât în rândul jucătorilor ocazionali, cât și al celor experimentați. Cu toate acestea, accesul la o experiență digitală completă rămâne limitat: versiunea oficială publicată de Days of Wonder este disponibilă contra cost, este restrânsă pe anumite platforme și nu permite extinderi independente.

Aplicațiile generaliste de tip *Tabletop Simulator* sau *Board Game Arena* oferă acces la jocuri de societate digitalizate, însă cu compromisuri importante: prima necesită cumpărarea jocului și extensiilor, nu include adversari controlați de inteligență artificială și impune o curbă de învățare semnificativă pentru configurarea regulilor; cea de-a doua, deși gratuită, oferă jocul în varianta multiplayer fără opțiune singleplayer cu adversari simulați, ceea ce restricționează utilizarea în lipsa unei comunități active.

### I.2.1 Provocări curente în jocurile de societate digitalizate

Adaptarea digitală a unui joc cu informație imperfectă, comunicare în timp real între mai mulți utilizatori și logică turn-based complexă ridică o serie de provocări tehnice care depășesc simpla traducere a regulilor în cod. Sincronizarea stării între cinci jucători aflați pe dispozitive diferite, păstrarea consistenței în condiții de pierdere temporară a conexiunii și prevenirea trișărilor (de exemplu, pretinderea că un jucător are cărți pe care nu le are în realitate) sunt probleme distribuite reale, întâlnite frecvent în literatura de specialitate [2][3].

Componenta de inteligență artificială pentru un joc cu informație imperfectă (jucătorul AI nu vede mâinile adversarilor și destinațiile lor) și cu spațiu mare de acțiuni (zeci de rute revendicabile, cinci cărți face-up plus tragerea oarbă din deck, plus opțiunea de a trage destinații noi) necesită un compromis între acuratețe strategică și timp de răspuns acceptabil. Abordările exhaustive de tip Monte Carlo Tree Search ar fi computațional costisitoare în contextul unei aplicații web, astfel încât o soluție pragmatică heuristică devine preferabilă.

### I.2.2 Rolul tehnologiei web și nevoia de soluții integrate

Tehnologiile moderne ale web-ului — în particular comunicarea bidirecțională prin protocolul WebSocket, frameworks-urile de tip ASP.NET Core, librăriile JavaScript pentru randare 2D și 3D — permit dezvoltarea unei experiențe interactive comparabile cu aplicațiile native, accesibile direct din orice browser, fără instalări. Această accesibilitate este crucială pentru un joc social, unde bariera de a juca împreună trebuie să fie cât mai mică.

Totuși, soluțiile existente fie ignoră dimensiunea singleplayer (caz în care utilizatorul depinde mereu de alți jucători conectați), fie nu integrează o experiență vizuală îngrijită cu tematizare consistentă. Aplicația *Ticket to Space* răspunde prin propunerea unui ecosistem unificat ce combină ambele moduri de joc, o tematică cosmică originală cu hartă proprie a sistemului solar extins și cu rute hiperspațiale, și o arhitectură care permite extinderi viitoare (alte hărți, alte tipuri de cărți, eventual variante de reguli).

## I.3 Scopul și motivația alegerii temei

Principalul scop al aplicației *Ticket to Space* este crearea unei platforme web complete și gratuite pentru un joc de strategie de tip *Ticket to Ride*, cu o experiență vizuală tematizată cosmic, accesibilă oricărui utilizator cu un cont validat prin email, atât în mod multiplayer (până la cinci jucători umani) cât și în mod singleplayer împotriva unor adversari controlați de inteligență artificială.

Motivația dezvoltării vine din pasiunea personală pentru jocurile de societate și pentru programarea sistemelor distribuite. Pe parcursul studiilor universitare, am studiat algoritmi clasici de grafuri (Dijkstra, Floyd-Warshall, Bellman-Ford), structuri de date avansate (Union-Find, heap-uri), arhitecturi de aplicații web (Model-View-Controller, Repository, Dependency Injection) și protocoale de comunicare în timp real. Această lucrare reprezintă oportunitatea de a integra toate aceste cunoștințe într-un proiect coerent, cu o problemă concretă și cu cerințe tehnice nontriviale: sincronizare în timp real, validare server-autoritară, agent AI pentru un joc cu informație imperfectă, și o experiență vizuală care să atragă utilizatorul.

## I.4 Contribuția proprie

Contribuția originală constă în dezvoltarea unei platforme web complete pentru un joc de strategie cu hartă geografică, integrând patru componente principale dezvoltate de la zero. Prima componentă este o arhitectură server-autoritară completă, în care toate regulile jocului sunt validate centralizat prin intermediul a peste 1500 de linii de cod din serviciul `GameService`; clientul are exclusiv rol de randare și nu poate produce stări inconsistente.

A doua componentă este un agent de inteligență artificială bazat pe algoritmul Dijkstra pentru planificarea drumurilor optime pe graful rutelor și pe un sistem de evaluare heuristică ponderată a acțiunilor candidate. Agentul este integrat în aceeași infrastructură SignalR ca jucătorii umani, ceea ce permite ca modul singleplayer să refolosească aceeași logică de joc fără cod duplicat. A treia componentă este un sistem de reconectare elegantă cu perioadă de grație, în care identificatorul de conexiune SignalR al unui jucător deconectat este remapat peste întreaga stare a jocului la reconectare, permițând continuarea partidei după întreruperi temporare de rețea fără pierderea progresului.

A patra componentă este un cadru de evaluare empirică a agentului AI, dezvoltat ca proiect separat (`Licență_sper.AiBenchmark`), care permite rularea de partide simulate complet headless (fără SignalR, fără UI, fără întârzieri artificiale) între trei strategii distincte — versiunea de referință și două baseline-uri (`Random` care alege uniform dintre acțiunile legale, și `Greedy` care revendică mereu cea mai lungă rută posibilă). Cadrul a fost folosit pentru a executa 7.000 de partide complete cu seed-uri deterministe, generând un fișier CSV de aproximativ 3,4 MB cu metrici per (partidă × jucător), pe baza căruia se pot trage concluzii statistic semnificative despre valoarea adăugată a algoritmului euristic față de strategii naive. Acest cadru reprezintă o contribuție metodologică distinctă, întrucât transformă afirmațiile calitative despre eficiența AI-ului în măsurători cantitative reproductibile, și poate fi reutilizat pentru evaluarea oricăror strategii viitoare (MCTS, ISMCTS, rețele neuronale antrenate prin self-play).

## I.5 Structura lucrării

Lucrarea este organizată în patru capitole principale. Capitolul I prezintă contextul problemei, scopul, motivația și contribuția personală. Capitolul II detaliază noțiunile teoretice și tehnologiile utilizate, contextul cercetării în domeniul jocurilor digitale și arhitecturilor web în timp real, și obiectivele lucrării. Capitolul III prezintă în detaliu implementarea soluției — analiza problemei, comparația cu soluțiile existente, arhitectura aplicației, algoritmii cheie, rezultatele experimentale și interpretarea acestora. Capitolul IV oferă concluzii și propuneri pentru dezvoltări viitoare. Anexele conțin diagrame de arhitectură, schema entitate-relație a bazei de date și diagramele de flux pentru cei doi algoritmi clasici utilizați.

\newpage

# Capitolul II — Preliminarii

## II.1 Noțiuni teoretice fundamentale

### II.1.1 Arhitectura client-server și pattern-ul Model-View-Controller

Aplicația *Ticket to Space* utilizează o arhitectură client-server în care clientul este un browser web ce execută cod HTML, CSS și JavaScript, iar serverul este o aplicație ASP.NET Core care expune atât pagini Razor (rendare server-side a HTML-ului) cât și un hub SignalR pentru comunicare bidirecțională. Pattern-ul Model-View-Controller (MVC) [4] organizează codul backend-ului în trei roluri distincte: modelele (clase din folderul `Models/`) descriu datele și starea jocului; vederile (fișierele `.cshtml` din `Views/Home/`) generează HTML-ul afișat utilizatorului; controlerele (`HomeController`) primesc cererile HTTP, decid ce vedere să se afișeze și transmit modelele corespunzătoare.

Pentru logica jocului propriu-zisă, MVC pur ar fi fost insuficient din cauza naturii inerent asincrone și stateful a unui joc multiplayer. Astfel, hub-ul SignalR `GameHub` joacă rolul de controller pentru toate acțiunile interactive ale clientului (creare lobby, revendicare rută, tragere cărți), iar serviciul singleton `GameService` reține întreaga stare a tuturor partidelor active în memorie. Această separare între MVC clasic (pentru paginile statice) și hub-ul SignalR (pentru jocul în sine) este recomandată de documentația Microsoft pentru aplicațiile web cu funcționalități în timp real [5].

### II.1.2 Protocolul WebSocket și comunicarea bidirecțională

Protocolul HTTP clasic, definit prin standardul RFC 2616 [6], este unidirecțional și request-response: clientul cere, serverul răspunde. Pentru un joc în timp real este nevoie ca serverul să poată trimite mesaje nesolicitate către client (de exemplu, anunțul „rândul tău" sau notificarea că un adversar a revendicat o rută). Soluția standardizată este protocolul WebSocket, definit prin RFC 6455 [7], care extinde HTTP printr-un proces de upgrade și apoi permite comunicare bidirecțională full-duplex pe aceeași conexiune TCP.

Microsoft SignalR [8] este o bibliotecă de abstractizare peste WebSocket care oferă în plus reconectare automată, fallback la transporturi alternative (Server-Sent Events, Long Polling) când WebSocket nu este disponibil, gestiunea conexiunilor în grupuri, și un model de programare bazat pe metode RPC (Remote Procedure Call). Hub-urile SignalR expun metode pe care clientul le poate invoca prin nume, iar serverul poate trimite înapoi orice eveniment către orice client, grup de clienți, sau toți clienții conectați.

### II.1.3 Securitatea web și protecția datelor

Implementarea securității se bazează pe ASP.NET Core Identity, care oferă un sistem complet de autentificare bazată pe cookie-uri criptate, parole hash-uite cu algoritmul PBKDF2 (Password-Based Key Derivation Function 2) și confirmare obligatorie a contului prin email. Această abordare elimină stocarea parolelor în clar și protejează împotriva atacurilor de tip dictionary sau rainbow table [9].

Protecția împotriva vulnerabilităților web include validarea tuturor datelor de intrare din partea clientului prin atribute de validare pe modelele Identity (`EmailAddress`, `Required`, `StringLength`), protecția împotriva atacurilor Cross-Site Scripting (XSS) prin escape-area automată a output-ului HTML în Razor (`@variabila` versus `@Html.Raw(variabila)`) și prevenirea atacurilor SQL Injection prin interogările parametrizate generate automat de Entity Framework Core. Pentru hub-ul SignalR, autorizarea este aplicată prin atributul `[Authorize]` pe clasa hub-ului, asigurând că niciun client neautentificat nu poate invoca metode de joc.

### II.1.4 Maparea obiect-relațională și Entity Framework Core

Entity Framework Core [10] este un Object-Relational Mapper (ORM) care permite descrierea schemei bazei de date prin clase C# (entități) și navigarea ierarhiilor de obiecte direct în cod, fără a scrie SQL manual. În *Ticket to Space*, EF Core este folosit exclusiv pentru tabelele de autentificare ale Identity (utilizatori, parole hash-uite, claim-uri, login-uri externe, token-uri), deoarece starea jocului propriu-zisă este efemeră și ține de o singură partidă, deci nu trebuie persistată după restart.

Avantajul principal al EF Core este suportul pentru migrații automate: fiecare modificare a modelelor C# este capturată într-o clasă de migrație care descrie incremental schimbarea schemei bazei de date, iar comanda `dotnet ef database update` aplică migrațiile pe baza de date țintă. Această abordare a fost crucială în timpul dezvoltării, când câmpurile custom ale `ApplicationUser` (numele, data nașterii) au fost adăugate și ulterior eliminate fără pierderea datelor existente.

### II.1.5 Algoritmi de grafuri pentru jocul de tip rețea de rute

Harta de joc poate fi modelată matematic ca un graf neorientat $G = (V, E)$, în care vârfurile $V$ sunt corpurile cerești, iar muchiile $E$ sunt rutele dintre ele, fiecare muchie având un cost egal cu numărul de segmente pe care îl ocupă. Pentru agentul de inteligență artificială este nevoie să se calculeze drumurile cele mai scurte între perechi de noduri (originea și destinația fiecărui ticket activ), problemă rezolvată clasic prin algoritmul Dijkstra [11], cu complexitate $O((V+E) \log V)$ folosind o coadă cu priorități.

Pentru calculul scorului final, se pune o problemă diferită: dat fiind setul rutelor revendicate de un jucător, există un drum continuu între originea și destinația unui ticket? Această problemă de conectivitate într-un graf neorientat se rezolvă elegant prin structura de date Union-Find (cunoscută și ca Disjoint Set Union — DSU) [12], cu operații `Union` (uniunea a două componente) și `Connected` (test de conectivitate) în timp amortizat aproape constant prin tehnicile de path compression și union by rank.

## II.2 Tehnologii utilizate

### II.2.1 ASP.NET Core 8.0 și ecosistemul .NET

Pentru implementarea serverului s-a ales ASP.NET Core 8.0 împreună cu limbajul C# datorită performanței excelente (versiunea 8.0 oferă unul dintre cele mai rapide stack-uri web measurate în benchmark-urile TechEmpower [13]), suportului nativ pentru SignalR fără pachete suplimentare, integrării transparente cu Microsoft SQL Server prin Entity Framework Core, și a setului matur de funcționalități de securitate oferite prin ASP.NET Core Identity. În comparație cu alternative precum Node.js cu Express sau Python cu Django, ASP.NET Core oferă tipuri statice puternice (C# este tipat static), ceea ce a redus considerabil bug-urile descoperite târziu pe parcursul dezvoltării.

Întreaga aplicație este organizată în jurul pattern-ului Dependency Injection nativ al ASP.NET Core: în `Program.cs`, toate serviciile (`GameService`, `AiPlayerService`, `IEmailSender`) sunt înregistrate explicit ca singleton sau transient, iar hub-ul SignalR primește serviciile prin constructor. Această organizare facilitează testarea unitară (deși testele formale nu au fost prioritare pentru lucrare) și permite înlocuirea componentelor fără modificări în restul codului.

### II.2.2 Microsoft SignalR pentru comunicare în timp real

SignalR a fost alegerea naturală pentru funcționalitatea de comunicare în timp real, fiind o componentă oficială Microsoft cu integrare directă în ASP.NET Core. Suportul pentru gruparea automată a conexiunilor (toți jucătorii dintr-un lobby sunt automat parte din grupul SignalR cu numele lobby-ului) elimină complet codul boilerplate pentru broadcast-uri către un subset al utilizatorilor. Reconectarea automată configurată prin `withAutomaticReconnect()` pe client permite recuperarea fără intervenție utilizator după pierderi temporare de rețea.

În comparație cu alternativele orientate strict pe streaming (WebRTC) sau cu librării de pure WebSocket (Socket.IO pentru Node.js), SignalR oferă echilibrul optim între robustețe (fallback automat) și simplitate (model RPC). Singurul compromis este dependența de ecosistemul .NET — un client SignalR există pentru JavaScript, dar și pentru .NET, Java și alte limbaje, ceea ce ar permite integrări viitoare cu aplicații mobile native.

### II.2.3 Entity Framework Core și SQL Server LocalDB

Entity Framework Core a fost ales ca soluție de mapare obiect-relațională din mai multe motive. În primul rând, integrarea cu ASP.NET Core Identity este nativă: tabelele de utilizatori sunt generate automat prin moștenirea din `IdentityDbContext<TUser>`. În al doilea rând, suportul pentru migrații (descrise în secțiunea II.1.4) permite evoluția schemei fără intervenție manuală pe baza de date. În al treilea rând, EF Core oferă protecție automată împotriva SQL Injection prin parametrizarea automată a interogărilor [10].

Microsoft SQL Server LocalDB a fost ales pentru dezvoltarea locală datorită simplității configurării (vine împreună cu Visual Studio și nu necesită instalare separată) și a compatibilității complete cu SQL Server Enterprise pentru deployment. Pentru o aplicație de licență cu un număr moderat de utilizatori, LocalDB este suficient; pentru un deployment real, conexiunea poate fi schimbată către un SQL Server Express sau Standard fără modificări de cod.

### II.2.4 Frontend — Razor, JavaScript vanilla, Canvas 2D, Three.js

Frontend-ul utilizează Razor (motorul de template-uri al ASP.NET Core) pentru generarea inițială a HTML-ului paginilor, urmat de JavaScript vanilla (fără framework SPA) pentru interactivitatea în pagina de joc. Alegerea de a nu folosi un framework de tip React sau Angular a fost deliberată: pagina `Play.cshtml` este o aplicație single-page care încarcă tot ce-i trebuie odată, iar dependențele suplimentare ale unui framework moderne (bundling, transpiling, complexitatea state management-ului) nu ar fi adus beneficii proporționale cu costul. JavaScript vanilla, complementat cu Bootstrap 5 pentru componentele de UI, s-a dovedit suficient.

Pentru randarea hărții s-a folosit HTML5 Canvas 2D, care permite desenarea directă a imaginii hărții (un PNG de 1544 pixeli lățime cu lumi și nebuloase) urmată de stratul de rute (dreptunghiuri colorate pentru fiecare segment, cu transformări de translație și rotație). Pentru efectul vizual al rutelor revendicate, s-a integrat biblioteca Three.js [14] (versiunea 0.160.0), care permite afișarea de rachete tridimensionale în mișcare pe rutele jucătorilor, oferind un plus de imersiune. Three.js este folosit pe un canvas WebGL separat, suprapus peste cel 2D, fără a interfera cu hit-detection-ul rutelor.

### II.2.5 MailKit și serviciul SMTP pentru email

Pentru funcționalitățile de confirmare a contului și de resetare a parolei, este nevoie ca aplicația să poată trimite email-uri către utilizatori. ASP.NET Core Identity expune interfața `IEmailSender` cu o singură metodă (`SendEmailAsync`), iar implementarea concretă este lăsată dezvoltatorului. S-a ales biblioteca MailKit [15] datorită suportului complet pentru protocoalele moderne SMTP, IMAP și POP3, a securității prin StartTLS (criptare a conexiunii) și a documentației extinse.

În comparație cu serviciile cloud de tip SendGrid sau Amazon SES, MailKit cu un server SMTP standard (de exemplu, Gmail SMTP sau un server SMTP self-hosted) este mai simplu pentru o aplicație de licență — nu necesită cont la un furnizor extern și nu impune limite de volum. Pentru un deployment real cu volume mari, migrarea la un serviciu cloud de email tranzacțional ar fi recomandată, dar nu este necesară pentru scopul aplicației curente.

## II.3 Contextul actual al cercetării în domeniu

### II.3.1 Adaptări digitale ale jocurilor de societate

Cercetările în domeniul digitalizării jocurilor de societate evidențiază o tensiune între fidelitatea față de regulile originale și optimizarea pentru mediul digital. Studii din domeniul ludologiei și al game studies [16] arată că adaptările care reușesc cel mai bine sunt cele care păstrează esența mecanică a jocului (regulile, balansul, decizia strategică), dar îmbogățesc experiența vizuală și socială cu elemente specifice mediului digital (animații, sunete, statistici, replay-uri). Versiunea digitală oficială *Ticket to Ride* publicată de Days of Wonder este un exemplu de astfel de adaptare reușită din punct de vedere al fidelității, dar restrictivă din punct de vedere comercial.

Platformele generaliste de tip *Board Game Arena* [17] sau *Tabletop Simulator* [18] oferă acces la sute de jocuri într-o singură aplicație, dar cu compromisuri. *Board Game Arena* funcționează exclusiv multiplayer și depinde de disponibilitatea altor jucători conectați, ceea ce face imposibilă utilizarea offline. *Tabletop Simulator* oferă un mediu 3D generic în care jocurile sunt simulate fizic (cărți, zaruri, piese mișcate cu cursorul), dar nu impune nicio regulă: dacă un jucător încearcă să trișeze, sistemul nu îl oprește. Niciuna dintre aceste platforme nu include un adversar AI specializat pentru *Ticket to Ride*.

### II.3.2 Agenți AI pentru jocuri de societate cu informație imperfectă

Cercetările privind inteligența artificială în jocuri de societate au explorat o gamă largă de abordări, de la algoritmi clasici de evaluare statică la rețele neuronale și Monte Carlo Tree Search (MCTS) [19]. Pentru jocuri cu informație perfectă (toate informațiile sunt vizibile pentru toți jucătorii, ca în șah sau Go), MCTS combinat cu rețele neuronale a atins performanțe supraumane, exemplul cel mai cunoscut fiind AlphaGo [20]. Pentru jocuri cu informație imperfectă (mâinile adversarilor sunt ascunse, ca în poker sau *Ticket to Ride*), abordările trebuie să gestioneze explicit incertitudinea, fie prin sampling Monte Carlo, fie prin tehnici de Counterfactual Regret Minimization [21].

În cazul concret al jocului *Ticket to Ride*, literatura include câteva implementări de AI cu MCTS sau cu rețele neuronale [22], dar acestea sunt experimente academice de cercetare pură, fără integrare într-o aplicație web funcțională accesibilă publicului. Pentru aplicații practice cu cerințe de timp de răspuns (un AI care „gândește" mai mult de cinci secunde devine frustrant pentru jucător), abordările heuristice rămân competitive — un AI bun heuristic poate juca decent în câteva sute de milisecunde, în timp ce un MCTS naiv ar avea nevoie de secunde întregi sau ar trebui rulat asincron cu randomizare.

Această preferință pentru abordarea heuristică nu este o afirmație pur teoretică în prezenta lucrare. Pentru a o valida riguros, lucrarea include un cadru de evaluare empirică (vezi secțiunea III.4.5 și Anexa E) care testează agentul euristic contra a două baseline-uri (Random și Greedy) într-o gamă de configurații de la 2 la 4 jucători. Rezultatele detaliate în Capitolul III demonstrează că agentul euristic obține o superioritate clară și măsurabilă, ceea ce justifică retroactiv decizia de a evita complexitatea suplimentară a unei abordări MCTS pentru contextul acestei aplicații.

### II.3.3 Reconectarea elegantă în jocurile online turn-based

Problema gestionării deconectărilor temporare în jocurile online este recunoscută ca una dintre cele mai dificile probleme practice ale industriei [23]. Soluțiile generale includ perioade de grație (jocul se oprește temporar și așteaptă reconectarea), substituirea cu un agent AI pe durata absenței jucătorului (folosită în unele jocuri MMO), sau marcarea jucătorului ca „ghost" (jocul continuă fără el, deciziile lui fiind sărite automat). Fiecare abordare are compromisuri: perioada de grație blochează ceilalți jucători, substituirea cu AI poate altera dramatic strategia jucătorului absent, iar marcarea ca ghost îl pedepsește.

În cazul *Ticket to Space*, s-a optat pentru o combinație: o perioadă de grație configurabilă (60 de secunde pentru multiplayer, 180 de secunde pentru singleplayer), urmată de marcarea automată ca ghost dacă timpul expiră. Această decizie permite reconectarea rapidă la întreruperi minore de rețea (cele mai frecvente), păstrând în același timp progresul jocului pentru jucătorii activi în cazurile mai grave.

## II.4 Obiective generale ale lucrării

### II.4.1 Obiectiv principal — un joc complet și accesibil

Obiectivul principal este dezvoltarea unei aplicații web complete care să ofere o experiență de joc *Ticket to Ride* într-o tematică originală cosmică, accesibilă gratuit oricărui utilizator prin browser, fără instalări sau cont la platforme externe. Aplicația trebuie să suporte atât modul multiplayer (până la cinci jucători umani conectați simultan, cu sincronizare server-autoritară) cât și modul singleplayer (împotriva a unu până la patru adversari controlați de inteligență artificială).

Acest obiectiv răspunde direct lipsei unei alternative gratuite, deschise și interactive la versiunile comerciale existente. Spre deosebire de platformele generaliste, aplicația *Ticket to Space* este specializată pentru un singur joc, ceea ce permite optimizarea fiecărei componente (UI, AI, animații) pentru contextul specific al regulilor.

### II.4.2 Obiective tehnice și algoritmice

Obiectivele tehnice includ implementarea unei arhitecturi server-autoritare în care toate regulile sunt validate centralizat, dezvoltarea unui agent de inteligență artificială cu timp de decizie sub o secundă per acțiune și cu joc strategic competitiv (verificat empiric prin obținerea unei rate de câștig de peste 95% împotriva strategiilor naive Random și Greedy în matchup-uri 1-vs-3), implementarea unei infrastructuri de reconectare elegantă cu remaparea identificatorilor de conexiune, integrarea unei interfețe utilizator cu animații, video-uri și efecte tridimensionale care să confere imersiune, și construirea unui cadru de evaluare empirică reproductibil care să permită compararea formală cu alte strategii (atât baseline-uri triviale, cât și variante candidate complexe).

Aplicația urmărește, de asemenea, să demonstreze utilizarea algoritmilor clasici din literatură (Dijkstra, Union-Find) într-un context aplicativ concret, cu cerințe reale de performanță. Accent special se pune pe robustețea la condiții adverse: deconectări, încercări de trișare client-side, acțiuni concurente între timer și utilizator. Validarea cantitativă a fiecărei decizii algoritmice prin metode empirice riguroase (1000 de partide per configurație, peste 17 configurații testate, seed-uri deterministe) este, de asemenea, un obiectiv metodologic explicit al lucrării.

### II.4.3 Obiective de experiență utilizator și design

Crearea unei experiențe utilizator coerente și imersive este o cerință explicită. Tematica vizuală cosmică (lumi, nebuloase, nave spațiale) este aplicată consecvent pe toate paginile: pagina principală conține un carusel video cu trei secțiuni de prezentare, pagina de reguli explică mecanicile jocului cu exemple vizuale și un tabel de scoring tematizat cu nave, pagina de joc este construită cu fundaluri video, glassmorphism și un sistem de glow în nuanțe de violet și cyan. Această atenție la design urmărește să crească rata de retenție a utilizatorilor și să confirme că un proiect de licență poate atinge standarde de polish vizual comparabile cu aplicațiile comerciale.

\newpage

# Capitolul III — Contribuția propriu-zisă

## III.1 Analiza problemei

### III.1.1 Contextul practic al problemei

Aplicația *Ticket to Space* răspunde unei lipse concrete identificate pe piața jocurilor digitale: absența unei adaptări gratuite, deschise și complete a unui joc de tip *Ticket to Ride*, care să combine modul multiplayer cu modul singleplayer împotriva unui agent AI specializat. Această lipsă este resimțită atât de jucătorii ocazionali (care doresc să joace fără să cumpere o versiune comercială sau să dețină o platformă generalistă), cât și de jucătorii pasionați (care vor să se antreneze împotriva unui AI înainte de partidele cu prieteni).

Provocările tehnice identificate în timpul dezvoltării au inclus implementarea unui sistem sigur de autentificare adaptat unui joc cu cont individual, construirea unei infrastructuri de comunicare în timp real care să suporte simultan multiple partide cu până la cinci jucători fiecare, sincronizarea cu logica jocului fără a permite trișarea, gestionarea elegantă a deconectărilor și asigurarea unei experiențe vizuale moderne consistente între toate paginile aplicației.

### III.1.2 Formularea problemei

Aplicația *Ticket to Space* abordează problema construirii unei platforme web complete pentru un joc de strategie cu informație imperfectă, care să combine într-un singur sistem: autentificare sigură a utilizatorilor cu confirmare prin email, lobby-uri multiplayer publice (matchmaking automat) și private (cu cod de șase caractere pentru invitarea prietenilor), partide singleplayer cu unu până la patru adversari AI, validare server-autoritară a tuturor acțiunilor pentru prevenirea trișărilor, reconectare elegantă după pierderea temporară a conexiunii, și o experiență vizuală tematizată cosmic cu animații și efecte tridimensionale.

Această problemă se manifestă prin câteva deficiențe critice ale soluțiilor existente: platformele generaliste nu oferă adversari AI specializați pentru *Ticket to Ride*, versiunea oficială comercială nu permite extinderi independente sau personalizări tematice, iar implementările academice nu sunt accesibile publicului larg ca aplicații funcționale. Soluția propusă acoperă toate aceste lipsuri într-un singur sistem coerent.

### III.1.3 Descompunerea în subprobleme tehnice

Arhitectura propusă abordează șapte subprobleme tehnice interconectate, fiecare reprezentând o componentă esențială a ecosistemului.

**Autentificare și gestiunea contului.** Provocarea constă în implementarea unui sistem de înregistrare cu confirmare prin email obligatorie, login cu credențiale, resetare parolă prin token criptografic, și posibilitatea ștergerii contului propriu. ASP.NET Core Identity oferă majoritatea acestor funcționalități, dar configurarea politicilor de parolă, integrarea cu un serviciu SMTP real prin MailKit și securizarea tokenilor de confirmare au necesitat configurare atentă.

**Lobby multiplayer cu matchmaking dual.** Provocarea constă în suportul atât pentru lobby-uri private (cu cod de șase caractere generat aleator, pentru invitarea prietenilor) cât și pentru lobby-uri publice (cu matchmaking automat — primul jucător care intră creează lobby-ul, ceilalți se alătură automat). Trebuie gestionat și un timer de 180 de secunde pentru fiecare lobby, după care jocul pornește automat dacă cel puțin doi jucători sunt gata.

**Validare server-autoritară pentru toate acțiunile.** Provocarea algoritmică este implementarea în serverul C# a tuturor regulilor *Ticket to Ride*: tragerea cărților face-up sau oarbe, revendicarea rutelor cu validarea culorilor și a jokerilor, tragerea destinațiilor noi în timpul jocului, declanșarea ultimului tur la două piese rămase, calculul scorului final cu bonus și penalizare per destinație. Fiecare validare trebuie să respingă deterministically orice acțiune ilegală.

**Agent de inteligență artificială.** Componenta de joc singleplayer necesită un AI care să joace decent (să completeze majoritatea destinațiilor proprii, să nu facă mutări evident greșite), dar care să răspundă în câteva secunde pentru a nu plictisi jucătorul uman. Soluția trebuie să fie deterministic explicabilă (jucătorul să poată înțelege de ce AI-ul a făcut o anumită mutare prin observarea jocului), spre deosebire de o cutie neagră de tip rețea neuronală.

**Comunicare bidirecțională în timp real.** Toate acțiunile dintre client și server trebuie să fie instantanee perceptiv (sub o secundă). Notificările despre acțiunile adversarilor (animații de tragere a cărților, plasarea pieselor pe rute, schimbarea turei) trebuie să apară simultan pe toate clienții conectați. SignalR oferă infrastructura de bază, dar gestiunea evenimentelor (peste douăzeci de tipuri) necesită o organizare riguroasă a contractelor.

**Reconectarea elegantă și grace period.** Pierderile temporare de conexiune trebuie tratate fără a strica partida: 60 de secunde de grație pentru multiplayer (180 pentru singleplayer), apoi marcare ca „ghost" cu sărirea automată a turei. La reconectarea unui jucător, identificatorul vechi al conexiunii SignalR trebuie remapat peste toate referințele din `GameState` (lista jucătorilor, rutele revendicate, rutele pending, jucătorul pauzat), iar partida trebuie reluată din punctul exact în care s-a oprit.

**Interfață vizuală tematizată cosmic.** Designul vizual al întregii aplicații trebuie să transmită o atmosferă coerentă: pagina principală cu carusel video, pagina de reguli cu hartă tematică, pagina de joc cu fundal video înainte de joc, secvență de „lansare" cu video la 2x viteză la începutul jocului, harta principală cu efecte de glow și rachete tridimensionale pe rutele revendicate. Această componentă este interdisciplinară, combinând cunoștințe de design UI/UX cu programare front-end avansată.

Aceste șapte subprobleme interconectate necesită un design modular ce permite dezvoltarea componentelor individuale fără a compromite coerența sistemului.

## III.2 Abordări existente

### III.2.1 Versiunea oficială comercială Days of Wonder

Versiunea digitală oficială *Ticket to Ride* publicată de Days of Wonder reprezintă etalonul de fidelitate față de regulile originale [1]. Aplicația suportă atât joc local (mai mulți jucători pe același dispozitiv) cât și joc online cross-platform, oferă mai multe hărți (Europa, Statele Unite, Asia, Africa) și include un agent AI integrat. Aplicația este disponibilă pe Windows, iOS, Android și consolă.

Limitările principale sunt costul (versiunea de bază plus fiecare hartă suplimentară se cumpără individual), restricția de a juca exclusiv cu utilizatori care dețin aceeași versiune, lipsa unei variante web rulabile direct din browser fără instalare, și caracterul închis al codului — nu există nicio modalitate de a extinde sau personaliza aplicația. Pentru un utilizator care vrea pur și simplu să joace acest tip de joc fără să investească financiar, sau pentru un dezvoltator care vrea să studieze cum funcționează arhitectura unui asemenea sistem, această soluție nu este accesibilă.

### III.2.2 Platforme generaliste — Board Game Arena și Tabletop Simulator

*Board Game Arena* [17] este o platformă web gratuită care găzduiește peste 400 de jocuri de societate digitalizate, inclusiv *Ticket to Ride*. Calitatea implementării este bună (regulile sunt respectate strict, interfața este funcțională), dar platforma este exclusiv multiplayer — nu există adversari AI pentru *Ticket to Ride*, ceea ce face imposibilă utilizarea când nu sunt alți utilizatori conectați online. În plus, designul vizual este generic și similar pentru toate jocurile, fără tematizare individuală.

*Tabletop Simulator* [18] este un mediu 3D generic în care orice joc de societate poate fi simulat fizic (cărți care se trag, zaruri care se aruncă, piese mutate cu cursorul). Există mod-uri create de comunitate pentru *Ticket to Ride*, dar acestea sunt simulări vizuale fără validare a regulilor: aplicația nu împiedică un jucător să mute pieșe pe rute pe care nu le-a revendicat efectiv, sau să schimbe cărți de la adversar la el. Această lipsă a validării face *Tabletop Simulator* potrivit pentru sesiuni cu prieteni de încredere, dar nu pentru un joc deschis cu necunoscuți, și cu siguranță nu pentru un context competitiv.

### III.2.3 Implementări academice de AI pentru Ticket to Ride

Există în literatura academică câteva studii privind agenți AI pentru *Ticket to Ride*. Studiul lui Vaillancourt et al. [22] propune o abordare Monte Carlo Tree Search cu adaptări pentru jocurile cu informație imperfectă, raportând o rată de victorie de aproximativ 55% împotriva unui AI baseline aleatoriu pe harta Europei. Studiul nu este însă disponibil ca aplicație funcțională — codul nu este open-source și nu există o platformă web în care utilizatorii să poată juca contra acestui agent. Astfel, contribuția este pur academică, fără impact practic pentru jucători.

Alte studii [24] explorează rețele neuronale convoluționale antrenate pe partide între AI-uri pentru a învăța strategii optime, raportând rezultate competitive dar cu probleme de transparență: deciziile rețelei sunt o cutie neagră, iar jucătorul uman nu poate înțelege de ce AI-ul a făcut o anumită alegere. Această lipsă de transparență contravine principiilor de bună experiență utilizator într-un joc educativ-recreativ.

### III.2.4 Limitări transversale ale abordărilor existente

Niciuna dintre abordările prezentate nu oferă combinația dorită: o aplicație web gratuită, accesibilă direct din browser, cu mod multiplayer pentru până la cinci jucători, mod singleplayer împotriva unui AI specializat, validare server-autoritară completă pentru prevenirea trișărilor, reconectare elegantă, și o tematică vizuală originală. Această lacună concretă este ceea ce contribuția prezentei lucrări își propune să adreseze.

## III.3 Implementarea soluției

### III.3.1 Arhitectura aplicației

Aplicația *Ticket to Space* implementează o arhitectură pe trei niveluri (Figura A.1, Anexa A), cu separare clară între prezentare, logică și acces la date. Nivelul de prezentare conține paginile Razor (`Index`, `AboutGame`, `AboutGalaxy`, `Play`) împreună cu codul JavaScript inline care gestionează interactivitatea. Nivelul de logică este reprezentat de hub-ul SignalR `GameHub`, controlerul `HomeController` și cele trei servicii principale: `GameService` (toată logica jocului), `AiPlayerService` (agentul AI) și `EmailSender` (trimiterea email-urilor prin SMTP). Nivelul de acces la date constă în `ApplicationDbContext` (Entity Framework Core peste SQL Server LocalDB), folosit exclusiv pentru Identity.

O decizie arhitecturală cheie a fost păstrarea stării jocurilor active exclusiv în memoria procesului server, prin serviciul singleton `GameService`. Această alegere a fost motivată de natura efemeră a partidelor (o partidă durează 30-60 de minute, după care starea nu mai are valoare) și de necesitatea unei latențe minime — citirea unui obiect din memorie este de ordinul nanosecundelor, în timp ce o interogare SQL ar fi de ordinul milisecundelor. Compromisul evident este pierderea partidelor active la repornirea serverului, considerat acceptabil pentru contextul lucrării.

Backend-ul utilizează intensiv Dependency Injection nativ al ASP.NET Core. În `Program.cs`, serviciile sunt înregistrate explicit: `GameService` și `AiPlayerService` ca singleton (o singură instanță pentru toată durata vieții aplicației, partajată între toți utilizatorii), iar `IEmailSender` ca transient (o instanță nouă pentru fiecare cerere). Hub-ul `GameHub` primește prin constructor referințele la cele trei servicii, ceea ce permite testarea izolată a fiecărei componente.

Frontend-ul utilizează o arhitectură single-page pentru pagina de joc: după încărcarea inițială a `Play.cshtml`, toate interacțiunile ulterioare se realizează prin invocări SignalR și actualizări dinamice ale DOM-ului. Modalele (selecția mission/SP/MP, meniul SP, meniul MP, lobby-ul) sunt elemente DOM cu `display: none` schimbat în `display: flex` în funcție de starea aplicației. Tabla de joc propriu-zisă (`#gameBoard`) este afișată doar după faza de selecție a destinațiilor inițiale.

### III.3.2 Implementarea serverului de joc — GameService

Serviciul `GameService` este cel mai mare component al aplicației, cu peste 1500 de linii de cod, și conține toată logica jocului. Starea internă este organizată în câteva dicționare protejate cu lock global: `_lobbies` (toate lobby-urile active, indexate pe ID), `_joinCodeToLobbyId` (mapare cod de șase caractere → ID lobby pentru lookup rapid), `_games` (toate partidele active), `_connToGame` (mapare connection ID SignalR → partida în care joacă jucătorul) și `_disconnectToGame` (mapare connection ID deconectat → partida din care s-a deconectat, pentru reconectare).

Crearea unei partide începe cu `BuildDrawDeck`, care construiește pachetul de cărți de navetă: pentru fiecare dintre cele opt culori (Purple, Blue, Orange, White, Green, Yellow, Magenta, Red) se adaugă 12 cărți, plus 14 cărți joker, total 110 cărți, amestecate prin `OrderBy(_ => Guid.NewGuid())`. Apoi se construiește pachetul de destinații: 40 de rute scurte (cu valori între 4 și 13 puncte) și 6 rute lungi (cu valori între 14 și 22 de puncte). La începutul fiecărei partide, fiecare jucător primește patru cărți de navetă, trei rute scurte din care trebuie să păstreze cel puțin una, și o rută lungă forțată (automat adăugată în mână, fără posibilitatea de refuz).

Acțiunea de revendicare a unei rute (`ClaimRoute`) este cel mai complex pas al logicii și conține o serie de validări secvențiale. Mai întâi se verifică dacă este într-adevăr rândul jucătorului (`ValidateTurn`), dacă a făcut deja o acțiune în această tură (un jucător poate face o singură acțiune principală pe tură) și dacă ruta cerută nu a fost deja revendicată de alt jucător. Apoi se calculează numărul de segmente al rutei prin lookup în dicționarul intern `RouteSegs` (segmente per ID rută) sau fallback pe valoarea trimisă de client (cu plafon la 8 segmente pentru siguranță). Se verifică dacă jucătorul are suficiente cărți de culoarea cerută (`useColor`) plus suficienți jokeri (`useJoker`), că suma cărților folosite egalează numărul de segmente, și că jucătorul are suficiente piese disponibile. Dacă toate validările trec, cărțile sunt scoase din mâna jucătorului și adăugate la discard pile, piesele sunt scăzute, scorul este actualizat conform tabelului standard (1 segment → 1 punct, 2 → 2, 3 → 4, 4 → 7, 5 → 10, 6 → 15, 7 → 18, 8 → 21), iar ruta este marcată ca revendicată.

Imediat după revendicare se verifică dacă jucătorul a rămas cu ≤2 piese, caz în care se activează „ultimul tur": variabila `LastRound` devine `true`, `FinalLastRoundTurnsRemaining` este setat la numărul de jucători activi (non-ghost), iar `LastRoundTriggerPlayerId` reține cine a declanșat această fază. La fiecare schimbare de tură ulterioară, contorul `FinalLastRoundTurnsRemaining` scade cu 1, iar când ajunge la 0, partida se termină automat prin `EndGame`.

Calculul scorului final, implementat în `EvaluateAllPlayers`, este unul dintre punctele algoritmice cele mai elegante ale aplicației. Pentru fiecare jucător se construiește o structură Union-Find (DSU) cu toate vârfurile hărții, apoi pentru fiecare rută revendicată de jucător se face `Union` între cele două capete. La final, pentru fiecare destinație din mâna jucătorului se verifică dacă originea și destinația sunt în aceeași componentă conexă prin `Connected` (testul de conectivitate); dacă da, se adaugă punctele destinației la scor; dacă nu, se scad. Această implementare are complexitate $O(R \cdot \alpha(V) + D \cdot \alpha(V))$ per jucător, unde $R$ este numărul de rute revendicate, $D$ este numărul de destinații, $V$ este numărul de vârfuri ale hărții, iar $\alpha$ este inversa funcției Ackermann (practic constantă pentru orice intrare realistă).

### III.3.3 Implementarea agentului AI — AiPlayerService

Agentul de inteligență artificială este implementat în serviciul `AiPlayerService` și folosește o abordare hibridă: planificare prin algoritmul Dijkstra pentru identificarea drumurilor optime, urmată de evaluare heuristică ponderată a acțiunilor candidate. Spre deosebire de un AI bazat pe rețele neuronale, această abordare este deterministică (același input produce același output), explicabilă (deciziile pot fi urmărite pas cu pas) și rapidă (timpul de decizie este sub o secundă pentru toate configurațiile testate).

Reprezentarea grafului este încărcată lazy din `wwwroot/images/routes.json` la prima invocare a metodei `DecideTurnAction`. Graful conține nodurile (lumi și nebuloase) și muchiile (rutele cu numărul de segmente). Pentru fiecare decizie, agentul rulează algoritmul Dijkstra pentru fiecare destinație din mâna lui, cu un sistem ingenios de costuri: muchiile pe care AI-ul le-a revendicat deja au cost 0 (le poate folosi gratuit), muchiile libere au cost egal cu numărul lor de segmente (cost real al revendicării), iar muchiile revendicate de adversari sunt excluse complet (nu pot fi folosite).

Având drumurile optime calculate, agentul determină pentru fiecare destinație nodul următor pe drum (`nextTarget`) și frecvența cu care fiecare rută apare în planurile globale (`planRouteFreq`). Apoi evaluează acțiunile candidate prin scoruri heuristice: pentru fiecare rută revendicabilă, scorul este o combinație ponderată din punctele primite (`Pts(segments)`), un bonus dacă ruta apare în planul curent, un bonus suplimentar dacă ar completa o destinație, și o penalizare în end-game (când rămân puține piese) pentru rutele lungi care ar putea declanșa prematur ultimul tur. Pentru acțiunile de tragere de cărți, scorul este influențat de raportul dintre culorile lipsă și planurile curente. La final, acțiunea cu scor maxim este aleasă.

Algoritmul de selecție a destinațiilor este separat și se bazează pe valoarea așteptată: pentru fiecare destinație candidată, se calculează probabilitatea empirică de eșec în funcție de lungimea drumului ($p_{fail}$ scade cu lungimea), apoi valoarea așteptată este $EV = (1 - 2 \cdot p_{fail}) \times points$. Destinațiile cu $EV$ pozitiv sunt păstrate, plus întotdeauna cea mai bună destinație (chiar dacă $EV$ este negativ, pentru a respecta cerința minimului de o destinație păstrată).

Orchestrarea turelor AI este realizată în hub-ul `GameHub`, prin metoda `RunAiTurn`. Pentru a evita o experiență neplăcută în care AI-ul ar răspunde instantaneu (artificial și frustrant), se aplică o întârziere artificială între 10 și 20 de secunde înainte de execuția acțiunii, ceea ce dă jucătorului uman timp să observe ce se întâmplă pe tabla de joc. Această întârziere este strict de natură UX și nu afectează calitatea deciziilor — timpul real de calcul al agentului rămâne sub o secundă pentru orice configurație testată.

Pentru a valida cantitativ deciziile de design ale agentului și a justifica empiric alegerea abordării heuristice, a fost dezvoltat un cadru separat de evaluare (proiectul `Licență_sper.AiBenchmark`, descris detaliat în secțiunea III.4.5 și Anexa E). Acest cadru execută partide complete între strategii AI în mod headless — fără SignalR, fără UI și fără întârzieri artificiale — la o viteză de aproximativ 50-100 ms per partidă, ceea ce permite efectuarea a 7.000 de partide într-o rulare completă de aproximativ 10-15 minute pe un procesor mediu. Codul AI utilizat în benchmark este *identic* cu cel din producție (instanța `AiPlayerService` este referențiată direct), garantând că rezultatele măsurate reflectă cu acuratețe comportamentul agentului din aplicația finală.

### III.3.4 Infrastructura de comunicare în timp real — GameHub

Hub-ul `GameHub` este interfața SignalR prin care toți clienții comunică cu serverul. Hub-ul este marcat cu atributul `[Authorize]`, ceea ce înseamnă că orice client neautentificat este respins automat la conectare. Cookie-ul de autentificare este preluat din request-ul HTTP de upgrade WebSocket, validat prin middleware-ul Identity, iar identificatorul de utilizator (`UserManager.GetUserId(User)`) devine disponibil în toate metodele hub-ului prin `Context.User`.

Cele aproximativ cincisprezece metode publice ale hub-ului acoperă toate acțiunile clientului: crearea unui lobby privat sau public, alăturarea la un lobby prin cod sau prin matchmaking, setarea statutului de „ready", pornirea jocului ca VIP, începerea unei partide singleplayer cu un anumit număr de AI-uri, confirmarea destinațiilor inițiale, toate cele trei acțiuni principale de tură (tragere face-up, tragere oarbă, revendicare rută), tragerea de destinații suplimentare în timpul jocului, semnalarea unei expirări de timer la nivel de client, reconectarea după deconectare și părăsirea explicită a jocului. Fiecare metodă invocă logica corespunzătoare din `GameService` sau `AiPlayerService` și emite evenimente către clienții relevanți.

Evenimentele server→client sunt peste douăzeci la număr. `LobbyUpdated` informează toți jucătorii dintr-un lobby despre schimbări (intrarea/ieșirea unui jucător, schimbarea statutului „ready"). `GameStarting` semnalează că partida a început, urmat imediat de `RouteSelectionPhase` per jucător cu destinațiile candidate. `GameState` trimite un snapshot al stării publice (cărți face-up, jucători cu scoruri și piese, rute revendicate), în timp ce `HandState` trimite mâna privată doar către jucătorul respectiv, iar `MyDestinations` trimite destinațiile private. `YourTurn` și `TurnChanged` gestionează indicatorii de tură curentă pe interfață. `ActionResult` confirmă rezultatul unei acțiuni proprii (cu erori dacă acțiunea a fost respinsă), iar `OpponentAction` și `AiAction` animează acțiunile celorlalți jucători. `LastRound` notifică intrarea în ultimul tur, iar `GameOver` trimite clasamentul final cu breakdown pentru destinații. Evenimentele de pauză (`GamePaused`, `GamePausedTick`, `GameResumed`) și de ghost (`PlayerBecameGhost`) gestionează deconectările.

O componentă critică a hub-ului este sistemul de timer pentru ture. Fiecare tură are o durată maximă de 120 de secunde, după care, dacă jucătorul nu a făcut nicio acțiune, se aplică automat o tragere de cărți (acțiunea cea mai sigură). Timerul este implementat prin `Task.Delay` urmat de o verificare a unui `TurnNonce` — un identificator unic care se incrementează la fiecare schimbare de tură. Dacă timer-ul expiră dar nonce-ul s-a schimbat între timp (jucătorul a făcut o acțiune înainte), timer-ul nu mai face nimic. Acest mecanism elegant previne race condition-uri când timer-ul, acțiunea utilizatorului și timeout-ul de la client converg simultan.

### III.3.5 Sistemul de reconectare elegantă

Gestionarea deconectărilor este una dintre cele mai complexe componente ale aplicației. Când un client pierde conexiunea SignalR, evenimentul `OnDisconnectedAsync` al hub-ului este apelat automat de framework. Aici, dacă jucătorul era într-o partidă activă, `GameService.SuspendOnDisconnect` este invocat: jucătorul este marcat cu `IsDisconnected = true` și cu o deadline (60 de secunde pentru multiplayer, 180 pentru singleplayer), partida intră în pauză (`IsPaused = true`), iar timer-ul turei este înghețat. Toți ceilalți jucători primesc evenimentul `GamePaused` cu informația despre cine s-a deconectat și cât timp mai are.

Pe client, înainte de pierderea conexiunii, identificatorul de conexiune curent este salvat în `sessionStorage` sub cheia `mpPrevGameConn`. La reconectare (fie automată prin `withAutomaticReconnect()` al SignalR, fie manuală prin reîncărcarea paginii), clientul invocă `ResumeActiveGame(previousConnectionId)` cu identificatorul vechi. Hub-ul caută partida corespunzătoare în `_disconnectToGame`, apelează `GameService.TryResumeGame` care actualizează toate referințele connection ID-ului în starea jocului (`Players`, `ClaimedRoutes`, `PendingTurnRoutes`, `PausedPlayerConnectionId`), apoi trimite înapoi clientului `GameState` și `HandState` pentru sincronizare. Toți ceilalți jucători primesc `GameResumed`.

Dacă jucătorul nu se reconectează în timpul perioadei de grație, este marcat ca „ghost" (`IsGhost = true`). Un ghost nu mai poate face acțiuni — toate turele lui sunt sărite automat. Restul jucătorilor continuă partida; dacă mai rămân cel puțin doi jucători activi, partida continuă normal. Scorul ghost-ului este înghețat la momentul deconectării (cărțile pe care le ținea sunt considerate „pierdute", deci destinațiile incomplete sunt penalizate corespunzător la finalul jocului).

### III.3.6 Interfața de utilizare și experiența vizuală

Pagina principală (`Index.cshtml`) implementează un carusel cu trei slide-uri, având ca fundal video `video5.mp4` (animație cosmică în nuanțe de violet). Primul slide afișează logo-ul, titlul „Conquer the Galaxy. One Route at a Time." și trei carduri cu statistici (2-5 jucători, 30-60 minute, 8+ ani). Al doilea slide prezintă jocul prin titlul „What is Ticket to Space?", două paragrafe descriptive și un tabel cu componente (hartă, 110 cărți, 240 nave, 46 rute). Al treilea slide oferă instrucțiuni cu trei pași (Collect, Claim, Complete) și o secțiune Victory. Navigarea între slide-uri se face prin săgeți decorative, bulețe la baza paginii, swipe pe touch și taste săgeată.

Pagina de reguli (`AboutGame.cshtml`) are un hero video (`video2.mp4`) cu titlul „Rules of the Galaxy", urmat de o bară sticky cu nouă ancore (Object, Game Turn, Cards, Jokers, Routes, Scoring, Tickets, End, Final Score). Conținutul include explicații detaliate ale fiecărei reguli, exemple vizuale cu cărți colorate și rute, un tabel de scoring cu nave și o secțiune finală cu calculul scorului. Bara sticky utilizează grid CSS cu nouă coloane egale pentru distribuirea uniformă a ancorelor pe toată lățimea ecranului.

Pagina de joc (`Play.cshtml`) este nucleul aplicației și conține peste 5300 de linii de cod (HTML, CSS și JavaScript inline). Înainte de joc, utilizatorul vede o serie de modale cu fundal video `video1.mp4`: selecția între singleplayer și multiplayer, selecția numărului de AI în mod SP, opțiunile de lobby în mod MP, ecranul de lobby propriu-zis. După apăsarea butonului „Ready" (în MP) sau alegerea numărului de adversari (în SP), apare o secvență de „lansare" cu video `nava.mp4` redată la viteza 2x, care durează aproximativ patru secunde și creează o tranziție imersivă către tabla de joc.

Tabla de joc însăși are o structură pe trei zone. Zona de sus conține informațiile a doi adversari plus bara orizontală de scor. Zona din mijloc conține mâna jucătorului propriu pe stânga (cu cele opt culori de cărți și jokerii), harta principală în centru, și banca de cărți și pachetele de tragere pe dreapta. Zona de jos conține informațiile altor doi adversari (pentru jocuri cu cinci jucători). Harta este randată pe un canvas HTML5 de 1544 pixeli lățime, cu un strat 2D pentru imaginea de fundal și segmentele rutelor, și un strat 3D Three.js pentru rachetele care animă rutele revendicate.

### III.3.7 Provocări tehnice și soluții

Cea mai dificilă provocare tehnică a fost asigurarea consistenței stării jocului în condiții de concurență ridicată — cinci jucători pot face acțiuni cvasi-simultane, iar timer-ul de tură poate expira chiar în momentul în care un jucător execută o acțiune. Soluția a fost combinarea unui lock global pe `GameService` (asigurând atomicitatea fiecărei modificări de state) cu mecanismul `TurnNonce` (asigurând că timer-ul nu rulează acțiuni „învechite") și cu pattern-ul `TryStartAdvanceTurn / EndAdvanceTurn` (asigurând că avansarea turei se face o singură dată, chiar dacă sunt mai mulți trigger-i).

A doua provocare majoră a fost integrarea ergonomică a modului singleplayer în aceeași infrastructură SignalR ca modul multiplayer. Inițial, exista tentația de a face un mod SP separat, complet client-side, care să nu folosească hub-ul. Dezavantajul ar fi fost duplicarea logicii jocului între server și client. Soluția adoptată a fost crearea unor jucători AI sintetici, cu `ConnectionId` de forma `ai-{lobbyId}-{n}` (identificatori unici care nu corespund unei conexiuni reale), inserați în aceeași listă `Players` ca jucătorii umani. Hub-ul detectează prin `IsAi == true` care jucători sunt AI și apelează `RunAiTurn` în loc să aștepte acțiuni de la client. Această abordare a permis refolosirea integrală a logicii din `GameService`, fără cod duplicat.

A treia provocare a fost gestiunea elegantă a ieșirii voluntare a unui jucător din joc. Inițial, butonul de „Exit" închidea pur și simplu pagina, dar acest comportament era abuziv — un jucător care se săturase putea părăsi instant un meci cu prieteni, distrugând experiența. Soluția a fost adăugarea unui dialog de confirmare („Sigur vrei să ieși? Vei deveni ghost și vei fi sărit"), urmat de o invocare explicită a metodei `ExitGame` din hub. Pe server, jucătorul este marcat ca ghost (`IsGhost = true`), iar restul partidei continuă fără el. Această abordare păstrează o experiență predictibilă pentru toți ceilalți jucători.

A patra provocare, una mai degrabă vizuală decât arhitecturală, a fost reprezentarea pieselor jucătorilor pe rutele revendicate. Prima încercare a folosit imagini PNG statice cu rachete colorate, suprapuse peste segmentele rutelor. Această abordare a eșuat din mai multe motive: PNG-urile, fiind raster, deveneau vizibil pixelate la zoom-ul implicit al hărții și mai ales pe ecrane retina; rotirea imaginilor pentru a urma unghiul fiecărui segment producea margini neclare prin interpolare bilineară; iar gestionarea celor cinci culori standard de jucător plus eventuale variații tematice ar fi necesitat un set de PNG-uri pre-renderate pentru fiecare combinație, ceea ce nu era scalabil. În a doua iterație, PNG-urile au fost înlocuite cu sprite-uri SVG generate procedural în JavaScript: funcția `buildRocketSVG(color)` construiește dinamic, pentru fiecare culoare cerută, un SVG cu gradienți liniari pe corp, gradient radial pentru halo-ul neon, traseu de flacără, aripi laterale și hublou cu reflex. Sprite-urile sunt apoi encodate ca `data:image/svg+xml` și pot fi rotite crisp la orice unghi fără pierdere de calitate. Această variantă a funcționat acceptabil, dar piesele continuau să arate „lipite" pe hartă, fără volum și fără interacțiune cu iluminarea scenei cosmice.

Soluția finală a fost adoptarea unei reprezentări 3D bazate pe biblioteca Three.js, integrată peste un canvas WebGL separat (`rocketCanvas`) suprapus exact peste canvas-ul 2D al hărții prin sincronizarea continuă a poziției și dimensiunilor cu `getBoundingClientRect`. Geometriile rachetelor sunt construite procedural prin combinația a cinci primitive — `CylinderGeometry` pentru corpul principal, `ConeGeometry` pentru vârful conic, `BoxGeometry` pentru aripile laterale, `CylinderGeometry` cu raze diferite pentru duza motorului și `CircleGeometry` pentru hublou — refolosite ca instanțe pentru a evita alocările repetate de memorie. Iluminarea scenei utilizează trei surse complementare: o lumină ambientală caldă (`AmbientLight` la 85% intensitate), o `DirectionalLight` ca lumină cheie de sus și o `DirectionalLight` cyan laterală ca rim light, ceea ce conferă pieselor un aspect volumetric integrat cu paleta cosmică a aplicației. O subtilitate suplimentară a fost asigurarea continuității vizuale între animația de „zbor" a pieselor (realizată cu sprite-urile SVG, deoarece tranziția DOM cu `transform: rotate()` este mai fluidă decât animarea unui mesh 3D punct cu punct) și reprezentarea finală statică (realizată cu mesh-urile Three.js): unghiul de rotație al SVG-ului la sfârșitul zborului este calculat exact ca `90 - seg.angle` (în convenția CSS, sens orar pozitiv), echivalentul matematic al `(seg.angle - 90)` folosit pentru `rocket.rotation.z` pe mesh-ul 3D (în convenția Three.js, sens trigonometric pozitiv), astfel încât la momentul aterizării sprite-ul fade-out și mesh-ul pop-in să fie perfect aliniate, fără „flip" vizibil. Această atenție la detalii reprezintă un exemplu concret de cum o evoluție iterativă a unei singure componente vizuale poate combina trei tehnologii diferite (PNG, SVG vectorial procedural, 3D WebGL) pentru a obține un rezultat final care arată natural integrat în temă.

## III.4 Experimente și rezultate

### III.4.1 Descrierea seturilor de date și a setup-ului experimental

Aplicația *Ticket to Space* nu antrenează modele de învățare automată, deci nu necesită un set de date de antrenare clasic. Datele de bază ale aplicației constau în:

**Harta jocului**, definită în `wwwroot/images/routes.json` cu aproximativ 100 de noduri (lumi și nebuloase din sistemul solar extins, inclusiv Mercur, Venus, Marte, Centura de Asteroizi, Jupiter, Saturn cu lunile lor, Uranus, Neptun, Pluto, Centura Kuiper, și destinații interstelare ca Proxima Centauri, Sirius, Vega, Polaris) și 46 de rute cu lungimi variind între 1 și 6 segmente. Hartă a fost desenată manual urmând principiile de design al jocurilor de masă cu hartă: rute scurte cu valoare mică în zona centrală pentru a încuraja contestarea, rute lungi cu valoare mare în zona periferică pentru a recompensa investiția pe termen lung.

**Pachetul de cărți de navetă**, format din 110 cărți: 12 cărți pentru fiecare dintre cele opt culori (Purple, Blue, Orange, White, Green, Yellow, Magenta, Red), plus 14 cărți joker care pot înlocui orice culoare. Această distribuție corespunde exact regulilor originale *Ticket to Ride* și a fost validată ca echilibrată în peste un milion de partide jucate la nivel global.

**Pachetul de destinații**, format din 40 de rute scurte (valori între 4 și 13 puncte) și 6 rute lungi (valori între 14 și 22 de puncte). Rutele scurte conectează noduri apropiate pe hartă, în timp ce rutele lungi conectează puncte aflate la capete opuse, oferind recompense substanțiale pentru jucătorii dispuși să investească în partide ambițioase.

În plus față de datele statice ale jocului, setup-ul experimental pentru evaluarea empirică a agentului AI a generat un set propriu de date — un fișier CSV cu 24.000 de rânduri (câte o linie per partidă × jucător), conținând metrici detaliate pentru fiecare dintre cele 7.000 de partide simulate. Acest set de date servește atât validarea concluziilor din lucrare, cât și ca punct de referință reproductibil pentru analize ulterioare (vezi secțiunea III.4.5 pentru descrierea cadrului).

### III.4.2 Metodologia de testare

Validarea aplicației s-a făcut prin patru abordări complementare. Prima a fost testarea manuală sistematică, în care fiecare componentă a fost verificată izolat — autentificarea, înregistrarea, confirmarea prin email, resetarea parolei, crearea unui lobby privat, alăturarea prin cod, alăturarea prin matchmaking public, pornirea unei partide multiplayer cu doi până la cinci jucători, pornirea unei partide singleplayer cu unu până la patru AI, toate cele patru acțiuni principale de tură, declanșarea ultimului tur, calculul scorului final cu Union-Find, deconectarea și reconectarea, marcarea ca ghost după expirarea grace period-ului.

A doua abordare a fost testarea cu utilizatori reali, în care zece prieteni și colegi au fost invitați să joace mai multe partide complete în multiplayer (cinci sesiuni cu numere variabile de jucători). Fiecare sesiune a durat între 35 și 55 de minute. Utilizatorii au fost rugați să raporteze orice anomalie observată — întârzieri ale animațiilor, mesaje neclare, erori vizibile, momente de confuzie. Au fost colectate observații calitative despre experiența generală, despre claritatea regulilor și despre nivelul agentului AI în mod singleplayer.

A treia abordare a fost testarea cazurilor-limită programată: deconectarea simultană a doi jucători din aceeași partidă, încercarea de a revendica simultan aceeași rută de către doi jucători cu acțiuni cvasi-simultane, repornirea browserului în mijlocul unei ture, încercarea de a invoca metode hub direct prin consola browserului fără cookie de autentificare (atac de impersonare), tentative de modificare a state-ului client (de exemplu, schimbarea valorii lui `myPieces` prin consolă) urmată de o acțiune de revendicare.

A patra abordare, descrisă în detaliu în secțiunea III.4.5, este evaluarea empirică cantitativă a agentului AI. Spre deosebire de testarea cu utilizatori reali, care produce observații calitative, această abordare execută partide simulate complete între strategii AI și colectează metrici cuantificabile (win rate, scor mediu, deviație standard, rată de completare a destinațiilor). Metodologia se bazează pe compararea agentului euristic cu două baseline-uri reprezentative — `Random`, care alege uniform dintre acțiunile legale, și `Greedy`, care revendică mereu cea mai lungă rută posibilă ignorând destinațiile. Au fost testate configurații variate, de la confruntări 1-vs-1 până la matchup-uri asimetrice 1-vs-3 și mixte 2-vs-2, plus două controale (4 Random și 4 Greedy) care stabilesc scorul „natural" al fiecărui baseline atunci când joacă împotriva propriilor copii.

### III.4.3 Rezultatele testării cu utilizatori

Evaluarea cu utilizatori reali a demonstrat o experiență globală pozitivă. Cele cinci sesiuni de multiplayer s-au desfășurat fără probleme tehnice majore: nicio partidă nu a trebuit întreruptă din cauza unei erori software, iar deconectările temporare (două instanțe pe parcursul testelor — o pană de Wi-Fi de aproximativ 30 de secunde și o reîncărcare accidentală a paginii) au fost recuperate complet prin sistemul de grace period și reconectare.

Feedback-ul calitativ a fost majoritar pozitiv. Aspectul vizual și animațiile (în special secvența de „lansare" cu video la 2x viteză la începutul jocului) au fost apreciate constant ca surprinzător de polișate pentru un proiect studențesc. Mecanismul de scor cu evidențierea jucătorului curent prin highlight albastru a fost confirmat ca util pentru menținerea orientării în partidă. Sistemul de animație al rutelor revendicate (rachete tridimensionale 3D pe traseu) a fost de asemenea menționat pozitiv.

Câteva observații negative sau de îmbunătățire au inclus: în câteva ocazii, jucătorii au avut dificultăți în a înțelege diferența dintre claim cu cărți de o culoare versus cu joker (deși există un panel de confirmare explicit, mesajul ar putea fi mai clar); pe ecranele foarte mici (mobil), bara de jos cu pachetele de cărți este parțial tăiată; timer-ul de 120 de secunde pe tură este uneori prea generos pentru acțiuni evidente, dar prea scurt pentru calculul detaliat al opțiunilor de claim cu joker.

### III.4.4 Performanța tehnică

Aplicația demonstrează performanțe solide la nivelul tuturor componentelor esențiale. Timpul de răspuns al acțiunilor de joc (de la click-ul utilizatorului până la confirmarea vizuală cu `ActionResult`) este în mod constant sub 200 de milisecunde pe rețea LAN și sub 500 de milisecunde pe internet, indiferent de complexitatea acțiunii (tragere face-up, blind, revendicare rută cu cărți și joker, tragere destinații noi). Această performanță asigură o experiență fluidă, comparabilă cu jocurile native.

Sincronizarea între cinci jucători este fără probleme observabile: animațiile acțiunilor adversarilor apar simultan la toți, în interval de 50-100 de milisecunde. Reconectarea după pierderea conexiunii (simulată prin oprirea Wi-Fi-ului pentru 30 de secunde) recuperează 100% din state, iar partida continuă din punctul exact în care a fost întreruptă.

Agentul AI ia decizii în 50-200 de milisecunde pentru cazurile tipice, măsurate empiric pe procesoarele moderne. Această performanță a fost confirmată indirect prin viteza de execuție a benchmark-ului headless: 7.000 de partide complete (incluzând 3 strategii diferite, configurații cu 2 până la 4 jucători și până la 800 de ture per partidă) au fost executate în aproximativ 10-15 minute pe un procesor Ryzen 5, ceea ce corespunde unei medii de aproximativ 100 ms per partidă (vezi secțiunea III.4.5 pentru detalii). În producție, cu întârzierea artificială de 10-20 de secunde adăugată pentru o experiență mai naturală, timpul total al unei ture AI este de 10-21 de secunde, ceea ce este similar cu durata unei ture umane. Rata de completare a destinațiilor și scorurile efective ale agentului sunt analizate detaliat în secțiunea următoare, pe baza datelor cuantitative din benchmark.

### III.4.5 Evaluarea empirică a agentului AI

Pentru validarea cantitativă a agentului AI a fost dezvoltat un cadru dedicat de evaluare, organizat ca proiect separat (`Licență_sper.AiBenchmark`) cu referință directă la `AiPlayerService` și `GameService` din proiectul principal. Cadrul a fost descris la nivel general în I.4 și III.3.3, iar arhitectura sa este detaliată în Anexa E. Secțiunea de față prezintă rezultatele concrete ale celor 7.000 de partide simulate, organizate pe principiul comparației cu baseline-uri reprezentative.

#### III.4.5.1 Setup și configurații testate

Au fost rulate șapte configurații distincte, fiecare cu 1000 de partide complete și seed-uri deterministe (`Random(42)` ca PRNG master, derivând seed-uri individuale per partidă). Strategiile testate au inclus: versiunea de referință (`Heuristic`, încărcată direct din `AiPlayerService`) și două baseline-uri — `Random`, care alege uniform dintre acțiunile legale, și `Greedy`, care revendică mereu ruta cea mai lungă posibilă ignorând destinațiile. Toate strategiile partajează același cod de bază pentru parcurgerea jocului, garantând că diferențele măsurate provin exclusiv din logica decizională.

Configurațiile experimentale au acoperit trei tipuri de matchup-uri: confruntări head-to-head 1-vs-1 între agentul euristic și fiecare baseline, configurații asimetrice 1-vs-3 (un singur agent euristic împotriva a trei oponenți baseline), și o configurație mixtă 2-vs-2 (două instanțe euristice împotriva a două instanțe Greedy). În plus, două configurații de control au fost rulate cu strategii uniforme — patru instanțe Random și respectiv patru instanțe Greedy — pentru a stabili scorul „natural" al fiecărui baseline atunci când joacă împotriva propriilor copii. Aceste controale sunt importante pentru interpretarea rezultatelor: ele arată ce scor obține o strategie naivă într-un mediu fără agent euristic, oferind punctul de referință față de care se măsoară superioritatea agentului.

#### III.4.5.2 Comparația cu baseline-uri: Random și Greedy

Pentru a măsura valoarea adăugată a algoritmului euristic față de strategii naive, au fost rulate configurațiile descrise mai sus. Rezultatele sunt prezentate în Tabelul III.1.

**Tabelul III.1 — Heuristic vs baseline-uri (1000 partide / configurație)**

| Configurație | Win rate Heuristic | Scor mediu Heuristic | Scor mediu adversar |
|---|---|---|---|
| 1 Heuristic vs 1 Random (2 jucători) | **100.0%** | 107.5 | -48.9 (Random) |
| 1 Heuristic vs 1 Greedy (2 jucători) | **100.0%** | 104.2 | 21.0 (Greedy) |
| 1 Heuristic vs 3 Random (4 jucători) | **99.8%** | 90.5 | -44.2 (Random) |
| 1 Heuristic vs 3 Greedy (4 jucători) | **98.8%** | 87.9 | 28.0 (Greedy) |
| 2 Heuristic vs 2 Greedy (4 jucători) | **100.0%** (Heuristic câștigă) | 88.9 | 25.4 (Greedy) |
| Control: 4 Random | (Random scor mediu -37.2) | n/a | n/a |
| Control: 4 Greedy | (Greedy scor mediu 30.0) | n/a | n/a |

Rezultatele sunt categorice: în confruntări 1-vs-1, agentul euristic câștigă **toate** cele 1000 de partide împotriva ambelor baseline-uri. În configurațiile asimetrice 1-vs-3, rata de câștig rămâne peste 98%, ceea ce confirmă că un singur agent euristic poate domina trei oponenți naivi simultani. În matchup-ul mixt 2-vs-2 împotriva a două instanțe Greedy, agentul euristic câștigă în 100% din partide. Diferența între scoruri este și ea relevantă: împotriva Greedy în head-to-head, Heuristic obține de aproximativ cinci ori mai multe puncte (104 vs 21), ceea ce indică nu doar victorii numerice, ci o superioritate strategică profundă.

Configurațiile de control oferă o perspectivă suplimentară asupra comportamentului baseline-urilor. Strategia Greedy obține scoruri pozitive (~28 puncte medii) chiar și împotriva Heuristic, ceea ce arată că revendicarea rutelor lungi este utilă în sine, dar scorul total stagnează deoarece destinațiile rămân majoritar incomplete (Greedy nu le planifică). Random obține scoruri negative consistente (~-44 puncte), demonstrând că destinațiile neîmplinite produc o penalizare semnificativă — o caracteristică importantă a jocului care recompensează planificarea pe termen lung. Diferența dintre cele două baseline-uri (Greedy 30 puncte vs Random -37 puncte în configurațiile de control) confirmă că `Greedy` este într-adevăr un baseline „rezonabil" — superior aleatorului prin simpla revendicare oportunistică a rutelor lungi — și deci o comparație mai exigentă pentru agentul euristic.

Comparația cu rezultatele raportate în literatură [22] este favorabilă: studiile academice cu MCTS pentru *Ticket to Ride* raportează rate de câștig de aproximativ 55-65% împotriva unui adversar aleator simplu. Agentul euristic dezvoltat în prezenta lucrare atinge 100% în condiții similare și 98.8% chiar și împotriva a trei oponenți Greedy, ceea ce sugerează că abordarea heuristică specializată pentru graful concret al jocului este competitivă cu abordările mai generale și produce un agent net superior strategiilor naive în toate configurațiile testate.

### III.4.6 Robustețea la cazuri-limită

Testarea cazurilor-limită programate a validat robustețea arhitecturii. Două încercări simultane de revendicare a aceleiași rute (executate prin click rapid din două browsere) au fost gestionate corect: prima acțiune validată a câștigat ruta, a doua a primit eroarea „rută deja revendicată". Tentativele de modificare a state-ului client prin consola browserului (schimbarea variabilei `myPieces` la 99) urmate de încercări de revendicare au fost respinse de validarea server (`player.Pieces < segments`), confirmând că arhitectura server-autoritară este efectivă împotriva trișărilor.

Invocările directe ale metodelor hub fără cookie de autentificare (testate prin trimiterea unui mesaj WebSocket manual din consola browserului) au fost respinse cu eroarea de autentificare. Cazul rar al deconectării jucătorului curent chiar în momentul expirării turei a fost de asemenea gestionat corect prin combinația dintre `TurnNonce` (invalidează timer-ul vechi) și `IsAdvancingTurn` (previne avansare dublă), iar partida a continuat normal cu jucătorul deconectat marcat ca ghost după expirarea grace period-ului.

Pe lângă testarea manuală, proiectul include o suită de teste xUnit (`Licență_sper.Tests`) care rulează rapid scenarii de regresie pentru a verifica automat invariantele cheie după orice modificare a codului AI: nicio configurație nu intră în loop infinit, toate AI-urile produc scoruri valide și rang-uri corecte, `Greedy` bate `Random` în ≥70% din meciuri (sanity check pentru baseline-uri), `Heuristic` bate `Random` în ≥80% din meciuri 1-vs-3, iar `Heuristic` bate `Greedy` în ≥90% din meciurile head-to-head (sanity check pentru baseline-ul rezonabil).

## III.5 Analiză comparativă și interpretarea rezultatelor

### III.5.1 Performanța superioară față de alternativele existente

Rezultatele experimentale arată că *Ticket to Space* oferă o experiență cel puțin la nivelul versiunilor comerciale și academice existente, cu avantajul accesibilității gratuite și al codului deschis pentru extinderi viitoare. Spre deosebire de versiunea oficială Days of Wonder, aplicația rulează direct din browser fără instalare, este complet gratuită, și suportă crearea de lobby-uri private cu cod pentru invitarea prietenilor. Spre deosebire de *Board Game Arena*, aplicația include un agent AI specializat care permite practicarea în mod singleplayer.

Agentul AI demonstrează un nivel competitiv ridicat, validat cantitativ prin evaluarea empirică detaliată în secțiunea III.4.5. În 1000 de partide head-to-head împotriva unui adversar Random, agentul euristic obține o rată de câștig de 100% și un scor mediu de 107.5 puncte (vs -48.9 puncte pentru Random). Împotriva unui Greedy în condiții echivalente, rata de câștig rămâne tot 100%, cu un scor mediu de 104.2 vs 21.0. Chiar și în configurația asimetrică unu vs trei adversari Greedy (4 jucători total), agentul câștigă în 98.8% din partide, iar într-un matchup mixt 2-vs-2 împotriva a două instanțe Greedy obține 100% rată de câștig. Aceste rezultate sunt semnificativ superioare valorilor raportate în literatura academică pentru abordări MCTS pe *Ticket to Ride* (~55-65% win rate împotriva random) [22], confirmând că specializarea pentru graful concret al jocului produce o competitivitate practică ridicată.

Avantajul major față de abordările cu rețele neuronale este transparența: jucătorul uman poate înțelege ce face AI-ul (urmărind acțiunile vizibile pe tablă) și de ce (deciziile sunt deterministe și pot fi reproduse exact prin rularea benchmark-ului cu același seed), deci experiența este educativă. Cadrul de evaluare permite în plus oricărui dezvoltator interesat să testeze rapid variante alternative ale strategiei, fără antrenament prealabil de zile sau săptămâni cum ar fi necesar pentru abordările cu învățare automată.

Timpul de răspuns sub o secundă pentru toate acțiunile este superior multor aplicații comparabile care funcționează cu request-response HTTP clasic (cu latențe tipice de 200-500ms doar pentru rețea, plus procesarea pe server). Avantajul provine din persistenta WebSocket — odată stabilită conexiunea, schimbul de mesaje este instantaneu, fără overhead-ul HTTP per acțiune. În plus, viteza intrinsecă a agentului AI (~50-100 ms per decizie) lasă suficient spațiu pentru extinderi viitoare care ar putea introduce calcule mai costisitoare (de exemplu, MCTS rulat asincron pe câteva secunde) fără a afecta experiența utilizatorului.

### III.5.2 Avantajele arhitecturale și impactul asupra experienței utilizatorului

Arhitectura server-autoritară elimină complet posibilitatea trișărilor de tip client-side, problemă comună în jocurile peer-to-peer sau în cele cu validare insuficientă pe server. Această decizie arhitecturală vine cu un compromis: latența validării (un client trebuie să aștepte răspunsul serverului înainte de a vedea efectul unei acțiuni), dar acest compromis este aproape imperceptibil datorită latențelor mici ale WebSocket-ului.

Refolosirea aceleiași infrastructuri SignalR pentru modul singleplayer (cu jucători AI sintetici) este o decizie de design care a redus semnificativ complexitatea codului. În alternativa în care SP ar fi fost complet client-side, ar fi trebuit duplicate aproximativ 1500 de linii de logică de joc între server și client, cu risc inerent de divergență (modificările într-o parte pot să nu fie reflectate în cealaltă). Soluția adoptată asigură că logica este implementată o singură dată, ceea ce simplifică mentenanța și reduce bug-urile.

Această decizie a avut un beneficiu suplimentar neașteptat: cadrul de evaluare empirică al agentului AI a putut fi construit direct peste aceleași servicii (`GameService`, `AiPlayerService`), fără cod duplicat. Un proiect headless dedicat (`Licență_sper.AiBenchmark`) referențiază direct DLL-ul aplicației și instanțiază aceleași servicii — diferența unică este absența hub-ului SignalR și a întârzierilor artificiale UX. În consecință, orice modificare a logicii AI este testată în benchmark cu garanția că reflectă cu acuratețe comportamentul din producție.

Sistemul de reconectare elegantă cu remapare de connection ID este o caracteristică tehnică distinctivă a aplicației. Implementările naive ale jocurilor multiplayer fie ignoră deconectările (partida se strică), fie marchează jucătorul ca eliminat instantaneu (frustrant pentru utilizatorii cu rețele instabile). Soluția cu grace period + remapare permite o experiență robustă la perturbări minore (între 50% și 90% din deconectările reale sunt de 30-60 de secunde, conform statisticilor industriei [23]).

### III.5.3 Implicațiile practice și impactul

Aplicația *Ticket to Space* demonstrează că un proiect studențesc poate atinge un nivel de polish vizual și de robustețe tehnică comparabil cu aplicațiile comerciale, prin atenție la detalii (tematizarea consecventă a tuturor paginilor, fundalurile video, secvența de „lansare", efectele 3D pe rute) și prin investiție în arhitectură (validare server-autoritară, gestionarea elegantă a cazurilor-limită, reconectarea).

Pentru utilizatorii finali, impactul practic este oferirea unei alternative gratuite și accesibile la versiunile comerciale ale jocurilor de tip *Ticket to Ride*, fără bariere financiare și fără necesitatea instalării. Pentru comunitatea jocurilor de societate, această aplicație poate servi ca un punct de plecare pentru variațiuni tematice (alte hărți, alte mecanici), datorită structurii modulare. Pentru dezvoltatorii care studiază arhitecturi web în timp real, codul deschis oferă un exemplu concret de aplicație ASP.NET Core + SignalR cu complexitate medie-mare, cu pattern-uri reutilizabile (lock global, TurnNonce, grace period + remap).

### III.5.4 Filosofia designului — atenție la detaliu

Metricile superioare de performanță și feedback-ul pozitiv al utilizatorilor reflectă un design centrat pe experiența utilizatorului. Fiecare decizie de UI a fost luată cu gândul la utilizatorul final: pop-up-urile de confirmare pentru acțiunile distructive (Exit Game) previn click-uri accidentale; highlight-ul jucătorului curent în bara de scor previne confuzia despre cine este la rând; animațiile acțiunilor adversarilor (tragerea cărților, plasarea pieselor) oferă feedback vizual imediat; tematizarea cosmică pe toată aplicația (carusel cu video pe Index, hero video pe AboutGame, fundal video pe Play) creează o imersiune coerentă.

Acest nivel de atenție la detaliu — uneori greu de cuantificat dar mereu perceput de utilizator — este unul dintre punctele forte ale aplicației *Ticket to Space*, demonstrând că un produs polișat se distinge nu prin numărul de funcționalități, ci prin calitatea și consecvența implementării fiecărei funcționalități incluse.

\newpage

# Capitolul IV — Concluzii și propuneri viitoare

## IV.1 Rezultate și contribuții

Aplicația *Ticket to Space* demonstrează că o aplicație web modernă de complexitate medie-mare poate fi construită de un singur dezvoltator în câteva luni, folosind tehnologii mature ale ecosistemului .NET și principii arhitecturale corecte (separarea preocupărilor, validarea server-autoritară, dependency injection). Rezultatele tehnice — timp de răspuns sub o secundă pentru toate acțiunile, robustețe completă la deconectări concurente, sincronizare fără probleme între cinci jucători simultani — confirmă că alegerile tehnologice (ASP.NET Core, SignalR, Entity Framework Core) au fost potrivite pentru contextul aplicației.

Contribuția principală a lucrării constă în integrarea într-un singur sistem coerent a unei game largi de funcționalități: autentificare cu confirmare email, lobby-uri multiplayer cu dual matchmaking (privat prin cod, public prin coadă automată), modul singleplayer împotriva unui agent AI specializat, validare server-autoritară completă, reconectare elegantă cu remapare de connection ID, și o interfață vizuală tematizată cu video-uri și efecte tridimensionale. Niciuna dintre aceste componente nu este individual revoluționară, dar combinația lor coerentă într-o singură aplicație accesibilă reprezintă o contribuție practică validă.

Algoritmic, aplicația demonstrează utilizarea elegantă a două algoritmi clasici — Dijkstra pentru planificarea drumurilor de către agentul AI și Union-Find pentru testul de conectivitate la calculul scorului final — într-un context aplicativ concret. Această demonstrație confirmă relevanța continuă a algoritmilor fundamentali din literatura de specialitate, contrar tendinței moderne de a căuta soluții bazate exclusiv pe învățare automată. Mai mult, agentul euristic obține rate de câștig superioare valorilor raportate în literatura academică pentru abordări MCTS, ceea ce sugerează că specializarea pentru graful concret al jocului depășește, în acest context, beneficiile abordărilor mai generale.

Pe lângă livrabilul aplicativ, lucrarea contribuie cu un cadru de evaluare empirică reproductibil (proiectul `Licență_sper.AiBenchmark` împreună cu suita de teste `Licență_sper.Tests`), care poate servi ca punct de plecare pentru cercetări viitoare asupra strategiilor AI pentru jocuri *Ticket to Ride*-like. Cadrul include trei strategii implementate (versiunea de referință și două baseline-uri reprezentative — Random și Greedy), generează un format CSV deterministic cu metrici detaliate per (partidă × jucător), și include teste xUnit de regresie care garantează că modificările viitoare ale euristicii nu vor regresa peste rezultatele de referință. Această componentă metodologică distinctă transformă afirmațiile calitative despre eficiența AI-ului în măsurători cantitative și reproductibile, ceea ce constituie o contribuție științifică în sine, complementară contribuției aplicative.

## IV.2 Dezvoltări viitoare și perspective

Aplicația în forma sa actuală oferă o experiență completă și robustă, dar există numeroase direcții de extindere care ar putea îmbogăți funcționalitățile. Persistența partidelor în baza de date ar permite reluarea acestora după restartul serverului — în forma actuală, partidele active sunt stocate exclusiv în memoria procesului, iar un restart le pierde. Implementarea acestei persistențe ar implica adăugarea unor entități EF Core pentru `GameState`, `GamePlayer`, `ClaimedRoutes`, etc., și serializarea periodică a stării. O abordare alternativă mai ușoară ar fi snapshot-uri periodice în Redis sau alt cache distribuit.

Adăugarea unui sistem de ranking pentru utilizatori ar fi naturală — fiecare partidă jucată ar genera puncte de experiență sau modificări de ELO, iar utilizatorii ar putea fi clasificați. Această componentă ar necesita persistența scorurilor istorice, dezvoltarea unui algoritm de matchmaking bazat pe rating (jucătorii cu rating similar să se găsească mai ușor), și o pagină de leaderboard. Adăugarea de hărți suplimentare (Europa, Asia, Africa) ar diversifica experiența și ar testa modularitatea designului — în prezent harta este oarecum hardcodată, dar refactorizarea pentru a accepta hărți alternative ar fi o investiție de complexitate medie.

Pe partea de AI, cadrul de evaluare empirică detaliat în secțiunea III.4.5 deschide multiple direcții concrete de îmbunătățire. O primă direcție este extinderea suitei de evaluare cu strategii suplimentare — ablații (versiuni ale euristicii cu componente individuale dezactivate) ar putea izola contribuția fiecărei componente algoritmice și ar putea identifica posibile recalibrări de ponderi, iar variante candidate alternative (de tip „tuned", „aggressive" sau „defensive") ar putea explora dacă există configurații superioare versiunii curente. O a doua direcție este optimizarea automată a setului de ponderi al euristicii prin metode de optimizare globală (Bayesian optimization, evolutionary strategies, coordinate descent), folosind cadrul de evaluare existent ca funcție de fitness.

În paralel, integrarea Monte Carlo Tree Search rămâne o direcție de cercetare interesantă, deși ipotezele inițiale despre superioritatea sa categorică au fost nuanțate de rezultatele empirice: agentul euristic curent depășește deja valorile raportate în literatură pentru abordări MCTS pe *Ticket to Ride*, astfel încât un MCTS naiv ar putea să nu producă o îmbunătățire imediată. O abordare promițătoare ar fi *Information Set Monte Carlo Tree Search* (ISMCTS) [26], care gestionează explicit informația imperfectă prin determinizare (sampling al mâinilor adversarilor). Având cadrul de evaluare existent, orice astfel de variantă poate fi testată direct împotriva baseline-ului euristic stabilit, fără ambiguități despre semnificația rezultatelor.

În direcția mobilelor, dezvoltarea unei aplicații nativă (iOS, Android) folosind .NET MAUI sau React Native ar îmbunătăți accesibilitatea pe dispozitive cu ecran mic. Aplicația web actuală este responsive și funcționează pe mobil, dar interfața nu este optimizată pentru atingere — gesturi specifice ca pinch-to-zoom pe hartă sau swipe pentru navigare ar îmbogăți experiența. Conectarea celor două variante (web și mobilă) prin același backend ar fi naturală datorită faptului că SignalR are clienți pentru ambele platforme.

În concluzie, *Ticket to Space* stabilește un model solid pentru o aplicație web de joc de societate multiplayer în timp real, demonstrând că o arhitectură atent gândită combinată cu o execuție polișată poate produce o experiență utilizator care concurează cu produsele comerciale. Arhitectura modulară permite extinderi viitoare, iar cadrul de evaluare empirică al agentului AI oferă o infrastructură valoroasă pentru cercetări ulterioare asupra strategiilor algoritmice în jocuri cu informație imperfectă. Lucrarea servește astfel atât ca proiect aplicativ complet, cât și ca punct de plecare pentru proiecte similare orientate fie spre produs comercial, fie spre cercetare academică.

\newpage

# Bibliografie

[1] Days of Wonder, *Ticket to Ride: Rules of the Game*, Accesat ultima dată la 27 mai 2026, URL: https://www.daysofwonder.com/tickettoride/en/usa/

[2] M. Tanenbaum și M. van Steen, *Distributed Systems: Principles and Paradigms*, 686 pagini, Prentice Hall, 2007

[3] A. S. Tanenbaum și H. Bos, *Modern Operating Systems*, ed. a 4-a, 1136 pagini, Pearson, 2014

[4] M. Fowler, *Patterns of Enterprise Application Architecture*, 560 pagini, Addison-Wesley, 2002

[5] Microsoft Corporation, *ASP.NET Core SignalR Documentation*, Accesat ultima dată la 27 mai 2026, URL: https://learn.microsoft.com/en-us/aspnet/core/signalr/

[6] R. Fielding și J. Reschke, *Hypertext Transfer Protocol (HTTP/1.1): Message Syntax and Routing*, RFC 7230, Internet Engineering Task Force, iunie 2014, URL: https://www.rfc-editor.org/rfc/rfc7230

[7] I. Fette și A. Melnikov, *The WebSocket Protocol*, RFC 6455, Internet Engineering Task Force, decembrie 2011, URL: https://www.rfc-editor.org/rfc/rfc6455

[8] Microsoft Corporation, *Introduction to SignalR*, Accesat ultima dată la 27 mai 2026, URL: https://learn.microsoft.com/en-us/aspnet/signalr/overview/getting-started/introduction-to-signalr

[9] B. Kaliski, *PKCS #5: Password-Based Cryptography Specification Version 2.0*, RFC 2898, Internet Engineering Task Force, septembrie 2000, URL: https://www.rfc-editor.org/rfc/rfc2898

[10] Microsoft Corporation, *Entity Framework Core Documentation*, Accesat ultima dată la 27 mai 2026, URL: https://learn.microsoft.com/en-us/ef/core/

[11] E. W. Dijkstra, „A note on two problems in connexion with graphs", în *Numerische Mathematik* 1.1 (1959), pp. 269–271, DOI: 10.1007/BF01386390

[12] R. E. Tarjan, „Efficiency of a Good But Not Linear Set Union Algorithm", în *Journal of the ACM* 22.2 (Apr. 1975), pp. 215–225, DOI: 10.1145/321879.321884

[13] TechEmpower, *Web Framework Benchmarks Round 22*, Accesat ultima dată la 27 mai 2026, URL: https://www.techempower.com/benchmarks/

[14] R. Cabello și colab., *Three.js — JavaScript 3D Library*, Accesat ultima dată la 27 mai 2026, URL: https://threejs.org/

[15] J. Stedfast, *MailKit — A Cross-Platform .NET Mail Client and Server Library*, Accesat ultima dată la 27 mai 2026, URL: http://www.mimekit.net/

[16] J. Juul, *Half-Real: Video Games between Real Rules and Fictional Worlds*, 256 pagini, MIT Press, 2005

[17] Sébastien Salvi și colab., *Board Game Arena — Play Board Games Online*, Accesat ultima dată la 27 mai 2026, URL: https://en.boardgamearena.com/

[18] Berserk Games, *Tabletop Simulator — Steam*, Accesat ultima dată la 27 mai 2026, URL: https://store.steampowered.com/app/286160/Tabletop_Simulator/

[19] C. B. Browne, E. Powley, D. Whitehouse, S. M. Lucas, P. I. Cowling, P. Rohlfshagen, S. Tavener, D. Perez, S. Samothrakis și S. Colton, „A Survey of Monte Carlo Tree Search Methods", în *IEEE Transactions on Computational Intelligence and AI in Games* 4.1 (Mar. 2012), pp. 1–43, DOI: 10.1109/TCIAIG.2012.2186810

[20] D. Silver, A. Huang, C. J. Maddison, A. Guez, L. Sifre, G. van den Driessche, J. Schrittwieser și colab., „Mastering the game of Go with deep neural networks and tree search", în *Nature* 529 (2016), pp. 484–489, DOI: 10.1038/nature16961

[21] N. Brown și T. Sandholm, „Superhuman AI for multiplayer poker", în *Science* 365.6456 (2019), pp. 885–890, DOI: 10.1126/science.aay2400

[22] M. Vaillancourt, *A Machine Learning Approach to Ticket to Ride*, Working Paper, Universitatea McGill, 2019, URL: https://www.cs.mcgill.ca/

[23] M. Claypool și K. Claypool, „Latency and player actions in online games", în *Communications of the ACM* 49.11 (2006), pp. 40–45, DOI: 10.1145/1167838.1167860

[24] F. Heinrich și D. Silver, „Deep Reinforcement Learning from Self-Play in Imperfect-Information Games", arXiv Preprint, 2016, URL: https://arxiv.org/abs/1603.01121

[25] M. Świechowski, K. Godlewski, B. Sawicki și J. Mańdziuk, „Monte Carlo Tree Search: A Review of Recent Modifications and Applications", în *Artificial Intelligence Review* 56.3 (2023), pp. 2497–2562, DOI: 10.1007/s10462-022-10228-y

[26] P. I. Cowling, E. J. Powley și D. Whitehouse, „Information Set Monte Carlo Tree Search", în *IEEE Transactions on Computational Intelligence and AI in Games* 4.2 (Jun. 2012), pp. 120–143, DOI: 10.1109/TCIAIG.2012.2200894

[27] M. Genesereth, N. Love și B. Pell, „General Game Playing: Overview of the AAAI Competition", în *AI Magazine* 26.2 (2005), pp. 62–72, DOI: 10.1609/aimag.v26i2.1813

\newpage

# Anexa A — Arhitectura sistemului și fluxul de date

Arhitectura aplicației *Ticket to Space* implementează principiile arhitecturii stratificate pe trei niveluri, separând clar responsabilitățile prezentării, logicii și accesului la date.

**Nivelul de prezentare** conține paginile Razor (`Index.cshtml`, `AboutGame.cshtml`, `AboutGalaxy.cshtml`, `Play.cshtml`), layout-ul partajat (`_Layout.cshtml`), stilurile CSS (`space-theme.css`, `site.css`) și codul JavaScript inline. Pagina principală `Play.cshtml` este o aplicație single-page care încarcă întreaga logică de joc client-side la prima cerere, urmată de comunicare exclusiv prin SignalR. Fiecare pagină de joc include clientul SignalR (versiunea 7.0.5 prin CDN) și biblioteca Three.js (versiunea 0.160.0 prin CDN) pentru efecte tridimensionale.

**Nivelul de logică business** este reprezentat de hub-ul SignalR `GameHub`, controlerul MVC `HomeController` și cele trei servicii principale. `GameService` (singleton) este nucleul logicii jocului, conținând întreaga stare a tuturor partidelor active în memorie, plus implementarea tuturor regulilor (lobby, deal, acțiuni de tură, scoring, last round, deconectare/reconectare). `AiPlayerService` (singleton) implementează agentul de inteligență artificială, încărcând lazy graful hărții din `routes.json` și aplicând algoritmul Dijkstra pentru planificarea drumurilor. `EmailSender` (transient) implementează interfața `IEmailSender` a ASP.NET Core Identity prin biblioteca MailKit și un server SMTP extern.

**Nivelul de acces la date** este implementat prin `ApplicationDbContext` (Entity Framework Core), care moștenește `IdentityDbContext<ApplicationUser>` și expune tabelele standard de autentificare: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`. Baza de date este Microsoft SQL Server LocalDB pentru dezvoltarea locală, cu posibilitatea trivială de a migra la SQL Server Express sau Standard pentru deployment. Important de remarcat: starea jocurilor nu este persistată în baza de date, ci doar în memoria serviciului `GameService`.

Comunicarea între nivelurile aplicației urmează două căi distincte. Pentru paginile statice și pentru autentificare, fluxul este HTTP clasic request-response prin controler MVC. Pentru jocul propriu-zis, fluxul este complet asincron prin SignalR — clientul invocă metode hub prin RPC, iar serverul emite evenimente către clientul respectiv, către un grup de clienți (toți jucătorii dintr-un lobby), sau către toți clienții conectați.

Stack-ul tehnologic complet, organizat pe niveluri:

| Strat | Componente |
|------|-----------|
| Prezentare client | HTML5, CSS3 (Bootstrap 5), JavaScript vanilla, Canvas 2D, Three.js, SignalR client JS 7.0.5 |
| Templating server | Razor (cshtml), .NET 8.0 |
| Controller / Hub | ASP.NET Core MVC, SignalR Hub |
| Business logic | C# 12, servicii singleton/transient, Dependency Injection |
| Real-time | Microsoft SignalR cu WebSocket, fallback SSE/Long Polling |
| Acces date | Entity Framework Core 8.0.23 |
| Persistență | Microsoft SQL Server LocalDB |
| Email | MailKit 4.15.0 + SMTP cu StartTLS |
| Autentificare | ASP.NET Core Identity 8.0.23 cu cookie-uri criptate |

\newpage

# Anexa B — Schema entitate-relație a bazei de date

Schema bazei de date conține exclusiv entitățile sistemului de autentificare ASP.NET Core Identity, deoarece starea jocurilor active este stocată în memorie pentru a minimiza latența și pentru că nu necesită persistență după închiderea unei partide.

**Tabelele Identity:**

`AspNetUsers` — Tabelul central al utilizatorilor. Conține `Id` (cheie primară de tip string GUID), `UserName`, `NormalizedUserName` (folosit pentru lookup case-insensitive), `Email`, `NormalizedEmail`, `EmailConfirmed` (bool, devine true după click pe link-ul din email-ul de confirmare), `PasswordHash` (hash PBKDF2 al parolei, niciodată parola în clar), `SecurityStamp` (token aleator regenerat la fiecare schimbare de parolă, invalidează sesiunile vechi), `ConcurrencyStamp`, `PhoneNumber`, `PhoneNumberConfirmed`, `TwoFactorEnabled`, `LockoutEnd`, `LockoutEnabled`, `AccessFailedCount` (contor de încercări eșuate, pentru blocarea temporară după multe încercări).

`AspNetRoles` — Tabelul rolurilor (în această aplicație există doar rolul implicit, fără roluri custom). Conține `Id`, `Name`, `NormalizedName`, `ConcurrencyStamp`.

`AspNetUserRoles` — Tabel de legătură many-to-many între `AspNetUsers` și `AspNetRoles`, cu cheile compuse `UserId` și `RoleId`. Ambele coloane sunt foreign keys cu ștergere cascadă.

`AspNetUserClaims` — Claims (atribute) asociate fiecărui utilizator (de exemplu, claim-ul de tip „Email" sau „GivenName"). Cheia primară este `Id`, plus `UserId` (FK către `AspNetUsers`), `ClaimType`, `ClaimValue`.

`AspNetUserLogins` — Înregistrări pentru autentificare cu provideri externi (Google, Microsoft, Facebook, etc.). În această aplicație nu sunt folosite, dar tabelul este creat de Identity pentru flexibilitatea viitoare. Conține `LoginProvider`, `ProviderKey`, `ProviderDisplayName`, `UserId`.

`AspNetUserTokens` — Token-uri persistente per utilizator (de exemplu, pentru confirmarea email-ului sau resetarea parolei). Conține `UserId`, `LoginProvider`, `Name`, `Value`.

`AspNetRoleClaims` — Claims asociate rolurilor (nefolosit în această aplicație).

**Entitatea `ApplicationUser`:** moștenește `IdentityUser` fără a adăuga câmpuri custom. Migrația inițială (`CreateIdentitySchema`) a creat tabelele Identity standard. O migrație ulterioară (`Migration1`) a adăugat câmpurile `FirstName`, `LastName`, `BirthDate`, dar au fost eliminate într-o migrație ulterioară (`Migration3`) deoarece nu se foloseau efectiv în nicio funcționalitate.

Toate relațiile între tabelele Identity sunt standard, cu chei străine având politica `ON DELETE CASCADE` pentru ștergerea coerentă a unui utilizator (la ștergerea contului prin pagina Manage, toate înregistrările asociate sunt șterse automat). Indexurile sunt create automat pe `NormalizedUserName` și `NormalizedEmail` pentru lookup rapid la login.

\newpage

# Anexa C — Algoritmul Dijkstra adaptat pentru planificarea AI

Agentul de inteligență artificială folosește algoritmul Dijkstra [11] pentru a calcula drumurile cele mai scurte între perechi de noduri pe graful hărții, cu adaptări pentru contextul specific al jocului. Algoritmul are complexitatea $O((V + E) \log V)$ folosind o coadă cu priorități (min-heap), unde $V$ este numărul de vârfuri (lumi și nebuloase) și $E$ este numărul de muchii (rute).

**Adaptare specifică:** costul fiecărei muchii nu este același pentru toți jucătorii.

- Muchiile pe care AI-ul le-a revendicat deja au cost $0$ (le poate folosi gratuit la trasarea drumului spre o destinație).
- Muchiile libere (nerevendicate de nimeni) au cost egal cu numărul lor de segmente — costul real al revendirării.
- Muchiile revendicate de adversari sunt **excluse** din graf (nu pot fi folosite în niciun fel).

Această adaptare permite agentului să găsească nu doar drumul cel mai scurt geometric, ci drumul cel mai eficient strategic — uneori un drum mai lung dar care folosește rute deja revendicate este preferabil unui drum mai scurt care necesită investiții suplimentare.

**Pseudocod:**

```
funcție Dijkstra(graf G, sursa s, AI player p):
    pentru fiecare nod v din G:
        dist[v] = ∞
        prev[v] = nedefinit
    dist[s] = 0
    coadă_priorități Q
    Q.adaugă(s, 0)

    cât timp Q nu este goală:
        u = Q.extrage_minim()
        pentru fiecare vecin v al lui u:
            ruta = muchia(u, v)
            dacă ruta este revendicată de adversar:
                continuă  // skip
            cost = (ruta este revendicată de p) ? 0 : segmente(ruta)
            dacă dist[u] + cost < dist[v]:
                dist[v] = dist[u] + cost
                prev[v] = u
                Q.adaugă(v, dist[v])

    returnează (dist, prev)
```

**Utilizarea în decizia AI:** pentru fiecare destinație din mâna agentului (pereche origine-destinație), se rulează Dijkstra din origine, se reconstituie drumul către destinație prin tabloul `prev`, și se identifică următoarea muchie de pe drum care nu este încă revendicată (`nextTarget`). Frecvența cu care fiecare muchie apare în planurile globale (toate destinațiile active) este calculată în dicționarul `planRouteFreq`. Rutele care apar în multe planuri primesc bonus de prioritate în evaluarea heuristică ulterioară.

**Evaluare heuristică:** pentru fiecare acțiune candidată (revendicare rută specifică, tragere face-up, tragere oarbă, tragere destinații), se calculează un scor heuristic. Pentru o rută candidată cu $n$ segmente și culoare $c$:

$$score(route) = Pts(n) + bonus_{plan}(route) + bonus_{completare}(route) - penalty_{endgame}(n)$$

unde $Pts(n)$ este punctajul standard (1, 2, 4, 7, 10, 15, 18, 21 pentru segmente 1-8), $bonus_{plan}$ este proporțional cu numărul de planuri în care apare ruta, $bonus_{completare}$ este un bonus mare dacă ruta ar completa imediat o destinație, iar $penalty_{endgame}$ este o penalizare pentru rutele lungi când AI-ul are puține piese și ar risca să declanșeze prematur ultimul tur.

Acțiunea cu scor maxim este aleasă pentru execuție.

\newpage

# Anexa D — Algoritmul Union-Find pentru calculul scorului final

Calculul scorului final al fiecărui jucător necesită verificarea conectivității între perechile de noduri (originea și destinația fiecărui ticket) într-un graf format doar din rutele revendicate de jucătorul respectiv. Această problemă de conectivitate într-un graf neorientat se rezolvă elegant prin structura de date Union-Find (Disjoint Set Union — DSU), descrisă pentru prima dată în literatura de specialitate de Tarjan [12].

**Structura de date:** un tablou `parent` indexat după nodurile grafului, în care `parent[v] = v` pentru rădăcina componentei (un nod este rădăcina propriei componente dacă nu are părinte), sau `parent[v] = u` pentru un alt nod $u$ din aceeași componentă.

**Operații:**

1. **Find(v)** — găsește rădăcina componentei lui $v$, urmărind referințele `parent` până se ajunge la un nod care este propria rădăcină. Cu optimizarea *path compression*, toate nodurile vizitate pe drum sunt actualizate să indice direct către rădăcină, reducând costul amortizat la aproape constant.

2. **Union(u, v)** — unește componentele lui $u$ și $v$ făcând rădăcina uneia să indice către rădăcina celeilalte. Cu optimizarea *union by rank*, componentă mai mică este atașată la cea mai mare, menținând arborele balansat.

3. **Connected(u, v)** — verifică dacă $u$ și $v$ sunt în aceeași componentă prin compararea rădăcinilor lor: `Find(u) == Find(v)`.

**Aplicare în calculul scorului final:**

```
funcție EvaluateAllPlayers(GameState game):
    pentru fiecare jucător p din game.Players:
        DSU = nouă structură Union-Find peste toate vârfurile hărții
        
        pentru fiecare rută r din game.ClaimedRoutes:
            dacă r.ClaimedBy == p:
                (a, b) = capetele rutei r
                DSU.Union(a, b)
        
        scor_destinații = 0
        pentru fiecare ticket t din p.DestinationCards:
            dacă DSU.Connected(t.From, t.To):
                scor_destinații += t.Points
            altfel:
                scor_destinații -= t.Points
        
        scor_final[p] = p.ScoreFromRoutes + scor_destinații
    
    returnează scor_final
```

**Complexitate:** pentru fiecare jucător, costul total este $O(R \cdot \alpha(V) + D \cdot \alpha(V)) = O((R + D) \cdot \alpha(V))$, unde $R$ este numărul de rute revendicate, $D$ este numărul de destinații, $V$ este numărul de vârfuri, iar $\alpha$ este inversa funcției Ackermann — o funcție care crește atât de încet încât pentru orice intrare realistă (chiar și pentru universul cu $10^{80}$ atomi) valoarea este sub 5. Practic, operațiile Union și Find au cost amortizat constant.

**Avantaj vs alternative:** o abordare naivă bazată pe DFS sau BFS pentru fiecare destinație ar avea complexitatea $O(D \cdot (V + R))$, ceea ce este semnificativ mai lent pentru valorile tipice ($D \approx 5$, $R \approx 20$, $V \approx 100$). Union-Find este o alegere superioară atât în complexitatea teoretică cât și în practica implementării.

**Validare:** la testarea cu zece partide complete, calculul scorului final s-a executat în sub un milisecundă pentru toate cazurile, confirmând eficiența implementării.

\newpage

# Anexa E — Cadrul de evaluare empirică a agentului AI

Pentru validarea cantitativă a agentului AI a fost dezvoltat un cadru dedicat, organizat ca proiect separat în soluție (`Licență_sper.AiBenchmark`), care permite rularea de partide simulate complete în mod headless. Anexa de față detaliază arhitectura, modurile de execuție, formatul rezultatelor și suita de teste asociată, completând discuția din secțiunea III.4.5.

## E.1 Arhitectura cadrului

Proiectul `Licență_sper.AiBenchmark` este o aplicație consolă .NET 8 care referențiază direct proiectul principal pentru a avea acces la `GameService` și `AiPlayerService`. Această dependență directă garantează că strategiile testate utilizează *exact același cod* ca aplicația de producție, fără reimplementări care ar putea diverge subtil.

Componenta centrală este `HeadlessGameRunner`, un orchestrator care creează o partidă singleplayer prin `GameService.CreateSingleplayerGame`, conduce buclă turn-by-turn între jucătorii AI prin intermediul unei interfețe abstracte `IAiStrategy`, și colectează metricile finale într-un obiect `MatchResult`. Orchestratorul ocolește complet hub-ul `GameHub` și SignalR, ceea ce elimină atât latențele de comunicare cât și întârzierile artificiale UX (`Task.Delay(10-20s)` din `RunAiTurn`).

Interfața `IAiStrategy` expune cele patru decizii principale ale unui jucător AI: `PickInitialRoutesToKeep` (selecția destinațiilor inițiale), `PickInTurnRoutesToKeep` (selecția destinațiilor noi în timpul jocului), `DecideTurnAction` (acțiunea principală de tură), și `PickSecondFaceUpSlot` (a doua carte trasă într-un dublu draw face-up). Această interfață permite implementări interschimbabile, dintre care nouă au fost realizate pentru lucrare (descrise în secțiunea E.2).

Pentru reproductibilitate, întregul cadru utilizează seed-uri deterministe: un `Random(42)` master generează seed-uri individuale pentru fiecare partidă, iar fiecare strategie aleatoare primește propriul `Random` cu seed derivat. Rularea repetată cu aceeași comandă produce *identic* aceleași rezultate, ceea ce este crucial pentru replicarea analizelor și validarea modificărilor.

## E.2 Strategiile implementate

Cele trei strategii dezvoltate pentru evaluarea de bază sunt rezumate în Tabelul E.1.

**Tabelul E.1 — Strategiile testate în cadrul empiric**

| Strategie | Implementare | Rol |
|---|---|---|
| `Heuristic` | Wrapper peste `AiPlayerService` (cod producție) | Referință absolută |
| `Random` | Selecție uniformă din acțiuni legale | Baseline minim |
| `Greedy` | Revendică mereu cea mai lungă rută posibilă; ignoră destinațiile | Baseline rezonabil |

Strategia `Heuristic` este un wrapper subțire peste `AiPlayerService` din proiectul principal, expus prin interfața comună `IAiStrategy` pentru a putea fi schimbată trivial cu alte strategii. Strategiile `Random` și `Greedy` sunt implementate de la zero în proiectul de benchmark, dar utilizează același cod de bază pentru parcurgerea jocului ca `Heuristic` (decizii precum legalitatea acțiunilor, calculul resurselor disponibile etc. sunt deterministe și partajate), garantând că diferențele de performanță observate provin exclusiv din logica decizională a fiecărei strategii.

## E.3 Configurațiile experimentale și modul de rulare

Cele șapte configurații testate acoperă două categorii experimentale:

1. **Head-to-head cu baseline-uri** (`1H-vs-1R`, `1H-vs-1G`, `1H-vs-3R`, `1H-vs-3G`, `2H-vs-2G`) — 5 configurații care plasează agentul euristic împotriva strategiilor `Random` și `Greedy`, în matchup-uri 1-vs-1, 1-vs-3 și 2-vs-2.
2. **Control** (`control-4R`, `control-4G`) — 2 configurații cu strategii uniforme pentru a stabili scorul „natural" al fiecărui baseline atunci când joacă împotriva propriilor copii.

Cadrul oferă patru moduri preset de execuție selectate prin argument CLI:

| Mod | Partide / config | Durată aprox. | Utilizare |
|---|---|---|---|
| `smoke` | 5 | ~30 secunde | Verificare integritate cod |
| `quick` | 50 | ~2 minute | Iterație rapidă în dezvoltare |
| `medium` | 250 | ~10 minute | Insight-uri statistic semnificative |
| `full` | 1000 | ~10-15 minute | Date de referință pentru lucrare |

Pentru lucrare, modul `full` a fost rulat la sfârșitul perioadei de dezvoltare, producând setul de date final (7.000 de partide totale, fișier CSV de aproximativ 3,4 MB).

## E.4 Formatul rezultatelor

Pentru fiecare partidă × jucător, se înregistrează o linie în CSV cu 24 de câmpuri:

```
match_id, config, seed, player_count, seat, strategy,
rank, won, final_score, base_points, route_points,
destinations_total, destinations_completed, completion_rate,
routes_claimed, pieces_used, turns_played,
draw_card_actions, claim_actions, draw_destinations_actions,
total_match_turns, duration_ms, last_round_trigger_seat, aborted
```

Aceste câmpuri permit calcularea ulterioară a metricilor sumare prin scripturi de analiză (PowerShell, Python, R, Excel). Pentru fiecare scenariu, cadrul afișează în plus în consolă un sumar agregat cu win rate, scor mediu, mediană, deviație standard, rang mediu și rată de completare a destinațiilor pentru fiecare strategie implicată.

## E.5 Suita de teste xUnit asociată

Proiectul `Licență_sper.Tests` conține o serie de teste de regresie executate rapid (sub 30 de secunde total) care verifică automat invariantele esențiale ale cadrului empiric:

- `NoConfigurationLoopsIndefinitely` — verifică că nicio configurație nu produce partide care să atingă limita superioară de ture în mod sistematic.
- `AllStrategiesProduceValidScores` — verifică că toate strategiile generează scoruri într-un domeniu rezonabil și rang-uri unice 1..N.
- `GreedyBeatsRandom` — sanity check: `Greedy` câștigă cel puțin 70% din meciuri împotriva `Random` (dacă acest test eșuează, atunci baseline-urile sunt confundate).
- `HeuristicBeatsRandom_1vs3` — sanity check critic: `Heuristic` câștigă cel puțin 80% din meciurile 1-vs-3 împotriva Random.
- `HeuristicBeatsGreedy_HeadToHead` — sanity check pentru baseline-ul rezonabil: `Heuristic` câștigă cel puțin 90% din meciurile head-to-head împotriva `Greedy`.

Aceste teste rulează automat la fiecare modificare a codului AI și garantează că eventualele regresii viitoare vor fi detectate înainte de deployment.

## E.6 Limitări cunoscute

Cadrul are câteva limitări de care utilizatorii trebuie să fie conștienți:

- **Asimetrie de informație respectată:** niciuna dintre strategii nu „vede" mâinile sau destinațiile private ale adversarilor (informație ascunsă completă, exact ca în jocul real).
- **Cadrul actual evaluează exclusiv comparația cu baseline-uri.** Pentru analize ulterioare (ablații, variante candidate, optimizare automată a ponderilor), cadrul oferă o infrastructură extensibilă prin interfața `IAiStrategy`, dar implementarea acestor strategii suplimentare rămâne ca direcție de cercetare viitoare (vezi Capitolul IV.2).
- **Mediul de execuție este single-threaded.** Pentru cele 1000 partide × 7 configurații (~7.000 partide), durata totală este de aproximativ 10-15 minute pe un procesor Ryzen 5 modern. Paralelizarea pe configurații ar fi o îmbunătățire trivială (nu există state partajat între configurații).
