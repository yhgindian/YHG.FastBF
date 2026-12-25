using System;
using System.Collections.Generic;
using YHG.FastBF.Abstractions;
using YHG.FastBF.Metadata;

namespace YHG.FastBF.Binary
{
    // Typed Set/Get helpers. Everything here is generic code only: no reflection.
    public partial class NrbfClass
    {
        private readonly Dictionary<string, Type> _declared = new(StringComparer.OrdinalIgnoreCase);

        internal BfTypeRegistry? Registry { get; set; }

        /// <summary>The object already read from this record (keeps shared references shared).</summary>
        internal object? Instance { get; set; }

        internal Type DeclaredType(string name) =>
            _declared.TryGetValue(name, out Type? t) ? t : this[name]?.GetType() ?? typeof(object);

        #region Write

        /// <summary>A number, bool, string, enum, DateTime, primitive array or an IBfSerializable object.</summary>
        public NrbfClass Set<T>(string name, T value)
        {
            this[name] = value;
            _declared[name] = typeof(T);
            return this;
        }

        /// <summary>T[] of objects, strings or primitives.</summary>
        public NrbfClass SetArray<T>(string name, T[]? value)
        {
            Registry?.Array<T>();
            return Set(name, value);
        }

        public NrbfClass SetList<T>(string name, List<T>? value)
        {
            Registry?.List<T>();
            return Set(name, value);
        }

        public NrbfClass SetDict<TKey, TValue>(string name, Dictionary<TKey, TValue>? value) where TKey : notnull
        {
            Registry?.Dictionary<TKey, TValue>();
            return Set(name, value);
        }

        #endregion

        #region Read

        /// <summary>A nested class. Returns null when the value is missing.</summary>
        public T? GetObject<T>(string name) where T : class, IBfReadable, new() => ToObject<T>(this[name]);

        /// <summary>A nested struct.</summary>
        public T GetStruct<T>(string name) where T : struct, IBfReadable => ToStruct<T>(this[name]);

        /// <summary>T[] of structs.</summary>
        public T[] GetStructArray<T>(string name) where T : struct, IBfReadable =>
            ReadItems(this[name], v => ToStruct<T>(v));

        /// <summary>List of structs.</summary>
        public List<T> GetStructList<T>(string name) where T : struct, IBfReadable => new(GetStructArray<T>(name));

        /// <summary>T[] of strings, numbers or enums.</summary>
        public T[] GetArray<T>(string name) => ReadItems(this[name], v => ConvertTo<T>(v, default)!);

        /// <summary>T[] of classes.</summary>
        public T[] GetObjectArray<T>(string name) where T : class, IBfReadable, new() =>
            ReadItems(this[name], v => ToObject<T>(v)!);

        /// <summary>List of strings, numbers or enums.</summary>
        public List<T> GetList<T>(string name) => new(ReadItems(this[name], v => ConvertTo<T>(v, default)!));

        /// <summary>List of classes.</summary>
        public List<T> GetObjectList<T>(string name) where T : class, IBfReadable, new() =>
            new(ReadItems(this[name], v => ToObject<T>(v)!));

        /// <summary>Dictionary with string, number or enum values.</summary>
        public Dictionary<TKey, TValue> GetDict<TKey, TValue>(string name) where TKey : notnull =>
            ReadDict<TKey, TValue>(name, v => ConvertTo<TValue>(v, default)!);

        /// <summary>Dictionary whose values are arrays of classes or structs.</summary>
        public Dictionary<TKey, TValue[]> GetObjectArrayDict<TKey, TValue>(string name)
            where TKey : notnull where TValue : IBfReadable, new() =>
            ReadDict<TKey, TValue[]>(name, v => ReadItems(v, x => ToItem<TValue>(x)!));

        /// <summary>Dictionary with class or struct values.</summary>
        public Dictionary<TKey, TValue> GetObjectDict<TKey, TValue>(string name)
            where TKey : notnull where TValue : IBfReadable, new() =>
            ReadDict<TKey, TValue>(name, v => ToItem<TValue>(v)!);

        private Dictionary<TKey, TValue> ReadDict<TKey, TValue>(string name, Func<object?, TValue> convert) where TKey : notnull
        {
            var result = new Dictionary<TKey, TValue>();
            if (this[name] is NrbfClass dict)
                foreach (var pair in dict.GetDictionaryPairs())
                    result[ConvertTo<TKey>(pair.Key, default)!] = convert(pair.Value);
            return result;
        }

        // accepts an array, or a List<T> record (_items + _size)
        private static T[] ReadItems<T>(object? raw, Func<object?, T> convert)
        {
            int count = -1;
            if (raw is NrbfClass list)
            {
                count = ToInt(list["_size"]);
                raw = list["_items"];
            }

            if (raw is T[] same) // primitive arrays arrive already typed
                return count < 0 || count == same.Length ? same : same[..count];

            if (raw is not System.Collections.IList items) return Array.Empty<T>();

            var result = new T[count < 0 ? items.Count : count];
            for (int i = 0; i < result.Length; i++) result[i] = convert(items[i]);
            return result;
        }

        private static T? ToObject<T>(object? raw) where T : class, IBfReadable, new() => ToItem<T>(raw);

        private static T? ToItem<T>(object? raw) where T : IBfReadable, new()
        {
            if (raw is not NrbfClass record) return default;
            if (!typeof(T).IsValueType && record.Instance is T existing) return existing;

            var item = new T();
            if (!typeof(T).IsValueType) record.Instance = item; // before ReadBf, so that cycles end here
            item.ReadBf(record);
            if (item is IBfDeserialized cb) cb.OnDeserialized();
            return item;
        }

        private static T ToStruct<T>(object? raw) where T : struct, IBfReadable
        {
            var item = default(T);
            if (raw is NrbfClass record) item.ReadBf(record);
            return item;
        }

        #endregion
    }
}
