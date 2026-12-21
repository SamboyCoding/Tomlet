using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Tomlet.Exceptions;
using Tomlet.Extensions;
using Tomlet.Models;

namespace Tomlet;

public static class TomlSerializationMethods
{
#if MODERN_DOTNET
    internal const DynamicallyAccessedMemberTypes MainDeserializerAccessedMemberTypes = DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicFields | DynamicallyAccessedMemberTypes.NonPublicProperties;
#endif
        
    private static MethodInfo _stringKeyedDictionaryMethod = typeof(TomlSerializationMethods).GetMethod(nameof(StringKeyedDictionaryDeserializerFor), BindingFlags.Static | BindingFlags.NonPublic)!;
    private static MethodInfo _primitiveKeyedDictionaryMethod = typeof(TomlSerializationMethods).GetMethod(nameof(PrimitiveKeyedDictionaryDeserializerFor), BindingFlags.Static | BindingFlags.NonPublic)!;
    private static MethodInfo _genericDictionarySerializerMethod = typeof(TomlSerializationMethods).GetMethod(nameof(GenericDictionarySerializer), BindingFlags.Static | BindingFlags.NonPublic)!;
    private static MethodInfo _genericNullableSerializerMethod = typeof(TomlSerializationMethods).GetMethod(nameof(GenericNullableSerializer), BindingFlags.Static | BindingFlags.NonPublic)!;

    public delegate T Deserialize<out T>(TomlValue value);
    public delegate T ComplexDeserialize<out T>(TomlValue value, TomlSerializerOptions options);
    public delegate TomlValue? Serialize<in T>(T? t);
    public delegate TomlValue? ComplexSerialize<in T>(T? t, TomlSerializerOptions options);

    private static readonly Dictionary<Type, Delegate> Deserializers = new();
    private static readonly Dictionary<Type, Delegate> Serializers = new();


    [Attributes.ExcludeFromCodeCoverage]
    static TomlSerializationMethods()
    {
        //Register built-in serializers

        //String
        Register(s => new TomlString(s!), value => (value as TomlString)?.Value ?? value.StringValue);

        //Bool
        Register(TomlBoolean.ValueOf, value => (value as TomlBoolean)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlBoolean), value.GetType(), typeof(bool)));

        //Byte
        Register(i => new TomlLong(i), value => (byte)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(byte))));

        //SByte
        Register(i => new TomlLong(i), value => (sbyte)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(sbyte))));

        //UShort
        Register(i => new TomlLong(i), value => (ushort)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(ushort))));

        //Short
        Register(i => new TomlLong(i), value => (short)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(short))));

        //UInt
        Register(i => new TomlLong(i), value => (uint)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(uint))));

        //Int
        Register(i => new TomlLong(i), value => (int)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(int))));

        //ULong
        Register(l => new TomlLong((long)l), value => (ulong)((value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(ulong))));

        //Long
        Register(l => new TomlLong(l), value => (value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLong), value.GetType(), typeof(long)));

        //Double
        Register(d => new TomlDouble(d), value => (value as TomlDouble)?.Value ?? (value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlDouble), value.GetType(), typeof(double)));

        //Float
        Register(f => new TomlDouble(f), value => (float)((value as TomlDouble)?.Value ?? (value as TomlLong)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlDouble), value.GetType(), typeof(float))));

        //LocalDate(Time)
        Register(dt => dt.TimeOfDay == TimeSpan.Zero ? new TomlLocalDate(dt) : new TomlLocalDateTime(dt), value => (value as ITomlValueWithDateTime)?.Value ?? throw new TomlTypeMismatchException(typeof(ITomlValueWithDateTime), value.GetType(), typeof(DateTime)));

        //OffsetDateTime
        Register(odt => new TomlOffsetDateTime(odt), value => (value as TomlOffsetDateTime)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlOffsetDateTime), value.GetType(), typeof(DateTimeOffset)));

        //LocalTime
        Register(lt => new TomlLocalTime(lt), value => (value as TomlLocalTime)?.Value ?? throw new TomlTypeMismatchException(typeof(TomlLocalTime), value.GetType(), typeof(TimeSpan)));
    }

    /// <summary>
    /// Returns the default (reflection-based) serializer for the given type. Can be useful if you're implementing your own custom serializer but want to use the default behavior (e.g. to extend it or to use it as a fallback). 
    /// </summary>
    /// <param name="type">The type to get the default serializer for</param>
    /// <param name="options">The options to use for the serializer</param>
    /// <returns>The default reflection-based serializer for the given type.</returns>
    /// <exception cref="ArgumentException">Thrown if <paramref name="type"/> is a primitive type.</exception>
#if MODERN_DOTNET
    public static Serialize<object> GetDefaultSerializerForType([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type type, TomlSerializerOptions? options = null)
#else
    public static Serialize<object> GetDefaultSerializerForType(Type type, TomlSerializerOptions? options = null)
#endif
    {
        options ??= TomlSerializerOptions.Default;
        if(type.IsPrimitive)
            throw new ArgumentException("Can't use reflection-based serializer for primitive types.", nameof(type));
            
        return TomlCompositeSerializer.For(type, options);
    }
        
    /// <summary>
    /// Returns the default (reflection-based) deserializer for the given type. Can be useful if you're implementing your own custom deserializer but want to use the default behavior (e.g. to extend it or to use it as a fallback).
    /// </summary>
    /// <param name="type">The type to get the default deserializer for</param>
    /// <param name="options">The options to use for the deserializer</param>
    /// <returns>The default reflection-based deserializer for the given type.</returns>
    /// <exception cref="ArgumentException">Thrown if <paramref name="type"/> is a primitive type.</exception>
#if MODERN_DOTNET
    public static Deserialize<object> GetDefaultDeserializerForType([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type type, TomlSerializerOptions? options = null)
#else
    public static Deserialize<object> GetDefaultDeserializerForType(Type type, TomlSerializerOptions? options = null)
#endif
    {
        options ??= TomlSerializerOptions.Default;
        if(type.IsPrimitive)
            throw new ArgumentException("Can't use reflection-based deserializer for primitive types.", nameof(type));
            
        return TomlCompositeDeserializer.For(type, options);
    }

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2072", Justification = "Any runtime value serialized via object/dynamic must have been constructed in consuming code, so its members are already preserved.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    internal static Serialize<object> GetSerializer([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type t, TomlSerializerOptions? options)
#else
        internal static Serialize<object> GetSerializer(Type t, TomlSerializerOptions? options)
#endif
    {
        options ??= TomlSerializerOptions.Default;

        if (Serializers.TryGetValue(t, out var value))
            return (Serialize<object>)value;

        if (t == typeof(object))
        {
            return o =>
            {
                if (o == null)
                    return null;

                var runtimeType = o.GetType();
                if (runtimeType == typeof(object))
                    return new TomlTable();

                return GetSerializer(runtimeType, options).Invoke(o);
            };
        }

        if (t.IsArray || t is { Namespace: "System.Collections.Generic", Name: "List`1" })
            return GenericEnumerableSerializer(options);

        if (TryGetDictionaryKeyValueTypes(t, out var dictGenericArgs))
        {
            return DictionarySerializerFor(t, dictGenericArgs!, options);
        }

        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>))
        {
            return NullableSerializerFor(t, options);
        }
            
        if (typeof(IEnumerable).IsAssignableFrom(t))
            return GenericEnumerableSerializer(options);

        return TomlCompositeSerializer.For(t, options);
    }

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2060", Justification = "Any provided list, enumerable, nullable, or array type's underlying generic arguments must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
    [UnconditionalSuppressMessage("AOT", "IL2062", Justification = "Any provided list, enumerable, nullable, or array type's underlying generic arguments must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
    [UnconditionalSuppressMessage("AOT", "IL2072", Justification = "Any provided list, enumerable, nullable, or array type's underlying generic arguments must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
#if NET7_0_OR_GREATER        
    [RequiresDynamicCode("The native code for underlying implementations of deserialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    internal static Deserialize<object> GetDeserializer([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type t, TomlSerializerOptions? options)
#else
        internal static Deserialize<object> GetDeserializer(Type t, TomlSerializerOptions? options)
#endif
    {
        options ??= TomlSerializerOptions.Default;
            
        if (Deserializers.TryGetValue(t, out var value))
            return (Deserialize<object>)value;

        if (t == typeof(object))
            return DeserializeDynamicObject;

        if (IsDeserializableDictionaryType(t, out var dictGenericArgs))
        {
            if (dictGenericArgs![0] == typeof(string))
            {
                return (Deserialize<object>)_stringKeyedDictionaryMethod.MakeGenericMethod(dictGenericArgs[1]).Invoke(null, new object[]{options})!;
            }

            if (dictGenericArgs[0].IsIntegerType() || dictGenericArgs[0] == typeof(bool) || dictGenericArgs[0] == typeof(char))
            {
                return (Deserialize<object>)_primitiveKeyedDictionaryMethod.MakeGenericMethod(dictGenericArgs).Invoke(null, new object[]{options})!;
            }
        }

        //We allow deserializing to IEnumerable fields/props, by setting them an array. We DO NOT do anything for classes that implement IEnumerable, though, because that would mess with deserializing lists, dictionaries, etc.
        if (t.IsArray || t.IsInterface && typeof(IEnumerable).IsAssignableFrom(t)) 
        {
            var elementType = t.IsInterface ? t.GetGenericArguments()[0] : t.GetElementType()!;
            var arrayDeserializer = ArrayDeserializerFor(elementType, options);
            Deserializers[t] = arrayDeserializer;
            return arrayDeserializer;
        }

        if (t.Namespace == "System.Collections.Generic" && t.Name == "List`1")
        {
            var listDeserializer = ListDeserializerFor(t.GetGenericArguments()[0], options);
            Deserializers[t] = listDeserializer;
            return listDeserializer;
        }
            
        if(t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>) && t.GetGenericArguments() is {Length: 1})
        {
            var nullableDeserializer = NullableDeserializerFor(t, options);
            Deserializers[t] = nullableDeserializer;
            return nullableDeserializer;
        }

        return TomlCompositeDeserializer.For(t, options);
    }

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2072", Justification = "Array elements were constructed in consuming code, so their members are already preserved.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif
#endif
    private static Serialize<object?> GenericEnumerableSerializer(TomlSerializerOptions options) =>
        o =>
        {
            if (o is not IEnumerable arr)
                throw new Exception("How did ArraySerializer end up getting a non-array?");

            var ret = new TomlArray { MaxInlineEntriesCount = options.MaxTableArrayEntriesCountToInline };
            foreach (var entry in arr)
            {
                if (entry == null)
                    continue;

                var tomlValue = entry is TomlValue tv ? tv : TomletMain.ValueFrom(entry.GetType(), entry, options);
                if (tomlValue != null)
                    ret.ArrayValues.Add(tomlValue);
            }

            return ret;
        };

    private static bool IsGenericDictionaryDefinition(Type genericDef) =>
        genericDef == typeof(Dictionary<,>) || genericDef == typeof(IDictionary<,>)
#if !NETFRAMEWORK
        || genericDef == typeof(IReadOnlyDictionary<,>)
#endif
        ;

    private static bool IsDeserializableDictionaryType(Type t, out Type[]? genericArgs)
    {
        if (t.IsGenericType && IsGenericDictionaryDefinition(t.GetGenericTypeDefinition()) && t.GetGenericArguments() is { Length: 2 } args)
        {
            genericArgs = args;
            return true;
        }

        genericArgs = null;
        return false;
    }

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2070", Justification = "Dictionary interface lookup is used for serialization of runtime dictionary instances already present in consuming code.")]
#endif
    private static bool TryGetDictionaryKeyValueTypes(Type t, out Type[]? genericArgs)
    {
        if (IsDeserializableDictionaryType(t, out genericArgs))
            return true;

        foreach (var iface in t.GetInterfaces())
        {
            if (iface.IsGenericType && IsGenericDictionaryDefinition(iface.GetGenericTypeDefinition()) && iface.GetGenericArguments() is { Length: 2 } args)
            {
                genericArgs = args;
                return true;
            }
        }

        genericArgs = null;
        return false;
    }

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2060", Justification = "The dictType's underlying generic arguments must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Serialize<object> DictionarySerializerFor([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type dictType, Type[] genericArgs, TomlSerializerOptions options)
#else
        private static Serialize<object> DictionarySerializerFor(Type dictType, Type[] genericArgs, TomlSerializerOptions options)
#endif
    {
        var serializer = _genericDictionarySerializerMethod.MakeGenericMethod(genericArgs);
        var kvpEnumerableType = typeof(IEnumerable<>).MakeGenericType(typeof(KeyValuePair<,>).MakeGenericType(genericArgs));

        var del = Delegate.CreateDelegate(typeof(ComplexSerialize<>).MakeGenericType(kvpEnumerableType), serializer);
        var ret = (Serialize<object>)(dict => (TomlValue?)del.DynamicInvoke(dict, options));
        Serializers[dictType] = ret;

        return ret;
    }
        
#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2060", Justification = "The nullableType's underlying T must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Serialize<object> NullableSerializerFor([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type nullableType, TomlSerializerOptions options)
#else
        private static Serialize<object> NullableSerializerFor(Type nullableType, TomlSerializerOptions options)
#endif
    {
        var serializer = _genericNullableSerializerMethod.MakeGenericMethod(nullableType.GetGenericArguments());
                    
        var del = Delegate.CreateDelegate(typeof(ComplexSerialize<>).MakeGenericType(nullableType), serializer);
        var ret = (Serialize<object>)(dict => (TomlValue?)del.DynamicInvoke(dict, options));
        Serializers[nullableType] = ret;
                    
        return ret;
    }

#if MODERN_DOTNET
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of deserialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Deserialize<object> ArrayDeserializerFor([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type elementType, TomlSerializerOptions options) =>
#else
        private static Deserialize<object> ArrayDeserializerFor(Type elementType, TomlSerializerOptions options) =>
#endif
        value =>
        {
            if (value is not TomlArray tomlArray)
                throw new TomlTypeMismatchException(typeof(TomlArray), value.GetType(), elementType.MakeArrayType());

            var ret = Array.CreateInstance(elementType, tomlArray.Count);
            var deserializer = GetDeserializer(elementType, options);
            for (var index = 0; index < tomlArray.ArrayValues.Count; index++)
            {
                var arrayValue = tomlArray.ArrayValues[index];
                ret.SetValue(deserializer(arrayValue), index);
            }

            return ret;
        };

#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "The element type must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
    private static Deserialize<object> ListDeserializerFor([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type elementType, TomlSerializerOptions options)
#else
        private static Deserialize<object> ListDeserializerFor(Type elementType, TomlSerializerOptions options)
#endif
    {
        var listType = typeof(List<>).MakeGenericType(elementType);
        var relevantAddMethod = listType.GetMethod("Add")!;

        return value =>
        {
            if (value is not TomlArray tomlArray)
                throw new TomlTypeMismatchException(typeof(TomlArray), value.GetType(), listType);

            var ret = Activator.CreateInstance(listType)!;
            var deserializer = GetDeserializer(elementType, options);

            foreach (var arrayValue in tomlArray.ArrayValues)
            {
                relevantAddMethod.Invoke(ret, new[] { deserializer(arrayValue) });
            }

            return ret;
        };
    }
        
#if MODERN_DOTNET
    [UnconditionalSuppressMessage("AOT", "IL2062", Justification = "The nullableType's underlying T must have been used somewhere in the consuming code in order for this method to be called, so the dynamic code requirement is already satisfied.")]
#if NET7_0_OR_GREATER        
    [RequiresDynamicCode("The native code for underlying implementations of deserialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Deserialize<object> NullableDeserializerFor([DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] Type nullableType, TomlSerializerOptions options)
#else 
        private static Deserialize<object> NullableDeserializerFor(Type nullableType, TomlSerializerOptions options)
#endif
    {
        var elementType = nullableType.GetGenericArguments()[0];
        var elementDeserializer = GetDeserializer(elementType, options);
            
        return value =>
        {
            //If we're deserializing, we know the value is not null
            var element = elementDeserializer(value);
            return Activator.CreateInstance(nullableType, element)!;
        };
    }

#if MODERN_DOTNET
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of deserialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Deserialize<Dictionary<string, T>> StringKeyedDictionaryDeserializerFor<[DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] T>(TomlSerializerOptions options)
#else
        private static Deserialize<Dictionary<string, T>> StringKeyedDictionaryDeserializerFor<T>(TomlSerializerOptions options)
#endif
    {
        var deserializer = GetDeserializer(typeof(T), options);

        return value =>
        {
            if (value is not TomlTable table)
                throw new TomlTypeMismatchException(typeof(TomlTable), value.GetType(), typeof(Dictionary<string, T>));

            return table.Entries.ToDictionary(entry => entry.Key, entry => (T)deserializer(entry.Value));
        };
    }

#if MODERN_DOTNET
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of deserialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static Deserialize<Dictionary<TKey, TValue>> PrimitiveKeyedDictionaryDeserializerFor<TKey, [DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] TValue>(TomlSerializerOptions options)
#else
        private static Deserialize<Dictionary<TKey, TValue>> PrimitiveKeyedDictionaryDeserializerFor<TKey, TValue>(TomlSerializerOptions options)
#endif
    {
        var valueDeserializer = GetDeserializer(typeof(TValue), options);
        var type = typeof(TKey);
        return value =>
        {
            if (value is not TomlTable table)
                throw new TomlTypeMismatchException(typeof(TomlTable), value.GetType(), typeof(Dictionary<TKey, TValue>));

            return table.Entries
                .Where(entry =>
                {
                    if (!type.IsEnum || !options.IgnoreInvalidEnumValues)
                        return true;

                    try
                    {
                        _ = Enum.Parse(type, entry.Key, true);
                        return true;
                    }
                    catch (ArgumentException)
                    {
                        return false;
                    }
                })
                .ToDictionary(entry =>
                {
                    if (!type.IsEnum)
                    {
                        return (TKey)(entry.Key as IConvertible).ToType(typeof(TKey), CultureInfo.InvariantCulture);
                    }

                    return (TKey)Enum.Parse(type, entry.Key, true);
                },
                entry => (TValue)valueDeserializer(entry.Value));
        };
    }

#if MODERN_DOTNET
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static TomlValue? GenericNullableSerializer<[DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] T>(T? nullable, TomlSerializerOptions options) where T : struct
#else
        private static TomlValue? GenericNullableSerializer<T>(T? nullable, TomlSerializerOptions options) where T : struct
#endif
    {
        var elementSerializer = GetSerializer(typeof(T), options);
            
        if (nullable.HasValue)
            return elementSerializer(nullable.Value);

        return null;
    }

#if MODERN_DOTNET
#if NET7_0_OR_GREATER
    [RequiresDynamicCode("The native code for underlying implementations of serialize helper methods may not be available for a given type.")]
#endif // NET7_0_OR_GREATER
    private static TomlValue GenericDictionarySerializer<TKey, [DynamicallyAccessedMembers(MainDeserializerAccessedMemberTypes)] TValue>(IEnumerable<KeyValuePair<TKey, TValue>> dict, TomlSerializerOptions options) where TKey : notnull
#else
        private static TomlValue GenericDictionarySerializer<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> dict, TomlSerializerOptions options) where TKey : notnull
#endif
    {
        var valueSerializer = GetSerializer(typeof(TValue), options);

        var ret = new TomlTable { MaxInlineEntriesCount = options.MaxTableEntriesCountToInline };
        foreach (var entry in dict)
        {
            var keyAsString = entry.Key.ToString();
                
            if(keyAsString == null)
                continue;

            var value = valueSerializer(entry.Value);
                
            if(value == null)
                continue;
                
            ret.PutValue(keyAsString, value, true);
        }

        return ret;
    }

    internal static void Register<T>(Serialize<T>? serializer, Deserialize<T>? deserializer)
    {
        if (serializer != null)
        {
            RegisterSerializer(serializer);

            RegisterDictionarySerializer(serializer);
        }

        if (deserializer != null)
        {
            RegisterDeserializer(deserializer);
            RegisterDictionaryDeserializer(deserializer);
        }
    }

    private static object DeserializeDynamicObject(TomlValue value) => value switch
    {
        TomlString s => s.Value,
        TomlLong l => l.Value,
        TomlDouble d => d.Value,
        TomlBoolean b => b.Value,
        TomlOffsetDateTime odt => odt.Value,
        ITomlValueWithDateTime dt => dt.Value,
        TomlLocalTime lt => lt.Value,
        TomlArray arr => arr.ArrayValues.Select(DeserializeDynamicObject).ToArray(),
        TomlTable tbl => tbl.Entries.ToDictionary(kvp => kvp.Key, kvp => DeserializeDynamicObject(kvp.Value)),
        _ => value
    };

    internal static void Register(Type t, Serialize<object>? serializer, Deserialize<object>? deserializer)
    {
        if (serializer != null)
            Serializers[t] = serializer;

        if (deserializer != null)
            Deserializers[t] = deserializer;
    }

    private static void RegisterDeserializer<T>(Deserialize<T> deserializer)
    {
        object BoxedDeserializer(TomlValue value) => deserializer.Invoke(value) ?? throw new Exception($"TOML Deserializer returned null for type {nameof(T)}");
        Deserializers[typeof(T)] = (Deserialize<object>)BoxedDeserializer;
    }

    private static void RegisterSerializer<T>(Serialize<T> serializer)
    {
        TomlValue? ObjectAcceptingSerializer(object value) => serializer.Invoke((T)value);
        Serializers[typeof(T)] = (Serialize<object>)ObjectAcceptingSerializer!;
    }

    private static void RegisterDictionarySerializer<T>(Serialize<T> serializer)
    {
        RegisterSerializer<Dictionary<string, T>>(dict =>
        {
            var table = new TomlTable();

            if (dict == null)
                return table;

            var keys = dict.Keys.ToList();
            var values = dict.Values.Select(serializer.Invoke).ToList();

            for (var i = 0; i < keys.Count; i++)
            {
                var tomlValue = values[i];
                if (tomlValue == null)
                    //Skip null values
                    continue;
                    
                table.PutValue(keys[i], tomlValue, true);
            }

            return table;
        });
    }

    private static void RegisterDictionaryDeserializer<T>(Deserialize<T> deserializer)
    {
        RegisterDeserializer(value =>
        {
            if (value is not TomlTable table)
                throw new TomlTypeMismatchException(typeof(TomlTable), value.GetType(), typeof(Dictionary<string, T>));

            return table.Entries
                .Select(kvp => new KeyValuePair<string, T>(kvp.Key, deserializer.Invoke(kvp.Value)))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        });
    }
}
