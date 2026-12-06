using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Integration;

/// <summary>
///     The command-line helper that gives a tool a <c>help</c> command: the topic list, cards, examples, search, and tags,
///     in text, Markdown, or JSON.
/// </summary>
/// <remarks>
///     <para>
///         The helper is independent of any command-line library. A tool calls <see cref="TryRun"/> with its arguments
///         before its own parser; when the first argument is the help verb the helper answers the command and the tool
///         exits with the returned code. Every other command returns at once, without creating the catalog or reading any
///         resource, and <see cref="Footer"/> is a constant for the tool's own usage text. A helper is typically kept in a
///         static field because creating it does no work.
///     </para>
///     <para>
///         The command is <c>{tool} {verb} [PATH...] [OPTIONS]</c> with the options <c>--json</c>, <c>--format</c>,
///         <c>--examples</c>, <c>--example</c>, <c>--search</c>, <c>--tag</c>, <c>--source</c>, <c>--all</c>,
///         <c>--width</c>, and, when enabled, <c>--lang</c>. Success exits with 0 and writes to the output; wrong
///         arguments and names that match nothing exit with 2; a defective catalog exits with 70 (these are the
///         defaults of <see cref="HelpCliOptions.ExitCodes"/>). In text and Markdown
///         an error goes to the error writer as <c>Error: {message}</c> and an optional hint line; in JSON it is the
///         error document on the output.
///     </para>
///     <para>
///         A tool that has a JSON contract of its own adopts the helper end to end: <see cref="HelpCliOptions.JsonEnvelope"/>
///         replaces the top-level object of every JSON document, <see cref="HelpCliOptions.JsonError"/> writes the body
///         of an error in the shape of the tool, <see cref="HelpCliOptions.TextError"/> writes a text error in the
///         layout of the tool, and <see cref="HelpCliOptions.ExitCodes"/> maps the exit codes.
///         <see cref="HelpCliOptions.OutputProvider"/> and <see cref="HelpCliOptions.ErrorProvider"/> route the output
///         through the writers or the logger of the host. With none of these set the output and the exit codes are
///         those described here.
///     </para>
///     <para>
///         A helper is immutable and safe for concurrent use as far as its writers, writer providers, the
///         <see cref="HelpCliOptions.JsonEnvelope"/>, <see cref="HelpCliOptions.JsonError"/>, and
///         <see cref="HelpCliOptions.TextError"/> callbacks, the
///         <see cref="HelpCliOptions.FallbackResolver"/>, and its catalog configuration are: the helper calls each of
///         them from the thread that runs the command, possibly from several threads at once, and does not
///         synchronize them. The tool name and the version are set once, in the options: with
///         <see cref="HelpCliOptions.ConfigureCatalog"/> the helper gives both to the catalog builder, and
///         <see cref="HelpCliOptions.GetCatalogConfiguration"/> gives the same configuration to the tests.
///     </para>
///     <para>
///         Links in the printed text use the <em>command</em> style: a link to a card reads as the command that prints
///         it (<c>`tool help getting-started install`</c>, built from <see cref="HelpCliOptions.CommandTemplate"/>), and
///         a link to an example reads the full command <c>`tool help getting-started --example load`</c>, also for an
///         example of the card that holds the link. This differs from the plain style (<c>the card `id`</c>) of <c>HelpCatalog.Render</c> without options
///         and of the agent tool. <c>--examples</c> and <c>--example name</c> need the path of a card. Generated text is
///         wrapped to the width (78 by default, <c>--width</c>), and the continuation lines of a wrapped entry, such as
///         a subtopic, are indented by two spaces, while the hints at the end of the examples keep each command whole
///         so that it can be copied; that is intended, not a rendering defect.
///     </para>
/// </remarks>
/// <example>
///     The commands of a tool with two root cards and one child, run in a loop so that the program prints exactly what
///     a user sees (the sample points both writers at the console output, so errors appear in order). The cards are
///     in-memory text; a real tool uses <c>HelpSource.FromAssembly</c>. The tool name and the version are set once, in
///     the options; the helper gives them to the catalog builder.
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using DemaConsulting.HelpCards.Integration;
/// using DemaConsulting.HelpCards.Loading;
///
/// HelpSource cards = HelpSource.FromFiles(new Dictionary&lt;string, string&gt;
/// {
///     ["_source.md"] = "---\nname: demo\ntitle: Demo tool\nsummary: Help cards of the demo tool.\n---\nThe demo tool loads data files.",
///     ["getting-started.md"] = "---\ntitle: Getting started\nsummary: Install the tool and run it for the first time.\ntags:\n  - tutorial\nexamples:\n  - name: load\n    kind: command\n    language: shell\n    content: '{{tool}} load data.csv'\n    description: Load a data file.\n---\nInstall the package, then run [[#load]]. Next, see [[getting-started/install]] and [[reports]].",
///     ["getting-started/install.md"] = "---\ntitle: Install\nsummary: Install the tool with the dotnet CLI.\n---\nRun `dotnet tool install {{tool}}`.",
///     ["reports.md"] = "---\ntitle: Reports\nsummary: Write a report from loaded data.\naliases:\n  - report\ntags:\n  - tutorial\n---\nReports are written as Markdown files.",
/// }, name: "demo");
///
/// HelpCli help = HelpCli.Create(new HelpCliOptions
/// {
///     ToolName = "tool",
///     Version = "1.4.0",
///     ConfigureCatalog = (builder, culture) => builder.AddSource(cards),
///     Output = Console.Out,
///     Error = Console.Out,
/// });
///
/// string[] commands =
/// [
///     "help",
///     "help getting-started",
///     "help getting-started install",
///     "help --search install",
///     "help getting-started --examples",
///     "help getting-started --example load",
///     "help --search install --json",
///     "help nothing",
/// ];
///
/// foreach (string command in commands)
/// {
///     Console.WriteLine($"$ tool {command}");
///     bool answered = help.TryRun(command.Split(' '), out int exitCode);
///     Console.WriteLine($"[answered: {answered}, exit code: {exitCode}]");
///     Console.WriteLine();
/// }
/// </code>
///     The output:
///     <code language="text">
/// $ tool help
/// Help topics (tool help &lt;topic&gt;):
/// getting-started  Install the tool and run it for the first time.
/// reports          Write a report from loaded data.
///
/// Options: --search &lt;words&gt;, --tag &lt;tag&gt;, --all, --examples, --example &lt;name&gt;,
///   --json, --format &lt;text|markdown|json&gt;, --width &lt;n|auto&gt;, --source &lt;name&gt;,
///   --help, -h
/// [answered: True, exit code: 0]
///
/// $ tool help getting-started
/// # Getting started
///
/// Install the tool and run it for the first time.
///
/// Install the package, then run `tool help getting-started --example load`. Next, see `tool help getting-started install` and `tool help reports`.
///
/// ## Subtopics
///
/// - tool help getting-started install
///   Install the tool with the dotnet CLI.
///
/// ## Examples
///
/// - load: Load a data file.
///
/// Print them in full with: tool help getting-started --examples
/// Print one alone with: tool help getting-started --example &lt;name&gt;
/// [answered: True, exit code: 0]
///
/// $ tool help getting-started install
/// # Install
///
/// Install the tool with the dotnet CLI.
///
/// Run `dotnet tool install tool`.
/// [answered: True, exit code: 0]
///
/// $ tool help --search install
/// tool help getting-started install  Install the tool with the dotnet CLI.
/// tool help getting-started          Install the tool and run it for the first
///                                    time.
/// [answered: True, exit code: 0]
///
/// $ tool help getting-started --examples
/// # Getting started: examples
///
/// ## load
///
/// Load a data file.
///
/// ```shell
/// tool load data.csv
/// ```
///
/// Print one alone with: tool help getting-started --example &lt;name&gt;
/// [answered: True, exit code: 0]
///
/// $ tool help getting-started --example load
/// tool load data.csv
/// [answered: True, exit code: 0]
///
/// $ tool help --search install --json
/// {"helpSchemaVersion":1,"ok":true,"kind":"search","query":"install","results":[{"id":"getting-started/install","title":"Install","summary":"Install the tool with the dotnet CLI.","source":"demo","score":190,"matchedOn":["id","title","summary"],"weak":false,"command":"tool help getting-started install"},{"id":"getting-started","title":"Getting started","summary":"Install the tool and run it for the first time.","source":"demo","score":60,"matchedOn":["summary"],"weak":false,"command":"tool help getting-started"}]}
/// [answered: True, exit code: 0]
///
/// $ tool help nothing
/// Error: Unknown help card 'nothing'.
/// Topics: getting-started, reports.
/// List the topics with 'tool help'.
/// Search with 'tool help --search "nothing"'.
/// [answered: True, exit code: 2]
/// </code>
/// </example>
public sealed class HelpCli
{
    /// <summary>
    ///     The dispatcher that runs the commands.
    /// </summary>
    private readonly CliDispatcher _dispatcher;

    /// <summary>
    ///     The verb that starts help.
    /// </summary>
    private readonly string _verb;

    /// <summary>
    ///     Creates a helper from checked options.
    /// </summary>
    /// <param name="options">The options.</param>
    private HelpCli(HelpCliOptions options)
    {
        _verb = options.Verb;
        _dispatcher = new CliDispatcher(options);
    }

    /// <summary>
    ///     Gets the sentence that tells users how to start help, for the usage text of the tool.
    /// </summary>
    /// <remarks>
    ///     The sentence is <c>Run '{tool} {verb}' for topics and examples.</c> It is a constant: reading it never
    ///     creates the catalog.
    /// </remarks>
    public string Footer => _dispatcher.Footer;

    /// <summary>
    ///     Creates a helper.
    /// </summary>
    /// <remarks>
    ///     Creating a helper does not call the catalog factory and does no I/O.
    /// </remarks>
    /// <param name="options">The options. Must not be null.</param>
    /// <returns>The helper.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the tool name or the verb is empty or white space, the verb contains white space or starts with
    ///     a hyphen, the tool name contains a brace, neither or both of the catalog configuration and the catalog
    ///     factory are set, an output or error writer is set together with its provider, the command template is
    ///     white space, or the default width is not 0 or 20 to 500.
    /// </exception>
    public static HelpCli Create(HelpCliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ToolName);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Verb);
        if (options.ToolName.Contains('{', StringComparison.Ordinal) || options.ToolName.Contains('}', StringComparison.Ordinal))
        {
            throw new ArgumentException("The tool name must not contain a brace.");
        }

        if (options.Verb.Any(char.IsWhiteSpace) || options.Verb.StartsWith('-'))
        {
            throw new ArgumentException("The verb must not contain white space or start with a hyphen.");
        }

        if ((options.ConfigureCatalog is null) == (options.CatalogFactory is null))
        {
            throw new ArgumentException("Set exactly one of ConfigureCatalog and CatalogFactory.");
        }

        if (options.Output is not null && options.OutputProvider is not null)
        {
            throw new ArgumentException("Set only one of Output and OutputProvider.");
        }

        if (options.Error is not null && options.ErrorProvider is not null)
        {
            throw new ArgumentException("Set only one of Error and ErrorProvider.");
        }

        // The render options check the template and the width, so their rules stay in one place
        _ = new HelpRenderOptions { CommandTemplate = options.CommandTemplate ?? "{path}", Width = options.DefaultWidth };
        return new HelpCli(options);
    }

    /// <summary>
    ///     Runs a help command when the arguments start with the help verb.
    /// </summary>
    /// <remarks>
    ///     The verb is compared ignoring case. When it does not match, or there are no arguments, the method returns
    ///     <see langword="false"/> at once, without creating the catalog or touching any resource. Once the verb matches,
    ///     an exception that a callback of the options throws propagates unchanged; see <see cref="Run"/>.
    /// </remarks>
    /// <param name="args">The arguments of the tool. Must not be null.</param>
    /// <param name="exitCode">
    ///     Receives the exit code when the command was a help command (by default 0 success, 2 wrong arguments or a name
    ///     that matches nothing, 70 defective catalog; see <see cref="HelpCliOptions.ExitCodes"/>); otherwise 0.
    /// </param>
    /// <returns><see langword="true"/> when the arguments were a help command and have been answered.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="args"/> is null.</exception>
    public bool TryRun(string[] args, out int exitCode)
    {
        ArgumentNullException.ThrowIfNull(args);
        exitCode = 0;
        if (args.Length == 0 || !string.Equals(args[0], _verb, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        exitCode = Run(args.Skip(1).ToList());
        return true;
    }

    /// <summary>
    ///     Runs a help command whose verb is already removed.
    /// </summary>
    /// <param name="helpArguments">The arguments after the verb. Must not be null or contain null.</param>
    /// <returns>
    ///     The exit code: by default 0 for success, 2 for wrong arguments or unknown names, 70 for a defective catalog
    ///     (see <see cref="HelpCliOptions.ExitCodes"/>).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="helpArguments"/> is null or contains null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the <see cref="HelpCliOptions.JsonEnvelope"/> callback returns <see langword="null"/>.
    /// </exception>
    /// <remarks>
    ///     The helper catches only the catalog exception of the catalog configuration or factory. An exception that
    ///     <see cref="HelpCliOptions.JsonEnvelope"/>, <see cref="HelpCliOptions.JsonError"/>,
    ///     <see cref="HelpCliOptions.OutputProvider"/>, <see cref="HelpCliOptions.ErrorProvider"/>, or
    ///     <see cref="HelpCliOptions.FallbackResolver"/> throws is not caught and propagates out of this method, so
    ///     the tool decides how it fails.
    /// </remarks>
    public int Run(IReadOnlyList<string> helpArguments)
    {
        return _dispatcher.Run(helpArguments);
    }
}
