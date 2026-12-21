using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Tomlet.Exceptions;
using Tomlet.Extensions;

namespace Tomlet.Models;

[SuppressMessage("ReSharper", "UnusedMember.Global")]
public class TomlTable : TomlValue, IEnumerable<KeyValuePair<string, TomlValue>>
{
    public readonly Dictionary<string, TomlValue> Entries = new();

    internal bool Locked;
    internal bool Defined;
    internal bool DefinedByDottedKey;

    public bool ForceNoInline { get; set; }
    public int MaxInlineEntriesCount { get; set; } = 3;

    public override string StringValue => $"Table ({Entries.Count} entries)";

    public HashSet<string> Keys => new(Entries.Keys);

    public bool ShouldBeSerializedInline => !ForceNoInline && Entries.Count <= MaxInlineEntriesCount
                                                           && Entries.All(e => !e.Key.Contains(" ")
                                                                               && e.Value.Comments.ThereAreNoComments
                                                                               && (e.Value is TomlArray arr ? arr.IsSimpleArray : e.Value is not TomlTable));

    public override string SerializedValue
    {
        get
        {
            if (!ShouldBeSerializedInline)
                throw new Exception("Cannot use SerializeValue to serialize non-inline tables. Use SerializeNonInlineTable(keyName).");

            var builder = new StringBuilder("{ ");

            builder.Append(string.Join(", ", Entries.Select(o => EscapeKeyIfNeeded(o.Key) + " = " + o.Value.SerializedValue).ToArray()));

            builder.Append(" }");

            return builder.ToString();
        }
    }

    public string SerializeNonInlineTable(string? keyName, bool includeHeader = true)
    {
        var builder = new StringBuilder();
        if (includeHeader)
        {
            builder.Append('[').Append(keyName).Append("]");

            //For non-inline tables, the inline comment goes on the header line.
            if (Comments.InlineComment != null)
                builder.Append(" # ").Append(Comments.InlineComment);

            builder.Append('\n');
        }

        //Three passes: Simple key-value pairs including inline arrays and tables, sub-tables, then sub-table-arrays.
        foreach (var (subKey, value) in Entries)
        {
            if (value is TomlTable { ShouldBeSerializedInline: false } or TomlArray { CanBeSerializedInline: false })
                continue;

            WriteValueToStringBuilder(keyName, subKey, value, builder);
        }

        foreach (var (subKey, value) in Entries)
        {
            if (value is not TomlTable { ShouldBeSerializedInline: false })
                continue;

            WriteValueToStringBuilder(keyName, subKey, value, builder);
        }

        foreach (var (subKey, value) in Entries)
        {
            if (value is not TomlArray { CanBeSerializedInline: false })
                continue;

            WriteValueToStringBuilder(keyName, subKey, value, builder);
        }

        return builder.ToString();
    }

    private void WriteValueToStringBuilder(string? keyName, string subKey, TomlValue value, StringBuilder builder)
    {
        subKey = EscapeKeyIfNeeded(subKey);

        var fullSubKey = keyName == null ? subKey : $"{keyName}.{subKey}";

        var hadBlankLine = builder.Length < 2 || builder[builder.Length - 2] == '\n';

        //Handle any preceding comment - this will ALWAYS go before any sort of value
        if (value.Comments.PrecedingComment != null)
            builder.Append(value.Comments.FormatPrecedingComment())
                .Append('\n');

        switch (value)
        {
            case TomlArray { CanBeSerializedInline: false } subArray:
                if (!hadBlankLine)
                    builder.Append('\n');

                builder.Append(subArray.SerializeTableArray(fullSubKey)); //No need to append newline as SerializeTableArray always ensure it ends with 2
                return; //Return because we don't do newline or handle inline comment here.
            case TomlArray subArray:
                builder.Append(subKey).Append(" = ").Append(subArray.SerializedValue);
                break;
            case TomlTable { ShouldBeSerializedInline: true } subTable:
                builder.Append(subKey).Append(" = ").Append(subTable.SerializedValue);
                break;
            case TomlTable subTable:
                builder.Append(subTable.SerializeNonInlineTable(fullSubKey)).Append('\n');
                return; //Return because we don't handle inline comment here.
            default:
                builder.Append(subKey).Append(" = ").Append(value.SerializedValue);
                break;
        }

        //If we're here we did something resembling an inline value, even if that value is actually a multi-line array.

        //First off, handle the inline comment.
        if (value.Comments.InlineComment != null)
            builder.Append(" # ").Append(value.Comments.InlineComment);

        //Then append a newline
        builder.Append('\n');
    }

    private static string EscapeKeyIfNeeded(string key)
    {
        if (key.StartsWith("\"") && key.EndsWith("\"") && key.Count(c => c == '"') == 2)
            //Already double quoted
            return key;

        if (key.StartsWith("'") && key.EndsWith("'") && key.Count(c => c == '\'') == 2)
            //Already single quoted
            return key;

        if (IsValidKey(key))
            return key;
                    
        key = TomlUtils.EscapeStringValue(key);
        return TomlUtils.AddCorrectQuotes(key);
    }

    private static bool IsValidKey(string key)
    {
        if (key.Length == 0)
            return false;

        foreach (var c in key)
        {
            if (!((int) c).IsValidBareKeyChar())
            {
                return false;
            }
        }

        return true;
    }

    internal void ParserPutValue(IList<string> keyParts, TomlValue value, int lineNumber)
    {
        var current = this;
        for (var i = 0; i < keyParts.Count - 1; i++)
        {
            var part = keyParts[i];
            if (current.Locked)
                throw new TomlTableLockedException(lineNumber, string.Join(".", keyParts.ToArray()));

            if (current.Entries.TryGetValue(part, out var existing))
            {
                if (existing is not TomlTable existingTable)
                    throw new TomlDottedKeyParserException(lineNumber, part);

                if (existingTable.Locked)
                    throw new TomlTableLockedException(lineNumber, string.Join(".", keyParts.ToArray()));

                if (existingTable.Defined)
                    throw new TomlTableRedefinitionException(lineNumber, string.Join(".", keyParts.ToArray()));

                current = existingTable;
            }
            else
            {
                var subTable = new TomlTable {DefinedByDottedKey = true};
                current.Entries[part] = subTable;
                current = subTable;
            }
        }

        var lastKey = keyParts[keyParts.Count - 1];
        if (current.Locked)
            throw new TomlTableLockedException(lineNumber, lastKey);

        if (current.Entries.ContainsKey(lastKey))
            throw new TomlKeyRedefinitionException(lineNumber, lastKey);

        current.Entries[lastKey] = value;
    }

    public void PutValue(string key, TomlValue value, bool quote = false)
    {
        if (key == null)
            throw new ArgumentNullException(nameof(key));

        if (value == null)
            throw new ArgumentNullException(nameof(value));

        if (quote)
            key = TomlUtils.AddCorrectQuotes(key);
        InternalPutValue(key, value);
    }

#if MODERN_DOTNET
    public void Put<[DynamicallyAccessedMembers(TomlSerializationMethods.MainDeserializerAccessedMemberTypes)] T>(string key, T t, bool quote = false)
#else
    public void Put<T>(string key, T t, bool quote = false)
#endif
    {
        TomlValue? tomlValue;
        tomlValue = t is not TomlValue tv ? TomletMain.ValueFrom(t) : tv;

        if (tomlValue == null)
            throw new ArgumentException("Value to insert into TOML table serialized to null.", nameof(t));
            
        PutValue(key, tomlValue, quote);
    }

    public string DeQuoteKey(string key)
    {
        var wholeKeyIsQuoted = key.StartsWith("\"") && key.EndsWith("\"") || key.StartsWith("'") && key.EndsWith("'");
        return !wholeKeyIsQuoted ? key : key.Substring(1, key.Length - 2);
    }

    private void InternalPutValue(string key, TomlValue value)
    {
        key = key.Trim();
        TomlKeyUtils.GetTopLevelAndSubKeys(key, out var ourKeyName, out var restOfKey);

        if (!string.IsNullOrEmpty(restOfKey))
        {
            if (!Entries.TryGetValue(DeQuoteKey(ourKeyName), out var existingValue))
            {
                var subtable = new TomlTable();
                PutValue(ourKeyName, subtable);
                subtable.PutValue(restOfKey, value);
                return;
            }

            if (existingValue is not TomlTable existingTable)
                throw new TomlDottedKeyException(ourKeyName);

            existingTable.PutValue(restOfKey, value);
            return;
        }

        key = DeQuoteKey(key);
        Entries[key] = value;
    }

    public bool ContainsKey(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        TomlKeyUtils.GetTopLevelAndSubKeys(key, out var ourKeyName, out var restOfKey);

        if (string.IsNullOrEmpty(restOfKey))
            //Non-dotted key
            return Entries.ContainsKey(DeQuoteKey(key));

        if (!Entries.TryGetValue(ourKeyName, out var existingKey))
            return false;

        if (existingKey is TomlTable table)
            return table.ContainsKey(restOfKey);

        throw new TomlContainsDottedKeyNonTableException(key);
    }

#if MODERN_DOTNET
        public bool TryGetValue(string key, [NotNullWhen(true)] out TomlValue? value)
#else
    public bool TryGetValue(string key, out TomlValue value)
#endif
    {
        if (ContainsKey(key))
            return (value = GetValue(key)) != null;

#if MODERN_DOTNET
            value = null;
#else
        value = null!; //Not null asserting because this is the failure case, callers are expected to check the return value, and this is only on old frameworks that don't support NotNullWhen
#endif
        return false;
    }

    /// <summary>
    /// Returns the raw instance of <see cref="TomlValue"/> associated with this key. You must cast to a sub-class and access its value
    /// yourself.
    /// Unlike all the specific getters, this Getter respects dotted keys and quotes. You must quote any keys which contain a dot if you want to access the key itself,
    /// not a sub-key.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>An instance of <see cref="TomlValue"/> associated with this key.</returns>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public TomlValue GetValue(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        if (!ContainsKey(key))
            throw new TomlNoSuchValueException(key);

        TomlKeyUtils.GetTopLevelAndSubKeys(key, out var ourKeyName, out var restOfKey);

        if (string.IsNullOrEmpty(restOfKey))
            //Non-dotted key
            return Entries[DeQuoteKey(key)];

        if (!Entries.TryGetValue(ourKeyName, out var existingKey))
            throw new TomlNoSuchValueException(key); //Should already be handled by ContainsKey test

        if (existingKey is TomlTable table)
            return table.GetValue(restOfKey);

        throw new Exception("Tomlet Internal bug - existing key is not a table in TomlTable GetValue, but we didn't throw in ContainsKey?");
    }

    /// <summary>
    /// Returns the string value associated with the provided key.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The string value associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not a string.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public string GetString(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlString str)
            throw new TomlTypeMismatchException(typeof(TomlString), value.GetType(), typeof(string));

        return str.Value;
    }

    /// <summary>
    /// Returns the integer value associated with the provided key, downsized from a long.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The integer value associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not an integer type.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public int GetInteger(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlLong lng)
            throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(int));

        return (int)lng.Value;
    }

    /// <summary>
    /// Returns the long (64-bit int) value associated with the provided key.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The long/64-bit integer value associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not an integer type.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public long GetLong(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlLong lng)
            throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(int));

        return lng.Value;
    }

    /// <summary>
    /// Returns the 32-bit floating-point value associated with the provided key, downsized from a double.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The float value associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not a floating-point type.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public float GetFloat(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlDouble dbl)
            throw new TomlTypeMismatchException(typeof(TomlDouble), value.GetType(), typeof(float));

        return (float)dbl.Value;
    }

    /// <summary>
    /// Returns the boolean value associated with the provided key
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The boolean value associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not a boolean.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public bool GetBoolean(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlBoolean b)
            throw new TomlTypeMismatchException(typeof(TomlBoolean), value.GetType(), typeof(bool));

        return b.Value;
    }

    /// <summary>
    /// Returns the TOML array associated with the provided key.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The TOML array associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not an array.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public TomlArray GetArray(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlArray arr)
            throw new TomlTypeMismatchException(typeof(TomlArray), value.GetType(), typeof(TomlArray));

        return arr;
    }

    /// <summary>
    /// Returns the TOML table associated with the provided key.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <returns>The TOML table associated with the key.</returns>
    /// <exception cref="TomlTypeMismatchException">If the value associated with this key is not a table.</exception>
    /// <exception cref="TomlNoSuchValueException">If the key is not present in the table.</exception>
    public TomlTable GetSubTable(string key)
    {
        if (key == null)
            throw new ArgumentNullException("key");

        var value = GetValue(TomlUtils.AddCorrectQuotes(key));

        if (value is not TomlTable tbl)
            throw new TomlTypeMismatchException(typeof(TomlTable), value.GetType(), typeof(TomlTable));

        return tbl;
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public IEnumerator<KeyValuePair<string, TomlValue>> GetEnumerator()
    {
        return Entries.GetEnumerator();
    }
}