namespace DemaConsulting.HelpCards.Tests.TestSupport;

/// <summary>
///     Defines the Sequential test collection.
/// </summary>
/// <remarks>
///     Test classes that replace <see cref="Console.Out"/> or <see cref="Console.Error"/>, set
///     <see cref="Environment.ExitCode"/>, or change the current directory or environment variables share
///     process-wide state, so they belong to this collection, which never runs in parallel with other tests.
/// </remarks>
[CollectionDefinition("Sequential", DisableParallelization = true)]
public sealed class SequentialCollection
{
}
