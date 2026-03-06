// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Microsoft.Extensions.Configuration.CommandLineEx;

/// <summary>
/// Extension methods for adding <see cref="GenericCommandLineProvider"/> to an <see cref="IConfigurationBuilder"/>.
/// </summary>
public static class GenericCommandLineExtensions
{
    /// <summary>
    /// Adds a command-line configuration source that reads from <see cref="Environment.GetCommandLineArgs"/>.
    /// </summary>
    /// <param name="builder">The <see cref="IConfigurationBuilder"/> to add to.</param>
    /// <returns>The <see cref="IConfigurationBuilder"/>.</returns>
    public static IConfigurationBuilder AddGenericCommandLine(
      this IConfigurationBuilder builder) =>
      builder.AddGenericCommandLine(Environment.GetCommandLineArgs().Skip(1).ToArray());

    /// <summary>
    /// Adds a command-line configuration source with the specified arguments and optional switch mappings.
    /// </summary>
    /// <param name="builder">The <see cref="IConfigurationBuilder"/> to add to.</param>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="mappings">Optional switch mappings that map short names to full configuration keys.</param>
    /// <returns>The <see cref="IConfigurationBuilder"/>.</returns>
    public static IConfigurationBuilder AddGenericCommandLine(
        this IConfigurationBuilder builder,
        IList<string> args,
        IDictionary<string, string>? mappings = null)
    {
        // Remove any existing instance so we can re-add at the end (highest priority)
        foreach (GenericCommandLineSource? existing in builder.Sources.OfType<GenericCommandLineSource>().ToList())
            builder.Sources.Remove(existing);

        return builder.Add(new GenericCommandLineSource(args, mappings));
    }
}
