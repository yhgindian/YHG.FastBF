using System;
using System.Collections.Generic;
using System.Globalization;

namespace YHG.FastBF.Binary
{
    /// <summary>
    /// Represents an untyped NRBF Class record graph.
    /// Provides 100% Native AOT dynamic access without runtime reflection or IL generation.
    /// </summary>
    public partial class NrbfClass
    {
        private string[] _memberNames = Array.Empty<string>();
        private object?[] _values = Array.Empty<object?>();

        public int ObjectId { get; set; }
        public string ClassName { get; set; } = string.Empty;

        public string[] MemberNames
        {
            get => _memberNames;
            set => _memberNames = value ?? Array.Empty<string>();
        }

        public object?[] Values
        {
            get => _values;
            set => _values = value ?? Array.Empty<object?>();
        }

        #region Constructors

        public NrbfClass() { }

        public NrbfClass(string className)
        {
            ClassName = className;
        }

        public NrbfClass(string className, string[] memberNames, object?[] values)
        {
            ClassName = className;
            MemberNames = memberNames;
            Values = values;
        }

        #endregion

        #region Indexer & Dynamic Access

        /// <summary>
        /// Gets or sets a field value by its member name.
        /// If setting a property that doesn't exist, it dynamically expands the schema.
        /// </summary>
        public object? this[string memberName]
        {
            get
            {
                int idx = IndexOfMember(memberName);
                return idx >= 0 && idx < _values.Length ? _values[idx] : null;
            }
            set
            {
                int idx = IndexOfMember(memberName);
                if (idx >= 0)
                {
                    _values[idx] = value;
                }
                else
                {
                    int oldLen = _memberNames.Length;
                    Array.Resize(ref _memberNames, oldLen + 1);
                    Array.Resize(ref _values, oldLen + 1);
                    _memberNames[oldLen] = memberName;
                    _values[oldLen] = value;
                }
            }
        }

        private int IndexOfMember(string name)
        {
            for (int i = 0; i < _memberNames.Length; i++)
            {
                if (string.Equals(_memberNames[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public bool Contains(string memberName) => IndexOfMember(memberName) >= 0;

        #endregion

        #region Fluent API

        /// <summary>
        /// Adds or updates a field fluent-style: new NrbfClass("Header").Set("author", "Naveen")
        /// </summary>
        public NrbfClass Set(string memberName, object? value)
        {
            this[memberName] = value;
            return this;
        }

        #endregion

        #region Safe AOT Primitive Extractors

        /// <summary>
        /// Type-safe getter with fallback.
        /// </summary>
        public T? Get<T>(string memberName, T? defaultValue = default)
        {
            return ConvertTo(this[memberName], defaultValue);
        }

        private static T? ConvertTo<T>(object? val, T? defaultValue)
        {
            if (val == null) return defaultValue;

            if (val is T typedVal) return typedVal;

            Type targetType = typeof(T);

            if (targetType.IsEnum)
            {
                object? raw = val is NrbfClass e ? e["value__"] : val;
                if (raw is null or NrbfClass) return defaultValue;
                return (T)Enum.ToObject(targetType, raw);
            }

            if (targetType == typeof(int)) return (T)(object)ToInt(val);
            if (targetType == typeof(float)) return (T)(object)ToFloat(val);
            if (targetType == typeof(double)) return (T)(object)ToDouble(val);
            if (targetType == typeof(long)) return (T)(object)ToLong(val);
            if (targetType == typeof(bool)) return (T)(object)ToBool(val);
            if (targetType == typeof(string)) return (T)(object)(val.ToString() ?? string.Empty);
            if (targetType == typeof(byte[])) return val is byte[] b ? (T)(object)b : defaultValue;

            try
            {
                return (T)Convert.ChangeType(val, targetType, CultureInfo.InvariantCulture);
            }
            catch
            {
                return defaultValue;
            }
        }

        public static int ToInt(object? val)
        {
            // Agar val ek NrbfClass hai (jaise Enum record jisme "value__" field hota hai)
            if (val is NrbfClass rc)
            {
                if (rc.Contains("value__"))
                    return ToInt(rc["value__"]);
            }

            return val switch
            {
                null => 0,
                int i => i,
                short s => s,
                byte b => b,
                long l => (int)l,
                uint u => (int)u,
                float f => (int)f,
                double d => (int)d,
                string str when int.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out int parsed) => parsed,
                _ => 0
            };
        }

        public static float ToFloat(object? val)
        {
            return val switch
            {
                null => 0f,
                float f => f,
                double d => (float)d,
                int i => i,
                long l => l,
                string str when float.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out float parsed) => parsed,
                _ => 0f
            };
        }

        public static double ToDouble(object? val)
        {
            return val switch
            {
                null => 0.0,
                double d => d,
                float f => f,
                int i => i,
                long l => l,
                string str when double.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out double parsed) => parsed,
                _ => 0.0
            };
        }

        public static long ToLong(object? val)
        {
            return val switch
            {
                null => 0L,
                long l => l,
                int i => i,
                short s => s,
                byte b => b,
                string str when long.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out long parsed) => parsed,
                _ => 0L
            };
        }

        public static bool ToBool(object? val)
        {
            return val switch
            {
                null => false,
                bool b => b,
                int i => i != 0,
                long l => l != 0,
                string str when bool.TryParse(str, out bool parsed) => parsed,
                _ => false
            };
        }

        #endregion

        #region Dictionary Enumeration Helper

        /// <summary>
        /// Reads serialized KeyValuePairs from a dictionary record graph without generic reflection.
        /// </summary>
        public IEnumerable<KeyValuePair<object?, object?>> GetDictionaryPairs()
        {
            object? kvpObj = this["KeyValuePairs"];
            if (kvpObj is not object?[] kvpArray) yield break;

            foreach (object? item in kvpArray)
            {
                if (item is NrbfClass entryClass)
                {
                    yield return new KeyValuePair<object?, object?>(entryClass["key"], entryClass["value"]);
                }
            }
        }

        #endregion
    }
}