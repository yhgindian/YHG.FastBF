using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace YHG.FastBF.Metadata
{
    /// <summary>Setter used for struct members: the struct is passed by reference so the change sticks.</summary>
    public delegate void BfRefSetter<T, TValue>(ref T target, TValue value);

    /// <summary>
    /// Thrown in resolver mode when a type is not registered. Reflection is never used as a fallback there
    /// (it can silently lose data under trimming / Native AOT), so a missing registration is reported instead.
    /// </summary>
    public sealed class BfTypeNotRegisteredException : InvalidOperationException
    {
        public Type MissingType { get; }

        public BfTypeNotRegisteredException(Type type)
            : base($"Type '{type}' is not registered in the BfTypeRegistry. Register it (Class/Struct/Array/List/Dictionary) before reading or writing it.")
        {
            MissingType = type;
        }
    }

    /// <summary>One field or property of a registered type, with plain delegates instead of reflection.</summary>
    public sealed class BfMember
    {
        /// <summary>Name as it appears in the stream (for an auto-property that is "&lt;Name&gt;k__BackingField").</summary>
        public string Name { get; }
        public Type MemberType { get; }
        /// <summary>Other names the reader accepts for this member.</summary>
        public IReadOnlyList<string> Aliases { get; }

        internal Func<object, object?> Getter { get; }
        internal Action<object, object?> Setter { get; }

        internal BfMember(string name, Type memberType, Func<object, object?> getter, Action<object, object?> setter, string[] aliases)
        {
            Name = name;
            MemberType = memberType;
            Getter = getter;
            Setter = setter;
            Aliases = aliases;
        }
    }

    /// <summary>Everything the reader and writer need to know about a class or struct.</summary>
    public sealed class BfTypeInfo
    {
        public Type Type { get; }
        /// <summary>Type name written to the stream, when it differs from the CLR name (same as [BfType]).</summary>
        public string? TypeName { get; }
        /// <summary>Assembly name written to the stream, when it differs from the CLR one (same as [BfType]).</summary>
        public string? AssemblyName { get; }
        public IReadOnlyList<BfMember> Members { get; }

        internal Func<object> Create { get; }

        internal BfTypeInfo(Type type, Func<object> create, IReadOnlyList<BfMember> members, string? typeName, string? assemblyName)
        {
            Type = type;
            Create = create;
            Members = members;
            TypeName = typeName;
            AssemblyName = assemblyName;
        }
    }

    public sealed class BfArrayInfo
    {
        public Type ArrayType { get; }
        public Type ElementType { get; }

        internal Func<int, Array> Create { get; }

        internal BfArrayInfo(Type arrayType, Type elementType, Func<int, Array> create)
        {
            ArrayType = arrayType;
            ElementType = elementType;
            Create = create;
        }
    }

    public sealed class BfListInfo
    {
        public Type ListType { get; }
        public Type ElementType { get; }
        /// <summary>The element array type (T[]) the list stores in its "_items" member.</summary>
        public Type ItemsArrayType { get; }

        internal Func<object> Create { get; }
        internal Action<object, object?> Add { get; }
        internal Func<object, Array> ToArray { get; }
        internal Func<object, int> Count { get; }

        internal BfListInfo(Type listType, Type elementType, Type itemsArrayType, Func<object> create,
            Action<object, object?> add, Func<object, Array> toArray, Func<object, int> count)
        {
            ListType = listType;
            ElementType = elementType;
            ItemsArrayType = itemsArrayType;
            Create = create;
            Add = add;
            ToArray = toArray;
            Count = count;
        }
    }

    public sealed class BfDictionaryInfo
    {
        public Type DictionaryType { get; }
        public Type KeyType { get; }
        public Type ValueType { get; }
        public Type PairType { get; }
        public Type PairArrayType { get; }
        /// <summary>The key comparer written into the stream (EqualityComparer&lt;TKey&gt;.Default).</summary>
        public object Comparer { get; }

        internal Func<object> Create { get; }
        internal Action<object, object?, object?> Add { get; }
        internal Func<object, IEnumerable<KeyValuePair<object?, object?>>> Enumerate { get; }

        internal BfDictionaryInfo(Type dictionaryType, Type keyType, Type valueType, Type pairType, Type pairArrayType, object comparer,
            Func<object> create, Action<object, object?, object?> add, Func<object, IEnumerable<KeyValuePair<object?, object?>>> enumerate)
        {
            DictionaryType = dictionaryType;
            KeyType = keyType;
            ValueType = valueType;
            PairType = pairType;
            PairArrayType = pairArrayType;
            Comparer = comparer;
            Create = create;
            Add = add;
            Enumerate = enumerate;
        }
    }

    /// <summary>
    /// Supplies type information without reflection. With a resolver, <c>BfReader</c> and <c>BfWriter</c> never touch
    /// reflection, so they are safe for trimming and Native AOT. Every type that is read or written has to be known to it.
    /// </summary>
    public interface IBfTypeResolver
    {
        BfTypeInfo? GetTypeInfo(Type type);
        BfArrayInfo? GetArray(Type type);
        BfListInfo? GetList(Type type);
        BfDictionaryInfo? GetDictionary(Type type);
    }

    /// <summary>
    /// Hand-written or generated registrations. Nothing here uses reflection; the delegates do the work:
    /// <code>
    /// var registry = new BfTypeRegistry()
    ///     .Class(() => new Player(), b => b.Property("Level", o => o.Level, (o, v) => o.Level = v))
    ///     .Dictionary&lt;string, int&gt;();
    /// </code>
    /// </summary>
    public class BfTypeRegistry : IBfTypeResolver
    {
        private readonly Dictionary<Type, BfTypeInfo> _types = new();
        private readonly Dictionary<Type, BfArrayInfo> _arrays = new();
        private readonly Dictionary<Type, BfListInfo> _lists = new();
        private readonly Dictionary<Type, BfDictionaryInfo> _dictionaries = new();

        public BfTypeInfo? GetTypeInfo(Type type) => _types.TryGetValue(type, out var v) ? v : null;
        public BfArrayInfo? GetArray(Type type) => _arrays.TryGetValue(type, out var v) ? v : null;
        public BfListInfo? GetList(Type type) => _lists.TryGetValue(type, out var v) ? v : null;
        public BfDictionaryInfo? GetDictionary(Type type) => _dictionaries.TryGetValue(type, out var v) ? v : null;

        /// <summary>Registers a class. <paramref name="create"/> makes the empty instance the reader fills.</summary>
        public BfTypeRegistry Class<T>(Func<T> create, Action<BfClassBuilder<T>>? members = null,
            string? typeName = null, string? assemblyName = null) where T : class
        {
            ArgumentNullException.ThrowIfNull(create);
            var builder = new BfClassBuilder<T>();
            members?.Invoke(builder);
            _types[typeof(T)] = new BfTypeInfo(typeof(T), () => create(), builder.Members, typeName, assemblyName);
            return this;
        }

        /// <summary>Registers a struct (members are set through <see cref="BfRefSetter{T,TValue}"/>).</summary>
        public BfTypeRegistry Struct<T>(Action<BfStructBuilder<T>>? members = null,
            string? typeName = null, string? assemblyName = null) where T : struct
        {
            var builder = new BfStructBuilder<T>();
            members?.Invoke(builder);
            _types[typeof(T)] = new BfTypeInfo(typeof(T), () => default(T), builder.Members, typeName, assemblyName);
            return this;
        }

        /// <summary>Registers T[] (one-dimensional).</summary>
        public BfTypeRegistry Array<T>()
        {
            _arrays[typeof(T[])] = new BfArrayInfo(typeof(T[]), typeof(T), n => new T[n]);
            return this;
        }

        /// <summary>Registers List&lt;T&gt; (and T[] for its items).</summary>
        public BfTypeRegistry List<T>()
        {
            Array<T>();
            _lists[typeof(List<T>)] = new BfListInfo(
                typeof(List<T>), typeof(T), typeof(T[]),
                () => new List<T>(),
                (l, item) => ((List<T>)l).Add(item is T t ? t : default!),
                l => ((List<T>)l).ToArray(),
                l => ((List<T>)l).Count);
            return this;
        }

        /// <summary>Registers Dictionary&lt;TKey, TValue&gt; (and the key/value pair array it is stored as).</summary>
        public BfTypeRegistry Dictionary<TKey, TValue>() where TKey : notnull
        {
            _dictionaries[typeof(Dictionary<TKey, TValue>)] = new BfDictionaryInfo(
                typeof(Dictionary<TKey, TValue>), typeof(TKey), typeof(TValue),
                typeof(KeyValuePair<TKey, TValue>), typeof(KeyValuePair<TKey, TValue>[]),
                EqualityComparer<TKey>.Default,
                () => new Dictionary<TKey, TValue>(),
                (d, k, v) => ((Dictionary<TKey, TValue>)d)[(TKey)k!] = v is TValue tv ? tv : default!,
                d => EnumeratePairs((Dictionary<TKey, TValue>)d));
            return this;
        }

        private static IEnumerable<KeyValuePair<object?, object?>> EnumeratePairs<TKey, TValue>(Dictionary<TKey, TValue> dict) where TKey : notnull
        {
            foreach (var kv in dict)
                yield return new KeyValuePair<object?, object?>(kv.Key, kv.Value);
        }
    }

    public sealed class BfClassBuilder<T> where T : class
    {
        private readonly List<BfMember> _members = new();
        internal IReadOnlyList<BfMember> Members => _members;

        /// <summary>A field; <paramref name="name"/> is the name in the stream.</summary>
        public BfClassBuilder<T> Field<TValue>(string name, Func<T, TValue> get, Action<T, TValue> set, params string[] aliases)
        {
            _members.Add(new BfMember(name, typeof(TValue),
                o => get((T)o),
                (o, v) => set((T)o, v is TValue tv ? tv : default!),
                aliases));
            return this;
        }

        /// <summary>An auto-property; it is stored under its compiler-generated backing field name, like BinaryFormatter does.</summary>
        public BfClassBuilder<T> Property<TValue>(string name, Func<T, TValue> get, Action<T, TValue> set, params string[] aliases)
        {
            var all = new string[aliases.Length + 1];
            all[0] = name;
            Array.Copy(aliases, 0, all, 1, aliases.Length);
            return Field("<" + name + ">k__BackingField", get, set, all);
        }
    }

    public sealed class BfStructBuilder<T> where T : struct
    {
        private readonly List<BfMember> _members = new();
        internal IReadOnlyList<BfMember> Members => _members;

        public BfStructBuilder<T> Field<TValue>(string name, Func<T, TValue> get, BfRefSetter<T, TValue> set, params string[] aliases)
        {
            _members.Add(new BfMember(name, typeof(TValue),
                o => get((T)o),
                (o, v) =>
                {
                    // o is the boxed struct held by the reader, so changing it in place is what we want
                    ref T target = ref Unsafe.Unbox<T>(o);
                    set(ref target, v is TValue tv ? tv : default!);
                },
                aliases));
            return this;
        }

        public BfStructBuilder<T> Property<TValue>(string name, Func<T, TValue> get, BfRefSetter<T, TValue> set, params string[] aliases)
        {
            var all = new string[aliases.Length + 1];
            all[0] = name;
            Array.Copy(aliases, 0, all, 1, aliases.Length);
            return Field("<" + name + ">k__BackingField", get, set, all);
        }
    }
}
