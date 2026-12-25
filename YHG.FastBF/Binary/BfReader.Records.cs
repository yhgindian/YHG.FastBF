using System;
using System.Globalization;
using System.IO;

namespace YHG.FastBF.Binary
{
    public partial class BfReader
    {
        private object? NextValue()
        {
            if (_pendingNulls > 0)
            {
                _pendingNulls--;
                return null;
            }

            return ReadRecord(ReadByte());
        }

        private object? ReadRecord(byte tag)
        {
            long pos = BaseStream.Position - 1;

            switch (tag)
            {
                case 0x01: // ClassWithId
                case 0x04: // SystemClassWithMembersAndTypes
                case 0x05: // ClassWithMembersAndTypes
                    return ReadClassRecord(tag);

                case 0x06: // BinaryObjectString
                    {
                        int id = ReadInt32();
                        string s = ReadString();
                        _objects[id] = s;
                        return s;
                    }

                case 0x07: // BinaryArray
                    return ReadBinaryArray();

                case 0x08: // MemberPrimitiveTyped
                    return ReadPrimitive(ReadByte());

                case 0x09: // MemberReference
                    return new NrbfRef(ReadInt32());

                case 0x0A: // ObjectNull
                    return null;

                case 0x0C: // BinaryLibrary
                    {
                        int libId = ReadInt32();
                        _libraries[libId] = ReadString();
                        return ReadRecord(ReadByte());
                    }

                case 0x0D: // ObjectNullMultiple256
                    _pendingNulls = Math.Max(0, ReadByte() - 1);
                    return null;

                case 0x0E: // ObjectNullMultiple
                    _pendingNulls = Math.Max(0, ReadInt32() - 1);
                    return null;

                case 0x0F: // ArraySinglePrimitive
                    {
                        int id = ReadInt32();
                        int len = ReadInt32();
                        byte prim = ReadByte();
                        object arr = ReadPrimitiveArray(len, prim);
                        _objects[id] = arr;
                        return arr;
                    }

                case 0x10: // ArraySingleObject
                case 0x11: // ArraySingleString
                    {
                        int id = ReadInt32();
                        int len = ReadInt32();
                        if (len < 0) throw new InvalidDataException($"Negative array length encountered at stream offset {pos}.");

                        var arr = new object?[len];
                        _objects[id] = arr;
                        for (int i = 0; i < len; i++)
                            arr[i] = NextValue();

                        return arr;
                    }

                default:
                    throw new InvalidDataException($"Unknown NRBF record tag 0x{tag:X2} at stream offset {pos}.");
            }
        }

        private NrbfClass ReadClassRecord(byte tag)
        {
            int objectId = ReadInt32();
            ClassInfo info;

            if (tag == 0x01)
            {
                int metaId = ReadInt32();
                if (!_classInfos.TryGetValue(metaId, out info!))
                    throw new InvalidDataException($"ClassWithId references unindexed metadata ID {metaId}.");
            }
            else
            {
                string rawName = ReadString();
                int count = ReadInt32();
                if (count < 0) throw new InvalidDataException($"Negative member count for type '{rawName}'.");

                var names = new string[count];
                for (int i = 0; i < count; i++)
                    names[i] = ReadString();

                byte[] types = ReadBytes(count);
                var additional = new object?[count];
                for (int i = 0; i < count; i++)
                    additional[i] = ReadAdditionalInfo(types[i]);

                string? asmName = null;
                if (tag == 0x05)
                {
                    int lId = ReadInt32();
                    _libraries.TryGetValue(lId, out asmName);
                }

                Binder?.Invoke(ref asmName, ref rawName);

                info = new ClassInfo
                {
                    Name = rawName,
                    MemberNames = names,
                    Types = types,
                    Additional = additional
                };

                _classInfos[objectId] = info;
            }

            var cls = new NrbfClass
            {
                ObjectId = objectId,
                ClassName = info.Name,
                MemberNames = info.MemberNames,
                Values = new object?[info.MemberNames.Length]
            };

            _objects[objectId] = cls;

            for (int i = 0; i < info.MemberNames.Length; i++)
            {
                cls.Values[i] = info.Types[i] == 0
                    ? ReadPrimitive((byte)info.Additional[i]!)
                    : NextValue();
            }

            return cls;
        }

        private object? ReadAdditionalInfo(byte binaryType)
        {
            if (binaryType == 0 || binaryType == 7)
                return ReadByte();

            if (binaryType == 3)
            {
                string tName = ReadString();
                string? aName = null;
                Binder?.Invoke(ref aName, ref tName);
                return tName;
            }

            if (binaryType == 4)
            {
                string tName = ReadString();
                int lId = ReadInt32();
                string? aName = _libraries.TryGetValue(lId, out var lib) ? lib : null;
                Binder?.Invoke(ref aName, ref tName);
                return (tName, lId);
            }

            return null;
        }

        private object ReadBinaryArray()
        {
            int id = ReadInt32();
            byte arrayType = ReadByte();
            int rank = ReadInt32();

            int length = 1;
            for (int r = 0; r < rank; r++)
                length *= ReadInt32();

            if (arrayType >= 3)
            {
                for (int r = 0; r < rank; r++)
                    ReadInt32(); // Lower bounds
            }

            byte binaryType = ReadByte();
            object? additional = ReadAdditionalInfo(binaryType);

            if (binaryType == 0)
            {
                object primArr = ReadPrimitiveArray(length, (byte)additional!);
                _objects[id] = primArr;
                return primArr;
            }

            var arr = new object?[length];
            _objects[id] = arr;
            for (int i = 0; i < length; i++)
                arr[i] = NextValue();

            return arr;
        }

        private object? ReadPrimitive(byte code) => code switch
        {
            1 => ReadBoolean(),
            2 => ReadByte(),
            3 => ReadChar(),
            5 => decimal.Parse(ReadString(), CultureInfo.InvariantCulture),
            6 => ReadDouble(),
            7 => ReadInt16(),
            8 => ReadInt32(),
            9 => ReadInt64(),
            10 => ReadSByte(),
            11 => ReadSingle(),
            12 => TimeSpan.FromTicks(ReadInt64()),
            13 => ReadDateTime(),
            14 => ReadUInt16(),
            15 => ReadUInt32(),
            16 => ReadUInt64(),
            17 => null,
            18 => ReadString(),
            _ => (object)ReadInt32()
        };

        private DateTime ReadDateTime()
        {
            long v = ReadInt64();
            return new DateTime(v & 0x3FFFFFFFFFFFFFFF, (DateTimeKind)(int)((ulong)v >> 62));
        }

        private object ReadPrimitiveArray(int len, byte code)
        {
            if (len < 0) throw new InvalidDataException("Negative primitive array length.");

            return code switch
            {
                1 => ReadBools(len),
                2 => ReadBytes(len),
                6 => ReadDoubles(len),
                7 => ReadInt16s(len),
                8 => ReadInt32s(len),
                9 => ReadInt64s(len),
                11 => ReadSingles(len),
                _ => ReadGenericPrimitives(len, code)
            };
        }

        private bool[] ReadBools(int len) { var a = new bool[len]; for (int i = 0; i < len; i++) a[i] = ReadBoolean(); return a; }
        private double[] ReadDoubles(int len) { var a = new double[len]; for (int i = 0; i < len; i++) a[i] = ReadDouble(); return a; }
        private short[] ReadInt16s(int len) { var a = new short[len]; for (int i = 0; i < len; i++) a[i] = ReadInt16(); return a; }
        private int[] ReadInt32s(int len) { var a = new int[len]; for (int i = 0; i < len; i++) a[i] = ReadInt32(); return a; }
        private long[] ReadInt64s(int len) { var a = new long[len]; for (int i = 0; i < len; i++) a[i] = ReadInt64(); return a; }
        private float[] ReadSingles(int len) { var a = new float[len]; for (int i = 0; i < len; i++) a[i] = ReadSingle(); return a; }
        private object?[] ReadGenericPrimitives(int len, byte code) { var a = new object?[len]; for (int i = 0; i < len; i++) a[i] = ReadPrimitive(code); return a; }
    }
}