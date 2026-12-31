using System.Text.Json.Nodes;
using Mizan.Application.Queries;
using Mizan.Contracts.Ai;
using Mizan.Domain.Guidance;

namespace Mizan.Application.Tools.Catalogue;

/// <summary>General health guidance with its sources, apart from anyone's own log.</summary>
public static class GuidanceTools
{
    public static IReadOnlyList<TaskTool> All { get; } =
    [
        new TaskTool
        {
            Name = "get_health_notes",
            Title = "Health notes with sources",
            Description = "Short reviewed notes on exercise, strength, food, protein, energy, sleep and habits, each with who it applies to, "
                + "what kind of evidence carries it, its limits and its source. Read them before you answer a general question on one of these "
                + "(how much protein, salt, exercise or sleep is enough, or whether a missed day matters). Answer in your own words, say who it holds for, "
                + "keep the limits that matter to the person, and link the source. When no note covers the question, say that your answer is general knowledge. "
                + "They hold nothing about the person and replace no clinician.",
            Kind = ToolKind.Read,
            Properties = new JsonObject
            {
                ["topic"] = ToolSchema.Enum("One topic; leave it out for every note.", HealthNotes.Topics),
            },
            Modes =
            [
                new ToolMode
                {
                    Name = "notes",
                    Summary = "The notes on a topic, or all of them.",
                    Area = ToolMode.AnyConnection,
                    Impersonal = true,
                    Surfaces = ToolSurface.Both,
                    Requests = [typeof(GetHealthNotesQuery)],
                    Build = (args, _) => new GetHealthNotesQuery(args.OptionalString("topic")),
                    Shape = result => result is IReadOnlyList<HealthNote> notes ? new { notes } : result,
                    Describe = result => result is IReadOnlyList<HealthNote> notes
                        ? "Read the health notes.\n" + string.Join("\n\n", notes.Select(Text))
                        : TaskToolRunner.Serialize(result),
                    // Reading every topic at once does not say which one the answer rests on.
                    Sources = result => result is IReadOnlyList<HealthNote> notes && notes.Select(n => n.Topic).Distinct().Count() == 1
                        ? notes.Select(n => n.Source).Distinct().Select(s => new AiSourceDto(s.Title, s.Publisher, s.Year, s.Url)).ToList()
                        : [],
                },
            ],
        },
    ];

    private static string Text(HealthNote note) =>
        $"{note.Claim}\nWho: {note.AppliesTo}\nIn practice (Mizan's suggestion): {note.InPractice}\nEvidence: {note.Evidence}\nLimits: {note.Limits}\n"
        + $"Source: [{note.Source.Title}, {note.Source.Publisher}, {note.Source.Year}]({note.Source.Url})";
}
