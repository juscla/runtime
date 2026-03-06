// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Microsoft.Extensions.Configuration.CommandLineEx.Tests
{
    public class GenericConsoleProviderTests
    {
        private static GenericCommandLineProvider CreateAndLoad(params string[] args)
        {
            var provider = new GenericCommandLineProvider(args, null);
            provider.Load();
            return provider;
        }

        [Fact]
        public void Load_ShouldParseBooleanFlag()
        {
            var provider = CreateAndLoad("--demo");

            Assert.True(provider.TryGet("demo", out var value));
            Assert.Equal(bool.TrueString, value);
        }

        [Fact]
        public void Load_ShouldParseKeyValuePair()
        {
            var provider = CreateAndLoad("--file", "script.txt");

            Assert.True(provider.TryGet("file", out var value));
            Assert.Equal("script.txt", value);
        }

        [Fact]
        public void Load_ShouldParseEqualsSign()
        {
            var provider = CreateAndLoad("--file=script.txt");

            Assert.True(provider.TryGet("file", out var value));
            Assert.Equal("script.txt", value);
        }

        [Fact]
        public void Load_ShouldParseNestedKey()
        {
            var provider = CreateAndLoad("--logging:level", "debug");

            Assert.True(provider.TryGet("logging:level", out var value));
            Assert.Equal("debug", value);
        }

        [Fact]
        public void Load_ShouldParseNestedKeyWithEquals()
        {
            var provider = CreateAndLoad("--logging:level=debug");

            Assert.True(provider.TryGet("logging:level", out var value));
            Assert.Equal("debug", value);
        }

        [Fact]
        public void Load_ShouldUnquoteDoubleQuotedValue()
        {
            var provider = CreateAndLoad("--name=\"hello world\"");

            Assert.True(provider.TryGet("name", out var value));
            Assert.Equal("hello world", value);
        }

        [Fact]
        public void Load_ShouldUnquoteSingleQuotedValue()
        {
            var provider = CreateAndLoad("--name='hello world'");

            Assert.True(provider.TryGet("name", out var value));
            Assert.Equal("hello world", value);
        }

        [Fact]
        public void Load_ShouldPromoteDuplicateKeyToArray()
        {
            var provider = CreateAndLoad("--item", "a", "--item", "b");

            Assert.True(provider.TryGet("item:0", out var v0));
            Assert.True(provider.TryGet("item:1", out var v1));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);

            Assert.False(provider.TryGet("item", out _));
        }

        [Fact]
        public void Load_ShouldHandleLongArray()
        {
            var provider = CreateAndLoad(
                "--wow", "1", "--wow", "2", "--wow", "3",
                "--wow", "4", "--wow", "5");

            for (int i = 0; i < 5; i++)
            {
                Assert.True(provider.TryGet($"wow:{i}", out var value), $"wow:{i} not found");
                Assert.Equal((i + 1).ToString(), value);
            }

            Assert.False(provider.TryGet("wow", out _));
        }

        [Fact]
        public void Load_ShouldMixFlagsAndArrays()
        {
            var provider = CreateAndLoad(
                "--demo", "--wow", "1", "--wow", "2", "--wow", "3");

            Assert.True(provider.TryGet("demo", out var demo));
            Assert.Equal(bool.TrueString, demo);

            Assert.True(provider.TryGet("wow:0", out var v0));
            Assert.True(provider.TryGet("wow:1", out var v1));
            Assert.True(provider.TryGet("wow:2", out var v2));
            Assert.Equal("1", v0);
            Assert.Equal("2", v1);
            Assert.Equal("3", v2);
        }

        [Fact]
        public void Load_ShouldResolveMappings()
        {
            var mappings = new Dictionary<string, string> { { "-d", "demo" } };
            var provider = new GenericCommandLineProvider(new[] { "-d" }, mappings);
            provider.Load();

            Assert.True(provider.TryGet("demo", out var value));
            Assert.Equal(bool.TrueString, value);
        }

        [Fact]
        public void Load_ShouldIgnoreNonFlagArguments()
        {
            var provider = CreateAndLoad("positional", "--flag");

            Assert.False(provider.TryGet("positional", out _));
            Assert.True(provider.TryGet("flag", out _));
        }

        [Fact]
        public void Load_ShouldHandleSingleDash()
        {
            var provider = CreateAndLoad("-v");

            Assert.True(provider.TryGet("v", out var value));
            Assert.Equal(bool.TrueString, value);
        }

        [Fact]
        public void Load_ShouldHandleEmptyArgs()
        {
            var provider = CreateAndLoad();

            Assert.False(provider.TryGet("anything", out _));
        }

        [Fact]
        public void Load_ShouldExpandDotSeparatedBracketArray()
        {
            var provider = CreateAndLoad("--wow", "[1.2.3.4]");

            for (int i = 0; i < 4; i++)
            {
                Assert.True(provider.TryGet($"wow:{i}", out var value), $"wow:{i} not found");
                Assert.Equal((i + 1).ToString(), value);
            }

            Assert.False(provider.TryGet("wow", out _));
        }

        [Fact]
        public void Load_ShouldExpandCommaSeparatedBracketArray()
        {
            var provider = CreateAndLoad("--items", "[a,b,c]");

            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
        }

        [Fact]
        public void Load_ShouldExpandBracketArrayWithEquals()
        {
            var provider = CreateAndLoad("--wow=[1.2.3]");

            Assert.True(provider.TryGet("wow:0", out var v0));
            Assert.True(provider.TryGet("wow:1", out var v1));
            Assert.True(provider.TryGet("wow:2", out var v2));
            Assert.Equal("1", v0);
            Assert.Equal("2", v1);
            Assert.Equal("3", v2);
        }

        [Fact]
        public void Load_ShouldPreferCommaOverDotInBracketArray()
        {
            var provider = CreateAndLoad("--hosts", "[192.168.1.1,10.0.0.1]");

            Assert.True(provider.TryGet("hosts:0", out var v0));
            Assert.True(provider.TryGet("hosts:1", out var v1));
            Assert.Equal("192.168.1.1", v0);
            Assert.Equal("10.0.0.1", v1);
        }

        [Fact]
        public void Load_ShouldTrimBracketArrayElements()
        {
            var provider = CreateAndLoad("--items", "[a, b, c]");

            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
        }

        [Fact]
        public void Load_ShouldReplacePreviousValueWithBracketArray()
        {
            var provider = CreateAndLoad("--wow", "1", "--wow", "[2,3]");

            Assert.True(provider.TryGet("wow:0", out var v0));
            Assert.True(provider.TryGet("wow:1", out var v1));
            Assert.Equal("2", v0);
            Assert.Equal("3", v1);
            Assert.False(provider.TryGet("wow:2", out _));
        }

        [Fact]
        public void Load_ShouldTreatNegativeNumberAsValue()
        {
            var provider = CreateAndLoad("--offset", "-5");

            Assert.True(provider.TryGet("offset", out var value));
            Assert.Equal("-5", value);
        }

        [Fact]
        public void Load_ShouldHandleEqualsWithQuotedValue()
        {
            var provider = CreateAndLoad("--name=\"hello world\"");

            Assert.True(provider.TryGet("name", out var value));
            Assert.Equal("hello world", value);
        }

        [Fact]
        public void Load_ShouldStoreSingleElementBracketAsArray()
        {
            var provider = CreateAndLoad("--regex", "[abc]");

            Assert.True(provider.TryGet("regex:0", out var value));
            Assert.Equal("abc", value);
            Assert.False(provider.TryGet("regex", out _));
        }

        [Fact]
        public void Integration_CommandLineShouldOverrideJson()
        {
            var json = """{ "file": "default.txt", "verbose": false }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--file", "override.txt", "--verbose" }, null)
                    .Build();

                Assert.Equal("override.txt", config["file"]);
                Assert.Equal(bool.TrueString, config["verbose"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_JsonValuesSurviveWhenNotOverridden()
        {
            var json = """{ "plugins": "C:\\MyPlugins", "verbose": true }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--demo" }, null)
                    .Build();

                Assert.Equal("C:\\MyPlugins", config["plugins"]);
                Assert.Equal(bool.TrueString, config["verbose"]);
                Assert.Equal(bool.TrueString, config["demo"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_CommandLineArrayShouldOverrideJsonArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "[a,b,c]" }, null)
                    .Build();

                var section = config.GetSection("items");
                var children = section.GetChildren().ToList();

                Assert.Equal(3, children.Count);
                Assert.Equal("a", children[0].Value);
                Assert.Equal("b", children[1].Value);
                Assert.Equal("c", children[2].Value);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_CommandLineShouldOverrideNestedJsonKey()
        {
            var json = """{ "logging": { "level": "info" } }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--logging:level", "debug" }, null)
                    .Build();

                Assert.Equal("debug", config["logging:level"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_BindToOptionsRecord()
        {
            var json = """{ "file": "script.txt", "verbose": true }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--demo", "--file", "override.txt" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<TestOptions>();

                Assert.NotNull(options);
                Assert.Equal("override.txt", options.File);
                Assert.True(options.Demo);
                Assert.True(options.Verbose);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        private record TestOptions
        {
            public string File { get; init; }
            public bool Demo { get; init; }
            public bool Verbose { get; init; }
        }

        [Fact]
        public void Set_ShouldUpdateValue()
        {
            var provider = CreateAndLoad("--name", "old");

            provider.Set("name", "new");

            Assert.True(provider.TryGet("name", out var value));
            Assert.Equal("new", value);
        }

        [Fact]
        public void TryGet_ShouldBeCaseInsensitive()
        {
            var provider = CreateAndLoad("--MyKey", "value");

            Assert.True(provider.TryGet("mykey", out var v1));
            Assert.True(provider.TryGet("MYKEY", out var v2));
            Assert.True(provider.TryGet("MyKey", out var v3));
            Assert.Equal("value", v1);
            Assert.Equal("value", v2);
            Assert.Equal("value", v3);
        }

        [Fact]
        public void GetChildKeys_ShouldReturnTopLevelKeys()
        {
            var provider = CreateAndLoad("--alpha", "1", "--beta", "2");

            var keys = provider.GetChildKeys(new string[0], null).ToList();

            Assert.Contains("alpha", keys);
            Assert.Contains("beta", keys);
        }

        [Fact]
        public void GetChildKeys_ShouldReturnNestedChildren()
        {
            var provider = CreateAndLoad("--logging:level", "debug", "--logging:provider", "console");

            var keys = provider.GetChildKeys(new string[0], "logging").ToList();

            Assert.Contains("level", keys);
            Assert.Contains("provider", keys);
        }

        [Fact]
        public void GetChildKeys_ShouldIncludeEarlierKeys()
        {
            var provider = CreateAndLoad("--alpha", "1");

            var keys = provider.GetChildKeys(new[] { "earlier" }, null).ToList();

            Assert.Contains("alpha", keys);
            Assert.Contains("earlier", keys);
        }

        [Fact]
        public void GetChildKeys_ShouldSortArrayIndicesNumerically()
        {
            var args = Enumerable.Range(0, 12)
                .SelectMany(i => new[] { "--item", i.ToString() })
                .ToArray();

            var provider = CreateAndLoad(args);

            var keys = provider.GetChildKeys(new string[0], "item").ToList();

            var expected = Enumerable.Range(0, 12).Select(i => i.ToString()).ToList();
            Assert.Equal(expected, keys);
        }

        [Fact]
        public void Load_ShouldHandleMultiTokenQuotedValue()
        {
            var provider = CreateAndLoad("--name", "\"hello", "world\"");

            Assert.True(provider.TryGet("name", out var value));
            Assert.Equal("hello world", value);
        }

        [Fact]
        public void Load_ShouldHandleEqualsWithValueContainingEquals()
        {
            var provider = CreateAndLoad("--conn=Server=localhost;DB=test");

            Assert.True(provider.TryGet("conn", out var value));
            Assert.Equal("Server=localhost;DB=test", value);
        }

        [Fact]
        public void Load_ShouldTrackEmptyBracketsForSuppression()
        {
            var provider = CreateAndLoad("--items", "[]");

            Assert.False(provider.TryGet("items", out _));

            var children = provider.GetChildKeys(new[] { "0", "1" }, "items").ToList();
            Assert.Equal(0, children.Count);
        }

        [Fact]
        public void Integration_EmptyBracketsShouldClearJsonArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "[]" }, null)
                    .Build();

                var section = config.GetSection("items");
                var children = section.GetChildren().ToList();

                Assert.Equal(0, children.Count);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Load_ShouldSkipEmptyElementsInBracketArray()
        {
            var provider = CreateAndLoad("--items", "[a,,b]");

            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.False(provider.TryGet("items:2", out _));
        }

        [Fact]
        public void Load_ShouldHandleMultipleConsecutiveFlags()
        {
            var provider = CreateAndLoad("--verbose", "--demo", "--list");

            Assert.Equal(bool.TrueString, provider.TryGet("verbose", out var v1) ? v1 : null);
            Assert.Equal(bool.TrueString, provider.TryGet("demo", out var v2) ? v2 : null);
            Assert.Equal(bool.TrueString, provider.TryGet("list", out var v3) ? v3 : null);
        }

        [Fact]
        public void Load_ShouldTreatTrailingKeyAsFlag()
        {
            var provider = CreateAndLoad("--name", "test", "--file");

            Assert.Equal("test", provider.TryGet("name", out var n) ? n : null);
            Assert.Equal(bool.TrueString, provider.TryGet("file", out var f) ? f : null);
        }

        [Fact]
        public void Load_ShouldResolveMappingWithValue()
        {
            var mappings = new Dictionary<string, string> { { "-f", "file" } };
            var provider = new GenericCommandLineProvider(new[] { "-f", "script.txt" }, mappings);
            provider.Load();

            Assert.True(provider.TryGet("file", out var value));
            Assert.Equal("script.txt", value);
        }

        [Fact]
        public void Load_ShouldStoreMappedKeyForNestedKey()
        {
            var mappings = new Dictionary<string, string>
            {
                { "--gambit:bootstrap", "TestParameters:gambit:bootstrap" }
            };
            var provider = new GenericCommandLineProvider(
                new[] { "--gambit:bootstrap", "false" }, mappings);
            provider.Load();

            Assert.True(provider.TryGet("TestParameters:gambit:bootstrap", out var value));
            Assert.Equal("false", value);

            Assert.False(provider.TryGet("gambit:bootstrap", out _));
        }

        [Fact]
        public void Load_ShouldOverwriteValueOnDuplicateFlag()
        {
            var provider = CreateAndLoad("--key", "first", "--key", "second");

            Assert.True(provider.TryGet("key:0", out var v0));
            Assert.True(provider.TryGet("key:1", out var v1));
            Assert.Equal("first", v0);
            Assert.Equal("second", v1);
        }

        [Fact]
        public void Integration_ShouldBindIntArrayFromCommandLine()
        {
            var config = new ConfigurationBuilder()
                .AddGenericCommandLine(new[] { "--wow", "[1,2,3,4,5]" }, null)
                .Build();

            var options = ((IConfiguration)config).Get<OptionsWithArray>();

            Assert.NotNull(options);
            Assert.NotNull(options.Wow);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, options.Wow);
        }

        [Fact]
        public void Integration_ShouldBindIntArrayFromRepeatedKeys()
        {
            var config = new ConfigurationBuilder()
                .AddGenericCommandLine(new[] { "--wow", "10", "--wow", "20", "--wow", "30" }, null)
                .Build();

            var options = ((IConfiguration)config).Get<OptionsWithArray>();

            Assert.NotNull(options?.Wow);
            Assert.Equal(new[] { 10, 20, 30 }, options.Wow);
        }

        [Fact]
        public void Integration_ShouldBindIntArrayFromDotSyntax()
        {
            var config = new ConfigurationBuilder()
                .AddGenericCommandLine(new[] { "--wow", "[1.2.3]" }, null)
                .Build();

            var options = ((IConfiguration)config).Get<OptionsWithArray>();

            Assert.NotNull(options?.Wow);
            Assert.Equal(new[] { 1, 2, 3 }, options.Wow);
        }

        [Fact]
        public void Integration_JsonArrayOverriddenByCommandLineArray()
        {
            var json = """{ "wow": [100, 200] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--wow", "[1,2,3]" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<OptionsWithArray>();

                Assert.NotNull(options?.Wow);
                Assert.Equal(new[] { 1, 2, 3 }, options.Wow);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_DeeplyNestedJsonOverriddenByCommandLine()
        {
            var json = """{ "a": { "b": { "c": "original" } } }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--a:b:c", "overridden" }, null)
                    .Build();

                Assert.Equal("overridden", config["a:b:c"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_JsonNumericAndNullValuesPreserved()
        {
            var json = """{ "port": 8080, "name": null, "enabled": true }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--verbose" }, null)
                    .Build();

                Assert.Equal("8080", config["port"]);
                Assert.Null(config["name"]);
                Assert.Equal(bool.TrueString, config["enabled"]);
                Assert.Equal(bool.TrueString, config["verbose"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_CommandLineBeforeJsonShouldLosePriority()
        {
            var json = """{ "file": "from-json.txt" }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddGenericCommandLine(new[] { "--file", "from-cli.txt" }, null)
                    .AddJsonFile(jsonPath)
                    .Build();

                Assert.Equal("from-json.txt", config["file"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_ReAddingCommandLineMovesItToEnd()
        {
            var json = """{ "file": "from-json.txt" }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddGenericCommandLine(new[] { "--file", "from-cli.txt" }, null)
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--file", "from-cli.txt" }, null)
                    .Build();

                Assert.Equal("from-cli.txt", config["file"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_PartialOverrideOfJsonSection()
        {
            var json = """{ "logging": { "level": "info", "provider": "console" } }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--logging:level", "debug" }, null)
                    .Build();

                Assert.Equal("debug", config["logging:level"]);
                Assert.Equal("console", config["logging:provider"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_BindFullOptionsFromJsonAndCommandLine()
        {
            var json = """
            {
                "file": "default.txt",
                "verbose": false,
                "wow": [1, 2]
            }
            """;
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--demo", "--file", "cli.txt", "--wow", "[10,20,30]" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<FullOptions>();

                Assert.NotNull(options);
                Assert.Equal("cli.txt", options.File);
                Assert.True(options.Demo);
                Assert.False(options.Verbose);
                Assert.NotNull(options.Wow);
                Assert.Equal(new[] { 10, 20, 30 }, options.Wow);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        private record OptionsWithArray
        {
            public int[] Wow { get; init; }
        }

        private record FullOptions
        {
            public string File { get; init; }
            public bool Demo { get; init; }
            public bool Verbose { get; init; }
            public int[] Wow { get; init; }
        }

        private record ItemsOptions
        {
            public string[] Items { get; init; }
        }

        [Fact]
        public void Load_ShouldExpandParenArrayAsAppend()
        {
            var provider = CreateAndLoad("--items", "(a,b,c)");

            var keys = provider.GetChildKeys(new string[0], "items").ToList();

            Assert.Equal(3, keys.Count);
            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
        }

        [Fact]
        public void Load_ParenAppendShouldNotSuppressEarlierKeys()
        {
            var provider = CreateAndLoad("--items", "(a,b)");

            var keys = provider.GetChildKeys(new[] { "0", "1" }, "items").ToList();
            Assert.Contains("0", keys);
            Assert.Contains("1", keys);
            Assert.Contains("2", keys);
            Assert.Contains("3", keys);
            Assert.True(provider.TryGet("items:2", out var v0));
            Assert.True(provider.TryGet("items:3", out var v1));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
        }

        [Fact]
        public void Load_BracketReplaceShouldSuppressEarlierKeys()
        {
            var provider = CreateAndLoad("--items", "[a,b]");

            var keys = provider.GetChildKeys(new[] { "existing" }, "items").ToList();
            Assert.DoesNotContain("existing", keys);
            Assert.Contains("0", keys);
            Assert.Contains("1", keys);
        }

        [Fact]
        public void Integration_ParenShouldAppendToJsonArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "(a,b)" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<ItemsOptions>();

                Assert.NotNull(options?.Items);
                Assert.Equal(new[] { "x", "y", "a", "b" }, options.Items);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_BracketShouldReplaceJsonArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "[a,b]" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<ItemsOptions>();

                Assert.NotNull(options?.Items);
                Assert.Equal(new[] { "a", "b" }, options.Items);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_SingleElementBracketShouldBindToArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "[BOOM]" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<ItemsOptions>();

                Assert.NotNull(options?.Items);
                Assert.Equal(new[] { "BOOM" }, options.Items);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_SingleElementParenShouldAppendToArray()
        {
            var json = """{ "items": ["x", "y"] }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--items", "(BOOM)" }, null)
                    .Build();

                var options = ((IConfiguration)config).Get<ItemsOptions>();

                Assert.NotNull(options?.Items);
                Assert.Equal(new[] { "x", "y", "BOOM" }, options.Items);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_ParenShouldWorkWithoutJsonArray()
        {
            var config = new ConfigurationBuilder()
                .AddGenericCommandLine(new[] { "--items", "(a,b)" }, null)
                .Build();

            var options = ((IConfiguration)config).Get<ItemsOptions>();

            Assert.NotNull(options?.Items);
            Assert.Equal(new[] { "a", "b" }, options.Items);
        }

        [Fact]
        public void Integration_MappedParenShouldAppendToNestedSection()
        {
            var json = """{ "TestParams": { "NoiseProviders": ["AudioNoise"] } }""";
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                var mappings = new Dictionary<string, string>
                {
                    { "--NoiseProviders", "TestParams:NoiseProviders" }
                };

                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(new[] { "--NoiseProviders", "(NewNoise)" }, mappings)
                    .Build();

                var section = config.GetSection("TestParams:NoiseProviders");
                var children = section.GetChildren().Select(c => c.Value).ToList();

                Assert.Contains("AudioNoise", children);
                Assert.Contains("NewNoise", children);
                Assert.Equal(2, children.Count);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Integration_SchismExactScenario_AppendNoiseProvider()
        {
            var json = """
            {
                "TestParams": {
                    "TestClassName": "SimpleTestA",
                    "NoiseProviders": ["AudioNoise"],
                    "AudioNoise": { "PlayBackType": "File", "VolumeLevel": 5 }
                }
            }
            """;
            var jsonPath = Path.GetTempFileName();
            File.WriteAllText(jsonPath, json);

            try
            {
                string[] args = new[] { "--NoiseProviders", "(NewNoise)", "--gambit:bootstrap", "false" };
                var mappings = new Dictionary<string, string>();
                foreach (var arg in args.Where(a => a.Length > 0 && a[0] == '-'))
                    mappings[arg] = ConfigurationPath.Combine("TestParams", arg.Replace('-', ' ').Trim());

                var config = new ConfigurationBuilder()
                    .AddJsonFile(jsonPath)
                    .AddGenericCommandLine(args, mappings)
                    .Build();

                var section = config.GetSection("TestParams:NoiseProviders");
                var children = section.GetChildren().Select(c => c.Value).ToList();

                Assert.Equal(2, children.Count);
                Assert.Equal("AudioNoise", children[0]);
                Assert.Equal("NewNoise", children[1]);

                Assert.Equal("false", config["TestParams:gambit:bootstrap"]);
            }
            finally
            {
                File.Delete(jsonPath);
            }
        }

        [Fact]
        public void Load_ShouldRejectNumericOnlyKey()
        {
            var provider = CreateAndLoad("--123", "value");

            Assert.False(provider.TryGet("123", out _));
        }

        [Fact]
        public void Load_ShouldAcceptKeyWithUnderscores()
        {
            var provider = CreateAndLoad("--my_key", "value");

            Assert.True(provider.TryGet("my_key", out var value));
            Assert.Equal("value", value);
        }

        [Fact]
        public void Load_ShouldAcceptKeyWithDot()
        {
            var provider = CreateAndLoad("--my.key", "value");

            Assert.True(provider.TryGet("my.key", out var value));
            Assert.Equal("value", value);
        }

        [Fact]
        public void Load_ShouldRejectDoubleDashAlone()
        {
            var provider = CreateAndLoad("--");

            Assert.False(provider.TryGet("", out _));
        }

        [Fact]
        public void Load_ShouldRejectSingleDashAlone()
        {
            var provider = CreateAndLoad("-");

            Assert.False(provider.TryGet("", out _));
        }

        [Fact]
        public void Load_ShouldRejectTrailingEqualsWithNoValue()
        {
            var provider = CreateAndLoad("--key=");

            Assert.False(provider.TryGet("key", out _));
        }

        [Fact]
        public void Load_ShouldTreatEmptyParensAsScalar()
        {
            var provider = CreateAndLoad("--tag", "()");

            Assert.True(provider.TryGet("tag", out var value));
            Assert.Equal("()", value);
        }

        [Fact]
        public void Load_ShouldTreatUnclosedBracketAsScalar()
        {
            var provider = CreateAndLoad("--regex", "[abc");

            Assert.True(provider.TryGet("regex", out var value));
            Assert.Equal("[abc", value);
        }

        [Fact]
        public void Load_ShouldTreatMismatchedBracketsAsScalar()
        {
            var provider = CreateAndLoad("--tag", "[abc)");

            Assert.True(provider.TryGet("tag", out var value));
            Assert.Equal("[abc)", value);
        }

        [Fact]
        public void Load_ShouldTreatBracketsInMiddleAsScalar()
        {
            var provider = CreateAndLoad("--pattern", "a[b]c");

            Assert.True(provider.TryGet("pattern", out var value));
            Assert.Equal("a[b]c", value);
        }

        [Fact]
        public void Load_MultipleParenAppendsSameKey()
        {
            var provider = CreateAndLoad("--items", "(a,b)", "--items", "(c,d)");

            var keys = provider.GetChildKeys(new string[0], "items").ToList();

            Assert.Equal(4, keys.Count);
            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.True(provider.TryGet("items:3", out var v3));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
            Assert.Equal("d", v3);
        }

        [Fact]
        public void Load_ParenDotSeparatedFallback()
        {
            var provider = CreateAndLoad("--items", "(a.b.c)");

            var keys = provider.GetChildKeys(new string[0], "items").ToList();

            Assert.Equal(3, keys.Count);
            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
        }

        [Fact]
        public void Load_ShouldHandleMultiTokenSingleQuotedValue()
        {
            var provider = CreateAndLoad("--msg", "'hello", "world'");

            Assert.True(provider.TryGet("msg", out var value));
            Assert.Equal("hello world", value);
        }

        [Fact]
        public void Load_ShouldHandleQuotedValueAlreadyClosed()
        {
            var provider = CreateAndLoad("--msg", "'hello'");

            Assert.True(provider.TryGet("msg", out var value));
            Assert.Equal("hello", value);
        }

        [Fact]
        public void Load_ShouldPromoteTripleDuplicateToArray()
        {
            var provider = CreateAndLoad("--tag", "a", "--tag", "b", "--tag", "c");

            Assert.True(provider.TryGet("tag:0", out var v0));
            Assert.True(provider.TryGet("tag:1", out var v1));
            Assert.True(provider.TryGet("tag:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
            Assert.False(provider.TryGet("tag", out _));
        }

        [Fact]
        public void Load_ShouldHandleFlagBetweenKeyValuePairs()
        {
            var provider = CreateAndLoad("--name", "alice", "--verbose", "--file", "test.txt");

            Assert.Equal("alice", provider.TryGet("name", out var n) ? n : null);
            Assert.Equal(bool.TrueString, provider.TryGet("verbose", out var v) ? v : null);
            Assert.Equal("test.txt", provider.TryGet("file", out var f) ? f : null);
        }

        [Fact]
        public void Ctor_ShouldThrowOnNullArgs()
        {
            Assert.Throws<ArgumentNullException>(() => new GenericCommandLineProvider(null!, null));
        }

        [Fact]
        public void Load_ShouldParseSlashKeyValue()
        {
            var provider = CreateAndLoad("/file", "script.txt");

            Assert.True(provider.TryGet("file", out var value));
            Assert.Equal("script.txt", value);
        }

        [Fact]
        public void Load_ShouldParseSlashBooleanFlag()
        {
            var provider = CreateAndLoad("/verbose");

            Assert.True(provider.TryGet("verbose", out var value));
            Assert.Equal(bool.TrueString, value);
        }

        [Fact]
        public void Load_ShouldParseSlashEquals()
        {
            var provider = CreateAndLoad("/file=script.txt");

            Assert.True(provider.TryGet("file", out var value));
            Assert.Equal("script.txt", value);
        }

        [Fact]
        public void Load_ShouldParseSlashNestedKey()
        {
            var provider = CreateAndLoad("/logging:level", "debug");

            Assert.True(provider.TryGet("logging:level", out var value));
            Assert.Equal("debug", value);
        }

        [Fact]
        public void Load_ShouldMixSlashAndDashPrefixes()
        {
            var provider = CreateAndLoad("/name", "alice", "--verbose", "-f", "test.txt");

            Assert.Equal("alice", provider.TryGet("name", out var n) ? n : null);
            Assert.Equal(bool.TrueString, provider.TryGet("verbose", out var v) ? v : null);
            Assert.Equal("test.txt", provider.TryGet("f", out var f) ? f : null);
        }

        [Fact]
        public void Load_ShouldParseSlashWithBracketArray()
        {
            var provider = CreateAndLoad("/items", "[a,b,c]");

            Assert.True(provider.TryGet("items:0", out var v0));
            Assert.True(provider.TryGet("items:1", out var v1));
            Assert.True(provider.TryGet("items:2", out var v2));
            Assert.Equal("a", v0);
            Assert.Equal("b", v1);
            Assert.Equal("c", v2);
        }

        [Fact]
        public void Load_ShouldRejectSlashAlone()
        {
            var provider = CreateAndLoad("/");

            Assert.False(provider.TryGet("", out _));
        }

        [Fact]
        public void Load_ShouldResolveSlashMapping()
        {
            var mappings = new Dictionary<string, string> { { "/v", "verbose" } };
            var provider = new GenericCommandLineProvider(new[] { "/v" }, mappings);
            provider.Load();

            Assert.True(provider.TryGet("verbose", out var value));
            Assert.Equal(bool.TrueString, value);
        }
    }
}
