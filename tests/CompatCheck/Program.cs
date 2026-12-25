using System.Runtime.Serialization.Formatters.Binary;
using YHG.FastBF.Abstractions;
using YHG.FastBF.Binary;
using YHG.FastBF.Metadata;

[Serializable]
public sealed class SettingsData : IBfReadable
{
    public Dictionary<string, string> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public void ReadBf(NrbfClass record)
    {
        var dict = (record["<Values>k__BackingField"] ?? record["Values"]) as NrbfClass;
        if (dict == null) return;
        foreach (var kv in dict.GetDictionaryPairs())
            if (kv.Key is string k) Values[k] = kv.Value as string ?? string.Empty;
    }
}

[Serializable] public class Node : IBfSerializable
{
    public string Name; public Mode Kind; public Node Self, Friend; public List<Node> Children;
    public Dictionary<int, Node> ById; public int[] Numbers; public string[] Tags;
    public void WriteBf(NrbfClass r)
    {
        r.Set("Name", Name); r.Set("Kind", Kind); r.Set("Self", Self); r.Set("Friend", Friend);
        r.SetList("Children", Children); r.SetDict("ById", ById); r.Set("Numbers", Numbers); r.SetArray("Tags", Tags);
    }
    public void ReadBf(NrbfClass r)
    {
        Name = r.Get<string>("Name"); Kind = r.Get<Mode>("Kind"); Self = r.GetObject<Node>("Self"); Friend = r.GetObject<Node>("Friend");
        Children = r.GetObjectList<Node>("Children"); ById = r.GetObjectDict<int, Node>("ById");
        Numbers = r.GetArray<int>("Numbers"); Tags = r.GetArray<string>("Tags");
    }
}

[Serializable] public enum Mode { A = 1, B = 2 }
[Serializable] public struct Vec { public float X, Y; }
[Serializable] public class Child { public string Name; public int Score; }
[Serializable] public class Profile
{
    public int Level { get; set; }
    public string PlayerName { get; set; }
    public bool Flag; public double Ratio; public Mode Kind; public Vec Pos; public Child Kid;
    public int[] Numbers; public string[] Tags; public Child[] Kids;
    public Dictionary<string,int> Inventory; public List<int> Items;
}

static class T
{
    static int fail;
    static void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fail++; }
    static bool SameSettings(SettingsData a, SettingsData b) =>
        a.Values.Count == b.Values.Count && a.Values.All(kv => b.Values.TryGetValue(kv.Key, out var v) && v == kv.Value);

    static BfTypeRegistry SettingsReg() => new BfTypeRegistry()
        .Dictionary<string, string>()
        .Class(() => new SettingsData(), b => b.Property("Values", o => o.Values, (o, v) => o.Values = v));

    static BfTypeRegistry ProfileReg() => new BfTypeRegistry()
        .Class(() => new Child(), b => b.Field("Name", o => o.Name, (o, v) => o.Name = v).Field("Score", o => o.Score, (o, v) => o.Score = v))
        .Struct<Vec>(b => b.Field("X", o => o.X, (ref Vec o, float v) => o.X = v).Field("Y", o => o.Y, (ref Vec o, float v) => o.Y = v))
        .Array<int>().Array<string>().Array<Child>().List<int>().Dictionary<string, int>()
        .Class(() => new Profile(), b => b
            .Property("Level", o => o.Level, (o, v) => o.Level = v).Property("PlayerName", o => o.PlayerName, (o, v) => o.PlayerName = v)
            .Field("Flag", o => o.Flag, (o, v) => o.Flag = v).Field("Ratio", o => o.Ratio, (o, v) => o.Ratio = v)
            .Field("Kind", o => o.Kind, (o, v) => o.Kind = v).Field("Pos", o => o.Pos, (o, v) => o.Pos = v)
            .Field("Kid", o => o.Kid, (o, v) => o.Kid = v).Field("Numbers", o => o.Numbers, (o, v) => o.Numbers = v)
            .Field("Tags", o => o.Tags, (o, v) => o.Tags = v).Field("Kids", o => o.Kids, (o, v) => o.Kids = v)
            .Field("Inventory", o => o.Inventory, (o, v) => o.Inventory = v).Field("Items", o => o.Items, (o, v) => o.Items = v));

    static bool SameProfile(Profile a, Profile b) =>
        a.Level == b.Level && a.PlayerName == b.PlayerName && a.Flag == b.Flag && a.Ratio == b.Ratio && a.Kind == b.Kind && a.Pos.X == b.Pos.X && a.Pos.Y == b.Pos.Y
        && a.Kid?.Name == b.Kid?.Name && a.Kid?.Score == b.Kid?.Score && a.Numbers.SequenceEqual(b.Numbers) && a.Tags.SequenceEqual(b.Tags)
        && a.Kids.Select(k => k.Name + k.Score).SequenceEqual(b.Kids.Select(k => k.Name + k.Score))
        && a.Inventory.OrderBy(k => k.Key).SequenceEqual(b.Inventory.OrderBy(k => k.Key)) && a.Items.SequenceEqual(b.Items);

    static void Main()
    {
        var s = new SettingsData();
        s.Values["Theme"] = "Dark"; s.Values["Lang"] = "hi"; s.Values["Empty"] = ""; s.Values["Path"] = @"C:\Users\Lenovo\x";
        for (int i = 0; i < 40; i++) s.Values["key" + i] = "value " + i; // forces bigger hash size

        // 1. real BinaryFormatter bytes -> FastBF reader (IBfReadable)
        byte[] bf; using (var ms = new MemoryStream()) { new BinaryFormatter().Serialize(ms, s); bf = ms.ToArray(); }
        try { using var r = new BfReader(new MemoryStream(bf)); Check("settings: BinaryFormatter -> FastBF IBfReadable", SameSettings(s, r.ReadRootClass<SettingsData>())); } catch (Exception e) { Check("1: " + e, false); }

        // 2. reflection writer (what 1.0.x users have on disk) -> FastBF reader
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(s); ms.Position = 0; using var r = new BfReader(ms); Check("settings: reflection writer -> FastBF reader", SameSettings(s, r.ReadRootClass<SettingsData>())); } catch (Exception e) { Check("2: " + e, false); }

        // 3. registry writer (no reflection) -> FastBF reader
        var reg = SettingsReg();
        byte[] regBytes = null;
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(s, reg); regBytes = ms.ToArray(); using var r = new BfReader(new MemoryStream(regBytes)); Check("settings: registry writer -> FastBF reader", SameSettings(s, r.ReadRootClass<SettingsData>())); } catch (Exception e) { Check("3: " + e, false); }

        // 4. registry writer -> real BinaryFormatter
        try { var q = (SettingsData)new BinaryFormatter().Deserialize(new MemoryStream(regBytes)); Check("settings: registry writer -> BinaryFormatter", SameSettings(s, q)); } catch (Exception e) { Check("4: " + e, false); }

        // 5. empty settings
        try { var e0 = new SettingsData(); var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(e0, reg); ms.Position = 0; using var r = new BfReader(ms); Check("settings: empty dictionary", r.ReadRootClass<SettingsData>().Values.Count == 0); } catch (Exception e) { Check("5: " + e, false); }

        // 6. unicode values
        try { var u = new SettingsData(); u.Values["Naam"] = "नवीन ओझा ✓"; var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(u, reg); ms.Position = 0; using var r = new BfReader(ms); Check("settings: unicode", SameSettings(u, r.ReadRootClass<SettingsData>())); } catch (Exception e) { Check("6: " + e, false); }

        // 7. bigger type graph: registry & reflection writers -> real BinaryFormatter
        var p = new Profile { Level = 7, PlayerName = "Naveen", Flag = true, Ratio = 1.5, Kind = Mode.B, Pos = new Vec { X = 1, Y = 2 }, Kid = new Child { Name = "k", Score = 3 }, Numbers = new[] { 1, 2, 3 }, Tags = new[] { "a", "b" }, Kids = new[] { new Child { Name = "x", Score = 1 }, new Child { Name = "y", Score = 2 } }, Inventory = new() { { "sword", 1 }, { "gem", 5 } }, Items = new() { 4, 5, 6 } };
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(p, ProfileReg()); ms.Position = 0; Check("profile: registry writer -> BinaryFormatter", SameProfile(p, (Profile)new BinaryFormatter().Deserialize(ms))); } catch (Exception e) { Check("7a: " + e, false); }
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(p); ms.Position = 0; Check("profile: reflection writer -> BinaryFormatter", SameProfile(p, (Profile)new BinaryFormatter().Deserialize(ms))); } catch (Exception e) { Check("7b: " + e, false); }
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteRootClass(p, new BfTypeRegistry()); Check("missing registration throws", false); } catch (BfTypeNotRegisteredException) { Check("missing registration throws", true); } catch (Exception e) { Check("7c wrong ex " + e.GetType(), false); }

        // 9. IBfSerializable writer (no registry) -> real BinaryFormatter and back
        var kid = new Node { Name = "kid", Children = new(), ById = new(), Numbers = new int[0], Tags = new string[0] };
        var n = new Node { Name = "root", Kind = Mode.B, Friend = kid, Children = new() { kid }, ById = new() { { 3, kid } }, Numbers = new[] { 1, 2 }, Tags = new[] { "a", null } };
        n.Self = n;
        bool SameNode(Node q) => q.Name == "root" && q.Kind == Mode.B && ReferenceEquals(q.Self, q) && ReferenceEquals(q.Friend, q.Children[0])
            && ReferenceEquals(q.Friend, q.ById[3]) && q.Friend.Name == "kid" && q.Numbers.SequenceEqual(n.Numbers) && q.Tags.SequenceEqual(n.Tags);
        try { var ms = new MemoryStream(); using (var w = new BfWriter(ms, System.Text.Encoding.UTF8, true)) w.WriteBfRoot(n); ms.Position = 0; Check("serializable: WriteBfRoot -> BinaryFormatter", SameNode((Node)new BinaryFormatter().Deserialize(ms))); ms.Position = 0; using var r = new BfReader(ms); Check("serializable: WriteBfRoot -> FastBF reader", SameNode(r.ReadRootClass<Node>())); } catch (Exception e) { Check("9: " + e, false); }
        try { var ms = new MemoryStream(); new BinaryFormatter().Serialize(ms, n); ms.Position = 0; using var r = new BfReader(ms); Check("serializable: BinaryFormatter -> FastBF reader", SameNode(r.ReadRootClass<Node>())); } catch (Exception e) { Check("10: " + e, false); }

        // 8. reader error handling: garbage / truncated stream must throw, not hang
        try { using var r = new BfReader(new MemoryStream(new byte[] { 1, 2, 3 })); r.ReadRootClass<SettingsData>(); Check("garbage throws", false); } catch (Exception) { Check("garbage throws", true); }
        try { using var r = new BfReader(new MemoryStream(regBytes.Take(regBytes.Length / 2).ToArray())); r.ReadRootClass<SettingsData>(); Check("truncated throws", false); } catch (Exception) { Check("truncated throws", true); }

        Console.WriteLine(fail == 0 ? "ALL OK" : $"{fail} FAILED");
    }
}
