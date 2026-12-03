// Isolated transport validation only. Never copy this handler into the game.
namespace SeaWolf.Voice
{
    public static class PipecatVoiceCommands
    {
        public readonly struct Result
        {
            public readonly bool Ok;
            public readonly string Message;
            public Result(bool ok, string message) { Ok = ok; Message = message; }
        }

        // The fixture does not send arcade commands. This prevents game/scene side effects
        // if a test peer does send one; real launch/menu/volume actions are not validated.
        public static Result Execute(VoiceCommand command) =>
            new Result(false, "Arcade actions are not exercised by transport validation.");
    }
}
