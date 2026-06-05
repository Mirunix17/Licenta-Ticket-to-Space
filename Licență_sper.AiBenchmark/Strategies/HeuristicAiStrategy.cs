using Licență_sper.Models;
using Licență_sper.Services;

namespace Licență_sper.AiBenchmark.Strategies
{
    /// <summary>
    /// Wrapper subțire peste <see cref="AiPlayerService"/> existent — strategia
    /// folosită în producție (singleplayer). Zero modificări la cod producție:
    /// reutilizăm instanța AiPlayerService injectată din DI.
    /// </summary>
    public class HeuristicAiStrategy : IAiStrategy
    {
        private readonly AiPlayerService _ai;
        public string Name { get; }

        public HeuristicAiStrategy(AiPlayerService ai, string name = "Heuristic")
        {
            _ai = ai;
            Name = name;
        }

        public List<string> PickInitialRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => _ai.PickInitialRoutesToKeep(game, ai, offered);

        public List<string> PickInTurnRoutesToKeep(
            GameState game, GamePlayer ai, List<DestinationCard> offered)
            => _ai.PickInTurnRoutesToKeep(game, ai, offered);

        public AiAction DecideTurnAction(GameState game, GamePlayer ai)
            => _ai.DecideTurnAction(game, ai);

        public int? PickSecondFaceUpSlot(GameState game, GamePlayer ai)
            => _ai.PickSecondFaceUpSlot(game, ai);
    }
}
