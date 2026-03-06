// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Microsoft.Extensions.Configuration.CommandLineEx;

/// <summary>
/// Command-line configuration provider with array syntax:
/// <list type="bullet">
///   <item><c>--key value</c>, <c>--key=value</c>, or <c>/key value</c> — scalar value</item>
///   <item><c>--key</c> or <c>/key</c> (no value) — boolean flag (<c>True</c>)</item>
///   <item><c>--key [a,b,c]</c> — replace array (suppresses lower-priority providers)</item>
///   <item><c>--key (a,b,c)</c> — append array (adds after lower-priority entries)</item>
///   <item><c>--key []</c> — clear array</item>
/// </list>
/// Supports <c>--</c>, <c>-</c>, and <c>/</c> prefixes.
/// Comma-separated values are preferred; dot-separated is the fallback for bracket arrays.
/// </summary>
public partial class GenericCommandLineProvider(IList<string> args, IDictionary<string, string>? map) : IConfigurationProvider
{
    /// <summary>
    /// The literal value <c>[]</c> used to clear an array section.
    /// </summary>
    public const string EmptyArray = "[]";
    private static readonly char KeyDelimiterChar = ConfigurationPath.KeyDelimiter[0];
    private readonly IList<string> args = args ?? throw new ArgumentNullException(nameof(args));
    private readonly IDictionary<string, string> mappings = map ?? new Dictionary<string, string>();
    private readonly Dictionary<string, string?> data = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string?> resolvedAppends = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ArrayState> arrayStates = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public void Load()
    {
        bool nextParsed = false;
        string? nextRaw = null;
        string? nextEqValue = null;
        bool nextSuccess = false;

        for (int index = 0; index < args.Count; index++)
        {
            string raw;
            string? eqValue;
            bool success;

            if (nextParsed)
            {
                raw = nextRaw!;
                eqValue = nextEqValue;
                success = nextSuccess;
                nextParsed = false;
            }
            else
            {
                success = TryParseArg(args[index], out raw, out eqValue);
            }

            if (!success) continue;

            string key = mappings.TryGetValue(raw, out string? mapped) || mappings.TryGetValue(args[index], out mapped)
                ? mapped
                : raw;

            if (eqValue is not null)
            {
                SetValue(key, Unquote(eqValue));
                continue;
            }

            if (index + 1 < args.Count)
            {
                nextSuccess = TryParseArg(args[index + 1], out nextRaw!, out nextEqValue);
                nextParsed = true;
                if (!nextSuccess)
                {
                    nextParsed = false;
                    SetValue(key, Unquote(ConsumeValue(args, ref index)));
                    continue;
                }
            }

            SetValue(key, bool.TrueString);
        }
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public bool TryGet(string key, out string? value) =>
        data.TryGetValue(key, out value) || resolvedAppends.TryGetValue(key, out value);

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public void Set(string key, string? value) => data[key] = value;

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public Primitives.IChangeToken GetReloadToken() => new Primitives.CancellationChangeToken(CancellationToken.None);

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public IEnumerable<string> GetChildKeys(IEnumerable<string> earlierKeys, string? parentPath)
    {
        bool suppress = parentPath is not null
            && arrayStates.TryGetValue(parentPath, out ArrayState? parentState)
            && parentState.Suppress;
        List<string> results = suppress ? [] : [.. earlierKeys];

        AddDataChildren(results, parentPath);
        AddPendingChildren(results, parentPath);
        ResolveAppends(results, parentPath);

        results.Sort(CompareConfigurationKeys);
        return results;
    }

    private void SetValue(string key, string value)
    {
        if (value is EmptyArray)
        {
            ArrayState state = GetOrAddState(key);
            state.Suppress = true;
            return;
        }

        if (TryExpandArray(value, '[', ']', out string[]? replaceElements))
        {
            ArrayState state = GetOrAddState(key);
            state.Suppress = true;
            for (int i = 0; i < replaceElements.Length; i++)
                data[ConfigurationPath.Combine(key, i.ToString())] = replaceElements[i];
            return;
        }

        if (TryExpandArray(value, '(', ')', out string[]? appendElements))
        {
            ArrayState state = GetOrAddState(key);
            state.Appends ??= [];
            state.Appends.AddRange(appendElements);
            return;
        }

        Store(key, value);
    }

    private void Store(string key, string value)
    {
        if (arrayStates.TryGetValue(key, out ArrayState? state) && state.AutoIndex >= 0)
        {
            state.AutoIndex++;
            data[ConfigurationPath.Combine(key, (state.AutoIndex - 1).ToString())] = value;
            return;
        }

        if (data.TryGetValue(key, out string? existing))
        {
            data.Remove(key);
            ArrayState newState = GetOrAddState(key);
            newState.AutoIndex = 2;
            data[ConfigurationPath.Combine(key, "0")] = existing;
            data[ConfigurationPath.Combine(key, "1")] = value;
            return;
        }

        data[key] = value;
    }

    private void AddDataChildren(List<string> results, string? parentPath)
    {
        if (parentPath is null)
        {
            foreach (KeyValuePair<string, string?> kvp in data)
                results.Add(Segment(kvp.Key, 0));
            return;
        }

        foreach (KeyValuePair<string, string?> kvp in data)
            if (IsChildOf(kvp.Key, parentPath))
                results.Add(Segment(kvp.Key, parentPath.Length + 1));
    }
    private void AddPendingChildren(List<string> results, string? parentPath)
    {
        foreach (KeyValuePair<string, ArrayState> kvp in arrayStates)
        {
            if (kvp.Value.Appends is not { Count: > 0 }) continue;
            if (parentPath is null)
                results.Add(Segment(kvp.Key, 0));
            else if (IsChildOf(kvp.Key, parentPath))
                results.Add(Segment(kvp.Key, parentPath.Length + 1));
        }
    }
    private void ResolveAppends(List<string> results, string? parentPath)
    {
        if (parentPath is null
            || !arrayStates.TryGetValue(parentPath, out ArrayState? state)
            || state.Appends is not { Count: > 0 } appendList)
            return;

        // Clear previously resolved entries — indices may shift after a config reload
        string prefix = parentPath + ConfigurationPath.KeyDelimiter;
        foreach (string? key in resolvedAppends.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            resolvedAppends.Remove(key);

        int startIndex = 0;
        foreach (string k in results)
            if (int.TryParse(k, out int n) && n >= startIndex)
                startIndex = n + 1;

        for (int i = 0; i < appendList.Count; i++)
        {
            int idx = startIndex + i;
            resolvedAppends[ConfigurationPath.Combine(parentPath, idx.ToString())] = appendList[i];
            results.Add(idx.ToString());
        }
    }

    private ArrayState GetOrAddState(string key)
    {
        if (!arrayStates.TryGetValue(key, out ArrayState? state))
        {
            state = new ArrayState();
            arrayStates[key] = state;
        }
        return state;
    }

    private static bool IsChildOf(string key, string parentPath) =>
        key.Length > parentPath.Length &&
        key.StartsWith(parentPath, StringComparison.OrdinalIgnoreCase) &&
        key[parentPath.Length] == KeyDelimiterChar;
    private static string Unquote(string value) =>
        value.Length >= 2 && value[0] is '"' or '\'' && value[value.Length - 1] == value[0]
            ? value.Substring(1, value.Length - 2)
            : value;
    private static string ConsumeValue(IList<string> args, ref int index)
    {
        string next = args[++index];

        if (next.Length == 0 || next[0] is not ('"' or '\''))
            return next;

        char quote = next[0];

        if (next.Length > 1 && next[next.Length - 1] == quote)
            return next;

        var sb = new StringBuilder(next);
        while (++index < args.Count)
        {
            sb.Append(' ').Append(args[index]);
            if (args[index].Length > 0 && args[index][args[index].Length - 1] == quote) break;
        }

        return sb.ToString();
    }

    private static bool TryExpandArray(string value, char open, char close, out string[] elements)
    {
        elements = [];
        if (value.Length < 3 || value[0] != open || value[value.Length - 1] != close)
            return false;

        string inner = value.Substring(1, value.Length - 2);
        char separator = inner.Contains(',') ? ',' : '.';
        string[] parts = inner.Split([separator], StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
            parts[i] = parts[i].Trim();
        elements = parts;
        return true;
    }
    private static string Segment(string key, int prefixLength)
    {
        int idx = key.IndexOf(KeyDelimiterChar, prefixLength);
        return idx < 0 ? key.Substring(prefixLength) : key.Substring(prefixLength, idx - prefixLength);
    }

    private static int CompareConfigurationKeys(string x, string y)
    {
        int xPos = 0, yPos = 0;

        while (xPos < x.Length && yPos < y.Length)
        {
            int xEnd = x.IndexOf(KeyDelimiterChar, xPos);
            if (xEnd < 0) xEnd = x.Length;
            int yEnd = y.IndexOf(KeyDelimiterChar, yPos);
            if (yEnd < 0) yEnd = y.Length;

            string xSeg = x.Substring(xPos, xEnd - xPos);
            string ySeg = y.Substring(yPos, yEnd - yPos);

            int cmp = int.TryParse(xSeg, out int xi) && int.TryParse(ySeg, out int yi)
                ? xi.CompareTo(yi)
                : string.Compare(xSeg, ySeg, StringComparison.OrdinalIgnoreCase);

            if (cmp != 0) return cmp;

            xPos = xEnd < x.Length ? xEnd + 1 : x.Length;
            yPos = yEnd < y.Length ? yEnd + 1 : y.Length;
        }

        return (x.Length - xPos).CompareTo(y.Length - yPos);
    }
    private static bool TryParseArg(string arg, out string key, out string? value)
    {
        key = default!;
        value = null;

        if (arg.Length == 0)
            return false;

        int start;
        if (arg[0] == '-')
        {
            start = 1;
            if (arg.Length > 1 && arg[1] == '-')
                start = 2;
        }
        else if (arg[0] == '/')
        {
            start = 1;
        }
        else
        {
            return false;
        }

        if (start >= arg.Length)
            return false;

        int eqIdx = arg.IndexOf('=', start);
        string keyStr = eqIdx >= 0 ? arg.Substring(start, eqIdx - start) : arg.Substring(start);

        if (!IsValidKey(keyStr))
            return false;

        key = keyStr;
        if (eqIdx >= 0 && eqIdx < arg.Length - 1)
            value = arg.Substring(eqIdx + 1);
        else if (eqIdx >= 0)
            return false;

        return true;
    }
    private static bool IsValidKey(string key)
    {
        if (key.Length == 0) return false;
        bool hasLetter = false;
        foreach (char c in key)
        {
            if (char.IsLetter(c))
                hasLetter = true;
            else if (!char.IsDigit(c) && c != '_' && c != ':' && c != '.')
                return false;
        }
        return hasLetter;
    }

    private sealed class ArrayState
    {
        public bool Suppress;
        public int AutoIndex = -1;
        public List<string>? Appends;
    }
}
