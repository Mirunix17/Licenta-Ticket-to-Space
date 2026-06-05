using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Contract comun pentru toate strategiile evaluate în benchmark.
    /// Fiecare implementare ia decizii pe baza stării publice a jocului
    /// (GameState) și a propriei stări (GamePlayer) — identic cu informația
    /// disponibilă unui jucător uman.
    ///
    /// Sigur: nu are voie să citească mâinile altor jucători, nici ordinea
    /// din DrawDeck. Aceleași constrângeri ca în AiPlayerService.
    /// </summary>
    public interface IAiStrategy
    {
        /// <summary>Numele afișat în CSV și log-uri (ex: "Heuristic", "Greedy", "Random").</summary>
        string Name { get; }

        /// <summary>
        /// La startul partidei, AI-ul primește 3 destinații scurte oferite (plus
        /// 1 lungă forțată, deja adăugată în mâna sa). Returnează ID-urile celor
        /// pe care vrea să le păstreze. Minim 1.
        /// </summary>
        List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered);

        /// <summary>
        /// În timpul partidei, dacă AI-ul a decis să tragă destinații noi, primește
        /// 3 cărți și trebuie să păstreze minim 1.
        /// </summary>
        List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered);

        /// <summary>
        /// Decizia principală a turului: claim rută / draw face-up / draw blind /
        /// draw destinations.
        /// </summary>
        AiAction DecideTurnAction(GameState game, GamePlayer ai);

        /// <summary>
        /// La un face-up draw, după prima tragere AI-ul poate trage o a doua
        /// carte (NU joker). Returnează slot-ul preferat sau null dacă nu există
        /// opțiune validă.
        /// </summary>
        int? PickSecondFaceUpSlot(GameState game, GamePlayer ai);
    }
}
