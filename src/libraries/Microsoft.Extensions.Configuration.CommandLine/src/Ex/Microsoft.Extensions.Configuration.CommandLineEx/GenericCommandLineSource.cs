// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;

namespace Microsoft.Extensions.Configuration.CommandLineEx;

/// <summary>
/// An <see cref="IConfigurationSource"/> that creates a <see cref="GenericCommandLineProvider"/>.
/// </summary>
/// <param name="args">The command-line arguments.</param>
/// <param name="mappings">Optional switch mappings.</param>
public sealed class GenericCommandLineSource(IList<string> args, IDictionary<string, string>? mappings) : IConfigurationSource
{
    /// <inheritdoc/>
    public IConfigurationProvider Build(IConfigurationBuilder builder) => new GenericCommandLineProvider(args, mappings);
}
