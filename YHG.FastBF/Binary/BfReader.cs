using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using YHG.FastBF.Abstractions;

namespace YHG.FastBF.Binary
{
    public partial class BfReader : BinaryReader
    {
        #region Internal Definitions

        internal sealed class NrbfRef
        {
            public readonly int Id;
            public NrbfRef(int id) => Id = id;
        }

        internal sealed class ClassInfo
        {
            public string Name = string.Empty;
            public string[] MemberNames = Array.Empty<string>();
            public byte[] Types = Array.Empty<byte>();
            public object?[] Additional = Array.Empty<object?>();
        }

        #endregion

        #region Fields & State

        private readonly Dictionary<int, object> _objects = new(64);
        private readonly Dictionary<int, ClassInfo> _classInfos = new(32);
        private readonly Dictionary<int, string> _libraries = new(16);
        private int _pendingNulls;

        #endregion

        #region Properties & Bindings

        public NrbfBindToTypeBinderDelegate? Binder { get; set; }

        public int RootId { get; private set; }
        public int HeaderId { get; private set; }
        public int MajorVersion { get; private set; }
        public int MinorVersion { get; private set; }

        #endregion

        #region Constructors

        public BfReader(Stream input) : base(input, Encoding.UTF8, leaveOpen: false) { }
        public BfReader(Stream input, Encoding encoding, bool leaveOpen) : base(input, encoding, leaveOpen) { }

        #endregion

        #region 100% Native AOT Public API

        /// <summary>
        /// Reads the root object directly as a raw, untyped NrbfClass record graph.
        /// Zero reflection overhead, zero trimmer risk, 100% Native AOT Compatible.
        /// </summary>
        public NrbfClass ReadRawRoot()
        {
            ParseStream();

            if (_objects.TryGetValue(RootId, out object? resolvedRoot) && resolvedRoot is NrbfClass rc)
                return rc;

            throw new InvalidDataException("No valid root class record found in the NRBF stream.");
        }

        /// <summary>
        /// Hydrates a strongly-typed class that implements IBfReadable.
        /// Uses direct interface vtable invocation with ZERO runtime reflection.
        /// </summary>
        public T ReadRootClass<T>() where T : IBfReadable, new()
        {
            NrbfClass rawRoot = ReadRawRoot();
            T target = new();
            rawRoot.Instance = target; // so that references back to the root give this object
            target.ReadBf(rawRoot);

            if (target is IBfDeserialized cb)
                cb.OnDeserialized();

            return target;
        }

        #endregion

        #region Stream Initialization

        private void ParseStream()
        {
            _objects.Clear();
            _classInfos.Clear();
            _libraries.Clear();
            _pendingNulls = 0;

            long start = BaseStream.Position;
            byte header = ReadByte();
            if (header != 0x00)
                throw new InvalidDataException($"Invalid NRBF stream: expected header 0x00, got 0x{header:X2} at offset {start}.");

            RootId = ReadInt32();
            HeaderId = ReadInt32();
            MajorVersion = ReadInt32();
            MinorVersion = ReadInt32();

            while (BaseStream.Position < BaseStream.Length)
            {
                byte tag = ReadByte();
                if (tag == 0x0B) break; // MessageEnd
                ReadRecord(tag);
            }

            ResolveReferences();
        }

        #endregion
    }
}