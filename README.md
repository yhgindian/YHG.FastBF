# YHG.FastBF

A high-performance, zero-dependency [MS-NRBF] (BinaryFormatter) serialization and deserialization engine for modern .NET.

[![NuGet Version](https://img.shields.io/nuget/v/YHG.FastBF.svg)](https://www.nuget.org/packages/YHG.FastBF)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![.NET Version](https://img.shields.io/badge/.NET-8.0%20%7C%209.0%20%7C%2010.0-purple.svg)](https://dotnet.microsoft.com/)
[![Native AOT](https://img.shields.io/badge/Native%20AOT-reflection--free%20API-brightgreen.svg)](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

---

## Overview

Starting with .NET 8 and .NET 9, Microsoft marked `BinaryFormatter` obsolete and completely disabled it by default due to critical remote code execution (RCE) attack vectors. 

**YHG.FastBF** provides a secure, standalone replacement designed to read and write the official Microsoft .NET Remoting Binary Format (`[MS-NRBF]`) specification. It allows modern applications to serialize and hydrate binary streams, Unity asset structures, and legacy save containers without relying on deprecated framework APIs.

---

## Features

- **Protocol Compliant:** Fully implements major wire tags of the `[MS-NRBF]` specification.
- **Native AOT & Trimming:** Reading (`IBfReadable`) and writing with a `BfTypeRegistry` use no reflection and no runtime code generation. The reflection based `WriteRootClass(obj)` is still there for JIT apps and is marked `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`.
- **Throughput:** The reflection writer uses compiled `Expression` trees, or plain `FieldInfo` access when dynamic code is not available.
- **Cross-Framework Interoperability:** Automatically aliases modern `System.Private.CoreLib` types to legacy `mscorlib, Version=4.0.0.0` for backward compatibility with Unity and .NET Framework.
- **Graph Resolution:** Multi-pass object tracking resolves circular references and shared object instances safely.
- **Dictionary & Collection Hydration:** Native support for generic dictionaries, key-value pair arrays, and primitive lists.
- **Zero External Dependencies:** Pure managed code running seamlessly across `AnyCPU` (x86, x64, ARM64).

---

## Installation

### .NET CLI
```bash
dotnet add package YHG.FastBF
```

### Package Manager
```powershell
Install-Package YHG.FastBF
```

---

## Quick Start

### 1. Model

A type that should be read implements `IBfReadable`. `NrbfClass` is the untyped record graph of the stream, so reading needs no reflection:

```csharp
using System.Collections.Generic;
using YHG.FastBF.Abstractions;
using YHG.FastBF.Binary;

[Serializable]
public sealed class PlayerProfile : IBfReadable, IBfDeserialized
{
    public int Level { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public Dictionary<string, int> Inventory { get; set; } = new();

    public void ReadBf(NrbfClass record)
    {
        // auto-property backing fields are stored as "<Name>k__BackingField"
        Level = record.Get<int>("<Level>k__BackingField");
        PlayerName = record.Get<string>("<PlayerName>k__BackingField") ?? string.Empty;

        if (record["<Inventory>k__BackingField"] is NrbfClass dict)
        {
            foreach (var pair in dict.GetDictionaryPairs())
                Inventory[(string)pair.Key!] = NrbfClass.ToInt(pair.Value);
        }
    }

    public void OnDeserialized() { }
}
```

### 2. Writing (Native AOT safe)

Register every class, array, list and dictionary that is written. Nothing is dropped silently: a type that is not registered throws `BfTypeNotRegisteredException`.

```csharp
using YHG.FastBF.Binary;
using YHG.FastBF.Metadata;

var registry = new BfTypeRegistry()
    .Dictionary<string, int>()
    .Class(() => new PlayerProfile(), c => c
        .Property("Level", o => o.Level, (o, v) => o.Level = v)
        .Property("PlayerName", o => o.PlayerName, (o, v) => o.PlayerName = v)
        .Property("Inventory", o => o.Inventory, (o, v) => o.Inventory = v));

using (var stream = File.Create("savedata.bin"))
using (var writer = new BfWriter(stream))
{
    writer.WriteRootClass(profile, registry);
}
```

Apps that are not trimmed or compiled with Native AOT can skip the registry and let FastBF use reflection: `writer.WriteRootClass(profile);`

### 3. Reading

```csharp
using (var stream = File.OpenRead("savedata.bin"))
using (var reader = new BfReader(stream))
{
    PlayerProfile profile = reader.ReadRootClass<PlayerProfile>();
    Console.WriteLine($"Loaded: {profile.PlayerName} (Level {profile.Level})");
}
```

The stream can come from FastBF or from a real `BinaryFormatter`. Both directions are tested against it.

### Upgrading from 1.x

- `ReadRootClass<T>()` no longer uses reflection. `T` has to implement `IBfReadable` (see above), or use `ReadRawRoot()` to work with the `NrbfClass` graph directly.
- `IBfReadable` and `IBfDeserialized` moved to the `YHG.FastBF.Abstractions` namespace.
- `WriteRootClass(obj)` still works with reflection. Use `WriteRootClass(obj, registry)` for trimmed or Native AOT apps.

---

## Supported [MS-NRBF] Records

| Tag | Record Name | Status |
| :---: | :--- | :---: |
| `0x00` | `SerializedStreamHeader` | Supported |
| `0x01` | `ClassWithId` | Supported |
| `0x04` | `SystemClassWithMembers` | Supported |
| `0x05` | `ClassWithMembersAndTypes` | Supported |
| `0x06` | `BinaryObjectString` | Supported |
| `0x07` | `BinaryArray` | Supported |
| `0x08` | `MemberPrimitiveTyped` | Supported |
| `0x09` | `MemberReference` | Supported |
| `0x0A` | `ObjectNull` | Supported |
| `0x0B` | `MessageEnd` | Supported |
| `0x0C` | `BinaryLibrary` | Supported |
| `0x0D` | `ObjectNullMultiple256` | Supported |
| `0x0E` | `ObjectNullMultiple` | Supported |
| `0x0F` | `ArraySinglePrimitive` | Supported |
| `0x10` | `ArraySingleObject` | Supported |
| `0x11` | `ArraySingleString` | Supported |

---

## License

This project is licensed under the [MIT License](LICENSE).

## IBfSerializable (2.1.0): read and write without a registry

Works with Native AOT. No reflection.

```csharp
public class Texture : IBfSerializable
{
    public string name = "";
    public int width;

    public void WriteBf(NrbfClass r)
    {
        r.Set("name", name);
        r.Set("width", width);
    }

    public void ReadBf(NrbfClass r)
    {
        name = r.Get<string>("name") ?? "";
        width = r.Get<int>("width");
    }
}

using (var w = new BfWriter(File.Create("t.bin")))
    w.WriteBfRoot(new Texture { name = "wood", width = 64 });

using (var rd = new BfReader(File.OpenRead("t.bin")))
{
    var t = rd.ReadRootClass<Texture>();
}
```

| Value | Write | Read |
|---|---|---|
| number, bool, string, enum, DateTime, primitive array | `Set` | `Get<T>` |
| class / struct | `Set` | `GetObject<T>` / `GetStruct<T>` |
| array | `SetArray` | `GetArray<T>` / `GetObjectArray<T>` / `GetStructArray<T>` |
| List | `SetList` | `GetList<T>` / `GetObjectList<T>` / `GetStructList<T>` |
| Dictionary | `SetDict` | `GetDict<K,V>` / `GetObjectDict<K,V>` / `GetObjectArrayDict<K,V>` |

Collections inside collections and dictionaries with struct values have no read helper.
