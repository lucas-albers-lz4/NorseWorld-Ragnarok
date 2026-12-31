using System.Reflection;
using NWR.Game;
using NWR.Harness;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    // A failed load can leave the engine unusable. Never inspect game state
    // or include exception messages, file paths or stack traces in this case.
    public static string FailureReport(string client, Exception error) =>
        Header(client) + $"Error: {error.GetBaseException().GetType().Name}\n";

    static string Header(string client)
    {
        var build = typeof(Midgard).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        return $"Midgard diagnostics\nClient: {client}\nBuild: {build?.InformationalVersion ?? "unknown"}\n";
    }

    public string DiagnosticReport(string client)
    {
        var p = game.Player;
        var field = p.CurrentField;
        var messages = ((HeadlessHost)GlobalVars.nwrHost).Messages.TakeLast(12);
        return Header(client) +
            (Dead ? "Game over\n" : $"Turn: {Turn}\n") +
            $"Land: {field.LandID}\nLayer: {p.LayerID}\nField: {field.Coords.X}, {field.Coords.Y}\n" +
            $"Position: {Position}\nClass: {p.Entry.Name}\nLevel: {p.Level}\n{Health}\n" +
            $"State: {p.State} / {game.TurnState}\nMovement: {MovementFeedback}\n" +
            "Recent messages:\n" + string.Join("\n", messages) + "\n";
    }
}
