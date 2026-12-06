using System.Text;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     Runs one help command: reads its arguments, creates the catalog when it is needed, selects the answer, and writes
///     it with the exit code of the contract.
/// </summary>
/// <remarks>
///     <para>
///         The order of work is fixed. The arguments are read first, and a usage error is reported without creating the
///         catalog. A card command is then offered to the fallback resolver of the tool. Only after that is the catalog
///         factory called, once for the command. A defective catalog ends the command with exit code 70; arguments that
///         name nothing end it with exit code 2.
///     </para>
///     <para>
///         The dispatcher holds only the options it was created with, so one dispatcher serves any number of commands,
///         including concurrent ones. The writers are read from the options on each command, so a tool may change the
///         console writers between commands, and a writer provider is called each time the dispatcher writes. This part holds the flow of a command; the other parts select the answer of
///         each mode and look up cards and examples.
///     </para>
/// </remarks>
internal sealed partial class CliDispatcher
{
    /// <summary>
    ///     The least width of a wrapped line when the width of the console is used.
    /// </summary>
    private const int AutoMinimumWidth = 40;

    /// <summary>
    ///     The most width of a wrapped line when the width of the console is used.
    /// </summary>
    private const int AutoMaximumWidth = 120;

    /// <summary>
    ///     The width of a wrapped line when the width of the console is asked for but not available.
    /// </summary>
    private const int FallbackWidth = HelpRenderOptions.DefaultWidth;

    /// <summary>
    ///     The placeholder for a topic in the command that the heading of the index shows.
    /// </summary>
    private const string TopicPlaceholder = "<topic>";

    /// <summary>
    ///     The most valid names a not-found hint lists; above it the first ones are listed and the rest are counted, so
    ///     a long list does not bury the sentence that tells how to list or search them, and the JSON candidates still
    ///     hold every name.
    /// </summary>
    private const int MaxHintNames = 10;

    /// <summary>
    ///     The hanging indent of the continuation lines of a hint sentence that is wider than the width.
    /// </summary>
    private const string HintIndent = "  ";

    /// <summary>
    ///     The options of the helper.
    /// </summary>
    private readonly HelpCliOptions _options;

    /// <summary>
    ///     The template of the command that prints a card.
    /// </summary>
    private readonly string _commandTemplate;

    /// <summary>
    ///     Creates a dispatcher.
    /// </summary>
    /// <param name="options">The options, already checked. Must not be null.</param>
    public CliDispatcher(HelpCliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;

        // The tool name of the options is the one users type, whatever name the catalog has for its tool
        _commandTemplate = options.CommandTemplate ?? $"{options.ToolName} {options.Verb} {{path}}";
    }

    /// <summary>
    ///     Gets the sentence that points a user at the help command.
    /// </summary>
    public string Footer => $"Run '{_options.ToolName} {_options.Verb}' for topics and examples.";

    /// <summary>
    ///     Runs a help command.
    /// </summary>
    /// <param name="arguments">The arguments that follow the verb. Must not be null or contain null.</param>
    /// <returns>
    ///     The exit code: by default 0 for success, 2 for wrong arguments or unknown names, 70 for a defective catalog.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="arguments"/> is null or contains null.</exception>
    public int Run(IReadOnlyList<string> arguments)
    {
        var parsed = CliArgumentParser.Parse(arguments, _options.EnableLanguageOption);
        if (parsed.Request is not { } request)
        {
            var usage = new CliFailure(JsonDocumentWriter.UsageErrorCode, parsed.Message!, parsed.Hint, null);
            return Report(usage, parsed.JsonRequested ? HelpFormat.Json : HelpFormat.Text, _options.DefaultWidth);
        }

        var render = CreateRenderOptions(request);

        // A subject that the tool owns is answered before the catalog is even created
        if (request.Mode == CliMode.Card && _options.FallbackResolver?.Invoke(request.Path) is { } answer)
        {
            Write(Output, answer.Text);
            return answer.ExitCode;
        }

        var catalog = CreateCatalog(request, out var failure);
        var outcome = catalog is null ? CliOutcome.Fail(failure!) : Execute(catalog, request, render);
        if (outcome.Failure is not null)
        {
            return Report(outcome.Failure, request.Format, WrapWidth(render));
        }

        Write(Output, outcome.Text!);
        return _options.ExitCodes.Success;
    }

    /// <summary>
    ///     Gets the writer for output: the fixed writer, else the result of the provider now, else the console.
    /// </summary>
    private TextWriter Output => _options.Output ?? _options.OutputProvider?.Invoke() ?? Console.Out;

    /// <summary>
    ///     Gets the writer for errors: the fixed writer, else the result of the provider now, else the console.
    /// </summary>
    private TextWriter Error => _options.Error ?? _options.ErrorProvider?.Invoke() ?? Console.Error;

    /// <summary>
    ///     Creates the catalog with the configuration or the factory of the tool.
    /// </summary>
    /// <param name="request">The request, which holds the culture.</param>
    /// <param name="failure">Receives the failure when no catalog could be created.</param>
    /// <returns>The catalog, or <see langword="null"/> when the factory failed with a catalog exception.</returns>
    private HelpCatalog? CreateCatalog(CliRequest request, out CliFailure? failure)
    {
        failure = null;
        try
        {
            var catalog = _options.ConfigureCatalog is not null
                ? HelpCatalog.Create(_options.GetCatalogConfiguration(request.Culture))
                : _options.CatalogFactory!(request.Culture);
            if (catalog is not null)
            {
                return catalog;
            }

            failure = new CliFailure(JsonDocumentWriter.CatalogErrorCode, "Help is unavailable: the tool created no catalog.", null, null);
        }
        catch (HelpCatalogException exception)
        {
            failure = new CliFailure(
                JsonDocumentWriter.CatalogErrorCode,
                $"Help is unavailable: {exception.Problems[0].ToDisplayText()}",
                null,
                null);
        }

        return null;
    }

    /// <summary>
    ///     Writes a failure and gives its exit code.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <param name="format">The output format; JSON writes the error document to the output.</param>
    /// <param name="width">The width at which the error lines are wrapped, or 0 for no wrapping.</param>
    /// <returns>The exit code.</returns>
    private int Report(CliFailure failure, HelpFormat format, int width)
    {
        if (format == HelpFormat.Json)
        {
#if NET
            Write(Output, WriteJsonError(failure));
#else
            // .NET Standard 2.0 has neither a custom envelope nor a custom error body: the default document is written
            Write(Output, JsonDocumentWriter.WriteError(null, failure.Code, failure.Message, failure.Hint, failure.Candidates));
#endif
        }
        else if (_options.TextError is { } textError)
        {
            // The tool writes the error in its own layout; an empty or null text writes nothing
            var text = textError(CreateError(failure, width));
            if (text is { Length: > 0 })
            {
                Write(Error, text);
            }
        }
        else
        {
            Write(Error, FormatError(failure, width));
        }

        return failure.GetExitCode(_options.ExitCodes);
    }

    /// <summary>
    ///     Creates the data of a failure for the callbacks of the tool.
    /// </summary>
    /// <remarks>
    ///     The candidates belong to the codes that name something; every other code has none, as in the default body of
    ///     a JSON error.
    /// </remarks>
    /// <param name="failure">The failure.</param>
    /// <param name="width">The width at which the helper wraps the text of the error, or 0 for none.</param>
    /// <returns>The data of the error.</returns>
    private static HelpCliError CreateError(CliFailure failure, int width)
    {
        IReadOnlyList<string> candidates = failure.Code is JsonDocumentWriter.NotFoundCode or JsonDocumentWriter.AmbiguousCode
            ? failure.Candidates ?? []
            : [];
        return new HelpCliError(failure.Code, failure.Message, failure.Hint, candidates, width);
    }

    /// <summary>
    ///     Writes the text of a failure: <c>Error: {message}</c> and the lines of the hint, each line wrapped at the width.
    /// </summary>
    /// <remarks>
    ///     The hints are made of whole sentences, one per line, and are wrapped only here, when they are written, so
    ///     that <see cref="HelpCliOptions.TextError"/> receives them unwrapped. A line that fits is written as it is, so
    ///     a hint keeps its own line breaks and spacing; only a line wider than the width is wrapped, so that the error
    ///     obeys the same width as the rest of the help. Every sentence starts at column 0 and its continuation lines
    ///     are indented by two spaces, the same hanging indent as the options line of the index, so a reader sees where
    ///     each sentence starts (the same layout as <see cref="HelpCliError.FormatHint"/> with an empty label). The
    ///     width of a usage error is the default width of the helper, because the request that would name a width could
    ///     not be read.
    /// </remarks>
    /// <param name="failure">The failure.</param>
    /// <param name="width">The width, or 0 for no wrapping.</param>
    /// <returns>The text, without a trailing line feed.</returns>
    private static string FormatError(CliFailure failure, int width)
    {
        var lines = new List<string> { $"Error: {failure.Message}" };
        if (failure.Hint is not null)
        {
            lines.AddRange(failure.Hint.Split('\n'));
        }

        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            if (width == 0 || line.Length <= width)
            {
                builder.Append(line).Append('\n');
            }
            else
            {
                TextWrapper.Append(builder, line, width, string.Empty, HintIndent);
            }
        }

        return builder.ToString().TrimEnd('\n');
    }

#if NET
    /// <summary>
    ///     Writes the error document of a failure inside the envelope of the tool, with the body of the tool when it has one.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The document.</returns>
    private string WriteJsonError(CliFailure failure)
    {
        var options = new HelpRenderOptions { JsonEnvelope = _options.JsonEnvelope };
        var body = _options.JsonError;
        if (body is null)
        {
            return JsonDocumentWriter.WriteError(options, failure.Code, failure.Message, failure.Hint, failure.Candidates);
        }

        // JSON is never wrapped, so the width of the error is 0
        var error = CreateError(failure, 0);
        return JsonDocumentWriter.WriteError(
            options,
            failure.Code,
            failure.Message,
            failure.Hint,
            failure.Candidates,
            writer => body(writer, error));
    }
#endif

    /// <summary>
    ///     Writes text and one line feed, whatever the line ending of the platform is.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="text">The text.</param>
    private static void Write(TextWriter writer, string text)
    {
        writer.Write(text + "\n");
        writer.Flush();
    }

    /// <summary>
    ///     Creates the render options of a request: commands for links, the template of the tool, and the width.
    /// </summary>
    /// <remarks>
    ///     The tags and the aliases of a card are left out of text and Markdown: a person asked for the card by a name
    ///     and reads its content, and the extra lines only push the content down. JSON keeps both as data.
    /// </remarks>
    /// <param name="request">The request.</param>
    /// <returns>The options.</returns>
    private HelpRenderOptions CreateRenderOptions(CliRequest request)
    {
        return new HelpRenderOptions
        {
            Format = request.Format,
            LinkStyle = HelpLinkStyle.Command,
            CommandTemplate = _commandTemplate,
#if NET
            JsonEnvelope = _options.JsonEnvelope,
#endif
            Width = request.AutoWidth ? ResolveAutoWidth() : request.Width ?? _options.DefaultWidth,
            IncludeTags = false,
            IncludeAliases = false,
        };
    }

    /// <summary>
    ///     Gets the width for <c>--width auto</c>: the width of the console between 40 and 120, or 78 without a console.
    /// </summary>
    /// <returns>The width.</returns>
    private int ResolveAutoWidth()
    {
        var width = _options.OutputWidthProvider is { } provider ? provider() : ConsoleWidth();
        return width is { } value and > 0 ? Math.Clamp(value, AutoMinimumWidth, AutoMaximumWidth) : FallbackWidth;
    }

    /// <summary>
    ///     Gets the width of the console when the helper writes to it and the output is not redirected.
    /// </summary>
    /// <returns>The width, or <see langword="null"/> when there is none.</returns>
    private int? ConsoleWidth()
    {
        if (_options.Output is not null || _options.OutputProvider is not null || Console.IsOutputRedirected)
        {
            return null;
        }

        try
        {
            return Console.WindowWidth;
        }
        catch (IOException)
        {
            return null;
        }
        catch (PlatformNotSupportedException)
        {
            return null;
        }
    }
}
