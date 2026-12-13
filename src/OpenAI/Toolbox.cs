namespace AIShiftImporter.OpenAI;

/// <summary>Strict Responses API tools with no write operations.</summary>
internal static class Toolbox
{
    internal static IEnumerable<object> Definitions(bool workbook)
    {
        if (workbook)
        {
            yield return Function(READ, "Read all rows from one listed sheet.", new { sheet = _text });
        }

        yield return Function(LOOKUP, "Verify all personnel numbers in one database lookup.",
            new { ids = new { type = "array", items = _text } });
        yield return Function(FINISH, "Return the entire proposal. Set issue to a question if review is needed.",
            new
            {
                evidence = _text,
                issue = _text,
                rows = new
                {
                    type = "array",
                    items = Schema(new
                    {
                        employeeId = _text,
                        date = _text,
                        start = _text,
                        end = _text,
                        evidence = Schema(new
                        {
                            sheet = _text,
                            cells = new { type = "array", items = _text },
                            line = new { type = "integer" },
                            sourceText = _text
                        })
                    })
                }
            });
    }

    private static object Function(string name, string description, object parameters) =>
        new { type = "function", name, description, strict = true, parameters = Schema(parameters) };

    private static object Schema(object properties) => new
    {
        type = "object",
        properties,
        required = properties.GetType().GetProperties().Select(p => p.Name),
        additionalProperties = false
    };

    internal const string READ = "table_read";
    internal const string LOOKUP = "lookup_employees";
    internal const string FINISH = "submit_roster";
    private static readonly object _text = new { type = "string" };
}
